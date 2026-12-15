namespace MultiScala.Api;

/// <summary>
/// Calculates the deterministic weekly retroactive rest day. Sunday is deliberately
/// excluded: the independent Sunday rotation owns that day.
/// </summary>
public static class RetroactiveRestCycle
{
    private static readonly DayOfWeek[] Cycle =
    [
        DayOfWeek.Saturday,
        DayOfWeek.Friday,
        DayOfWeek.Thursday,
        DayOfWeek.Wednesday,
        DayOfWeek.Tuesday,
        DayOfWeek.Monday
    ];

    /// <summary>Returns the Sunday that begins the operational week containing <paramref name="date"/>.</summary>
    public static DateOnly GetWeekStart(DateOnly date) => date.AddDays(-(int)date.DayOfWeek);

    /// <summary>
    /// Returns the required Monday–Saturday rest day for the week containing <paramref name="date"/>.
    /// The anchor is expressed as a Sunday week start and a Monday–Saturday reference day.
    /// </summary>
    public static DayOfWeek GetRequiredDay(DateOnly date, DateOnly referenceWeekStart, DayOfWeek referenceDay)
    {
        ValidateReference(referenceWeekStart, referenceDay);
        var weekStart = GetWeekStart(date);
        var weekDelta = (weekStart.DayNumber - referenceWeekStart.DayNumber) / 7;
        var anchorIndex = Array.IndexOf(Cycle, referenceDay);
        var cycleIndex = PositiveModulo(anchorIndex + weekDelta, Cycle.Length);
        return Cycle[cycleIndex];
    }

    /// <summary>Returns the concrete date of the required day in the week containing <paramref name="date"/>.</summary>
    public static DateOnly GetRequiredDate(DateOnly date, DateOnly referenceWeekStart, DayOfWeek referenceDay)
    {
        var weekStart = GetWeekStart(date);
        return weekStart.AddDays((int)GetRequiredDay(date, referenceWeekStart, referenceDay));
    }

    /// <summary>Checks whether the cycle is enabled for a date under its optional inclusive effective window.</summary>
    public static bool IsEffective(DateOnly date, bool enabled, DateOnly? effectiveFrom, DateOnly? effectiveThrough)
    {
        if (!enabled || effectiveFrom is { } from && date < from || effectiveThrough is { } through && date > through)
            return false;
        return true;
    }

    public static void ValidateReference(DateOnly referenceWeekStart, DayOfWeek referenceDay)
    {
        if (referenceWeekStart.DayOfWeek != DayOfWeek.Sunday)
            throw new ArgumentException("A semana de referência precisa começar no domingo.", nameof(referenceWeekStart));
        if (referenceDay is DayOfWeek.Sunday or < DayOfWeek.Monday or > DayOfWeek.Saturday)
            throw new ArgumentOutOfRangeException(nameof(referenceDay), "A folga retroativa deve usar um dia de segunda-feira a sábado.");
    }

    private static int PositiveModulo(int value, int modulus) => (value % modulus + modulus) % modulus;
}
