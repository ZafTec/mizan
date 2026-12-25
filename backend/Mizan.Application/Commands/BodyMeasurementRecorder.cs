using Microsoft.EntityFrameworkCore;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Domain.Body;
using Mizan.Domain.Entities;

namespace Mizan.Application.Commands;

/// <summary>
/// Every write of a body measurement goes through here, so the day's row is found and updated
/// (<see cref="BodyMeasurementDay"/>) whichever surface sent it: the measurement form, log_day, or a
/// workout's bodyweight.
/// </summary>
public static class BodyMeasurementRecorder
{
    /// <summary>The unique index that keeps one row a day when two writes arrive together (#198).</summary>
    public const string DayIndex = "ux_body_measurements_user_date";

    /// <summary>
    /// Records the values on the day's row and saves everything the context holds. When another request
    /// adds the day first, the values go on that row instead.
    /// </summary>
    public static async Task<BodyMeasurement> SaveAsync(
        IMizanDbContext context,
        Guid userId,
        DateOnly date,
        BodyMeasurementValues values,
        string? notes,
        CancellationToken cancellationToken,
        string? noteForNewDay = null)
    {
        var day = await RecordAsync(context, userId, date, values, notes, noteForNewDay, cancellationToken);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (UniqueRace.Lost(ex, DayIndex))
        {
            UniqueRace.DropPendingInserts<BodyMeasurement>(context);
            day = await RecordAsync(context, userId, date, values, notes, noteForNewDay, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }
        return day;
    }

    private static async Task<BodyMeasurement> RecordAsync(
        IMizanDbContext context,
        Guid userId,
        DateOnly date,
        BodyMeasurementValues values,
        string? notes,
        string? noteForNewDay,
        CancellationToken cancellationToken)
    {
        var day = await context.BodyMeasurements.FirstOrDefaultAsync(m => m.UserId == userId && m.MeasurementDate == date, cancellationToken);
        if (day is null)
        {
            day = new BodyMeasurement
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                MeasurementDate = date,
                Notes = noteForNewDay,
                CreatedAt = DateTime.UtcNow,
            };
            context.BodyMeasurements.Add(day);
        }

        BodyMeasurementDay.Apply(day, values, notes);
        return day;
    }
}
