using CsCheck;
using FluentAssertions;
using Mizan.Domain.Streaks;
using Xunit;

namespace Mizan.Tests.Oracles;

/// <summary>Laws of the streak, checked over generated histories instead of picked cases (README, "Laws").</summary>
public class StreakOracle
{
    private static readonly DateOnly Start = new(2026, 1, 1);

    private static readonly string[] Zones =
    [
        "UTC", "Africa/Addis_Ababa", "America/Chicago", "America/New_York", "Pacific/Kiritimati", "Pacific/Pago_Pago",
        "Asia/Kathmandu", "Australia/Lord_Howe", "Africa/Cairo", "America/Havana", "Asia/Beirut", "America/Santiago",
    ];

    private sealed record Streak(int Current, int Longest, DateOnly? Last, int Freezes)
    {
        /// <summary>What StreakService does with one log: a day that does not count leaves the row alone.</summary>
        public Streak Log(DateOnly day, DateOnly today)
        {
            if (StreakClock.CountedDay(day, today) is not { } counted) return this;
            var t = StreakClock.Extend(Current, Longest, Last, Freezes, counted);
            return t.Extended ? new Streak(t.CurrentCount, t.LongestCount, counted, t.FreezesAvailable) : this;
        }
    }

    /// <summary>
    /// A person who logs something every day keeps their streak, whatever else they log on the way: a dinner
    /// forgotten yesterday, or a meal filed under tomorrow.
    /// </summary>
    [Fact]
    public void LoggingEveryDay_NeverShortensTheStreak_WhateverElseIsLogged()
    {
        // For each day, the offsets from today that are logged, in order. Zero is always one of them.
        var day = Gen.Select(Gen.Int[-3, 3].Array[0, 3], Gen.Int[-3, 3].Array[0, 3], (before, after) => (int[])[.. before, 0, .. after]);
        day.Array[1, 40].Sample(history =>
        {
            var streak = new Streak(0, 0, null, 0);
            for (var i = 0; i < history.Length; i++)
            {
                var today = Start.AddDays(i);
                foreach (var offset in history[i])
                {
                    var next = streak.Log(today.AddDays(offset), today);
                    if (next.Current < streak.Current) return false;
                    streak = next;
                }
            }
            return streak.Current >= history.Length && streak.Longest == streak.Current;
        }, iter: 5_000);
    }

    /// <summary>What a reader shows and what the next log does agree: a streak shown alive grows by one, a lapsed one starts again.</summary>
    [Fact]
    public void TheReaderAndTheWriter_AgreeOnWhetherAStreakIsAlive()
    {
        Gen.Select(Gen.Int[1, 400], Gen.Int[0, 5], Gen.Int[0, 2]).Sample((count, gap, freezes) =>
        {
            var now = new DateTimeOffset(Start.AddDays(gap), new TimeOnly(12, 0), TimeSpan.Zero);
            var shown = StreakClock.Evaluate(count, count, Start, freezes, "UTC", now);
            var next = StreakClock.Extend(count, count, Start, freezes, shown.Today);

            next.CurrentCount.Should().Be(shown.CurrentCount + (shown.IsActiveToday ? 0 : 1));
            next.FreezesAvailable.Should().BeInRange(0, 2);
            next.LongestCount.Should().BeGreaterThanOrEqualTo(next.CurrentCount);
        }, iter: 5_000);
    }

    /// <summary>The countdown ends exactly where the person's next day begins, in every zone and across every clock change.</summary>
    [Fact]
    public void TheDeadline_IsTheFirstMomentOfTheNextLocalDay()
    {
        Gen.Select(Gen.OneOf(Zones), Gen.Int[0, 5 * 366 * 24 * 60]).Sample((zone, minutes) =>
        {
            var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minutes);
            var today = StreakClock.Today(zone, now);
            var deadline = StreakClock.ResetsAt(zone, now);

            deadline.Should().BeAfter(now);
            StreakClock.Today(zone, deadline).Should().Be(today.AddDays(1));
            StreakClock.Today(zone, deadline.AddTicks(-1)).Should().Be(today);
        }, iter: 50_000);
    }
}
