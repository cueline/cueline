using Cueline.Artifacts;

namespace Cueline.Tests;

public sealed class StepsFileTests
{
    [Fact]
    public void Writes_the_whole_story_as_the_renderer_expects_it()
    {
        var json = StepsFile.ToJson(StoryReader.Read(typeof(HowToAddACustomer)));

        Assert.Equal(
            """
            {
              "cueline": "0.1",
              "slug": "how-to-add-a-customer",
              "order": 0,
              "skipUntilStep": 0,
              "perLanguage": false,
              "languages": [
                "en",
                "pl"
              ],
              "titles": {
                "en": "How to add a customer",
                "pl": "Jak dodać klienta"
              },
              "steps": [
                {
                  "n": 1,
                  "kind": "action",
                  "lines": {
                    "en": {
                      "chapter": "How to add a customer",
                      "cues": [
                        "Open the customer list."
                      ]
                    },
                    "pl": {
                      "chapter": "Jak dodać klienta",
                      "cues": [
                        "Otwórz listę klientów."
                      ]
                    }
                  }
                },
                {
                  "n": 2,
                  "kind": "still",
                  "lines": {
                    "en": {
                      "cues": [
                        "This is where everyone you design for lives."
                      ]
                    }
                  }
                },
                {
                  "kind": "offCamera"
                },
                {
                  "n": 3,
                  "kind": "action",
                  "lines": {
                    "en": {
                      "cues": [
                        "Click Add.",
                        "Both fields are required."
                      ]
                    }
                  }
                }
              ]
            }
            """.ReplaceLineEndings("\n"),
            json);
    }

    /// <summary>
    /// Prose is written as prose. This file is the one people open when a film sounds wrong, and
    /// a wall of escape sequences would make it useless for that.
    /// </summary>
    [Fact]
    public void Leaves_letters_alone()
        => Assert.Contains("Otwórz listę klientów.", StepsFile.ToJson(StoryReader.Read(typeof(HowToAddACustomer))));

    /// <summary>
    /// Expectations recorded on one operating system are compared against runs on another, so the
    /// same story has to produce the same bytes everywhere.
    /// </summary>
    [Fact]
    public void Never_writes_a_carriage_return()
        => Assert.DoesNotContain('\r', StepsFile.ToJson(StoryReader.Read(typeof(HowToAddACustomer))));

    [Fact]
    public void Writes_a_file_with_no_byte_order_mark()
    {
        using var directory = new TempFolder();

        var path = StepsFile.Write(StoryReader.Read(typeof(HowToAddACustomer)), directory);
        var bytes = File.ReadAllBytes(path);

        Assert.Equal(StepsFile.FileName, Path.GetFileName(path));
        Assert.NotEqual<byte[]>([0xEF, 0xBB, 0xBF], bytes.Take(3).ToArray());
    }

    /// <summary>
    /// A hold travels to the renderer, because it moves the still picture. The waiting itself
    /// already happened while the story was recorded; this is the story saying <b>why</b>.
    /// </summary>
    [Fact]
    public void Writes_down_how_long_a_step_was_held()
    {
        var json = StepsFile.ToJson(StoryReader.Read(typeof(HowToWatchSomethingFinish)));

        Assert.Contains("\"holdMs\": 800", json);
    }

    /// <summary>
    /// And says nothing about the steps that were not held. A line of nothing against every step is
    /// what makes a generated file useless to the person opening it because a film sounds wrong.
    /// </summary>
    [Fact]
    public void Says_nothing_about_a_step_that_was_not_held()
        => Assert.DoesNotContain("holdMs", StepsFile.ToJson(StoryReader.Read(typeof(HowToAddACustomer))));

    // --- material ------------------------------------------------------------------------------

    private sealed class HowToWatchSomethingFinish
    {
        private IEnumerable<Step> Story() =>
        [
            Step.Do(() => Task.CompletedTask)
                .Cue("en", "Save it.")
                .Hold(TimeSpan.FromMilliseconds(800)),
        ];
    }
}
