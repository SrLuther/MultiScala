using System.Globalization;
using MultiScala.Scheduling;

namespace MultiScala.Data;

/// <summary>Monta os pedidos do motor a partir do banco. Não altera nada no banco.</summary>
public sealed class ScheduleRequestBuilder(MultiScalaStore store)
{
    private static string Id(long id) => id.ToString(CultureInfo.InvariantCulture);
    private static bool IsPlanned(DayKind k) => k is DayKind.Trabalho or DayKind.Folga or DayKind.FolgaRetroativa;

    public ScheduleRequest Build(int year, int month, SolveOptions? options = null)
    {
        var horizon = ScheduleHorizon.For(year, month);
        var day1 = new DateOnly(year, month, 1);
        var arrangement = store.GetArrangement(year, month);
        var shifts = store.ListShifts().GroupBy(s => s.SectorId).ToDictionary(g => g.Key, g => g.ToList());
        var groups = store.ListGroups().GroupBy(g => g.SectorId).ToDictionary(g => g.Key, g => g.ToList());
        var teams = store.ListTeams().GroupBy(t => t.SectorId).ToDictionary(g => g.Key, g => g.ToList());
        var sectorRows = store.ListSectors();
        var sectors = sectorRows.Select(s => BuildSector(s, shifts, groups, teams, arrangement)).ToList();

        var employeeRows = store.ListEmployees(activeOnly: true);
        var activeIds = employeeRows.Select(e => e.Id).ToHashSet();
        var employees = employeeRows.Select(e => new EmployeeInput(Id(e.Id), e.Name, Id(e.SectorId), e.GroupId is { } g ? Id(g) : "", e.SundayTeamId is { } t ? Id(t) : null,
            e.RetroWeekStart, e.RetroDay, e.Role)).ToList();

        var previous = PreviousPublished(year, month);
        // Ajuste inicial: só vale enquanto o mês anterior não tem escala publicada.
        var seed = previous is null ? InitialDays(year, month).Where(d => activeIds.Contains(d.EmployeeId)).ToList() : [];

        var registered = store.ListAbsences().Where(a => activeIds.Contains(a.EmployeeId) && a.End >= horizon.Start && a.Start <= horizon.End).ToList();
        var absences = registered.Concat(SeedAbsences(seed, horizon.Start, day1, registered))
            .Select(a => new AbsenceInput(a.Id == 0 ? $"inicial-{a.EmployeeId}-{a.Start:yyyyMMdd}" : Id(a.Id), Id(a.EmployeeId), a.Start, a.End, a.Kind, a.Label)).ToList();

        var specialDays = store.ListSpecialDays().Where(d => d.Date >= horizon.Start && d.Date <= horizon.End)
            .Select(d => new SpecialDayInput(d.Date, d.Name, d.Mode, d.SectorId is { } s ? Id(s) : null, d.ReducedHeadcount)).Distinct().ToList();

        var pairs = store.ListPairRules().Where(p => activeIds.Contains(p.EmployeeA) && activeIds.Contains(p.EmployeeB))
            .Select(p => new PairRuleInput(Id(p.Id), p.Kind, Id(p.EmployeeA), Id(p.EmployeeB))).ToList();

        var exceptions = store.ListExceptions(year, month)
            .Select(x => new AuthorizedException(x.RuleCode, x.EmployeeId is { } e ? Id(e) : null, x.Date, x.SectorId is { } s ? Id(s) : null, x.Justification)).ToList();

        var draft = store.GetSchedule(year, month);

        // Fixas: última semana já publicada do mês anterior + células fixadas pelo administrador no rascunho.
        var fixedCells = new Dictionary<(string, DateOnly), CellAssignment>();
        if (previous is not null)
            foreach (var c in previous.Cells.Where(c => c.Date >= horizon.Start && c.Date < day1))
            {
                var kind = previous.EffectiveKind(c);
                if (IsPlanned(kind) && activeIds.Contains(long.Parse(c.EmployeeId, CultureInfo.InvariantCulture))) fixedCells[(c.EmployeeId, c.Date)] = new CellAssignment(c.EmployeeId, c.Date, kind);
            }
        foreach (var d in seed.Where(d => d.Date >= horizon.Start && d.Date < day1 && ToDayKind(d.Kind) is DayKind k && IsPlanned(k)))
            fixedCells[(Id(d.EmployeeId), d.Date)] = new CellAssignment(Id(d.EmployeeId), d.Date, ToDayKind(d.Kind));
        if (draft is not null && draft.Header.Status == ScheduleStatus.Rascunho)
            foreach (var c in draft.Cells.Where(c => c.Flags.HasFlag(CellFlags.Fixada) && IsPlanned(c.Kind) && c.Date >= horizon.Start && c.Date <= horizon.End))
                fixedCells[(c.EmployeeId, c.Date)] = new CellAssignment(c.EmployeeId, c.Date, c.Kind);

        // Base: rascunho atual + dias do mês seguinte já pré-planejados (sem sobrepor o rascunho).
        var baseline = new Dictionary<(string, DateOnly), CellAssignment>();
        var nextMonth = new DateOnly(year, month, 1).AddMonths(1);
        var next = store.GetSchedule(nextMonth.Year, nextMonth.Month);
        if (next is not null)
            foreach (var c in next.Cells.Where(c => c.Date >= horizon.Start && c.Date <= horizon.End && IsPlanned(c.Kind)))
                baseline[(c.EmployeeId, c.Date)] = new CellAssignment(c.EmployeeId, c.Date, c.Kind);
        if (draft is not null)
            foreach (var c in draft.Cells.Where(c => c.Date >= horizon.Start && c.Date <= horizon.End && IsPlanned(c.Kind)))
                baseline[(c.EmployeeId, c.Date)] = new CellAssignment(c.EmployeeId, c.Date, c.Kind);

        return new ScheduleRequest(year, month, sectors, employees, absences, specialDays, store.GetPolicies(), pairs,
            fixedCells.Values.OrderBy(c => c.Date).ThenBy(c => c.EmployeeId).ToList(), baseline.Values.OrderBy(c => c.Date).ThenBy(c => c.EmployeeId).ToList(),
            [], exceptions, BuildContinuity(horizon, sectorRows, employeeRows, previous, seed), options ?? new SolveOptions());
    }

    /// <summary>Intervalo do ajuste inicial: a semana inteira antes do horizonte (continuidade) até o último dia do mês anterior.</summary>
    public static (DateOnly From, DateOnly To) InitialRange(int year, int month)
    {
        var day1 = new DateOnly(year, month, 1);
        return (ScheduleHorizon.For(year, month).Start.AddDays(-7), day1.AddDays(-1));
    }

    /// <summary>Dias informados no ajuste inicial para gerar o mês (todos os colaboradores).</summary>
    public IReadOnlyList<InitialDayRow> InitialDays(int year, int month)
    {
        var (from, to) = InitialRange(year, month);
        return store.ListInitialDays(from, to);
    }

    /// <summary>Ausências vindas do ajuste inicial (Id 0) nos dias do horizonte antes do dia 1, quando o mês anterior não está publicado.</summary>
    public IReadOnlyList<AbsenceRow> InitialAbsences(int year, int month)
    {
        if (PreviousPublished(year, month) is not null) return [];
        var day1 = new DateOnly(year, month, 1);
        var registered = store.ListAbsences();
        return SeedAbsences(InitialDays(year, month), ScheduleHorizon.For(year, month).Start, day1, registered).ToList();
    }

    internal static DayKind ToDayKind(InitialDayKind k) => k switch
    {
        InitialDayKind.Trabalho => DayKind.Trabalho,
        InitialDayKind.Folga => DayKind.Folga,
        InitialDayKind.FolgaRetroativa => DayKind.FolgaRetroativa,
        _ => DayKind.Ausencia,
    };

    private static AbsenceKind? ToAbsenceKind(InitialDayKind k) => k switch
    {
        InitialDayKind.Ferias => AbsenceKind.Ferias,
        InitialDayKind.Licenca => AbsenceKind.Licenca,
        InitialDayKind.Afastamento => AbsenceKind.Afastamento,
        InitialDayKind.AusenciaEspecial => AbsenceKind.AusenciaEspecial,
        _ => null,
    };

    /// <summary>Agrupa dias seguidos de ausência do ajuste inicial (no horizonte, antes do dia 1) em períodos; ignora dias já cobertos por ausência cadastrada.</summary>
    private static IEnumerable<AbsenceRow> SeedAbsences(IReadOnlyList<InitialDayRow> seed, DateOnly horizonStart, DateOnly day1, IReadOnlyList<AbsenceRow> registered)
    {
        var days = seed.Where(d => d.Date >= horizonStart && d.Date < day1 && ToAbsenceKind(d.Kind) is not null
                && !registered.Any(a => a.EmployeeId == d.EmployeeId && d.Date >= a.Start && d.Date <= a.End))
            .OrderBy(d => d.EmployeeId).ThenBy(d => d.Date).ToList();
        AbsenceRow? run = null;
        foreach (var d in days)
        {
            var kind = ToAbsenceKind(d.Kind)!.Value;
            if (run is not null && run.EmployeeId == d.EmployeeId && run.Kind == kind && run.End.AddDays(1) == d.Date) { run = run with { End = d.Date }; continue; }
            if (run is not null) yield return run;
            run = new AbsenceRow(0, d.EmployeeId, d.Date, d.Date, kind, "Ajuste inicial");
        }
        if (run is not null) yield return run;
    }

    /// <summary>Escala publicada do mês anterior, quando existe.</summary>
    public ScheduleData? PreviousPublished(int year, int month)
    {
        var prev = new DateOnly(year, month, 1).AddMonths(-1);
        var data = store.GetSchedule(prev.Year, prev.Month);
        return data is { Header.Status: ScheduleStatus.Publicada } ? data : null;
    }

    private static SectorInput BuildSector(SectorRow s, Dictionary<long, List<ShiftRow>> shifts, Dictionary<long, List<GroupRow>> groups,
        Dictionary<long, List<TeamRow>> teams, IReadOnlyDictionary<long, long> arrangement)
    {
        var sh = (shifts.GetValueOrDefault(s.Id) ?? []).Select(x => new ShiftInput(Id(x.Id), x.Name, x.MinCoverage)).ToList();
        var gr = (groups.GetValueOrDefault(s.Id) ?? []).Select(g => new GroupInput(Id(g.Id), g.Name, arrangement.TryGetValue(g.Id, out var sid) ? Id(sid) : "")).ToList();
        var tm = (teams.GetValueOrDefault(s.Id) ?? []).Select(t => new SundayTeamInput(Id(t.Id), t.Name, t.SortOrder)).ToList();
        return new SectorInput(Id(s.Id), s.Name, sh, gr, tm, s.SundayHeadcount, s.MaxSimultaneousVacations);
    }

    private ContinuityState BuildContinuity(ScheduleHorizon horizon, IReadOnlyList<SectorRow> sectors, IReadOnlyList<EmployeeRow> employees,
        ScheduleData? previous, IReadOnlyList<InitialDayRow> seed)
    {
        var initialEmployees = store.ListEmployeeStates().ToDictionary(s => s.EmployeeId);
        var initialSectors = store.ListSectorStates().ToDictionary(s => s.SectorId);
        // Histórico antes do horizonte: escala publicada do mês anterior ou, na falta dela, o ajuste inicial.
        var fromSeed = previous is null;
        var history = previous is not null
            ? previous.Cells.Where(c => c.Date < horizon.Start).Select(c => (c.EmployeeId, c.Date, Kind: previous.EffectiveKind(c))).ToList()
            : seed.Where(d => d.Date < horizon.Start).Select(d => (EmployeeId: Id(d.EmployeeId), d.Date, Kind: ToDayKind(d.Kind))).ToList();
        var kinds = new Dictionary<string, Dictionary<DateOnly, DayKind>>();
        foreach (var (emp, date, kind) in history)
        {
            if (!kinds.TryGetValue(emp, out var m)) kinds[emp] = m = [];
            m[date] = kind;
        }

        var empResult = new List<EmployeeContinuity>();
        foreach (var e in employees)
        {
            var key = Id(e.Id);
            if (kinds.TryGetValue(key, out var m) && m.Count > 0)
            {
                int work = 0;
                var w = horizon.Start.AddDays(-1);
                for (; m.TryGetValue(w, out var k) && k == DayKind.Trabalho; w = w.AddDays(-1)) work++;
                int seq = 0;
                var sundays = new List<DayKind>();
                for (var d = horizon.Start.AddDays(-7); m.ContainsKey(d) && sundays.Count < 4; d = d.AddDays(-7)) sundays.Add(m[d]);
                foreach (var k in sundays) { if (k == DayKind.Trabalho) seq++; else break; }
                var saturdays = new List<DayKind>();
                for (var d = horizon.Start.AddDays(-1); m.ContainsKey(d) && saturdays.Count < 4; d = d.AddDays(-7)) saturdays.Add(m[d]);
                var recentSundays = sundays.Count(k => k == DayKind.Trabalho);
                var recentSaturdaysOff = saturdays.Count(k => k is DayKind.Folga or DayKind.FolgaRetroativa);
                var owed = 0;
                // O ajuste inicial cobre só uma semana antes do horizonte: quando a sequência chega ao começo dele,
                // a situação inicial cadastrada (mais longa) pode completar a informação, sem somar em dobro.
                if (fromSeed && initialEmployees.TryGetValue(e.Id, out var st))
                {
                    if (!m.ContainsKey(w)) work = Math.Max(work, st.ConsecutiveWorkDays);
                    if (seq == sundays.Count && seq > 0) seq = Math.Max(seq, st.ConsecutiveSundays);
                    recentSundays = Math.Max(recentSundays, st.RecentSundays);
                    recentSaturdaysOff = Math.Max(recentSaturdaysOff, st.RecentSaturdaysOff);
                    owed = st.ExtraSundaysOwed;
                }
                empResult.Add(new EmployeeContinuity(key, work, seq, recentSundays, recentSaturdaysOff, owed));
            }
            else if (initialEmployees.TryGetValue(e.Id, out var s))
                empResult.Add(new EmployeeContinuity(key, s.ConsecutiveWorkDays, s.ConsecutiveSundays, s.RecentSundays, s.RecentSaturdaysOff, s.ExtraSundaysOwed));
        }

        var specialDays = store.ListSpecialDays().Where(d => d.Mode == HolidayMode.EquipeReduzida && d.Date < horizon.Start).OrderByDescending(d => d.Date).ToList();
        var sectorResult = new List<SectorContinuity>();
        foreach (var sector in sectors)
        {
            initialSectors.TryGetValue(sector.Id, out var init);
            var sectorEmployees = employees.Where(e => e.SectorId == sector.Id).ToList();
            string? lastTeam = null;
            IReadOnlyList<string>? reduced = null;
            var sectorKeys = sectorEmployees.Select(e => Id(e.Id)).ToHashSet();
            var sectorHistory = history.Where(h => sectorKeys.Contains(h.EmployeeId)).ToList();
            if (sectorHistory.Count > 0)
            {
                var worked = sectorHistory.Where(h => h.Kind == DayKind.Trabalho).ToList();
                var lastSunday = worked.Where(h => h.Date.DayOfWeek == DayOfWeek.Sunday).Select(h => h.Date).DefaultIfEmpty().Max();
                if (lastSunday != default)
                {
                    var teamOf = sectorEmployees.ToDictionary(e => Id(e.Id), e => e.SundayTeamId);
                    var top = worked.Where(h => h.Date == lastSunday && teamOf[h.EmployeeId] is not null)
                        .GroupBy(h => teamOf[h.EmployeeId]!.Value).OrderByDescending(g => g.Count()).FirstOrDefault();
                    if (top is not null) lastTeam = Id(top.Key);
                }
                var holiday = specialDays.FirstOrDefault(d => (d.SectorId is null || d.SectorId == sector.Id) && sectorHistory.Any(h => h.Date == d.Date));
                if (holiday is not null)
                    reduced = worked.Where(h => h.Date == holiday.Date).Select(h => h.EmployeeId).ToList();
            }
            lastTeam ??= init?.LastSundayTeamId is { } t ? Id(t) : null;
            reduced ??= init?.LastReducedHolidayWorkers.Select(Id).ToList() ?? [];
            sectorResult.Add(new SectorContinuity(Id(sector.Id), lastTeam, reduced));
        }
        return new ContinuityState(sectorResult, empResult);
    }

    /// <summary>Pedido de sugestão de disposição dos grupos: parte do turno de cada grupo no mês anterior.</summary>
    public GroupRotationRequest BuildRotationRequest(long sectorId, int year, int month)
    {
        var sector = store.GetSector(sectorId) ?? throw new InvalidOperationException("Setor não encontrado.");
        var prev = new DateOnly(year, month, 1).AddMonths(-1);
        var shiftsOfSector = store.ListShifts(sectorId);
        var prevArrangement = store.GetArrangement(prev.Year, prev.Month);
        // sem disposição no mês anterior, usa a do próprio mês (se houver) como ponto de partida
        var fallback = store.GetArrangement(year, month);
        var groups = store.ListGroups(sectorId).Select(g => new GroupInput(Id(g.Id), g.Name,
            prevArrangement.TryGetValue(g.Id, out var s) ? Id(s) : fallback.TryGetValue(g.Id, out var f) ? Id(f) : shiftsOfSector.Count > 0 ? Id(shiftsOfSector[0].Id) : "")).ToList();
        var input = new SectorInput(Id(sector.Id), sector.Name, shiftsOfSector.Select(x => new ShiftInput(Id(x.Id), x.Name, x.MinCoverage)).ToList(), groups,
            store.ListTeams(sectorId).Select(t => new SundayTeamInput(Id(t.Id), t.Name, t.SortOrder)).ToList(), sector.SundayHeadcount, sector.MaxSimultaneousVacations);
        var horizon = ScheduleHorizon.For(year, month);
        var emps = store.ListEmployees(true).Where(e => e.SectorId == sectorId).ToList();
        var ids = emps.Select(e => e.Id).ToHashSet();
        return new GroupRotationRequest(year, month, input, sector.Alternation, sector.RotationOrder.Select(Id).ToList(),
            emps.Select(e => new EmployeeInput(Id(e.Id), e.Name, Id(e.SectorId), e.GroupId is { } g ? Id(g) : "", e.SundayTeamId is { } t ? Id(t) : null, e.RetroWeekStart, e.RetroDay, e.Role)).ToList(),
            store.ListAbsences().Where(a => ids.Contains(a.EmployeeId) && a.End >= horizon.Start && a.Start <= horizon.End).Select(a => new AbsenceInput(Id(a.Id), Id(a.EmployeeId), a.Start, a.End, a.Kind, a.Label)).ToList(),
            store.ListSpecialDays().Where(d => d.Date >= horizon.Start && d.Date <= horizon.End && (d.SectorId is null || d.SectorId == sectorId))
                .Select(d => new SpecialDayInput(d.Date, d.Name, d.Mode, d.SectorId is { } s ? Id(s) : null, d.ReducedHeadcount)).ToList());
    }
}
