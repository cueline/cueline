using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cueline.Render.Speech;

internal sealed partial class GoogleSpeechEngine
{
    /// <summary>
    /// How each request is signed: with the API key when there is one, otherwise with an access token
    /// for the service account. Asked once, before anything is sent, so a missing credential is one
    /// clear message and not a 403 from Google.
    /// </summary>
    private async Task<Func<HttpRequestMessage, HttpRequestMessage>> SignInAsync(CancellationToken cancellationToken)
    {
        if (Secrets.Find(Secret.GoogleKey) is { } key)
        {
            return request =>
            {
                request.Headers.Add("X-Goog-Api-Key", key);

                return request;
            };
        }

        if (Secrets.Find(Secret.GoogleCredentials) is { } file)
        {
            var bearer = await TokenAsync(file, cancellationToken);

            return request =>
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);

                return request;
            };
        }

        throw new RenderException(
            $"{Secrets.Missing(Secret.GoogleKey, "<api-key>")} A service account works too: set " +
            $"{Secret.GoogleCredentials.Name} to the path of its JSON key file.");
    }

    /// <summary>
    /// An access token for a service account, made the way Google's libraries make one: a JWT signed
    /// with the account's private key, exchanged at its token address. Kept until five minutes
    /// before it expires. No Google package is needed for this, and none is added.
    /// </summary>
    private async Task<string> TokenAsync(string file, CancellationToken cancellationToken)
    {
        if (_token is { } held && held.Expires > _now().AddMinutes(5))
            return held.Token;

        var (email, privateKey, address) = await ReadKeyAsync(file, cancellationToken);
        var issued = _now();
        var assertion = Jwt(email, privateKey, address, issued);

        using var response = await CloudHttp.SendAsync(
            Http,
            () => new HttpRequestMessage(HttpMethod.Post, address)
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                    ["assertion"] = assertion,
                }),
            },
            "Google sign-in",
            Wait,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new RenderException(
                $"Google refused the service account in {Secret.GoogleCredentials.Name} (HTTP {(int)response.StatusCode})." +
                await CloudHttp.DetailAsync(response, cancellationToken));

        var (access, seconds) = await ReadTokenAsync(response, cancellationToken);

        if (access.Length == 0)
            throw new RenderException("Google's sign-in answered with an empty access token.");

        _token = (access, issued.AddSeconds(seconds));

        return access;
    }

    /// <summary>The service account's address, private key and token endpoint, read from its JSON key file.</summary>
    /// <exception cref="RenderException">There is no such file, or it is not a service account key.</exception>
    private static async Task<(string Email, string PrivateKey, string Address)> ReadKeyAsync(string file, CancellationToken cancellationToken)
    {
        if (!File.Exists(file))
        {
            // Often the key's contents are pasted where its path belongs: then they are never quoted.
            var named = file.Contains('{', StringComparison.Ordinal) || file.Contains("PRIVATE KEY", StringComparison.Ordinal)
                ? "what looks like a key file's contents rather than its path"
                : $"'{file}', which does not exist";

            throw new RenderException(
                $"{Secret.GoogleCredentials.Name} names {named}. It should be the path of a service account's JSON key file.");
        }

        string email, privateKey, address;

        try
        {
            using var account = JsonDocument.Parse(await File.ReadAllTextAsync(file, cancellationToken));
            var root = account.RootElement;

            email = root.GetProperty("client_email").GetString() ?? string.Empty;
            privateKey = root.GetProperty("private_key").GetString() ?? string.Empty;
            address = root.TryGetProperty("token_uri", out var uri) ? uri.GetString() ?? string.Empty : string.Empty;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            // The file's contents are a private key: named, never quoted.
            throw new RenderException(
                $"'{file}' ({Secret.GoogleCredentials.Name}) is not a service account key file: it needs \"client_email\" " +
                "and \"private_key\". Download one from IAM → Service accounts → Keys → Add key → JSON.", ex);
        }

        if (string.IsNullOrWhiteSpace(address))
            address = "https://oauth2.googleapis.com/token";

        return (email, privateKey, address);
    }

    /// <summary>The access token Google's sign-in answered with, and how many seconds it lasts.</summary>
    /// <exception cref="RenderException">The answer holds no access token.</exception>
    private static async Task<(string Access, int Seconds)> ReadTokenAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        string access;
        int seconds;

        try
        {
            using var answer = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));

            access = answer.RootElement.GetProperty("access_token").GetString() ?? string.Empty;
            seconds = answer.RootElement.TryGetProperty("expires_in", out var e) && e.TryGetInt32(out var s) ? s : 3600;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new RenderException("Google's sign-in answered without an access token. Try again; if it keeps happening, " +
                $"download a new key file for the service account {Secret.GoogleCredentials.Name} names.", ex);
        }

        return (access, seconds);
    }

    /// <summary>A JWT asking for a token for <paramref name="email"/>, signed RS256 with its key.</summary>
    internal static string Jwt(string email, string privateKeyPem, string audience, DateTimeOffset issued)
    {
        var header = Base64Url(Encoding.UTF8.GetBytes("""{"alg":"RS256","typ":"JWT"}"""));
        var claims = Base64Url(Encoding.UTF8.GetBytes(new JsonObject
        {
            ["iss"] = email,
            ["scope"] = Scope,
            ["aud"] = audience,
            ["iat"] = issued.ToUnixTimeSeconds(),
            ["exp"] = issued.AddHours(1).ToUnixTimeSeconds(),
        }.ToJsonString()));

        using var rsa = RSA.Create();

        try
        {
            rsa.ImportFromPem(privateKeyPem);

            var signature = rsa.SignData(
                Encoding.ASCII.GetBytes($"{header}.{claims}"), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

            return $"{header}.{claims}.{Base64Url(signature)}";
        }
        catch (Exception ex) when (ex is ArgumentException or CryptographicException)
        {
            // The key itself is never quoted — only the setting that names its file.
            throw new RenderException(
                $"The \"private_key\" in the file {Secret.GoogleCredentials.Name} names could not be used as an RSA key " +
                $"({ex.GetType().Name}). Download a new JSON key for the service account.", ex);
        }
    }

    private static string Base64Url(byte[] bytes)
        => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
