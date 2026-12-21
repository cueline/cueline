using System.Globalization;

using static Cueline.Render.FfmpegValues;

namespace Cueline.Render;

internal sealed partial class Cutter
{
    /// <summary>
    /// Where the mark sits, in ffmpeg's own terms. Written against the overlay's own size rather
    /// than a number worked out here, because the picture is scaled by ffmpeg and its width is not
    /// known until then.
    /// </summary>
    private string Placement(WatermarkOptions watermark, FilmPlan plan, int height)
    {
        if (!watermark.Dodge || PngFile.Size(watermark.File) is not { } size || size.Height <= 0)
            return Corner(watermark);

        var width = (int)Math.Round(height * size.Width / (double)size.Height);
        var moves = WatermarkDodge.Moves(
            watermark.Position, watermark.MarginPx, width, height, _options.Width, _options.Height, plan.Targets, plan.DurationMs);

        if (moves.Count == 0)
            return Corner(watermark);

        // One expression per axis: the place of the move whose stretch holds t, the usual one otherwise.
        // On the cut's own clock, which starts after the opening — the clock the insets are laid on.
        string Axis(Func<WatermarkOptions, string> pick)
        {
            var expression = pick(watermark);

            foreach (var move in moves.Reverse())
            {
                var from = Seconds(Math.Max(0, move.FromMs - _options.LeadInMs));
                var to = Seconds(Math.Max(0, move.ToMs - _options.LeadInMs));
                expression = $"if(between(t\\,{from}\\,{to})\\,{pick(watermark with { Position = move.Position })}\\,{expression})";
            }

            return expression;
        }

        return $"x={Axis(w => Corner(w).Split(':')[0])}:y={Axis(w => Corner(w).Split(':')[1])}";
    }

    private static string Corner(WatermarkOptions watermark)
    {
        var margin = watermark.MarginPx.ToString(CultureInfo.InvariantCulture);
        var (column, row) = WatermarkPositions.Parse(watermark.Position);

        var x = column switch
        {
            WatermarkPositions.Start => margin,
            WatermarkPositions.Middle => "(main_w-overlay_w)/2",
            _ => $"main_w-overlay_w-{margin}",
        };

        var y = row switch
        {
            WatermarkPositions.Start => margin,
            WatermarkPositions.Middle => "(main_h-overlay_h)/2",
            _ => $"main_h-overlay_h-{margin}",
        };

        return $"{x}:{y}";
    }
}
