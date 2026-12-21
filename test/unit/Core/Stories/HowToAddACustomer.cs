namespace Cueline.Tests;

/// <summary>
/// The story the reader and steps.json tests read: a chapter in two languages, a still, off-camera work
/// that gets no number, and a step with two cues.
/// </summary>
internal sealed class HowToAddACustomer
{
    private IEnumerable<Step> Story() =>
    [
        Step.Do(() => Task.CompletedTask)
            .Chapter("en", "How to add a customer")
            .Chapter("pl", "Jak dodać klienta")
            .Cue("en", "Open the customer list.")
            .Cue("pl", "Otwórz listę klientów."),

        Step.Still()
            .Cue("en", "This is where everyone you design for lives."),

        Step.OffCamera(() => Task.CompletedTask),

        Step.Do(() => Task.CompletedTask)
            .Cue("en", "Click Add.", "Both fields are required."),
    ];
}
