using System.Globalization;

using Cueline.Cli;

// Started by cueline mcp, which reads the output as UTF-8: a console code page would mangle every
// title and cue outside ASCII. Nobody else sets this, so what a person sees is unchanged.
if (Environment.GetEnvironmentVariable(Cueline.Cli.Mcp.ChildProcess.Utf8VariableName) == "1")
{
    try
    {
        Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    }
    catch (IOException)
    {
        // No console to set it on; the streams are UTF-8 already.
    }
}

// Every number, date and time the tool writes reads the same on every machine — in messages, in the
// files it hands on and in the commands it builds for ffmpeg — whatever the user's regional settings.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

// The terminal is often what a film shows: the user's own folders stay off the screen.
ProfilePaths.HideOnScreen();

return await CommandLine.RunAsync(args);
