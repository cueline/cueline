using Microsoft.Playwright;

namespace Cueline.Browser.Tests;

/// <summary>
/// The three ways to put a browser action on camera — inheriting <see cref="PlaywrightPageObject"/>, taking an
/// <see cref="ICamera"/> in a page object of one's own, and <c>locator.OnCamera(camera)</c> — on a
/// real page.
/// <para>
/// The promise is that they are one camera and so one film. A mock can check the order of calls; only
/// a browser can say that the click really lands, and that the real pointer ends up in the same spot
/// whichever way the story was written.
/// </para>
/// </summary>
[Collection(BrowserCollection.Name)]
public class CameraTests(Browser browser) : BrowserTest(browser)
{
    /// <summary>Inheritance: the way page objects have always been written.</summary>
    private sealed class Inherited(IPlaywrightStage stage) : PlaywrightPageObject(stage)
    {
        public Task PressAsync() => ClickAsync(Page.GetByTestId("go"));
    }

    /// <summary>
    /// A company's own page-object base class, which knows nothing of Cueline — what a test suite
    /// with years of page objects already has.
    /// </summary>
    private abstract class CompanyPage(Func<IPage> page)
    {
        protected IPage Page => page();
    }

    /// <summary>Composition: a page object on the company's base class, handed the camera.</summary>
    private sealed class Composed(Func<IPage> page, ICamera camera) : CompanyPage(page)
    {
        public Task PressAsync() => camera.ClickAsync(Page.GetByTestId("go"));
    }

    /// <summary>
    /// Why: composition is the way in for a test suite whose page objects already inherit something
    /// else. The camera it is handed must do what PlaywrightPageObject does — including waiting for a layer over
    /// the button to go, which is the failure that made PlaywrightPageObject wait in the first place.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_page_object_with_its_own_base_class_clicks_through_the_camera()
    {
        var (page, stage) = await ShowAsync(Covered, drawn: false);

        await new Composed(() => page, stage.Camera).PressAsync();

        Assert.Equal("pressed", await page.GetByTestId("go").TextContentAsync());
    }

    /// <summary>
    /// Why: <c>OnCamera</c> is the way in for a line of plain Playwright. It must reach a button below
    /// the fold like PlaywrightPageObject does — a click sent to an unscrolled coordinate lands on nothing and
    /// raises nothing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task OnCamera_reaches_a_button_below_the_fold()
    {
        var (page, stage) = await ShowAsync(Tall);

        await page.GetByTestId("go").OnCamera(stage.Camera).ClickAsync();

        Assert.Equal("pressed", await page.GetByTestId("go").TextContentAsync());
    }

    /// <summary>
    /// Why: "one camera, three ways" is only true if the three leave the same film. The box written
    /// down for the close-up and the point the real pointer reaches must be the same whichever way the
    /// story was written — and must be what PlaywrightPageObject always produced: the button's own box, and its
    /// middle, worked out here from the markup rather than from the camera.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Inheritance_composition_and_OnCamera_leave_the_same_mark_and_pointer()
    {
        var inherited = await ClickAndMeasureAsync((page, stage) => new Inherited(stage).PressAsync());
        var composed = await ClickAndMeasureAsync((page, stage) => new Composed(() => page, stage.Camera).PressAsync());
        var onCamera = await ClickAndMeasureAsync((page, stage) => page.GetByTestId("go").OnCamera(stage.Camera).ClickAsync());

        Assert.Equal((new Mark(300, 200, 120, 40), "360,220"), inherited);
        Assert.Equal(inherited, composed);
        Assert.Equal(inherited, onCamera);
    }

    /// <summary>
    /// Why: Fill is what a Playwright test already says. On camera it has to type, not paste, and it
    /// has to replace what the field held rather than add to it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Fill_on_camera_replaces_what_the_field_held()
    {
        var (page, stage) = await ShowAsync(
            "<input data-testid=\"name\" value=\"old\" style=\"margin:40px\" oninput=\"window.inputs=(window.inputs||0)+1\">",
            drawn: false);

        await page.GetByTestId("name").OnCamera(stage.Camera).FillAsync("Ada");

        Assert.Equal("Ada", await page.GetByTestId("name").InputValueAsync());
        Assert.True(await page.EvaluateAsync<int>("() => window.inputs") >= 3, "Typed one character at a time.");
    }

    /// <summary>
    /// Why: a mark frames a close-up for a step that only reads. It must keep the element's box and
    /// leave the pointer alone — a mark that moved the pointer would hover things the story never
    /// touched.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Marking_keeps_the_box_without_moving_the_pointer()
    {
        var (page, stage) = await ShowAsync(Pointer + Button, drawn: false);

        await stage.Camera.MarkAsync(page.GetByTestId("go"));

        Assert.Equal(new Mark(300, 200, 120, 40), Assert.Single(stage.Marks.Take()));
        Assert.Null(await page.EvaluateAsync<string?>("() => window.pointer ?? null"));
    }

    /// <summary>
    /// Why: a locator lives on a page, and only a browser stage has one. A camera of some other scene
    /// handed a locator must say what went wrong instead of failing on a cast.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_camera_with_no_page_says_it_cannot_film_a_locator()
    {
        var (page, _) = await ShowAsync(Button, drawn: false);

        var failure = await Assert.ThrowsAsync<CuelineException>(
            () => new Camera(new NoPage()).PointAtAsync(page.GetByTestId("go")));

        Assert.Contains("browser stage", failure.Message);
    }

    private async Task<(Mark Mark, string? Pointer)> ClickAndMeasureAsync(Func<IPage, IPlaywrightStage, Task> click)
    {
        var (page, stage) = await ShowAsync(Pointer + Button, drawn: false);

        await click(page, stage);

        return (Assert.Single(stage.Marks.Take()), await page.EvaluateAsync<string?>("() => window.pointer ?? null"));
    }

    /// <summary>Writes down where the real pointer last was, as the page saw it.</summary>
    private const string Pointer =
        "<script>document.addEventListener('mousemove', e => window.pointer = e.clientX + ',' + e.clientY);</script>";

    private const string Button =
        "<button data-testid=\"go\" style=\"position:absolute;left:300px;top:200px;width:120px;height:40px\" onclick=\"this.textContent='pressed'\">go</button>";

    private const string Covered =
        """
        <button data-testid="go" style="margin:40px;width:120px" onclick="this.textContent='pressed'">go</button>
        <div id="wait" style="position:fixed;inset:0;background:rgba(0,0,0,.3)">Processing...</div>
        <script>setTimeout(() => document.getElementById('wait').remove(), 400);</script>
        """;

    private const string Tall =
        """
        <div style="height:3000px"></div>
        <button data-testid="go" onclick="this.textContent='pressed'">go</button>
        """;

    private sealed class NoPage : IScene
    {
        public Tempo Tempo => Tempo.Fast;

        public ICursor Cursor => ICursor.Hidden;

        public Marks Marks { get; } = new();

        public IDisposable Hurry() => throw new NotSupportedException();

        public Task ReleaseLookAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
