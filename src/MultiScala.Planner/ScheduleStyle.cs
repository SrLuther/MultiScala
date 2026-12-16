using System.Globalization;
using MultiScala.Data;
using MultiScala.Scheduling;

namespace MultiScala.Planner;

/// <summary>Marca visual de um dia: bolinha colorida (trabalho, folga, retroativa) ou letra (casos específicos).</summary>
internal enum DayMark { Nenhuma, Trabalho, Folga, Retroativa }

/// <summary>
/// Padrão visual único da escala, usado na tela e no PDF:
/// trabalho = bolinha verde; folga retroativa = bolinha vermelha clara; folga comum = bolinha vermelha escura;
/// letras só para os casos específicos (fechado, folga do feriado, férias, licença, afastamento, ausência especial);
/// domingos sempre em amarelo alaranjado; linhas alternadas para separar os colaboradores.
/// </summary>
internal static class ScheduleStyle
{
    public static readonly Color Trabalho = Color.FromArgb(46, 160, 67);
    public static readonly Color Retroativa = Color.FromArgb(240, 128, 128);
    public static readonly Color Folga = Color.FromArgb(150, 24, 24);

    public static readonly Color Domingo = Color.FromArgb(255, 204, 112);
    public static readonly Color DomingoCabecalho = Color.FromArgb(255, 176, 64);
    public static readonly Color LinhaPar = Color.White;
    public static readonly Color LinhaImpar = Color.FromArgb(232, 240, 252);
    public static readonly Color Cabecalho = Color.FromArgb(235, 238, 242);

    public static readonly Color Fechado = Color.FromArgb(166, 166, 166);
    public static readonly Color Ausencia = Color.FromArgb(248, 203, 173);
    public static readonly Color FolgaFeriado = Color.FromArgb(214, 200, 240);
    public static readonly Color ForaDoMes = Color.FromArgb(226, 226, 226);

    public static DayMark MarkOf(DayKind kind) => kind switch
    {
        DayKind.Trabalho => DayMark.Trabalho,
        DayKind.Folga => DayMark.Folga,
        DayKind.FolgaRetroativa => DayMark.Retroativa,
        _ => DayMark.Nenhuma
    };

    public static Color? DotColor(DayMark mark) => mark switch
    {
        DayMark.Trabalho => Trabalho,
        DayMark.Folga => Folga,
        DayMark.Retroativa => Retroativa,
        _ => null
    };

    /// <summary>Letra só para os casos específicos; nulo quando o dia é mostrado por bolinha.</summary>
    public static string? Letter(ScheduledCell c, IReadOnlyList<AbsenceRow> employeeAbsences)
    {
        switch (c.Kind)
        {
            case DayKind.Fechado: return "X";
            case DayKind.FolgaFeriado: return "FF";
            case DayKind.Ausencia:
                var a = employeeAbsences.FirstOrDefault(x => c.Date >= x.Start && c.Date <= x.End);
                return a?.Kind switch { AbsenceKind.Ferias => "FER", AbsenceKind.Licenca => "LIC", AbsenceKind.Afastamento => "AFA", _ => "AUS" };
            default: return null;
        }
    }

    /// <summary>Fundo de um caso específico (fechado, ausência, folga do feriado); nulo para os dias de bolinha.</summary>
    public static Color? SpecialBack(DayKind kind) => kind switch
    {
        DayKind.Fechado => Fechado,
        DayKind.Ausencia => Ausencia,
        DayKind.FolgaFeriado => FolgaFeriado,
        _ => null
    };

    public static Color RowBack(int index) => index % 2 == 0 ? LinhaPar : LinhaImpar;

    /// <summary>Turno do colaborador no mês (o do grupo, de segunda a sábado), pelo que está na escala.</summary>
    public static ShiftRow? ShiftOf(string employeeId, IEnumerable<ScheduledCell> cells, IReadOnlyList<ShiftRow> sectorShifts)
    {
        var id = cells.Where(c => c.EmployeeId == employeeId && c.Kind == DayKind.Trabalho && c.ShiftId is not null && c.Date.DayOfWeek != DayOfWeek.Sunday)
            .GroupBy(c => c.ShiftId).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
        return id is not null && long.TryParse(id, CultureInfo.InvariantCulture, out var n) ? sectorShifts.FirstOrDefault(s => s.Id == n) : null;
    }

    public static string Describe(ScheduledCell c, IReadOnlyList<ShiftRow> sectorShifts, IReadOnlyList<AbsenceRow> employeeAbsences)
    {
        switch (c.Kind)
        {
            case DayKind.Trabalho:
                var shift = c.ShiftId is not null && long.TryParse(c.ShiftId, CultureInfo.InvariantCulture, out var id) ? sectorShifts.FirstOrDefault(s => s.Id == id) : null;
                return shift is null ? "Trabalho" : "Trabalho — turno " + shift.Name;
            case DayKind.Folga: return "Folga";
            case DayKind.FolgaRetroativa: return "Folga retroativa";
            case DayKind.Fechado: return "Sem expediente (fechado)";
            case DayKind.FolgaFeriado: return "Folga do feriado (descanso a mais)";
            default:
                return Letter(c, employeeAbsences) switch { "FER" => "Férias", "LIC" => "Licença", "AFA" => "Afastamento", _ => "Ausência especial" };
        }
    }
}
