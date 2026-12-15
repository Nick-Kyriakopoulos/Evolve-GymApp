using System.Globalization;

using Xunit;

namespace Evolve.Members.Application.Tests;

public class GymClockTests
{
    private static readonly TimeZoneInfo Athens = TimeZoneInfo.FindSystemTimeZoneById("Europe/Athens");

    [Theory]
    // Χειμώνας, UTC+2: στην Ελλάδα 23:59 της 15ης, ίδια μέρα και στα δύο
    [InlineData("2026-12-15T21:59:00Z", "2026-12-15")]
    // Χειμώνας, UTC+2: στην Ελλάδα 00:30 της 16ης, ενώ το UTC έχει ακόμα 15
    [InlineData("2026-12-15T22:30:00Z", "2026-12-16")]
    // Καλοκαίρι, UTC+3: στην Ελλάδα 00:30 της 15ης. Με σταθερό +2 θα έβγαινε 14
    [InlineData("2026-07-14T21:30:00Z", "2026-07-15")]
    public void GetToday_NearMidnight_ReturnsDateInGymTimeZone(string utcNow, string expectedDate)
    {
        // Arrange
        FixedTimeProvider timeProvider = new(DateTimeOffset.Parse(utcNow, CultureInfo.InvariantCulture));
        GymClock clock = new(timeProvider, Athens);

        // Act
        DateOnly today = clock.GetToday();

        // Assert
        Assert.Equal(DateOnly.Parse(expectedDate, CultureInfo.InvariantCulture), today);
    }

    // Ρολόι που δείχνει πάντα την ώρα που του δώσαμε. Τρεις γραμμές, άρα δεν αξίζει νέο πακέτο
    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
