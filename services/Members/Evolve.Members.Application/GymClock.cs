namespace Evolve.Members.Application;

// Απαντά «τι μέρα είναι σήμερα στο γυμναστήριο» (ADR 0011).
// TimeProvider και όχι DateTime.UtcNow: στα tests δίνουμε όποια ώρα θέλουμε
public sealed class GymClock(TimeProvider timeProvider, TimeZoneInfo timeZone)
{
    public DateOnly GetToday()
    {
        // Στις 00:30 στην Ελλάδα το UTC έχει ακόμα χθες: πρώτα μετατροπή, μετά ημερομηνία.
        // Θερινή και χειμερινή ώρα τις χειρίζεται το TimeZoneInfo
        DateTimeOffset gymNow = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), timeZone);

        return DateOnly.FromDateTime(gymNow.DateTime);
    }
}
