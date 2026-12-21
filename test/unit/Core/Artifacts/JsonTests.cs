using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>How the files handed between Cueline's processes are written.</summary>
public sealed class JsonTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    /// <summary>
    /// Why: the file is read by another process, possibly while it is being written. It is written
    /// beside its place and moved there whole, so it replaces the earlier document in one step and
    /// leaves nothing else behind.
    /// </summary>
    [Fact]
    public void Replaces_the_earlier_document_whole_and_leaves_nothing_beside_it()
    {
        Json.Write(new Sample("first"), _folder, "sample.json");
        var path = Json.Write(new Sample("second"), _folder, "sample.json");

        Assert.Equal(Path.Combine(_folder, "sample.json"), path);
        Assert.Equal("second", Json.Read<Sample>(path).Name);
        Assert.Equal([path], Directory.GetFiles(_folder));
    }

    [Fact]
    public void Writes_utf8_without_a_byte_order_mark_and_with_plain_line_feeds()
    {
        var path = Json.Write(new Sample("łódź"), _folder, "sample.json");
        var bytes = File.ReadAllBytes(path);

        Assert.NotEqual(0xEF, bytes[0]);
        Assert.DoesNotContain((byte)'\r', bytes);
        Assert.Contains("łódź", File.ReadAllText(path), StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_file_is_named()
    {
        var missing = Path.Combine(_folder, "nothing.json");

        var thrown = Assert.Throws<FileNotFoundException>(() => Json.Read<Sample>(missing));

        Assert.Equal(missing, thrown.FileName);
    }

    private sealed record Sample(string Name);
}
