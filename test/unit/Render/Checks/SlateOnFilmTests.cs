using System.Diagnostics;

using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// Finding the clapperboard, and checking for it, on real encoded video rather than made-up pixels.
/// <para>
/// The clips are drawn by ffmpeg itself (lavfi) and encoded the way a film is — yuv420p, which
/// smears colour across neighbouring pixels — so what is tested here includes the arguments the
/// code hands ffmpeg, which no made-up pixel can. Skipped, not failed, where ffmpeg is not installed.
/// </para>
/// </summary>
public sealed class SlateOnFilmTests : IDisposable
{
    private const int Fps = 30;

    private readonly string folder = Path.Combine(Path.GetTempPath(), $"cueline-slate-{Guid.NewGuid():N}");

    public SlateOnFilmTests() => Directory.CreateDirectory(folder);

    public void Dispose()
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
            // A temporary folder left behind is not worth failing a test over.
        }
    }

    /// <summary>
    /// Why this test exists: SlateFinder used to report the start of the card's last frame, a
    /// frame before it was gone, and resampled every recording to 25 a second. On a 30 fps clip
    /// whose card is up for exactly one second it must now report the card gone at one second, to
    /// within a sample — never before it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Finds_the_card_gone_when_it_was_really_gone()
    {
        var clip = await ClipAsync("white", "drawbox=x=0:y=0:w=iw:h=ih:color=0xff00ff@1:t=fill:enable='lt(t,1)'");

        var gone = await new SlateFinder().FindAsync(clip, SlateCard.Rgb, TestContext.Current.CancellationToken);

        Assert.NotNull(gone);
        Assert.InRange(gone.Value, 1000, 1000 + 1000 / SlateFinder.SamplesPerSecond);
    }

    /// <summary>
    /// Why this test exists: two films on CI opened on a whole step of magenta. A recording whose
    /// card has a hole of two frames in it must still be found to end where the card really came
    /// down, not at the hole — otherwise every step is lined up early by the rest of the card.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Finds_the_card_gone_at_its_real_end_past_a_hole_in_it()
    {
        // Up for a second and a half, with two frames of application at 0.5 s.
        var clip = await ClipAsync(
            "white",
            "drawbox=x=0:y=0:w=iw:h=ih:color=0xff00ff@1:t=fill:enable='lt(t,1.5)*not(between(n,15,16))'");

        var gone = await new SlateFinder().FindAsync(clip, SlateCard.Rgb, TestContext.Current.CancellationToken);

        Assert.NotNull(gone);
        Assert.InRange(gone.Value, 1500, 1500 + 1000 / SlateFinder.SamplesPerSecond);
    }

    /// <summary>
    /// Why this test exists: two frames of the card at the head of a take is the defect that was
    /// reported. The check on the finished film has to catch it on real encoded video.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Catches_two_frames_of_the_card_at_the_head_of_a_take()
        => Assert.NotEmpty(await LeaksAsync(await ClipAsync(
            "white", "drawbox=x=0:y=0:w=iw:h=ih:color=0xff00ff@1:t=fill:enable='lt(t,0.06)'")));

    /// <summary>
    /// Why this test exists: the flashes were described as see-through. Half the card over a light
    /// application must be caught on real encoded video.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Catches_a_see_through_flash_over_a_light_application()
        => Assert.NotEmpty(await LeaksAsync(await ClipAsync(
            "white", "drawbox=x=0:y=0:w=iw:h=ih:color=0xff00ff@0.5:t=fill:enable='lt(t,0.06)'")));

    /// <summary>
    /// Why this test exists: and over a dark one (#110E1A), where a see-through card is a dim purple
    /// that no absolute colour test would recognise.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Catches_a_see_through_flash_over_a_dark_application()
        => Assert.NotEmpty(await LeaksAsync(await ClipAsync(
            "0x110E1A", "drawbox=x=0:y=0:w=iw:h=ih:color=0xff00ff@0.5:t=fill:enable='lt(t,0.06)'")));

    /// <summary>
    /// Why this test exists: the check stops the render, so an application that is fuchsia all the
    /// time — Tailwind's #D946EF and #C026D3 side by side, and a #F472B6 band over #6D28D9 — must
    /// pass. A colour that stays is not a flash.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Passes_an_application_that_is_fuchsia_all_the_time()
        => Assert.Empty(await LeaksAsync(await ClipAsync(
            "0x6D28D9",
            "drawbox=x=0:y=0:w=iw/2:h=ih*2/3:color=0xD946EF:t=fill," +
            "drawbox=x=iw/2:y=0:w=iw/2:h=ih*2/3:color=0xC026D3:t=fill," +
            "drawbox=x=0:y=ih*2/3:w=iw:h=ih/6:color=0xF472B6:t=fill")));

    /// <summary>
    /// Why this test exists: a seek past the end of a film hands back no frames and exits cleanly,
    /// and no frames contain no flash. The check must refuse to pass a film it could not see.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Refuses_to_pass_a_film_it_could_not_read()
    {
        var clip = await ClipAsync("white", "null");

        // A plan that puts the take's head at nine seconds into a two-second file.
        var plan = new FilmPlan([new FilmSegment(0, 0, 1000)], [], [], DurationMs: 10_000);

        await Assert.ThrowsAsync<RenderException>(
            () => new SlateLeakCheck().FindAsync(clip, plan, Fps, TestContext.Current.CancellationToken));
    }

    private static async Task<IReadOnlyList<int>> LeaksAsync(string clip)
        => await new SlateLeakCheck().FindAsync(
            clip,
            new FilmPlan([new FilmSegment(0, 0, 2000)], [], [], DurationMs: 2000),
            Fps,
            TestContext.Current.CancellationToken);

    /// <summary>A two-second 320×180 clip at 30 fps on a plain background, with a filter over it.</summary>
    private async Task<string> ClipAsync(string background, string filter)
    {
        if (!await HasFfmpegAsync())
            Assert.Skip("ffmpeg is not installed, so there is no video to test against.");

        var path = Path.Combine(folder, $"{Guid.NewGuid():N}.mp4");

        await ExternalTool.RunAsync(
            "ffmpeg",
            [
                "-v", "error", "-y",
                "-f", "lavfi", "-i", $"color=c={background}:s=320x180:r={Fps}:d=2",
                "-vf", filter,
                "-pix_fmt", "yuv420p",
                path,
            ],
            input: null,
            TestContext.Current.CancellationToken);

        return path;
    }

    private static async Task<bool> HasFfmpegAsync()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("ffmpeg", "-version")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            });

            if (process is null)
                return false;

            await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();

            return process.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}
