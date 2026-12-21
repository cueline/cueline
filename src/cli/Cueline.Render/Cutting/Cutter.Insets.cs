using System.Globalization;

using static Cueline.Render.FfmpegValues;

namespace Cueline.Render;

internal sealed partial class Cutter
{
    /// <summary>
    /// One inset made ready to lay on the film: sized, boxed, captioned, framed, faded, and moved to
    /// the moment it belongs at. Its output is <c>[ins{index}]</c>.
    /// <para>
    /// Everything is done to the inset's own stream, before it meets the film, so the film's picture
    /// is touched by exactly one overlay per inset — and so the moment can be set by moving the
    /// stream's timestamps rather than by an expression ffmpeg evaluates on every frame.
    /// </para>
    /// </summary>
    private List<string> Inset(InsetLayer layer, int index, int picture, int? caption)
    {
        var (width, height) = Box(layer);
        var look = _options.InsetLook;
        var chain = new List<string> { $"fps={_options.Fps}" };

        var (scale, factor) = Scale(layer, width, height);

        chain.AddRange(Highlight(layer, factor));
        chain.Add(scale);
        chain.Add("setsar=1");
        chain.Add("format=rgba");

        var filters = new List<string>();
        var content = $"ins{index}content";

        if (caption is { } line)
        {
            // A captioned inset is a card of a fixed width: the picture centred on it, the caption
            // under it. The caption was photographed at that width, so the two meet edge to edge.
            chain.Add($"pad={width}:ih:(ow-iw)/2:0:color={Color(look.Border)}");
            filters.Add($"[{picture}:v]{string.Join(',', chain)}[{content}]");
            filters.Add($"[{line}:v]fps={_options.Fps},scale={width}:-2,setsar=1,format=rgba[ins{index}caption]");
            filters.Add($"[{content}][ins{index}caption]vstack=inputs=2[ins{index}card]");
        }
        else
        {
            filters.Add($"[{picture}:v]{string.Join(',', chain)}[ins{index}card]");
        }

        var framed = Frame(look);
        var timing = Timing(layer);

        var spread = look.ShadowFor(_options.Height);

        if (spread > 0)
        {
            // The shadow is the framed picture itself, blacked out, partly transparent, grown by the
            // same amount on every side and softened — sized by ffmpeg, so it fits whatever came out.
            // The picture sits a little above its middle, so the shadow falls more below than above,
            // as it would under a light from above.
            framed.Add($"split[ins{index}top][ins{index}under]");
            filters.Add($"[ins{index}card]{string.Join(',', framed)}");
            filters.Add(
                $"[ins{index}under]colorchannelmixer=rr=0:gg=0:bb=0:aa=0.3," +
                $"pad=iw+{2 * spread}:ih+{2 * spread}:{spread}:{spread}:color=black@0," +
                $"boxblur=luma_radius=0:chroma_radius=0:alpha_radius={spread / 2}:alpha_power=2[ins{index}shadow]");
            filters.Add($"[ins{index}shadow][ins{index}top]overlay={spread}:{spread - Lift(spread)},{timing}[ins{index}]");
        }
        else
        {
            framed.Add(timing);
            filters.Add($"[ins{index}card]{string.Join(',', framed)}[ins{index}]");
        }

        return filters;
    }

    /// <summary>
    /// The scale filter for an inset, and the factor it scales by. Never larger than the page showed it:
    /// a small element blown up to fill the frame comes out soft, and its size is part of what it looks
    /// like. Known exactly for a picture taken during the run; for a file, ffmpeg is told not to grow it.
    /// </summary>
    private static (string Scale, double Factor) Scale(InsetLayer layer, int width, int height)
    {
        if (layer.PictureWidth is not > 0 || layer.PictureHeight is not > 0)
            return ($"scale=w='min(iw,{width})':h='min(ih,{height})':force_original_aspect_ratio=decrease:force_divisible_by=2", 1);

        var (pw, ph) = (layer.PictureWidth.Value, layer.PictureHeight.Value);
        var density = layer.Density > 0 ? layer.Density : 1;
        var factor = Math.Min(Math.Min(width / (double)pw, height / (double)ph), 1 / density);

        var w = Math.Max(2, Even((int)Math.Floor(pw * factor)));
        var h = Math.Max(2, Even((int)Math.Floor(ph * factor)));

        return ($"scale=w={w}:h={h}:force_original_aspect_ratio=decrease:force_divisible_by=2", factor);
    }

    /// <summary>
    /// The box round the element. It goes on before the picture is scaled, in the picture's own pixels —
    /// which is the only thing the run knew — and thick enough to come out at the asked-for width once
    /// scaled. What is round it is darkened first, so the neighbours a crop always catches some of do
    /// not compete with the element. Nothing for a file, whose size the run never knew.
    /// </summary>
    private List<string> Highlight(InsetLayer layer, double factor)
    {
        if (layer.Highlight is not { } box || layer.PictureWidth is not { } pictureWidth || layer.PictureHeight is not { } pictureHeight)
            return [];

        var look = _options.InsetLook;
        var filters = new List<string>();
        var thickness = Math.Max(1, (int)Math.Ceiling(look.HighlightPx / Math.Max(factor, 0.01)));
        var (x0, y0) = (box.X - thickness, box.Y - thickness);
        var (x1, y1) = (box.X + box.Width + thickness, box.Y + box.Height + thickness);

        if (look.Dim > 0)
        {
            var shade = $"black@{Number(look.Dim)}";
            var (cx0, cy0) = (Math.Clamp(x0, 0, pictureWidth), Math.Clamp(y0, 0, pictureHeight));
            var (cx1, cy1) = (Math.Clamp(x1, 0, pictureWidth), Math.Clamp(y1, 0, pictureHeight));

            // drawbox reads a width or height of 0 as "all of it", so an empty strip is left out
            // rather than handed over — or the whole picture goes dark.
            foreach (var (x, y, w, h) in new[]
            {
                (0, 0, pictureWidth, cy0),
                (0, cy1, pictureWidth, pictureHeight - cy1),
                (0, cy0, cx0, cy1 - cy0),
                (cx1, cy0, pictureWidth - cx1, cy1 - cy0),
            })
            {
                if (w > 0 && h > 0)
                    filters.Add($"drawbox=x={x}:y={y}:w={w}:h={h}:color={shade}:t=fill");
            }
        }

        filters.Add($"drawbox=x={x0}:y={y0}:w={x1 - x0}:h={y1 - y0}:color={Color(look.HighlightColor)}:t={thickness}");

        return filters;
    }

    /// <summary>The frame round an inset, and a thin darker line round that: a white frame on a white page is no frame at all.</summary>
    private static List<string> Frame(InsetLook look)
    {
        var framed = new List<string>();

        if (look.BorderPx > 0)
            framed.Add($"pad=iw+{2 * look.BorderPx}:ih+{2 * look.BorderPx}:{look.BorderPx}:{look.BorderPx}:color={Color(look.Border)}");

        if (look.OutlinePx > 0)
            framed.Add($"pad=iw+{2 * look.OutlinePx}:ih+{2 * look.OutlinePx}:{look.OutlinePx}:{look.OutlinePx}:color={Color(look.Outline)}");

        return framed;
    }

    /// <summary>The fades in and out, and the move to the moment the inset belongs at.</summary>
    private string Timing(InsetLayer layer)
    {
        var at = Math.Max(0, layer.AtMs - _options.LeadInMs);
        var fade = Fade(layer);

        return (fade > 0
                ? $"fade=t=in:st=0:d={Seconds(fade)}:alpha=1,fade=t=out:st={Seconds(layer.Ms)}:d={Seconds(fade)}:alpha=1,"
                : string.Empty) +
            $"setpts=PTS-STARTPTS+{Seconds(at)}/TB";
    }

    /// <summary>How far above the middle of its shadow the picture sits.</summary>
    private static int Lift(int spread) => spread / 3;

    /// <summary>
    /// How long an inset takes to fade in, and out: what the project asked for, and never more than
    /// a third of the step.
    /// </summary>
    private int Fade(InsetLayer layer) => Math.Min(_options.InsetLook.FadeMs, layer.Ms / 3);

    /// <summary>
    /// How long the end slate dissolves over the film: what the project asked for, and never more than
    /// the slate's own length — a dissolve longer than the slate would eat into the film.
    /// </summary>
    private static int Dissolve(BumperOptions slate) => Math.Clamp(slate.FadeMs, 0, slate.Ms);

    /// <summary>
    /// How long an inset is on the film: the whole of its step, fully there, and then its fade out —
    /// which runs into the next step rather than eating the end of its own.
    /// <para>
    /// The still picture of a step that waits for its narrator, or holds, is taken right at the end
    /// of the step; with the fade inside the step that picture caught the inset half gone, and the
    /// written guide showed a ghost of it. The fade in needs no such care: it is over well before the
    /// earliest moment a picture is taken.
    /// </para>
    /// </summary>
    private int Shown(InsetLayer layer) => layer.Ms + Fade(layer);

    /// <summary>
    /// The largest the picture inside an inset may be — see <see cref="InsetLook.ContentBox"/>, which
    /// the caption is photographed to as well.
    /// </summary>
    internal (int Width, int Height) Box(InsetLayer layer)
    {
        var (captionWidth, captionHeight) = layer.Caption is null ? (0, 0) : PngFile.Size(layer.Caption) ?? (0, 0);

        return _options.InsetLook.ContentBox(
            _options.Width, _options.Height, layer.Size, layer.Position, captionWidth, captionHeight);
    }

    /// <summary>
    /// Where an inset sits, in ffmpeg's own terms, against the inset's size as ffmpeg made it — so that
    /// the frame itself, not its shadow, is the margin away from each edge.
    /// </summary>
    private string Place(InsetLayer layer)
    {
        var margin = _options.InsetLook.MarginPx;
        var spread = _options.InsetLook.ShadowFor(_options.Height);
        var lift = spread > 0 ? Lift(spread) : 0;

        // How far the overlay's own edge is from the film's, for the frame to be the margin away.
        var left = margin - spread;
        var top = margin - (spread - lift);
        var right = margin - spread;
        var bottom = margin - (spread + lift);

        var x = InsetPlaces.Parse(layer.Position) switch
        {
            InsetPlace.TopLeft or InsetPlace.BottomLeft or InsetPlace.Left => Signed(left),
            _ => From("main_w-overlay_w", right),
        };

        var y = InsetPlaces.Parse(layer.Position) switch
        {
            InsetPlace.TopLeft or InsetPlace.TopRight => Signed(top),
            InsetPlace.BottomLeft or InsetPlace.BottomRight => From("main_h-overlay_h", bottom),
            _ => "(main_h-overlay_h)/2",
        };

        return $"{x}:{y}";
    }

    private static string Signed(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary><c>edge-n</c>, or <c>edge+n</c> when n is negative — ffmpeg reads "--" as nothing it knows.</summary>
    private static string From(string edge, int value)
        => value >= 0
            ? $"{edge}-{value.ToString(CultureInfo.InvariantCulture)}"
            : $"{edge}+{(-value).ToString(CultureInfo.InvariantCulture)}";

    /// <summary><c>#rrggbb</c> as ffmpeg writes a colour.</summary>
    private static string Color(string hex) => "0x" + InsetPlaces.Hex(hex);
}
