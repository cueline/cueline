using System.Diagnostics.CodeAnalysis;
using System.Security;

namespace Cueline.Cli;

/// <summary>
/// A read of a Windows setting that may be refused. A sandbox an AI assistant runs programs in can
/// forbid the registry altogether: that is "unknown", to be said, and never a reason to stop.
/// </summary>
internal static class SystemRead
{
    /// <summary>
    /// Reads into <paramref name="value"/>; <c>false</c> when the read was refused. A key or value that
    /// is simply not there is a successful read of nothing.
    /// </summary>
    public static bool TryRead<T>(Func<T> read, [MaybeNullWhen(false)] out T value)
    {
        try
        {
            value = read();

            return true;
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            value = default;

            return false;
        }
    }
}
