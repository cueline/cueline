using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>A guide some of whose pictures were deleted because they may show secrets.</summary>
public sealed class GuideDropPicturesTests : IDisposable
{
    private readonly TempFolder root = new TempFolder().Created();

    public void Dispose() => root.Dispose();

    /// <summary>Why: under "fail" the picture is deleted, so no page or export may still point at it.</summary>
    [Fact]
    public void Leaves_no_link_to_a_removed_picture_in_the_page_or_its_exports()
    {
        var files = GuideFiles.Default;
        Dictionary<string, string> written = new()
        {
            [files.Page] = Guide.Page(BookingGuide.Plan(), BookingGuide.Steps(), "en"),
            [files.Html] = Guide.Html(BookingGuide.Plan(), BookingGuide.Steps(), "en"),
            [files.Export(Guide.MkDocs)] = Guide.Export(Guide.MkDocs, BookingGuide.Plan(), BookingGuide.Steps(), "en"),
            [files.Export(Guide.Docusaurus)] = Guide.Export(Guide.Docusaurus, BookingGuide.Plan(), BookingGuide.Steps(), "en"),
        };

        foreach (var (name, text) in written)
            File.WriteAllText(Path.Combine(root, name), text);

        Guide.DropPictures(root, files, [Path.Combine(root, files.Frames, "step-03.png")]);

        foreach (var name in written.Keys)
        {
            var page = File.ReadAllText(Path.Combine(root, name));

            Assert.DoesNotContain("step-03.png", page);
            Assert.Contains(Guide.RemovedNote, page);
            Assert.Contains("step-01.png", page);
            Assert.Contains("step-03-control.png", page);
        }
    }
}
