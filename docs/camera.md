# The camera: page objects without compulsion

Everything Cueline does for the viewer around an action — the page brought to what is about to be
touched, the drawn cursor travelling there, the target lit, the ring a click leaves, and the box it
touched written down for a close-up, an inset and the guide — is one object, `Camera`, behind the
`ICamera` interface. A story has it next to `Stage` (and `Page` in a browser): `Camera` in every
`…StoryTest` base class (all nine adapters), `Stage.Camera` everywhere else.

Three ways to use it, all running the same camera and so all producing the same film:

```csharp
// 1. Inheritance — what page objects have always done. Nothing changes.
public sealed class CustomersPage(IPlaywrightStage stage) : PlaywrightPageObject(stage)
{
    public Task AddAsync() => ClickAsync(Page.GetByRole(AriaRole.Button, new() { Name = "Add" }));
}

// 2. Composition — a page object on your own base class, handed the camera.
public sealed class CustomersScreen(Func<IPage> page, ICamera camera) : CompanyPageBase(page)
{
    public Task AddAsync() => camera.ClickAsync(Page.GetByRole(AriaRole.Button, new() { Name = "Add" }));
}
// in the story: new CustomersScreen(() => Page, Camera)

// 3. OnCamera — a line of plain Playwright, put on camera where it stands.
Step.Do(() => Page.GetByLabel("Name").OnCamera(Camera).TypeAsync("Ada"))
```

The camera offers `ClickAsync`, `PointAtAsync`, `TypeAsync` (one character at a time, after a click),
`FillAsync` (the same, emptying the field first) and `MarkAsync` (bring it into view and write its
box down for a close-up, with no cursor and no light) — as `camera.ClickAsync(locator)` and as
`locator.OnCamera(camera).ClickAsync()`. `PlaywrightPageObject` keeps the three helpers it always had
(`ClickAsync`, `PointAtAsync`, `TypeAsync`); inside one, `Stage.Camera` reaches the other two. A desktop story uses the same words on a UI
Automation element — `camera.ClickAsync(element)`, `element.OnCamera(Camera).PointAtAsync()` — and
`DesktopObject` is the desktop's base class for inheritance.

## Inheritance, composition or OnCamera — when to pick which

| Pick | When | What you get |
|---|---|---|
| **Inheritance** (`: PlaywrightPageObject(stage)`, `: DesktopObject(stage)`) | A new suite, or page objects with no base class yet | The shortest page objects: `ClickAsync(locator)`, plus `Page` / `Window` and `Stage` |
| **Composition** (`ICamera` in the constructor) | Your page objects already inherit a company base class — C# has one base class, and yours is taken | Your hierarchy stays as it is; one constructor parameter more |
| **OnCamera** (`locator.OnCamera(camera)`) | One line in a story, a helper that is not a page object, or a Playwright test you are turning into a film step by step | No class at all; the action reads where it is written |

They mix freely: a story can use a `PlaywrightPageObject`, a composed page object and an `OnCamera` line side
by side. The Atlas stories in [`test/fixtures/atlas`](../test/fixtures/atlas) show two —
`AtlasPage` inherits, and `ReadingTwoEntries` points at a heading with `OnCamera`.

Another driver plugs in by implementing `ICameraTarget` for its elements (how to wait, measure,
light, click and type) — usually with a scene of its own for the drawn cursor and the light — and
the camera's order of work stays the same.
