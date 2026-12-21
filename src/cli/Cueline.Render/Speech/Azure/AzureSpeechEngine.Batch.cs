using System.IO.Compression;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using Cueline.Artifacts;

namespace Cueline.Render.Speech;

internal sealed partial class AzureSpeechEngine
{
    /// <summary>The batch synthesis API's version, as its documentation uses it.</summary>
    internal const string BatchApiVersion = "2024-04-01";

    /// <summary>How long a paragraph may take in the batch queue before the run gives up on it.</summary>
    internal static readonly TimeSpan BatchPatience = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Says one paragraph through Azure's batch synthesis API and returns when each word was said.
    /// <para>
    /// By https://learn.microsoft.com/azure/ai-services/speech-service/batch-synthesis: a job is made with
    /// <c>PUT {region}.api.cognitive.microsoft.com/texttospeech/batchsyntheses/{id}?api-version=2024-04-01</c>
    /// (<c>inputKind</c> <c>"SSML"</c>, one input, <c>properties.wordBoundaryEnabled</c>), asked for with
    /// <c>GET</c> until its <c>status</c> is <c>"Succeeded"</c> or <c>"Failed"</c>, and its
    /// <c>outputs.result</c> is a ZIP holding <c>0001.mp3</c> and <c>0001.word.json</c>. The job is
    /// deleted once its result is read; one left behind by a run that died is deleted by Azure after
    /// its <c>timeToLiveInHours</c>.
    /// </para>
    /// </summary>
    private async Task<IReadOnlyList<VoiceWord>> BatchAsync(
        string ssml, VoiceChoice voice, string outputPath, IReadOnlyList<string> risky, CancellationToken cancellationToken)
    {
        var (key, region) = Credentials();
        var id = $"cueline-{Guid.NewGuid():N}";
        var job = $"https://{region}.api.cognitive.microsoft.com/texttospeech/batchsyntheses/{id}?api-version={BatchApiVersion}";

        var body = new JsonObject
        {
            ["description"] = "cueline",
            ["inputKind"] = "SSML",
            ["inputs"] = new JsonArray(new JsonObject { ["content"] = ssml }),
            ["properties"] = new JsonObject
            {
                ["outputFormat"] = OutputFormat,
                ["wordBoundaryEnabled"] = true,
                ["sentenceBoundaryEnabled"] = false,
                ["concatenateResult"] = false,
                ["timeToLiveInHours"] = 24,
            },
        }.ToJsonString();

        using (var created = await SendAsync(
            () =>
            {
                var request = Request(HttpMethod.Put, job, key);

                request.Content = CloudHttp.Json(body);

                return request;
            },
            cancellationToken))
        {
            // A resource that cannot make batch jobs — its tier, or its region, which the documentation
            // says not every one offers — still says the paragraph the quick way. The words are then
            // estimated, as for an engine that cannot tell; a wrong key is refused there too, and
            // explained.
            if (created.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
            {
                await SpeakSsmlAsync(ssml, voice, outputPath, risky, cancellationToken);

                return [];
            }

            await Check(created, $"voice '{voice.Voice}' (batch synthesis)", cancellationToken);
        }

        try
        {
            var result = await AwaitBatchAsync(job, key, voice, risky, cancellationToken);

            // The result is a link with its own signature to a blob; the Speech key has no business there.
            using var zip = await SendAsync(
                () => new HttpRequestMessage(HttpMethod.Get, result), cancellationToken);

            if (!zip.IsSuccessStatusCode)
                throw new RenderException(
                    $"{Service} made the audio for voice '{voice.Voice}', and its result could not be downloaded (HTTP {(int)zip.StatusCode}).");

            var (audio, words) = BatchResult(await zip.Content.ReadAsByteArrayAsync(cancellationToken), voice.Voice);

            await WriteAudioAsync(audio, outputPath, voice.Voice, cancellationToken);

            return words;
        }
        finally
        {
            await ForgetAsync(job, key);
        }
    }

    /// <summary>Asks for a batch job until it is done, and returns where its result is.</summary>
    private async Task<string> AwaitBatchAsync(
        string job, string key, VoiceChoice voice, IReadOnlyList<string> risky, CancellationToken cancellationToken)
    {
        var waited = TimeSpan.Zero;

        for (var attempt = 0; ; attempt++)
        {
            // Half of all jobs are done within ten to twenty seconds, by the documentation; asked for
            // every two seconds at first, then less often.
            var delay = TimeSpan.FromSeconds(Math.Min(10, 2 + (2 * attempt)));

            if (waited + delay > BatchPatience)
                throw new RenderException(
                    $"{Service} had not said the paragraph for voice '{voice.Voice}' after {BatchPatience.TotalMinutes:0} minutes in " +
                    "its batch queue. Run again — what was said so far is cached — or turn \"wordTimings\" off to use the quick call.");

            await Wait(delay, cancellationToken);
            waited += delay;

            using var response = await SendAsync(
                () => Request(HttpMethod.Get, job, key), cancellationToken);

            await Check(response, $"voice '{voice.Voice}' (batch synthesis)", cancellationToken);

            var (status, result) = BatchStatus(await response.Content.ReadAsStringAsync(cancellationToken));

            switch (status)
            {
                case "Succeeded" when result is not null:
                    return result;

                case "Succeeded":
                    throw new RenderException($"{Service} finished the batch job for voice '{voice.Voice}' without saying where its result is.");

                case "Failed" when risky.Count > 0:
                    throw new SsmlRejectedException(Service, voice.Voice, risky, " The batch job failed.");

                case "Failed":
                    throw new RenderException(
                        $"{Service} could not say the paragraph for voice '{voice.Voice}' (the batch job failed). Usually the voice does " +
                        "not exist or does not have the style asked for; 'cueline voices --lang <code>' lists the voices.");
            }
        }
    }

    /// <summary>A batch job's <c>status</c>, and its <c>outputs.result</c> when it has one.</summary>
    internal static (string? Status, string? Result) BatchStatus(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var status = JsonFields.Text(root, "status");
            var result = root.TryGetProperty("outputs", out var outputs) && outputs.ValueKind == JsonValueKind.Object
                ? JsonFields.Text(outputs, "result")
                : string.Empty;

            return (status.Length == 0 ? null : status, result.Length == 0 ? null : result);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    /// <summary>
    /// The audio and the words of a batch job's result ZIP: <c>0001.mp3</c>, and <c>0001.word.json</c> —
    /// <c>[{ "Text": "The", "AudioOffset": 50, "Duration": 137 }, ...]</c>, both in milliseconds. A
    /// boundary that is only punctuation (the documentation's example has <c>"."</c>) is not a word.
    /// </summary>
    internal static (byte[] Audio, IReadOnlyList<VoiceWord> Words) BatchResult(byte[] zip, string voice)
    {
        try
        {
            using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);

            ZipArchiveEntry? Entry(string suffix)
                => archive.Entries.FirstOrDefault(e => e.Name.Equals("0001" + suffix, StringComparison.OrdinalIgnoreCase))
                    ?? archive.Entries.FirstOrDefault(e => e.Name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));

            var audio = Entry(".mp3")
                ?? throw new RenderException($"{Service} answered for voice '{voice}' with a result that holds no audio.");

            var bytes = Read(audio);
            var words = new List<VoiceWord>();

            var boundaries = Entry(".word.json");

            if (boundaries is not null)
            {
                using var document = JsonDocument.Parse(Read(boundaries));

                if (document.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var boundary in document.RootElement.EnumerateArray())
                    {
                        var text = JsonFields.Text(boundary, "Text").Trim();

                        if (!text.Any(char.IsLetterOrDigit)
                            || !boundary.TryGetProperty("AudioOffset", out var offset) || !offset.TryGetDouble(out var start))
                            continue;

                        var length = boundary.TryGetProperty("Duration", out var duration) && duration.TryGetDouble(out var d) ? d : 0;

                        words.Add(new VoiceWord(text, (int)Math.Round(start), (int)Math.Round(start + length)));
                    }
                }
            }

            return (bytes, words);
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException)
        {
            throw new RenderException($"{Service} answered for voice '{voice}' with a result that is not a ZIP of audio and word boundaries.", ex);
        }
    }

    private static byte[] Read(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var copy = new MemoryStream();

        stream.CopyTo(copy);

        return copy.ToArray();
    }

    /// <summary>Deletes a batch job once its result is read. A failure here costs nothing: Azure deletes it after a day.</summary>
    private async Task ForgetAsync(string job, string key)
    {
        try
        {
            using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            using var request = Request(HttpMethod.Delete, job, key);
            using var response = await Http.SendAsync(request, patience.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            // Best effort only: the result is already read, and Azure removes the job itself after a day.
        }
    }
}
