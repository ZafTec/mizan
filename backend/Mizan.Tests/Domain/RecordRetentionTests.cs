using FluentAssertions;
using Mizan.Domain.Outbox;
using Xunit;

namespace Mizan.Tests.OutboxRules;

/// <summary>From how far back contact messages (24 months) and the email log (12 months) are deleted.</summary>
public class RecordRetentionTests
{
    [Theory]
    [InlineData("2026-12-29", "2024-12-29", "2025-12-29")]
    [InlineData("2028-02-29", "2026-02-28", "2027-02-28")]
    public void ThePublishedPeriodsAreCountedInCalendarMonths(string now, string contact, string email)
    {
        RecordRetention.ContactCutoff(DateTime.Parse(now)).Should().Be(DateTime.Parse(contact));
        RecordRetention.EmailLogCutoff(DateTime.Parse(now)).Should().Be(DateTime.Parse(email));
    }
}
