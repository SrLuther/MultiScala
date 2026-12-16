using MultiScala.Engine;
using MultiScala.Scheduling;
using MultiScala.Validation;
using Xunit;

namespace MultiScala.Engine.Tests;

/// <summary>Construtor de cenários sintéticos. Nada aqui é dado real de colaboradores.</summary>
internal sealed class Scenario
{
    public static readonly DateOnly RefWeek = new(2026, 11, 29); // domingo

    public int Year { get; set; } = 2027;
    public int Month { get; set; } = 1;
    public List<SectorInput> Sectors { get; } = [];
    public List<EmployeeInput> Employees { get; } = [];
    public List<AbsenceInput> Absences { get; } = [];
    public List<SpecialDayInput> SpecialDays { get; } = [];
    public List<PairRuleInput> Pairs { get; } = [];
    public List<CellAssignment> Fixed { get; } = [];
    public List<AuthorizedException> Exceptions { get; } = [];
    public List<SectorContinuity> SectorContinuity { get; } = [];
    public List<EmployeeContinuity> EmployeeContinuity { get; } = [];
    public PolicySettings Policies { get; set; } = new(MaxConsecutiveWorkDays: 6);
    public int TimeLimit { get; set; } = 10;

    public ScheduleRequest Request() => new(Year, Month, Sectors, Employees, Absences, SpecialDays, Policies, Pairs,
        Fixed, [], [], Exceptions, new ContinuityState(SectorContinuity, EmployeeContinuity), new SolveOptions(TimeLimit));

    /// <summary>Açougue: 6 pessoas, 3 abertura / 3 fechamento (mínimo 2 cada), 3 por domingo, 2 equipes dominicais.</summary>
    public static Scenario Acougue(int year = 2027, int month = 1)
    {
        var s = new Scenario { Year = year, Month = month };
        s.Sectors.Add(new SectorInput("ACO", "Açougue",
            [new("ABE", "Abertura", 2), new("FEC", "Fechamento", 2)],
            [new("G1", "Grupo 1", "ABE"), new("G2", "Grupo 2", "FEC")],
            [new("EA", "Equipe A", 1), new("EB", "Equipe B", 2)],
            SundayHeadcount: 3));
        DayOfWeek[] refs = [DayOfWeek.Saturday, DayOfWeek.Thursday, DayOfWeek.Tuesday, DayOfWeek.Friday, DayOfWeek.Wednesday, DayOfWeek.Monday];
        string[] teams = ["EA", "EA", "EB", "EA", "EB", "EB"];
        for (var i = 0; i < 6; i++)
            s.Employees.Add(new EmployeeInput($"A{i + 1}", $"Pessoa A{i + 1}", "ACO", i < 3 ? "G1" : "G2", teams[i], RefWeek, refs[i], i == 0 ? "Açougueiro" : null));
        return s;
    }

    /// <summary>Setor genérico com N turnos, cada um com <paramref name="perShift"/> pessoas e equipes dominicais.</summary>
    public static Scenario Generic(string id, int[] perShift, int[] minCoverage, int sunday, int teams, int year = 2027, int month = 1)
    {
        var s = new Scenario { Year = year, Month = month };
        AddGeneric(s, id, perShift, minCoverage, sunday, teams);
        return s;
    }

    public static void AddGeneric(Scenario s, string id, int[] perShift, int[] minCoverage, int sunday, int teams)
    {
        var shifts = perShift.Select((_, i) => new ShiftInput($"{id}T{i}", $"Turno {i + 1}", minCoverage[i])).ToList();
        var groups = perShift.Select((_, i) => new GroupInput($"{id}G{i}", $"Grupo {i + 1}", $"{id}T{i}")).ToList();
        var teamList = Enumerable.Range(0, teams).Select(i => new SundayTeamInput($"{id}E{i}", $"Equipe {(char)('A' + i)}", i)).ToList();
        s.Sectors.Add(new SectorInput(id, $"Setor {id}", shifts, groups, teamList, sunday));
        DayOfWeek[] cycle = [DayOfWeek.Saturday, DayOfWeek.Friday, DayOfWeek.Thursday, DayOfWeek.Wednesday, DayOfWeek.Tuesday, DayOfWeek.Monday];
        var n = 0;
        for (var g = 0; g < perShift.Length; g++)
            for (var k = 0; k < perShift[g]; k++, n++)
                s.Employees.Add(new EmployeeInput($"{id}P{n}", $"{id} Pessoa {n}", id, $"{id}G{g}", teams > 0 ? $"{id}E{n % teams}" : null, RefWeek, cycle[(n * 5) % 6]));
    }
}

internal static class Check
{
    public static readonly SchedulingEngine Motor = new();

    public static ScheduleResult GenerateValid(ScheduleRequest request)
    {
        var result = Motor.Generate(request);
        AssertValid(request, result);
        return result;
    }

    public static void AssertValid(ScheduleRequest request, ScheduleResult result)
    {
        Assert.True(result.Status == ResultStatus.Solucionado,
            $"Esperava solução; veio {result.Status}: " + string.Join(" | ", result.Diagnostics.Select(d => $"[{d.RuleCode}] {d.Message}")));
        var report = ScheduleValidator.Validate(request, result.Cells);
        Assert.True(report.IsValid, "Validador independente reprovou: " + string.Join(" | ", report.Violations.Where(v => !v.Authorized).Take(15).Select(v => $"[{v.RuleCode}] {v.Message}")));
    }

    /// <summary>Monta o pedido do mês seguinte com continuidade explícita derivada da escala gerada.</summary>
    public static ScheduleRequest NextMonth(ScheduleRequest prev, ScheduleResult result, Func<IReadOnlyList<GroupInput>, string, IReadOnlyList<GroupInput>>? rotate = null)
    {
        var next = prev.Month == 12 ? (prev.Year + 1, 1) : (prev.Year, prev.Month + 1);
        var h = ScheduleHorizon.For(next.Item1, next.Item2);
        var firstOfMonth = new DateOnly(next.Item1, next.Item2, 1);
        // A semana dividida: os dias do mês anterior já publicados entram fixos.
        var fixedPrefix = result.Cells.Where(c => c.Date >= h.Start && c.Date < firstOfMonth && c.Kind is DayKind.Trabalho or DayKind.Folga or DayKind.FolgaRetroativa)
            .Select(c => new CellAssignment(c.EmployeeId, c.Date, c.Kind)).ToList();
        var before = result.Cells.Where(c => c.Date < h.Start).ToList();
        var sectors = prev.Sectors.Select(s =>
        {
            var lastSunday = before.Where(c => c.Date.DayOfWeek == DayOfWeek.Sunday && c.Kind == DayKind.Trabalho && prev.Employees.First(e => e.Id == c.EmployeeId).SectorId == s.Id)
                .GroupBy(c => c.Date).OrderByDescending(g => g.Key).FirstOrDefault();
            var team = lastSunday?.Select(c => prev.Employees.First(e => e.Id == c.EmployeeId).SundayTeamId).GroupBy(t => t).OrderByDescending(g => g.Count()).First().Key;
            return new SectorContinuity(s.Id, team, []);
        }).ToList();
        var emps = prev.Employees.Select(e =>
        {
            var mine = before.Where(c => c.EmployeeId == e.Id).OrderByDescending(c => c.Date).ToList();
            var consec = mine.TakeWhile(c => c.Kind == DayKind.Trabalho).Count();
            var sundays = mine.Where(c => c.Date.DayOfWeek == DayOfWeek.Sunday).TakeWhile(c => c.Kind == DayKind.Trabalho).Count();
            return new EmployeeContinuity(e.Id, consec, sundays, result.Cells.Count(c => c.EmployeeId == e.Id && c.Date.DayOfWeek == DayOfWeek.Sunday && c.Kind == DayKind.Trabalho));
        }).ToList();
        var newSectors = rotate is null ? prev.Sectors : prev.Sectors.Select(s => s with { Groups = rotate(s.Groups, s.Id) }).ToList();
        return prev with
        {
            Year = next.Item1,
            Month = next.Item2,
            Sectors = newSectors,
            FixedCells = fixedPrefix,
            Baseline = [],
            Continuity = new ContinuityState(sectors, emps)
        };
    }

    public static ScheduledCell Cell(ScheduleResult r, string emp, DateOnly d) => r.Cells.Single(c => c.EmployeeId == emp && c.Date == d);
}
