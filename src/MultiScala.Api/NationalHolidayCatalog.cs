namespace MultiScala.Api;

/// <summary>
/// Computed, local reference catalog of nationwide statutory holidays. This is a catalog only:
/// it is not persisted, does not alter company settings, and does not decide whether an employer
/// may operate on a date. State, municipal, religious and optional dates are intentionally omitted.
/// </summary>
public static class NationalHolidayCatalog
{
    // Lei 662/1949, art. 1 (wording given by Lei 10.607/2002), and Lei 14.759/2023.
    // Lei 9.093/1995 distinguishes locally declared religious holidays and optional days;
    // therefore Good Friday, Carnival and Corpus Christi are not inferred as nationwide holidays.
    public const string Law662Source = "https://www.planalto.gov.br/ccivil_03/leis/l0662.htm";
    public const string Law6802Source = "https://www.planalto.gov.br/ccivil_03/leis/l6802.htm";
    public const string Law140759Source = "https://www.planalto.gov.br/ccivil_03/_ato2023-2026/2023/lei/l14759.htm";
    public const string Law9093Source = "https://www.planalto.gov.br/ccivil_03/leis/l9093.htm";

    private static readonly (int Month, int Day, string Name)[] StatutoryDates =
    [
        (1, 1, "Confraternização Universal"),
        (4, 21, "Tiradentes"),
        (5, 1, "Dia Mundial do Trabalho"),
        (9, 7, "Independência do Brasil"),
        (10, 12, "Nossa Senhora Aparecida"),
        (11, 2, "Finados"),
        (11, 15, "Proclamação da República"),
        (11, 20, "Dia Nacional de Zumbi e da Consciência Negra"),
        (12, 25, "Natal")
    ];

    public static IReadOnlyList<NationalHolidayCatalogEntry> ForYear(int year)
    {
        if (year is < 1 or > 9998) throw new ArgumentOutOfRangeException(nameof(year), "O ano deve estar entre 1 e 9998.");

        return StatutoryDates
            .Select(item => new NationalHolidayCatalogEntry(
                new DateOnly(year, item.Month, item.Day).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                item.Name,
                "national",
                "federal-statutory",
                item.Month == 11 && item.Day == 20 ? Law140759Source
                    : item.Month == 10 && item.Day == 12 ? Law6802Source
                    : Law662Source))
            .ToArray();
    }
}

public sealed record NationalHolidayCatalogEntry(string Date, string Name, string Kind, string Basis, string SourceUrl);
