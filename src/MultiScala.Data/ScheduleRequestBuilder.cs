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

        var absences = store.ListAbsences().Where(a => activeIds.Contains(a.EmployeeId) && a.End >= horizon.Start && a.Start <= horizon.End)
            .Select(a => new AbsenceInput(Id(a.Id), Id(a.EmployeeId), a.Start, a.End, a.Kind, a.Label)).ToList();

        var specialDays = store.ListSpecialDays().Where(d => d.Date >= horizon.Start && d.Date <= horizon.End)
            .Select(d => new SpecialDayInput(d.Date, d.Name, d.Mode, d.SectorId is { } s ? Id(s) : null, d.ReducedHeadcount)).Distinct().ToList();

        var pairs = store.ListPairRules().Where(p => activeIds.Contains(p.EmployeeA) && activeIds.Contains(p.EmployeeB))
            .Select(p => new PairRuleInput(Id(p.Id), p.Kind, Id(p.EmployeeA), Id(p.EmployeeB))).ToList();

        var exceptions = store.ListExceptions(year, month)
            .Select(x => new AuthorizedException(x.RuleCode, x.EmployeeId is { } e ? Id(e) : null, x.Date, x.SectorId is { } s ? Id(s) : null, x.Justification)).ToList();

        var previous = PreviousPublished(year, month);
        var draft = store.GetSchedule(year, month);

        // Fixas: última semana já publicada do mês anterior + células fixadas pelo administrador no rascunho.
        var fixedCells = new Dictionary<(string, DateOnly), CellAssignment>();
        if (previous is not null)
            foreach (var c in previous.Cells.Where(c => c.Date >= horizon.Start && c.Date < day1))
            {
                var kind = previous.EffectiveKind(c);
                if (IsPlanned(kind) && activeIds.Contains(long.Parse(c.EmployeeId, CultureInfo.InvariantCulture))) fixedCells[(c.EmployeeId, c.Date)] = new CellAssignment(c.EmployeeId, c.Date, kind);
            }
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
            [], exceptions, BuildContinuity(horizon, sectorRows, employeeRows, previous), options ?? new SolveOptions());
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
        ScheduleData? previous)
    {
        var initialEmployees = store.ListEmployeeStates().ToDictionary(s => s.EmployeeId);
        var initialSectors = store.ListSectorStates().ToDictionary(s => s.SectorId);
        var kinds = new Dictionary<string, Dictionary<DateOnly, DayKind>>();
        if (previous is not null)
            foreach (var c in previous.Cells.Where(c => c.Date < horizon.Start))
            {
                if (!kinds.TryGetValue(c.EmployeeId, out var m)) kinds[c.EmployeeId] = m = [];
                m[c.Date] = previous.EffectiveKind(c);
            }

        var empResult = new List<EmployeeContinuity>();
        foreach (var e in employees)
        {
            var key = Id(e.Id);
            if (kinds.TryGetValue(key, out var m) && m.Count > 0)
            {
                int work = 0;
                for (var d = horizon.Start.AddDays(-1); m.TryGetValue(d, out var k) && k == DayKind.Trabalho; d = d.AddDays(-1)) work++;
                int seq = 0;
                var sundays = new List<DayKind>();
                for (var d = horizon.Start.AddDays(-7); m.ContainsKey(d) && sundays.Count < 4; d = d.AddDays(-7)) sundays.Add(m[d]);
                foreach (var k in sundays) { if (k == DayKind.Trabalho) seq++; else break; }
                var saturdays = new List<DayKind>();
                for (var d = horizon.Start.AddDays(-1); m.ContainsKey(d) && saturdays.Count < 4; d = d.AddDays(-7)) saturdays.Add(m[d]);
                empResult.Add(new EmployeeContinuity(key, work, seq, sundays.Count(k => k == DayKind.Trabalho),
                    saturdays.Count(k => k is DayKind.Folga or DayKind.FolgaRetroativa), 0));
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
            if (previous is not null)
            {
                var sectorKeys = sectorEmployees.Select(e => Id(e.Id)).ToHashSet();
                var worked = previous.Cells.Where(c => c.Date < horizon.Start && sectorKeys.Contains(c.EmployeeId) && previous.EffectiveKind(c) == DayKind.Trabalho).ToList();
                var lastSunday = worked.Where(c => c.Date.DayOfWeek == DayOfWeek.Sunday).Select(c => c.Date).DefaultIfEmpty().Max();
                if (lastSunday != default)
                {
                    var teamOf = sectorEmployees.ToDictionary(e => Id(e.Id), e => e.SundayTeamId);
                    var top = worked.Where(c => c.Date == lastSunday && teamOf[c.EmployeeId] is not null)
                        .GroupBy(c => teamOf[c.EmployeeId]!.Value).OrderByDescending(g => g.Count()).FirstOrDefault();
                    if (top is not null) lastTeam = Id(top.Key);
                }
                var holiday = specialDays.FirstOrDefault(d => (d.SectorId is null || d.SectorId == sector.Id) && previous.Cells.Any(c => c.Date == d.Date));
                if (holiday is not null)
                    reduced = worked.Where(c => c.Date == holiday.Date).Select(c => c.EmployeeId).ToList();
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
