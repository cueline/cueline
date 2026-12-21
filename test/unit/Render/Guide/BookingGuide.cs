using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The story the guide tests write a guide of: three steps, a chapter in each language on the first,
/// a step said only in Polish, and a control box on the last — with the plan of its film.
/// </summary>
internal static class BookingGuide
{
    /// <summary>The film's plan: one segment, each step's frame, the third with its control.</summary>
    public static FilmPlan Plan()
        => new(
            [new FilmSegment(1, 0, 9000)],
            [],
            [
                new StepFrame(1, 1000),
                new StepFrame(2, 4000),
                new StepFrame(3, 7000, new ControlBox(0.1, 0.2, 0.3, 0.1)),
            ],
            9000);

    /// <summary>The story's steps, in English and Polish.</summary>
    public static StepsDocument Steps()
        => new("1", "booking", 0, 0, false, ["en", "pl"], new Dictionary<string, string> { ["en"] = "Booking a stay", ["pl"] = "Rezerwacja" },
        [
            new StepEntry(1, "action", new Dictionary<string, LineEntry>
            {
                ["en"] = new("Getting started", ["Open the calendar."]),
                ["pl"] = new("Na początek", ["Otwórz kalendarz."]),
            }),
            new StepEntry(2, "action", new Dictionary<string, LineEntry> { ["pl"] = new(null, ["Tylko po polsku."]) }),
            new StepEntry(3, "action", new Dictionary<string, LineEntry>
            {
                ["en"] = new(null, ["Pick a date."]),
                ["pl"] = new(null, ["Wybierz datę."]),
            }),
        ]);
}
