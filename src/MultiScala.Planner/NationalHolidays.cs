namespace MultiScala.Planner;

/// <summary>
/// Catálogo de referência dos feriados nacionais fixos (Lei 662/1949, Lei 6.802/1980 e Lei 14.759/2023), calculado localmente.
/// Feriados estaduais, municipais, Carnaval, Sexta-feira Santa e Corpus Christi NÃO estão aqui: devem ser cadastrados manualmente
/// conforme as normas aplicáveis à empresa. Baseado em src/MultiScala.Api/NationalHolidayCatalog.cs (sem alterá-lo).
/// </summary>
internal static class NationalHolidays
{
    private static readonly (int Month, int Day, string Name)[] Dates =
    [
        (1, 1, "Confraternização Universal"),
        (4, 21, "Tiradentes"),
        (5, 1, "Dia do Trabalho"),
        (9, 7, "Independência do Brasil"),
        (10, 12, "Nossa Senhora Aparecida"),
        (11, 2, "Finados"),
        (11, 15, "Proclamação da República"),
        (11, 20, "Consciência Negra"),
        (12, 25, "Natal")
    ];

    public static IReadOnlyList<(DateOnly Date, string Name)> ForYear(int year) =>
        Dates.Select(d => (new DateOnly(year, d.Month, d.Day), d.Name)).ToList();
}
