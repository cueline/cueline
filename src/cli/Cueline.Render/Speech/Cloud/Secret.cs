namespace Cueline.Render.Speech;

/// <summary>
/// One key a speech service needs, under the one name it has everywhere: the environment variable is
/// called that, and so is the entry in a <c>dotnet user-secrets</c> store.
/// </summary>
/// <param name="Name">The name to use — <c>CUELINE_AZURE_SPEECH_KEY</c>.</param>
/// <param name="What">What it is, in words, for the message that says it is missing.</param>
/// <param name="Vendor">
/// The name the service's own tools use, read after <paramref name="Name"/>, so a machine that already has
/// it needs nothing more; <c>null</c> when there is none.
/// </param>
internal sealed record Secret(string Name, string What, string? Vendor = null)
{
    /// <summary>The Azure Speech resource's key.</summary>
    public static readonly Secret AzureKey = new(
        "CUELINE_AZURE_SPEECH_KEY", "Azure Speech key");

    /// <summary>The Azure region the Speech resource was made in — <c>westeurope</c>.</summary>
    public static readonly Secret AzureRegion = new(
        "CUELINE_AZURE_SPEECH_REGION", "Azure Speech region");

    /// <summary>The ElevenLabs API key.</summary>
    public static readonly Secret ElevenLabsKey = new(
        "CUELINE_ELEVENLABS_API_KEY", "ElevenLabs API key", "ELEVENLABS_API_KEY");

    /// <summary>
    /// The OpenAI API key. The general <c>OPENAI_API_KEY</c> is read after Cueline's own name, so a
    /// machine that already has one needs nothing more — and Cueline's name, when set, keeps a key of
    /// its own apart from the one other programs use.
    /// </summary>
    public static readonly Secret OpenAiKey = new(
        "CUELINE_OPENAI_API_KEY", "OpenAI API key", "OPENAI_API_KEY");

    /// <summary>A Google Cloud API key allowed to call the Text-to-Speech API.</summary>
    public static readonly Secret GoogleKey = new("CUELINE_GOOGLE_TTS_API_KEY", "Google Cloud API key");

    /// <summary>
    /// The path of a Google service account's JSON key file — Google's own convention, read when there
    /// is no API key.
    /// </summary>
    public static readonly Secret GoogleCredentials = new(
        "GOOGLE_APPLICATION_CREDENTIALS", "Google service account key file");
}
