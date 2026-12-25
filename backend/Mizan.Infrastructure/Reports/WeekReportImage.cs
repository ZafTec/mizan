using System.Globalization;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Nutrition;
using SkiaSharp;

namespace Mizan.Infrastructure.Reports;

/// <summary>
/// The week report as a picture in the app's own look: ink on paper, hairlines, one teal, Archivo
/// (docs/TELEGRAM.md#the-week-in-a-picture). One bar a day, each with its number because a picture has no
/// tooltip, a dashed line at the target, and the averages under it. Today is drawn as an outline: it is not over.
/// The text is Mizan's own words and numbers, so the Latin subset of the font covers it.
/// </summary>
public sealed class WeekReportImage : IWeekReportImage
{
    private const int Width = 1080;
    private const int Height = 1200;
    private const float Margin = 72;
    private const float PlotTop = 330;
    private const float PlotBottom = 730;

    private static readonly SKColor Paper = new(0xFB, 0xFA, 0xF7);
    private static readonly SKColor Ink = new(0x1C, 0x1A, 0x17);
    private static readonly SKColor Muted = new(0x6B, 0x66, 0x5E);
    private static readonly SKColor Hairline = new(0xDD, 0xD8, 0xCE);
    private static readonly SKColor Teal = new(0x1F, 0x7A, 0x72);

    private static readonly SKTypeface Regular = Load("Mizan.Reports.Archivo-400.ttf");
    private static readonly SKTypeface SemiBold = Load("Mizan.Reports.Archivo-600.ttf");

    public byte[] Draw(WeekReportDto report)
    {
        using var surface = SKSurface.Create(new SKImageInfo(Width, Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        var canvas = surface.Canvas;
        canvas.Clear(Paper);

        Text(canvas, "Your week", Margin, 128, SemiBold, 64, Ink);
        Text(canvas, Range(report.From, report.To), Margin, 184, Regular, 34, Muted);
        Text(canvas, "Mizan", Width - Margin, 128, SemiBold, 34, Teal, SKTextAlign.Right);
        Line(canvas, 228);

        Text(canvas, "Calories a day", Margin, 284, SemiBold, 32, Ink);
        Bars(canvas, report);
        Facts(canvas, report);

        using var image = surface.Snapshot();
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    private static void Bars(SKCanvas canvas, WeekReportDto report)
    {
        var top = Math.Max(report.Days.Max(day => day.Calories ?? 0), report.TargetCalories ?? 0);
        var scale = top > 0 ? (PlotBottom - PlotTop) / (float)top : 0;
        var slot = (Width - 2 * Margin) / report.Days.Count;
        const float barWidth = 92;

        using var fill = new SKPaint { Color = Teal, IsAntialias = true };
        using var outline = new SKPaint { Color = Teal, IsAntialias = true, IsStroke = true, StrokeWidth = 4 };
        for (var i = 0; i < report.Days.Count; i++)
        {
            var day = report.Days[i];
            var center = Margin + slot * (i + 0.5f);
            if (day.Calories is { } calories)
            {
                var barTop = PlotBottom - Math.Max((float)calories * scale, 4);
                var inset = day.IsToday ? 2 : 0;
                using var bar = new SKRoundRect();
                bar.SetRectRadii(
                    new SKRect(center - barWidth / 2 + inset, barTop + inset, center + barWidth / 2 - inset, PlotBottom - inset),
                    [new SKPoint(6, 6), new SKPoint(6, 6), SKPoint.Empty, SKPoint.Empty]);
                canvas.DrawRoundRect(bar, day.IsToday ? outline : fill);
                // The number sits at the foot of its bar, clear of the target line; a bar too low for it carries it on top.
                var inside = PlotBottom - barTop >= 56;
                Text(canvas, Whole(calories), center, inside ? PlotBottom - 18 : barTop - 14, SemiBold, 28,
                    inside && !day.IsToday ? Paper : Ink, SKTextAlign.Center);
            }
            else
            {
                Text(canvas, "–", center, PlotBottom - 14, Regular, 32, Muted, SKTextAlign.Center);
            }
            Text(canvas, day.IsToday ? "Today" : day.Date.ToString("ddd", CultureInfo.InvariantCulture),
                center, PlotBottom + 46, day.IsToday ? SemiBold : Regular, 28, day.IsToday ? Ink : Muted, SKTextAlign.Center);
        }

        using var axis = new SKPaint { Color = Ink, StrokeWidth = 2, IsAntialias = false };
        canvas.DrawLine(Margin, PlotBottom, Width - Margin, PlotBottom, axis);

        if (report.TargetCalories is { } target && scale > 0)
        {
            var y = PlotBottom - (float)target * scale;
            using var dashes = SKPathEffect.CreateDash([10, 8], 0);
            using var line = new SKPaint { Color = Ink, StrokeWidth = 2, IsStroke = true, PathEffect = dashes };
            canvas.DrawLine(Margin, y, Width - Margin, y, line);
        }
        if (report.TargetCalories is { } shown)
            Text(canvas, $"Dashed line: target {Whole(shown)} kcal", Width - Margin, 284, Regular, 28, Muted, SKTextAlign.Right);
    }

    /// <summary>Up to four facts in two columns; one with nothing to say leaves its place to the next.</summary>
    private static void Facts(SKCanvas canvas, WeekReportDto report)
    {
        var facts = new List<(string Label, string Value, string Detail)>();
        if (report.AverageCalories is { } calories)
        {
            var days = report.AverageLeavesOutToday ? "average day, without today" : "average logged day";
            facts.Add(("Calories", $"{Whole(calories)} kcal", report.TargetCalories is { } t ? $"of {Whole(t)}, {days}" : days));
            facts.Add(("Protein", $"{Whole(report.AverageProteinGrams ?? 0)} g", report.TargetProteinGrams is { } p ? $"of {Whole(p)} g, {days}" : days));
        }
        else
        {
            facts.Add(("Food", "Nothing logged", "in these 7 days"));
        }
        if (report.Training is { } training)
        {
            facts.Add(("Training", training.Workouts == 1 ? "1 workout" : $"{training.Workouts} workouts",
                training.Sets == 1 ? "1 set done" : $"{Whole(training.Sets)} sets done"));
        }
        if (report.Weight is { } weight)
        {
            var change = weight.ChangeKg switch
            {
                null => $"measured {Day(weight.MeasuredOn)}",
                0 => $"the same as on {Day(weight.Since!.Value)}",
                > 0 and var up => $"up {Kg(up)} kg since {Day(weight.Since!.Value)}",
                var down => $"down {Kg(-down.Value)} kg since {Day(weight.Since!.Value)}",
            };
            facts.Add(("Weight", $"{Kg(weight.Kg)} kg", change));
        }

        var column = (Width - 2 * Margin) / 2;
        for (var i = 0; i < facts.Count; i++)
        {
            var x = Margin + i % 2 * column;
            var y = 826 + i / 2 * 176;
            if (i % 2 == 0) Line(canvas, y);
            Text(canvas, facts[i].Label, x, y + 46, Regular, 28, Muted);
            Text(canvas, facts[i].Value, x, y + 100, SemiBold, 48, Ink);
            Text(canvas, facts[i].Detail, x, y + 142, Regular, 26, Muted);
        }
    }

    private static void Text(SKCanvas canvas, string text, float x, float y, SKTypeface face, float size, SKColor color, SKTextAlign align = SKTextAlign.Left)
    {
        using var font = new SKFont(face, size) { Subpixel = true, Edging = SKFontEdging.Antialias };
        using var paint = new SKPaint { Color = color, IsAntialias = true };
        canvas.DrawText(text, x, y, align, font, paint);
    }

    private static void Line(SKCanvas canvas, float y)
    {
        using var paint = new SKPaint { Color = Hairline, StrokeWidth = 2 };
        canvas.DrawLine(Margin, y, Width - Margin, y, paint);
    }

    private static string Range(DateOnly from, DateOnly to) => from.Month == to.Month
        ? $"{from.Day} to {to.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)}"
        : $"{from.ToString("d MMMM", CultureInfo.InvariantCulture)} to {to.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)}";

    private static string Whole(decimal value) => value.ToString("#,0", CultureInfo.InvariantCulture);
    private static string Kg(decimal value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    private static string Day(DateOnly date) => date.ToString("d MMM", CultureInfo.InvariantCulture);

    private static SKTypeface Load(string resource)
    {
        using var stream = typeof(WeekReportImage).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"The font {resource} is not in the assembly.");
        return SKTypeface.FromStream(stream) ?? throw new InvalidOperationException($"The font {resource} could not be read.");
    }
}
