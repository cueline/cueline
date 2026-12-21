using static Cueline.Render.FfmpegValues;

namespace Cueline.Render;

internal sealed partial class Cutter
{
    /// <summary>The picture as it is written out: the graph's [video], come up out of black.</summary>
    internal const string OpenedLabel = "[opened]";

    /// <summary>How long every film takes to come up out of black at its start.</summary>
    internal const int FromBlackMs = 300;

    /// <summary>
    /// Every film starts on a black frame and comes up out of it. A player shows the first frame at a
    /// far lower resolution while the film loads, so a film opening on a picture looked pixelated and
    /// frozen for a moment; black looks the same at any resolution. Laid over the
    /// opening rather than added before it, so nothing moves: subtitles, chapters and the sound keep
    /// their times.
    /// </summary>
    internal static string FromBlack(string graph)
        => $"{graph};[video]fade=t=in:st=0:d={Seconds(FromBlackMs)}{OpenedLabel}";

    /// <summary>
    /// The whole filter graph as one string. Internal so that it can be read in a test: this is
    /// where every mistake about which stream feeds which is made, and the alternative to reading
    /// it is producing a film and watching it.
    /// </summary>
    internal string Filters(FilmPlan plan, IReadOnlyDictionary<int, int> inputs)
    {
        var filters = new List<string>();
        var stage = AddPicture(plan, inputs, filters);

        if (Joined)
            AddDressing(plan, inputs, stage, filters);

        AddSound(plan, inputs, filters);

        return string.Join(";", filters);
    }

    /// <summary>
    /// The recording's stretches joined at a steady rate, with the insets and the mark laid on.
    /// Returns the label of the picture so far — <c>[video]</c> when nothing is put around it.
    /// </summary>
    private string AddPicture(FilmPlan plan, IReadOnlyDictionary<int, int> inputs, List<string> filters)
    {
        var labels = new List<string>();

        // Clips and insets are opened after everything else, in this order: see LayerInputs.
        var next = inputs.Count + plan.Clips.Count + Dressings;

        for (var i = 0; i < plan.Segments.Count; i++)
        {
            var segment = plan.Segments[i];

            if (segment.Clip is not null)
            {
                // Played from its start, at the film's rate, and held on its last frame for as long as
                // the step needs more than the clip has: tpad adds the whole length again as a held
                // frame, and trim keeps exactly what the plan asked for. Brought to the film's size
                // like every other stretch, or concat refuses it.
                var length = Seconds(segment.DurationMs);

                filters.Add(
                    $"[{next++}:v]setpts=PTS-STARTPTS,fps={_options.Fps}," +
                    $"tpad=stop_mode=clone:stop_duration={length},trim=duration={length}," +
                    $"setpts=PTS-STARTPTS,{Size()}[v{i}]");

                labels.Add($"[v{i}]");
                continue;
            }

            // setpts restarts each piece at zero; without it concat would honour the original
            // timestamps and leave the removed stretches behind as frozen picture.
            //
            // Brought to its final size here rather than after joining, because a stretch seen in
            // a close-up is cropped first and would otherwise reach concat at a different size from
            // its neighbours — which concat refuses, in a sentence that mentions neither close-ups
            // nor the step they belong to.
            filters.Add(
                $"[{inputs[segment.Take]}:v]trim=start={Seconds(segment.FromMs)}:end={Seconds(segment.ToMs)}," +
                $"setpts=PTS-STARTPTS,{Shot(segment)}{Size()}[v{i}]");

            labels.Add($"[v{i}]");
        }

        var joined = plan.Segments.Count == 1 ? "[v0]" : "[joined]";

        if (plan.Segments.Count > 1)
            filters.Add($"{string.Join(string.Empty, labels)}concat=n={plan.Segments.Count}:v=1:a=0[joined]");

        // A running label. Each thing laid on the picture takes the last one's output and names
        // its own, and whichever is last calls itself [video]. Written as a fixed chain instead,
        // adding anything means editing every step of it.
        var stage = Dressings + _options.Insets.Count == 0 && !Joined ? "[video]" : "[shown]";

        // Recording is variable rate; a steady one is what every later step assumes, from pulling
        // still frames out to lining audio up against it.
        filters.Add($"{joined}fps={_options.Fps}{stage}");

        // Under the mark and behind the card: an inset is part of what the step shows, the mark is
        // the film's, and the card is in front of everything.
        for (var i = 0; i < _options.Insets.Count; i++)
        {
            var layer = _options.Insets[i];
            var picture = next++;
            int? caption = layer.Caption is null ? null : next++;
            var output = i == _options.Insets.Count - 1 && Dressings == 0 && !Joined ? "[video]" : $"[inset{i}]";

            filters.AddRange(Inset(layer, i, picture, caption));
            filters.Add($"{stage}[ins{i}]overlay={Place(layer)}:eof_action=pass{output}");

            stage = output;
        }

        // Laid on after the picture has been scaled to its final size, so a corner is that corner
        // of the film — not of whatever the browser happened to be recorded at.
        if (_options.Watermark is { } watermark)
        {
            var height = Even((int)Math.Round(_options.Height * watermark.HeightPercent / 100.0));
            var mark = inputs.Count + plan.Clips.Count;
            var marked = Joined ? "[marked]" : "[video]";

            filters.Add(
                $"[{mark}:v]scale=-2:{height},format=rgba," +
                $"colorchannelmixer=aa={Number(watermark.Opacity)}[mark]");

            filters.Add($"{stage}[mark]overlay={Placement(watermark, plan, height)}{marked}");

            stage = marked;
        }

        return stage;
    }

    /// <summary>
    /// What the film is put between: the project's own videos, the card and the end slate. In front of
    /// everything, including the mark: the card is the mark's own business, and a watermark stamped on
    /// a title screen is a logo on a logo.
    /// </summary>
    private void AddDressing(FilmPlan plan, IReadOnlyDictionary<int, int> inputs, string stage, List<string> filters)
    {
        var card = inputs.Count + plan.Clips.Count + (_options.Watermark is null ? 0 : 1);
        var parts = new List<string>();

        // The project's own video first of all, before the card: [opening video] [card] film
        // [end slate] [closing video], each half the mirror of the other.
        if (_options.OpeningVideo is { } openingVideo)
        {
            filters.Add($"[{DressingVideoInput(plan, inputs.Count, 0)}:v]{Fitted(openingVideo)}[opening]");
            parts.Add("[opening]");
        }

        if (_options.Bumper is not null)
        {
            filters.Add($"[{card}:v]{Size()},fps={_options.Fps}[card]");
            parts.Add("[card]");
        }

        parts.Add(stage);

        // The end slate goes after everything, mark included, for the same reason the card does:
        // it is the film's own page, not a frame of the application.
        if (_options.Outro is { } slate)
        {
            var outro = card + (_options.Bumper is null ? 0 : 1);

            filters.Add($"[{outro}:v]{Size()},fps={_options.Fps}[outro]");

            if (Dissolve(slate) is var fade and > 0)
            {
                // The slate dissolves over the film's last frame instead of cutting to it. The film is
                // held on that frame for the length of the dissolve and the slate comes up over it,
                // so the film keeps the length the plan gave it: the dissolve is the slate's own time.
                var filmMs = plan.DurationMs - (plan.TrailMs ?? 0) - _options.LeadInMs;
                var common = $"fps={_options.Fps},format=yuv420p,setsar=1,settb=AVTB";

                parts.RemoveAt(parts.Count - 1);
                filters.Add(
                    $"{stage}trim=duration={Seconds(filmMs)},setpts=PTS-STARTPTS," +
                    $"tpad=stop_mode=clone:stop_duration={Seconds(fade)},{common}[held]");
                filters.Add($"[outro]{common}[slate]");
                filters.Add($"[held][slate]xfade=transition=fade:duration={Seconds(fade)}:offset={Seconds(filmMs)}[ending]");
                parts.Add("[ending]");
            }
            else
            {
                parts.Add("[outro]");
            }
        }

        if (_options.ClosingVideo is { } closingVideo)
        {
            filters.Add($"[{DressingVideoInput(plan, inputs.Count, _options.OpeningVideo is null ? 0 : 1)}:v]{Fitted(closingVideo)}[closing]");
            parts.Add("[closing]");
        }

        filters.Add($"{string.Join(string.Empty, parts)}concat=n={parts.Count}:v=1:a=0[video]");
    }

    /// <summary>The narration, the sound of the project's own videos and the music, mixed into <c>[audio]</c>.</summary>
    private void AddSound(FilmPlan plan, IReadOnlyDictionary<int, int> inputs, List<string> filters)
    {
        // The music's input comes after every other one, chapters included: see CutAsync.
        var musicInput = inputs.Count + plan.Clips.Count + Dressings + LayerInputCount(plan) + (_options.Chapters.Count > 0 ? 1 : 0);

        // The sound of the project's own videos, where each plays: the opening one from the start, the
        // closing one up to the end. The music goes down under it as it does under the narrator.
        var sounds = DressingSoundsAt(plan, inputs.Count).Concat(ClipSoundsAt(plan, inputs.Count)).ToList();

        if (_options.Music is { } music)
        {
            var ducks = sounds.Count == 0
                ? plan.Clips
                : [.. plan.Clips, .. sounds.Select(s => new PlacedClip(0, string.Empty, s.AtMs, s.Ms, string.Empty))];

            filters.Add(Music.Chain(musicInput, music, Music.Ducks(ducks, music.FadeMs), plan.DurationMs));
        }

        if (plan.Clips.Count == 0 && sounds.Count == 0)
        {
            // Music and nothing said: the music is the sound.
            if (_options.Music is not null)
                filters.Add("[music]apad[audio]");

            return;
        }

        for (var i = 0; i < plan.Clips.Count; i++)
        {
            // The clips come after every take's video, so their input numbers start where those end.
            // all=1 delays every channel; without it only the first is moved and a stereo clip
            // arrives with one ear early.
            filters.Add($"[{inputs.Count + i}:a]adelay=delays={plan.Clips[i].AtMs}:all=1[a{i}]");
        }

        // Cut to its length, resampled to the film's rate and moved to where it plays — mixed with the
        // narration, which never overlaps it: the narration is all inside the film between the two.
        foreach (var sound in sounds)
        {
            filters.Add(
                $"[{sound.Input}:a]atrim=duration={Seconds(sound.Ms)},asetpts=PTS-STARTPTS,aresample={SampleRate}," +
                $"adelay=delays={sound.AtMs}:all=1[{sound.Label}]");
        }

        var mixed = string.Join(string.Empty, Enumerable.Range(0, plan.Clips.Count).Select(i => $"[a{i}]"))
            + string.Join(string.Empty, sounds.Select(s => $"[{s.Label}]"));

        // normalize=0 keeps each clip at the level it was spoken. Left on, ffmpeg divides the volume
        // by the number of inputs, so a film with forty paragraphs comes out inaudible.
        filters.Add($"{mixed}amix=inputs={plan.Clips.Count + sounds.Count}:duration=longest:normalize=0,apad[{(_options.Music is null ? "audio" : "voice")}]");

        // Under the narration, at the level the plan worked out for every moment; normalize=0 for the
        // same reason as above — each keeps the level it was given. Two sources added together can
        // pass full scale where a loud word meets the music, so the sum goes through a limiter that
        // holds it at -0.5 dBFS: a look-ahead of 5 ms, compensated so nothing moves, a release of
        // 50 ms, and no automatic gain — it only ever turns a peak down. Only with music: a film
        // without it is mixed without the limiter.
        if (_options.Music is not null)
            filters.Add($"[voice][music]amix=inputs=2:duration=first:normalize=0,{Limiter}[audio]");
    }

    /// <summary>
    /// The input a video of the project's own is opened as: after every other input, music included,
    /// the opening one first. See <see cref="CutAsync"/>.
    /// </summary>
    private int DressingVideoInput(FilmPlan plan, int takes, int which)
        => takes + plan.Clips.Count + Dressings + LayerInputCount(plan) + (_options.Chapters.Count > 0 ? 1 : 0)
            + (_options.Music is null ? 0 : 1) + which;

    /// <summary>
    /// A video of the project's own made into film: from its start, at the film's rate, held on its last
    /// frame should its picture end early, cut to exactly its length, and fitted to the film's size like
    /// every recording — or concat refuses it.
    /// </summary>
    private string Fitted(DressingVideoOptions video)
    {
        var length = Seconds(video.Ms);

        return $"setpts=PTS-STARTPTS,fps={_options.Fps},tpad=stop_mode=clone:stop_duration={length}," +
            $"trim=duration={length},setpts=PTS-STARTPTS,{Size()}";
    }

    /// <summary>
    /// The sound of each of the project's own videos that has any: which input it is, where in the
    /// finished film it starts, how long it lasts, and the label it is mixed under.
    /// </summary>
    /// <summary>The spliced clips whose sound is heard, with their place among the spliced ones.</summary>
    private IEnumerable<(int Index, FilmSegment Clip)> ClipSoundsOf(FilmPlan plan) =>
        Spliced(plan)
            .Select((clip, index) => (index, clip))
            .Where(c => c.clip.ClipStep is { } step && _options.ClipSounds.Contains(step) && plan.ClipsAt.ContainsKey(step));

    /// <summary>
    /// The sound of every clip that asked for it, where its picture plays in the film and for as long.
    /// Each spliced clip's video was opened as an input of its own (<see cref="LayerInputs"/>), after
    /// the takes, the narration, the watermark and the cards; its sound is that same input.
    /// </summary>
    private IEnumerable<(int Input, int AtMs, int Ms, string Label)> ClipSoundsAt(FilmPlan plan, int takes)
    {
        var first = takes + plan.Clips.Count + Dressings;

        foreach (var (index, clip) in ClipSoundsOf(plan))
        {
            var (atMs, ms) = plan.ClipsAt[clip.ClipStep!.Value];
            yield return (first + index, atMs, ms, $"clipsound{clip.ClipStep}");
        }
    }

    private IEnumerable<(int Input, int AtMs, int Ms, string Label)> DressingSoundsAt(FilmPlan plan, int takes)
    {
        var which = 0;

        if (_options.OpeningVideo is { } opening)
        {
            if (opening.HasAudio)
                yield return (DressingVideoInput(plan, takes, which), 0, opening.Ms, "openingsound");

            which++;
        }

        if (_options.ClosingVideo is { HasAudio: true } closing)
            yield return (DressingVideoInput(plan, takes, which), Math.Max(0, plan.DurationMs - closing.Ms), closing.Ms, "closingsound");
    }

    /// <summary>
    /// The crop a stretch is seen through, or nothing at all when it is seen whole. Written as an
    /// empty string rather than as a branch at the call site, so the chain reads the same either
    /// way.
    /// </summary>
    private static string Shot(FilmSegment segment)
        => segment.Shot is { } shot
            ? $"crop={shot.Width}:{shot.Height}:{shot.X}:{shot.Y},"
            : string.Empty;

    /// <summary>
    /// Bringing a stretch to the film's size. Fitted rather than stretched, with whatever is left
    /// over padded, so a recording of a different shape is letterboxed instead of distorted.
    /// </summary>
    private string Size()
        => Fit(_options.Width, _options.Height);
}
