using System.Text;

using Cueline.Cli;

namespace Cueline.Tests;

/// <summary>The JSON <c>cueline describe --json</c> and <c>cueline stories --json</c> write for scripts.</summary>
public sealed class JsonOutputTests
{
    /// <summary>
    /// Why: found by rendering a real project end to end on a Polish Windows. <c>cueline describe --json
    /// &gt; films.json</c> wrote "Przegląd" in code page 852 — one byte a JSON reader refuses — and
    /// would have written a character the code page lacks as "?". JSON a program reads is written as
    /// UTF-8 without a byte-order mark, whatever the console's code page; at a terminal the console's
    /// own writer is kept, so a person still reads it correctly.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Json_for_a_program_is_utf8_whatever_the_consoles_code_page()
    {
        using var stream = new MemoryStream();
        using var console = new StringWriter();

        var writer = JsonOutput.For(redirected: true, () => stream, console);
        writer.Write("""{"title":"Przegląd · 日本"}""");

        Assert.NotSame(console, writer);
        Assert.Equal(Encoding.UTF8.GetBytes("""{"title":"Przegląd · 日本"}"""), stream.ToArray());
        Assert.Same(console, JsonOutput.For(redirected: false, () => throw new InvalidOperationException("not opened"), console));
    }

    /// <summary>
    /// Why: a byte-order mark at the start of a file is a character a strict JSON reader refuses
    /// (Python's <c>json.load</c> among them), so the encoding a document is written in has none.
    /// </summary>
    [Fact]
    public void Json_is_written_without_a_byte_order_mark()
    {
        Assert.Empty(JsonOutput.Encoding.GetPreamble());
        Assert.Equal("utf-8", JsonOutput.Encoding.WebName);
    }

    [Fact]
    public async Task Nothing_is_written_without_a_writer_to_write_with()
    {
        using var console = new StringWriter();

        Assert.Throws<ArgumentNullException>(() => JsonOutput.For(redirected: true, null!, console));
        Assert.Throws<ArgumentNullException>(() => JsonOutput.For(redirected: true, () => Stream.Null, null!));
        Assert.Throws<ArgumentNullException>(() => JsonOutput.ToStandard(null!));
        await Assert.ThrowsAsync<ArgumentNullException>(() => JsonOutput.ToStandardAsync(null!));
    }
}
