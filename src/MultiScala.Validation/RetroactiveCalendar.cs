using MultiScala.Scheduling;

namespace MultiScala.Validation;

/// <summary>Cálculo da folga retroativa (seção 3 da especificação): ciclo de seis semanas, de sábado a segunda.</summary>
public static class RetroactiveCalendar
{
    // Ordem do ciclo: sábado, sexta, quinta, quarta, terça, segunda, e recomeça.
    private static readonly DayOfWeek[] Cycle =
    [
        DayOfWeek.Saturday, DayOfWeek.Friday, DayOfWeek.Thursday,
        DayOfWeek.Wednesday, DayOfWeek.Tuesday, DayOfWeek.Monday
    ];

    /// <summary>Indica se a referência é utilizável: semana de referência é domingo e o dia vai de segunda a sábado.</summary>
    public static bool IsValidReference(DateOnly referenceWeekStart, DayOfWeek referenceDay)
        => referenceWeekStart.DayOfWeek == DayOfWeek.Sunday && referenceDay != DayOfWeek.Sunday;

    /// <summary>Data da folga retroativa da semana que começa no domingo <paramref name="weekStart"/>.</summary>
    public static DateOnly RetroDate(DateOnly weekStart, DateOnly referenceWeekStart, DayOfWeek referenceDay)
    {
        if (weekStart.DayOfWeek != DayOfWeek.Sunday)
            throw new ArgumentException("O início da semana deve ser um domingo.", nameof(weekStart));
        if (!IsValidReference(referenceWeekStart, referenceDay))
            throw new ArgumentException("Referência da retroativa inválida (domingo de referência e dia de segunda a sábado).");

        var delta = (weekStart.DayNumber - referenceWeekStart.DayNumber) / 7; // pode ser negativo (divisão exata)
        var position = Array.IndexOf(Cycle, referenceDay);
        var index = (((position + delta) % 6) + 6) % 6;
        return weekStart.AddDays((int)Cycle[index]);
    }
}
