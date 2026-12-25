using Mizan.Contracts.Nutrition;

namespace Mizan.Application.Interfaces;

/// <summary>Draws a week report as a PNG. It only draws: every number in it comes from the report.</summary>
public interface IWeekReportImage
{
    byte[] Draw(WeekReportDto report);
}
