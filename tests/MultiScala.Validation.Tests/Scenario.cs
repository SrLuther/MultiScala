using MultiScala.Scheduling;
using MultiScala.Validation;

namespace MultiScala.Validation.Tests;

/// <summary>Construtor de cenários: setor Açougue com seis pessoas, dois turnos (mínimo 2 cada), 3 por domingo, duas equipes dominicais.</summary>
internal static class Scenario
{
    public const string SectorId = "acougue";
    public const string Abertura = "abertura";
    public const string Fechamento = "fechamento";
    public const string TeamA = "eq-a";
    public const string TeamB = "eq-b";
    public static readonly DateOnly RefWeek = new(2026, 11, 29); // domingo

    public static readonly string[] Ids = ["e1", "e2", "e3", "e4", "e5", "e6"];
    public static readonly string[] AberturaIds = ["e1", "e2", "e3"];
    public static readonly string[] FechamentoIds = ["e4", "e5", "e6"];

    public static DateOnly D(int y, int m, int d) => new(y, m, d);

    public static SectorInput Sector(int minCoverage = 2, int sundayHeadcount = 3, int? maxVacations = null) => new(
        SectorId, "Açougue",
        [new ShiftInput(Abertura, "Abertura", minCoverage), new ShiftInput(Fechamento, "Fechamento", minCoverage)],
        [new GroupInput("g1", "Grupo 1", Abertura), new GroupInput("g2", "Grupo 2", Fechamento)],
        [new SundayTeamInput(TeamA, "Equipe A", 0), new SundayTeamInput(TeamB, "Equipe B", 1)],
        sundayHeadcount, maxVacations);

    // Posições no ciclo retroativo (sáb=0, sex=1, qui=2, qua=3, ter=4, seg=5) todas distintas: uma retroativa por dia útil.
    public static IReadOnlyList<EmployeeInput> Employees() =>
    [
        new("e1", "Ana", SectorId, "g1", TeamA, RefWeek, DayOfWeek.Saturday),
        new("e2", "Bruno", SectorId, "g1", TeamA, RefWeek, DayOfWeek.Thursday),
        new("e3", "Carla", SectorId, "g1", TeamA, RefWeek, DayOfWeek.Tuesday),
        new("e4", "Diego", SectorId, "g2", TeamB, RefWeek, DayOfWeek.Friday),
        new("e5", "Elisa", SectorId, "g2", TeamB, RefWeek, DayOfWeek.Wednesday),
        new("e6", "Fábio", SectorId, "g2", TeamB, RefWeek, DayOfWeek.Monday),
    ];

    public static PolicySettings Policies() => new(
        ClosedDayIsExtraRest: true, PartialWeekKeepsTwoRests: true, BalanceRestsAcrossShifts: true,
        EnforceSundayTeamRotation: true, MaxConsecutiveWorkDays: 10, MaxConsecutiveSundays: 1);

    public static ScheduleRequest Butcher(int year = 2026, int month = 12) => new(
        year, month, [Sector()], Employees(), [], [], Policies(), [], [], [], [], [],
        ContinuityState.Empty, new SolveOptions());

    /// <summary>Um único colaborador (Ana) num setor sem equipes, para testar o alvo semanal isoladamente.</summary>
    public static ScheduleRequest Solo(PolicySettings? policies = null, IReadOnlyList<AbsenceInput>? absences = null,
        IReadOnlyList<SpecialDayInput>? special = null, int year = 2026, int month = 12) => new(
        year, month,
        [new SectorInput("solo", "Setor", [new ShiftInput("t", "Turno", 0)], [new GroupInput("g", "Grupo", "t")], [], 0)],
        [new EmployeeInput("ana", "Ana", "solo", "g", null, RefWeek, DayOfWeek.Saturday)],
        absences ?? [], special ?? [],
        policies ?? new PolicySettings(BalanceRestsAcrossShifts: false, EnforceSundayTeamRotation: false),
        [], [], [], [], [], ContinuityState.Empty, new SolveOptions());

    public static string ShiftOf(string employeeId) => AberturaIds.Contains(employeeId) ? Abertura : Fechamento;

    public static DateOnly Retro(string employeeId, DateOnly weekStart)
    {
        var e = Employees().First(x => x.Id == employeeId);
        return RetroactiveCalendar.RetroDate(weekStart, e.RetroReferenceWeekStart, e.RetroReferenceDay);
    }

    // ---------- manipulação de células ----------

    public static List<ScheduledCell> Set(this IEnumerable<ScheduledCell> cells, string employeeId, DateOnly date, DayKind kind, string? shiftId = "auto")
    {
        var list = cells.Where(c => !(c.EmployeeId == employeeId && c.Date == date)).ToList();
        string? shift = shiftId == "auto"
            ? (kind == DayKind.Trabalho && date.DayOfWeek != DayOfWeek.Sunday ? ShiftOf(employeeId) : null)
            : shiftId;
        list.Add(new ScheduledCell(employeeId, date, kind, shift));
        return list;
    }

    public static DayKind KindAt(this IEnumerable<ScheduledCell> cells, string employeeId, DateOnly date)
        => cells.First(c => c.EmployeeId == employeeId && c.Date == date).Kind;

    // ---------- relatório ----------

    public static IEnumerable<Violation> Of(this ValidationReport r, string code) => r.Violations.Where(v => v.RuleCode == code);

    public static bool Has(this ValidationReport r, string code) => r.Violations.Any(v => v.RuleCode == code);

    public static string Describe(this ValidationReport r) => string.Join(" | ", r.Violations.Select(v => $"[{v.RuleCode}] {v.Message}"));
}

/// <summary>Gerador determinístico de escalas válidas para o cenário do Açougue (usado só nos testes).</summary>
internal static class ValidScheduleGenerator
{
    public static List<ScheduledCell> Generate(ScheduleRequest request, bool closedSundaysAdvanceRotation = false)
    {
        var horizon = request.Horizon;
        var employees = request.Employees;
        var cells = new List<ScheduledCell>();
        var k = 0;
        foreach (var week in horizon.WeekStarts())
        {
            var closed = request.SpecialDays.Any(s => s.Date == week && s.Mode == HolidayMode.SemExpediente);
            var dutyTeam = closed ? null : (k % 2 == 0 ? Scenario.TeamA : Scenario.TeamB);
            if (!closed || closedSundaysAdvanceRotation) k++;

            var retro = employees.ToDictionary(e => e.Id, e => RetroactiveCalendar.RetroDate(week, e.RetroReferenceWeekStart, e.RetroReferenceDay));
            var retroShiftByDay = retro.ToDictionary(p => p.Value, p => Scenario.ShiftOf(p.Key));
            var needsComp = employees.Where(e => closed || e.SundayTeamId == dutyTeam).ToList();
            var comp = new Dictionary<string, DateOnly>();
            foreach (var shiftGroup in needsComp.GroupBy(e => Scenario.ShiftOf(e.Id)))
            {
                var candidates = Enumerable.Range(1, 6).Select(i => week.AddDays(i))
                    .Where(d => retroShiftByDay[d] != shiftGroup.Key).OrderBy(d => d).ToList();
                var i = 0;
                foreach (var e in shiftGroup.OrderBy(e => e.Id, StringComparer.Ordinal)) comp[e.Id] = candidates[i++];
            }

            foreach (var e in employees)
                for (var i = 0; i < 7; i++)
                {
                    var d = week.AddDays(i);
                    DayKind kind; string? shift = null;
                    if (i == 0)
                    {
                        kind = closed ? DayKind.Fechado : e.SundayTeamId == dutyTeam ? DayKind.Trabalho : DayKind.Folga;
                    }
                    else if (d == retro[e.Id]) kind = DayKind.FolgaRetroativa;
                    else if (comp.TryGetValue(e.Id, out var cd) && cd == d) kind = DayKind.Folga;
                    else { kind = DayKind.Trabalho; shift = Scenario.ShiftOf(e.Id); }
                    cells.Add(new ScheduledCell(e.Id, d, kind, shift));
                }
        }
        return cells;
    }
}
