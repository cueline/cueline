using System.Globalization;
using System.Text;

using Cueline.Render.Speech;

namespace Cueline.Cli.Installers;

internal static partial class Piper
{
    /// <summary>
    /// What a person is told before agreeing to a download: who publishes each missing thing, under which
    /// licence, how large it is and what restricts its use. <c>null</c> when nothing would be downloaded.
    /// For a voice Cueline does not pin, its model card is read to say this — nothing is saved.
    /// </summary>
    public static async Task<string?> NoticeAsync(
        IMachine machine, IReadOnlyList<string> voices, HttpClient? http = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(voices);

        http ??= VerifiedDownload.Client;

        var home = Home(machine);
        var notice = new StringBuilder();

        if (Installed(machine) is null && BuildFor(machine) is { } build)
        {
            notice.AppendLine(CultureInfo.InvariantCulture, $"Piper {PiperTool.Release}, {VerifiedDownload.Megabytes(build.Size)}");
            notice.AppendLine("  publisher     rhasspy (github.com/rhasspy/piper)");
            notice.AppendLine("  licence       MIT; it carries espeak-ng (GPL-3.0-or-later) and ONNX Runtime (MIT)");
        }

        // A name that is not one is refused by the install itself, which says why.
        foreach (var voice in voices.Where(v => PiperTool.IsName(v) && PiperTool.Model(home, v) is null))
        {
            long? size;
            string? licence, warning;

            if (Pinned.FirstOrDefault(p => p.Name == voice) is { } pinned)
            {
                (size, licence) = (pinned.Size, pinned.Licence);

                // Every suggested voice but the default one was fine-tuned from the Lessac voice.
                warning = voice == DefaultVoice ? null : OriginWarning("lessac");
            }
            else
            {
                var (revision, files) = await FilesAsync(http, voice, cancellationToken);
                var card = files.FirstOrDefault(f => f.SavedAs.EndsWith(".MODEL_CARD.md", StringComparison.Ordinal));

                size = files.Sum(f => f.Size);

                using var response = card is null
                    ? null
                    : await VerifiedDownload.GetAsync(http, $"{VoicesRepository}/resolve/{revision}/{card.Path}", cancellationToken);
                var text = response is null ? string.Empty : await response.Content.ReadAsStringAsync(cancellationToken);

                (licence, warning) = (Licence(text), OriginWarning(text));
            }

            notice.AppendLine(CultureInfo.InvariantCulture, $"voice {voice}{(size is > 0 and var bytes ? $", {VerifiedDownload.Megabytes(bytes)}" : string.Empty)}");
            notice.AppendLine("  publisher     rhasspy/piper-voices (huggingface.co/rhasspy/piper-voices)");
            notice.AppendLine(CultureInfo.InvariantCulture, $"  licence       {licence ?? "not stated in its model card"}");

            if (warning is not null)
                notice.AppendLine(CultureInfo.InvariantCulture, $"  restrictions  {warning}");
        }

        return notice.Length == 0 ? null : notice.ToString().TrimEnd();
    }
}
