using System.Globalization;
using MultiScala.Scheduling;

namespace MultiScala.Engine;

internal enum DayClass { Open, Closed, Absent }

/// <summary>Ciclo de seis semanas da folga retroativa (sábado → segunda). Lógica preservada de RetroactiveRestCycle.</summary>
internal static class RetroCycle
{
    private static readonly DayOfWeek[] Cycle =
        [DayOfWeek.Saturday, DayOfWeek.Friday, DayOfWeek.Thursday, DayOfWeek.Wednesday, DayOfWeek.Tuesday, DayOfWeek.Monday];

    public static DateOnly WeekStart(DateOnly date) => date.AddDays(-(int)date.DayOfWeek);

    public static DateOnly RetroDate(DateOnly weekStart, DateOnly referenceWeekStart, DayOfWeek referenceDay)
    {
        var delta = (weekStart.DayNumber - referenceWeekStart.DayNumber) / 7;
        var anchor = Array.IndexOf(Cycle, referenceDay);
        var idx = ((anchor + delta) % Cycle.Length + Cycle.Length) % Cycle.Length;
        return weekStart.AddDays((int)Cycle[idx]);
    }
}

internal static class Text
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");
    public static string D(DateOnly d) => d.ToString("dd/MM/yyyy", Pt);
    public static string Dow(DateOnly d) => Pt.DateTimeFormat.GetDayName(d.DayOfWeek);
    public static string DD(DateOnly d) => $"{Dow(d)}, {D(d)}";
}

/// <summary>Entrada pré-processada e indexada. Nunca altera o pedido original.</summary>
internal sealed class Prepared
{
    public ScheduleRequest Request { get; }
    public ScheduleHorizon Horizon { get; }
    public DateOnly[] Days { get; }
    public Dictionary<string, SectorInput> Sectors { get; }
    public Dictionary<string, EmployeeInput> Employees { get; }
    public Dictionary<string, List<EmployeeInput>> EmployeesBySector { get; }
    public Dictionary<string, string> ShiftOfGroup { get; } = [];
    public Dictionary<string, EmployeeContinuity> EmployeeContinuity { get; }
    public Dictionary<string, SectorContinuity> SectorContinuity { get; }
    public Dictionary<(string Emp, DateOnly Date), CellAssignment> Pins { get; } = [];
    public Dictionary<(string Emp, DateOnly Date), CellAssignment> Baseline { get; } = [];
    public List<Diagnostic> InputErrors { get; } = [];
    public List<Diagnostic> Notes { get; } = [];

    private readonly Dictionary<(string Emp, DateOnly Date), AbsenceInput> _absence = [];
    private readonly Dictionary<(string Emp, DateOnly Week), WeeklyTarget> _targets = [];

    public Prepared(ScheduleRequest request)
    {
        Request = request;
        Horizon = request.Horizon;
        Days = Horizon.Days().ToArray();
        Sectors = new();
        foreach (var s in request.Sectors)
            if (!Sectors.TryAdd(s.Id, s)) Err(RuleCodes.Configuracao, $"Setor repetido: {s.Name}.", sector: s.Id, target: "setores");
        Employees = new();
        foreach (var e in request.Employees)
            if (!Employees.TryAdd(e.Id, e)) Err(RuleCodes.Configuracao, $"Colaborador repetido: {e.Name}.", e.Id, target: "colaboradores");
        EmployeesBySector = Sectors.Keys.ToDictionary(k => k, _ => new List<EmployeeInput>());
        EmployeeContinuity = request.Continuity.Employees.GroupBy(c => c.EmployeeId).ToDictionary(g => g.Key, g => g.First());
        SectorContinuity = request.Continuity.Sectors.GroupBy(c => c.SectorId).ToDictionary(g => g.Key, g => g.First());

        foreach (var s in request.Sectors)
        {
            var shiftIds = s.Shifts.Select(x => x.Id).ToHashSet();
            if (s.Shifts.Count == 0) Err(RuleCodes.Configuracao, $"O setor {s.Name} não tem turnos cadastrados.", sector: s.Id, target: "turnos-grupos");
            if (s.SundayHeadcount < 0) Err(RuleCodes.Configuracao, $"A quantidade por domingo do setor {s.Name} não pode ser negativa.", sector: s.Id, target: "setores");
            foreach (var g in s.Groups)
            {
                if (!shiftIds.Contains(g.ShiftId))
                    Err(RuleCodes.Configuracao, $"O grupo {g.Name} do setor {s.Name} não está ligado a um turno do setor neste mês.", sector: s.Id, target: "turnos-grupos",
                        suggestion: "Na aba Turnos e grupos, confirme a disposição dos grupos do mês.");
                ShiftOfGroup[g.Id] = g.ShiftId;
            }
        }

        foreach (var e in Employees.Values)
        {
            if (!Sectors.TryGetValue(e.SectorId, out var s))
            {
                Err(RuleCodes.Configuracao, $"{e.Name} está ligado a um setor inexistente.", e.Id, target: "colaboradores");
                continue;
            }
            EmployeesBySector[s.Id].Add(e);
            if (s.Groups.All(g => g.Id != e.GroupId))
                Err(RuleCodes.Configuracao, $"{e.Name} não pertence a um grupo operacional do setor {s.Name}.", e.Id, sector: s.Id, target: "colaboradores",
                    suggestion: "Escolha o grupo do colaborador no cadastro.");
            if (e.SundayTeamId is not null && s.SundayTeams.All(t => t.Id != e.SundayTeamId))
                Err(RuleCodes.Configuracao, $"{e.Name} está numa equipe dominical que não existe no setor {s.Name}.", e.Id, sector: s.Id, target: "turnos-grupos");
            if (e.RetroReferenceWeekStart.DayOfWeek != DayOfWeek.Sunday || e.RetroReferenceDay is DayOfWeek.Sunday)
                Err(RuleCodes.Configuracao, $"A referência da folga retroativa de {e.Name} é inválida (a semana começa no domingo e o dia vai de segunda a sábado).", e.Id, target: "colaboradores");
        }

        foreach (var a in request.Absences)
        {
            if (!Employees.ContainsKey(a.EmployeeId)) { Err(RuleCodes.Configuracao, "Há uma ausência de um colaborador que não existe.", target: "colaboradores"); continue; }
            if (a.End < a.Start) { Err(RuleCodes.Configuracao, $"A ausência de {Employees[a.EmployeeId].Name} termina antes de começar.", a.EmployeeId, a.Start, target: "colaboradores"); continue; }
            for (var d = Max(a.Start, Horizon.Start); d <= Min(a.End, Horizon.End); d = d.AddDays(1))
                _absence[(a.EmployeeId, d)] = a;
        }

        foreach (var p in request.PairRules)
        {
            if (!Employees.TryGetValue(p.EmployeeA, out var a) || !Employees.TryGetValue(p.EmployeeB, out var b))
                Err(RuleCodes.Configuracao, "Uma regra entre pessoas cita um colaborador que não existe.", target: "colaboradores");
            else if (a.SectorId != b.SectorId)
                Err(RuleCodes.Configuracao, $"A regra entre {a.Name} e {b.Name} liga pessoas de setores diferentes; só é permitida no mesmo setor.", a.Id, target: "colaboradores");
            else if (a.Id == b.Id)
                Err(RuleCodes.Configuracao, $"A regra entre pessoas de {a.Name} cita a mesma pessoa duas vezes.", a.Id, target: "colaboradores");
        }

        foreach (var x in request.AuthorizedExceptions)
            if (!RuleCatalog.IsAuthorizable(x.RuleCode))
                Notes.Add(new(DiagnosticSeverity.Erro, x.RuleCode, RuleLevel.Sistema,
                    $"Foi pedida uma exceção para a regra do sistema \"{RuleCatalog.Find(x.RuleCode)?.Title ?? x.RuleCode}\". Regras do sistema não admitem exceção; o pedido foi ignorado.",
                    x.EmployeeId, x.Date, x.SectorId, ConfigTarget: "regras-sistema"));

        foreach (var c in request.FixedCells)
        {
            if (!Employees.ContainsKey(c.EmployeeId) || c.Date < Horizon.Start || c.Date > Horizon.End) continue;
            Pins[(c.EmployeeId, c.Date)] = c; // a última ordem vale
        }
        foreach (var c in request.Baseline)
            if (Employees.ContainsKey(c.EmployeeId) && c.Date >= Horizon.Start && c.Date <= Horizon.End)
                Baseline[(c.EmployeeId, c.Date)] = c;

        foreach (var s in Sectors.Values)
            if (EmployeesBySector[s.Id].Count == 0)
                Notes.Add(new(DiagnosticSeverity.Aviso, RuleCodes.Configuracao, RuleLevel.Politica, $"O setor {s.Name} não tem colaboradores ativos; ele não entra na escala.", SectorId: s.Id, ConfigTarget: "setores"));

        if (InputErrors.Count == 0)
            foreach (var e in Employees.Values)
                foreach (var w in Horizon.WeekStarts())
                    _targets[(e.Id, w)] = ComputeTarget(e, w);
    }

    private void Err(string code, string msg, string? emp = null, DateOnly? date = null, string? sector = null, string? target = null, string? suggestion = null)
        => InputErrors.Add(new(DiagnosticSeverity.Erro, code, RuleLevel.Sistema, msg, emp, date, sector, suggestion, target));

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;
    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;

    public AbsenceInput? AbsenceOn(string emp, DateOnly d) => _absence.GetValueOrDefault((emp, d));

    public SpecialDayInput? Special(string sectorId, DateOnly d, HolidayMode mode)
        => Request.SpecialDays.FirstOrDefault(x => x.Date == d && x.Mode == mode && x.SectorId == sectorId)
           ?? Request.SpecialDays.FirstOrDefault(x => x.Date == d && x.Mode == mode && x.SectorId is null);

    public bool IsClosedForSector(string sectorId, DateOnly d) => Special(sectorId, d, HolidayMode.SemExpediente) is not null;

    public DayClass Classify(EmployeeInput e, DateOnly d)
        => AbsenceOn(e.Id, d) is not null ? DayClass.Absent : IsClosedForSector(e.SectorId, d) ? DayClass.Closed : DayClass.Open;

    public bool IsOpen(EmployeeInput e, DateOnly d) => Classify(e, d) == DayClass.Open;

    /// <summary>Dia aberto para o setor: ao menos um colaborador do setor com o dia aberto.</summary>
    public bool SectorOpen(string sectorId, DateOnly d) => EmployeesBySector[sectorId].Any(e => IsOpen(e, d));

    public int? ReducedHeadcount(string sectorId, DateOnly d)
    {
        var sp = Special(sectorId, d, HolidayMode.EquipeReduzida);
        return sp is null ? null : Math.Max(0, sp.ReducedHeadcount ?? 0);
    }

    public StaffingOverride? Override(string sectorId, DateOnly d)
        => Request.StaffingOverrides.LastOrDefault(o => o.SectorId == sectorId && o.Date == d);

    public int SundayRequired(SectorInput s, DateOnly d)
        => Override(s.Id, d)?.ExactHeadcount ?? ReducedHeadcount(s.Id, d) ?? s.SundayHeadcount;

    public WeeklyTarget Target(string emp, DateOnly weekStart) => _targets[(emp, weekStart)];

    public IEnumerable<WeeklyTarget> AllTargets => _targets.Values;

    private WeeklyTarget ComputeTarget(EmployeeInput e, DateOnly w)
    {
        int a = 0, c = 0, o = 0;
        var retro = RetroCycle.RetroDate(w, e.RetroReferenceWeekStart, e.RetroReferenceDay);
        var retroClosed = false;
        for (var i = 0; i < 7; i++)
        {
            var d = w.AddDays(i);
            switch (Classify(e, d))
            {
                case DayClass.Absent: a++; break;
                case DayClass.Closed: c++; if (d == retro) retroClosed = true; break;
                default: o++; break;
            }
        }
        var pol = Request.Policies;
        var red = pol.ClosedDayIsExtraRest ? (retroClosed ? 1 : 0) : c;
        var t = Math.Max(0, 2 - red);
        var why = new List<string>();
        if (c > 0)
            why.Add(pol.ClosedDayIsExtraRest
                ? retroClosed ? "o dia sem expediente coincide com a retroativa e conta como ela" : "dia sem expediente é descanso a mais"
                : "dia sem expediente conta como folga");
        if (a > 0)
        {
            if (!pol.PartialWeekKeepsTwoRests)
            {
                t = (2 * t * (7 - a) + 7) / 14;
                why.Add($"semana parcial de ausência ({a} dia(s)): folgas proporcionais");
            }
            else why.Add($"semana parcial de ausência ({a} dia(s)): mantém as folgas nos dias que sobram");
        }
        var req = Math.Min(t, o);
        if (req < t)
        {
            why.Add($"só cabem {req} folga(s) nos dias disponíveis");
            Notes.Add(new(DiagnosticSeverity.Aviso, RuleCodes.Semana5x2, RuleLevel.Sistema,
                $"{e.Name}: na semana de {Text.D(w)} só há {o} dia(s) disponível(is); concedida(s) {req} de {t} folga(s).", e.Id, w, e.SectorId, ConfigTarget: "colaboradores"));
        }
        var expl = $"{o} dia(s) aberto(s), {req} folga(s)" + (why.Count > 0 ? " — " + string.Join("; ", why) : "");
        return new WeeklyTarget(e.Id, w, o, c, a, req, retro, expl);
    }

    public bool IsAuthorized(string code, string? emp, DateOnly? date, string? sector)
        => RuleCatalog.IsAuthorizable(code) && Request.AuthorizedExceptions.Any(x =>
            x.RuleCode == code
            && (x.EmployeeId is null || x.EmployeeId == emp)
            && (x.Date is null || x.Date == date)
            && (x.SectorId is null || x.SectorId == sector));

    public string Name(string emp) => Employees.TryGetValue(emp, out var e) ? e.Name : emp;

    public string ShiftName(SectorInput s, string shiftId) => s.Shifts.FirstOrDefault(x => x.Id == shiftId)?.Name ?? shiftId;

    public string? ShiftOf(EmployeeInput e) => ShiftOfGroup.GetValueOrDefault(e.GroupId);

    /// <summary>Equipe de plantão por domingo aberto (seção 5.1). Nulo quando o setor não usa equipes.</summary>
    public Dictionary<DateOnly, SundayTeamInput> DutyTeams(SectorInput s)
    {
        var map = new Dictionary<DateOnly, SundayTeamInput>();
        if (!Request.Policies.EnforceSundayTeamRotation || s.SundayTeams.Count == 0) return map;
        var teams = s.SundayTeams.OrderBy(t => t.Order).ThenBy(t => t.Id, StringComparer.Ordinal).ToList();
        var last = SectorContinuity.GetValueOrDefault(s.Id)?.LastSundayTeamId;
        var p = last is null ? -1 : teams.FindIndex(t => t.Id == last);
        var k = 0;
        foreach (var d in Days.Where(d => d.DayOfWeek == DayOfWeek.Sunday))
        {
            if (!SectorOpen(s.Id, d)) continue;
            map[d] = teams[((p + 1 + k) % teams.Count + teams.Count) % teams.Count];
            k++;
        }
        return map;
    }

    /// <summary>
    /// Feriado com equipe reduzida (seg–sáb) em que, com a política ligada, não trabalhar é descanso a mais
    /// (FolgaFeriado), fora da contagem de folgas da semana. Não vale no dia da retroativa (seção 4.1).
    /// </summary>
    public bool IsExtraRestHoliday(EmployeeInput e, DateOnly d)
    {
        if (!Request.Policies.ClosedDayIsExtraRest || d.DayOfWeek == DayOfWeek.Sunday || !IsOpen(e, d) || ReducedHeadcount(e.SectorId, d) is null) return false;
        var t = Target(e.Id, RetroCycle.WeekStart(d));
        return !(t.RetroDate == d && t.RestsRequired > 0);
    }

    public bool PinnedRest(string emp, DateOnly d) => Pins.TryGetValue((emp, d), out var p) && p.Kind is DayKind.Folga or DayKind.FolgaRetroativa or DayKind.FolgaFeriado;
    public bool PinnedWork(string emp, DateOnly d) => Pins.TryGetValue((emp, d), out var p) && p.Kind == DayKind.Trabalho;
}
