using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace Cueline.Artifacts;

/// <summary>
/// Where a method is written, read from its assembly's debug symbols — the line a failed step's
/// action begins on.
/// <para>
/// The stack trace does not always say. An action written as <c>() =&gt; Notes.PublishAsync()</c>
/// returns the task without awaiting it, so neither it nor the page object's method is on the stack
/// when Playwright's timeout surfaces; only Cueline's own frames are. The step's delegate still names
/// the method the compiler made for the lambda, and the portable PDB beside the assembly (or embedded
/// in it) says which file and line that method starts on.
/// </para>
/// </summary>
internal static class SourceLine
{
    /// <summary>
    /// <c>file:line</c> where the method's body begins, or <c>null</c> without symbols or for a method
    /// that has none (a dynamic method, an assembly loaded from bytes).
    /// <para>
    /// Inside the standalone program (one file) Cueline's own assemblies have no location, and an
    /// empty one is already the "no symbols" answer; a story's assembly is always loaded from a file.
    /// </para>
    /// </summary>
    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage(
        "SingleFile", "IL3000:Avoid accessing Assembly file path when publishing as a single file",
        Justification = "An empty Location is handled: the method then has no source line.")]
    public static string? Of(MethodInfo method)
    {
        try
        {
            var assembly = method.Module.Assembly;

            if (assembly.IsDynamic || string.IsNullOrEmpty(assembly.Location))
                return null;

            using var pdb = Open(assembly.Location);

            if (pdb is null)
                return null;

            var reader = pdb.GetMetadataReader();
            var handle = MetadataTokens.MethodDefinitionHandle(method.MetadataToken);
            var debug = reader.GetMethodDebugInformation(handle);

            foreach (var point in debug.GetSequencePoints())
            {
                if (point.IsHidden)
                    continue;

                var document = reader.GetString(reader.GetDocument(point.Document).Name);

                return $"{document}:{point.StartLine}";
            }

            return null;
        }
        catch (Exception ex) when (ex is IOException or BadImageFormatException or InvalidOperationException or ArgumentException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The portable PDB of an assembly: embedded in it, or beside it.</summary>
    private static MetadataReaderProvider? Open(string assemblyPath)
    {
        using (var stream = File.OpenRead(assemblyPath))
        using (var pe = new PEReader(stream))
        {
            foreach (var entry in pe.ReadDebugDirectory())
            {
                if (entry.Type == DebugDirectoryEntryType.EmbeddedPortablePdb)
                    return pe.ReadEmbeddedPortablePdbDebugDirectoryData(entry);
            }
        }

        var beside = Path.ChangeExtension(assemblyPath, ".pdb");

        if (!File.Exists(beside))
            return null;

        // Read whole, so the file is not held open: the next build writes it again.
        return MetadataReaderProvider.FromPortablePdbStream(new MemoryStream(File.ReadAllBytes(beside)));
    }
}
