using System.Buffers.Binary;

using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Browser.Tests;

/// <summary><c>cueline shoot</c>: a page of the reference site photographed headless, at the size asked.</summary>
public sealed class ShootTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("cueline-shoot-").FullName;

    /// <summary>
    /// Why: a watermark or a title card is made by photographing a local page; the picture has the
    /// size given on the command line, and an element named with --select is photographed alone.
    /// </summary>
    [Fact]
    public async Task Photographs_a_local_page_at_the_size_asked()
    {
        var page = Path.Combine(AppContext.BaseDirectory, "site", "en", "index.html");
        var whole = Path.Combine(folder, "whole.png");
        var logo = Path.Combine(folder, "logo.png");

        Assert.Equal(0, await Shoot.RunAsync(page, whole, ["--width", "640", "--height", "400"]));
        Assert.Equal(0, await Shoot.RunAsync(page, logo, ["--select", ".brand img", "--transparent", "--width", "nonsense"]));

        Assert.Equal((640, 400), Size(whole));
        Assert.True(Size(logo).Width < 100, $"--select photographs the element alone, not the page: {Size(logo)}");
    }

    [Fact]
    public async Task A_page_that_is_not_there_is_named()
    {
        var thrown = await Assert.ThrowsAsync<RenderException>(() => Shoot.RunAsync(Path.Combine(folder, "nowhere.html"), Path.Combine(folder, "x.png"), []));

        Assert.Contains("nowhere.html", thrown.Message, StringComparison.Ordinal);
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);

    /// <summary>Width and height from a PNG's header.</summary>
    private static (int Width, int Height) Size(string png)
    {
        var bytes = File.ReadAllBytes(png);

        return (BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20)));
    }
}
