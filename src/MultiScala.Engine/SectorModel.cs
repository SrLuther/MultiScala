using System.Diagnostics;
using Google.OrTools.Sat;
using MultiScala.Scheduling;

namespace MultiScala.Engine;

/// <summary>Uma restrição rígida identificável (literal indicador) para explicar conflitos.</summary>
internal sealed record Guard(BoolVar Literal, string Code, string Message, string? EmployeeId, DateOnly? Date, string SectorId, string? Suggestion, string? Target);

internal sealed record SectorOutcome(
    ResultStatus Status,
    List<ScheduledCell> Cells,
    List<Diagnostic> Diagnostics,
    long ElapsedMs,
    string SolverStatus,
    double? Objective,
    int Variables);

/// <summary>Modelo de restrições de um setor no horizonte. Níveis 1 e 2 rígidos; nível 3 na função objetivo.</summary>
internal sealed class SectorModel
{
    private readonly Prepared _p;
    private readonly SectorInput _s;
    private readonly List<EmployeeInput> _emps;
    private readonly CpModel _m = new();
    private readonly Dictionary<(string, DateOnly), BoolVar> _work = [];
    private readonly List<Guard> _guards = [];
    private readonly List<LinearExpr> _objective = [];
    internal const int PreferredStreakCost = 400;
    private readonly Dictionary<DateOnly, SundayTeamInput> _duty;
    private readonly HashSet<DateOnly> _pinWeeks;

    public SectorModel(Prepared p, SectorInput s)
    {
        _p = p;
        _s = s;
        _emps = p.EmployeesBySector[s.Id];
        _duty = p.DutyTeams(s);
        _pinWeeks = p.Pins.Values.Where(x => _emps.Any(e => e.Id == x.EmployeeId)).Select(x => RetroCycle.WeekStart(x.Date)).ToHashSet();
    }

    private LinearExpr W(EmployeeInput e, DateOnly d) => _work.TryGetValue((e.Id, d), out var v) ? v : LinearExpr.Constant(0);
    private bool HasVar(EmployeeInput e, DateOnly d) => _work.ContainsKey((e.Id, d));
    private LinearExpr Sum(IEnumerable<LinearExpr> xs) => LinearExpr.Sum(xs);

    private BoolVar Guard(string code, string msg, string? emp, DateOnly? date, string? suggestion = null, string? target = null)
    {
        var lit = _m.NewBoolVar($"g{_guards.Count}");
        _guards.Add(new(lit, code, msg, emp, date, _s.Id, suggestion, target ?? RuleCatalog.Find(code)?.ConfigTarget));
        return lit;
    }

    private bool Authorized(string code, string? emp, DateOnly? date) => _p.IsAuthorized(code, emp, date, _s.Id);

    public SectorOutcome Solve(SolveOptions options, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        Build();
        _m.AddAssumptions(_guards.Select(g => (ILiteral)g.Literal));
        var solver = new CpSolver { StringParameters = Params(options.TimeLimitSeconds, 8, options.RandomSeed) };
        using var reg = ct.Register(() => solver.StopSearch());
        var status = solver.Solve(_m);
        var diags = new List<Diagnostic>();
        if (status is CpSolverStatus.Optimal or CpSolverStatus.Feasible)
        {
            var cells = Extract(solver);
            if (status == CpSolverStatus.Feasible)
                diags.Add(new(DiagnosticSeverity.Info, RuleCodes.TempoEsgotado, RuleLevel.Preferencia,
                    $"Setor {_s.Name}: a escala respeita todas as regras, mas o tempo acabou antes de confirmar que é a melhor distribuição possível.", SectorId: _s.Id,
                    Suggestion: "Se quiser, gere de novo com mais tempo."));
            return new(ResultStatus.Solucionado, cells, diags, sw.ElapsedMilliseconds, status.ToString(), solver.ObjectiveValue, _work.Count);
        }
        if (status == CpSolverStatus.Infeasible)
        {
            diags.AddRange(Explain(solver, options));
            return new(ResultStatus.Inviavel, [], diags, sw.ElapsedMilliseconds, status.ToString(), null, _work.Count);
        }
        if (status == CpSolverStatus.Unknown)
        {
            diags.Add(new(DiagnosticSeverity.Erro, RuleCodes.TempoEsgotado, RuleLevel.Preferencia,
                $"Setor {_s.Name}: o tempo de busca ({options.TimeLimitSeconds} s) acabou sem encontrar uma escala. Isso NÃO prova que seja impossível.",
                SectorId: _s.Id, Suggestion: "Tente por mais tempo.", ConfigTarget: "gerar"));
            return new(ResultStatus.TempoEsgotado, [], diags, sw.ElapsedMilliseconds, status.ToString(), null, _work.Count);
        }
        diags.Add(new(DiagnosticSeverity.Erro, RuleCodes.FalhaInterna, RuleLevel.Sistema,
            $"Setor {_s.Name}: falha interna do motor ({status}). Nenhum rascunho foi salvo.", SectorId: _s.Id));
        return new(ResultStatus.FalhaInterna, [], diags, sw.ElapsedMilliseconds, status.ToString(), null, _work.Count);
    }

    private static string Params(int seconds, int workers, int? seed)
        => $"max_time_in_seconds:{Math.Max(1, seconds)} num_workers:{workers} random_seed:{seed ?? 1}";

    // ------------------------------------------------------------------ construção

    private void Build()
    {
        foreach (var e in _emps)
            foreach (var d in _p.Days)
                if (_p.IsOpen(e, d))
                    _work[(e.Id, d)] = _m.NewBoolVar($"w_{e.Id}_{d:yyyyMMdd}");

        WeeklyRules();
        DailyCoverage();
        SundayRules();
        ShiftBalance();
        ConsecutiveDays();
        PairRules();
        Pins();
        Preferences();
        if (_objective.Count > 0) _m.Minimize(Sum(_objective));
    }

    private void WeeklyRules()
    {
        foreach (var e in _emps)
            foreach (var w in _p.Horizon.WeekStarts())
            {
                var t = _p.Target(e.Id, w);
                // Dias de feriado reduzido com descanso a mais ficam fora da contagem (seção 4.1).
                var open = Enumerable.Range(0, 7).Select(i => w.AddDays(i)).Where(d => HasVar(e, d) && !_p.IsExtraRestHoliday(e, d)).ToList();
                var lit = Guard(RuleCodes.Semana5x2, $"{e.Name} precisa de {t.RestsRequired} folga(s) na semana de {Text.D(w)} ({t.Explanation}).", e.Id, w);
                _m.Add(Sum(open.Select(d => W(e, d))) == open.Count - t.RestsRequired).OnlyEnforceIf(lit);
                if (t.RestsRequired > 0 && HasVar(e, t.RetroDate))
                {
                    var r = Guard(RuleCodes.FolgaRetroativa, $"A folga retroativa de {e.Name} é {Text.DD(t.RetroDate)} (fixa).", e.Id, t.RetroDate);
                    _m.Add(W(e, t.RetroDate) == 0).OnlyEnforceIf(r);
                }
            }
    }

    private void DailyCoverage()
    {
        foreach (var d in _p.Days)
        {
            if (!_p.SectorOpen(_s.Id, d)) continue;
            var all = _emps.Where(e => HasVar(e, d)).ToList();
            var lit = Guard(RuleCodes.CoberturaSetor, $"O setor {_s.Name} precisa de pelo menos uma pessoa em {Text.DD(d)}.", null, d);
            _m.Add(Sum(all.Select(e => W(e, d))) >= 1).OnlyEnforceIf(lit);
            if (d.DayOfWeek == DayOfWeek.Sunday) continue;

            var ov = _p.Override(_s.Id, d);
            var reduced = _p.ReducedHeadcount(_s.Id, d);
            if (ov is not null)
            {
                var g = Guard(RuleCodes.AjusteSimulado, $"A simulação pede exatamente {ov.ExactHeadcount} pessoa(s) no setor {_s.Name} em {Text.DD(d)}.", null, d);
                _m.Add(Sum(all.Select(e => W(e, d))) == ov.ExactHeadcount).OnlyEnforceIf(g);
            }
            else if (reduced is int r)
            {
                if (!Authorized(RuleCodes.FeriadoEquipeReduzida, null, d))
                {
                    var g = Guard(RuleCodes.FeriadoEquipeReduzida, $"O feriado de {Text.DD(d)} pede exatamente {r} pessoa(s) no setor {_s.Name}.", null, d);
                    _m.Add(Sum(all.Select(e => W(e, d))) == r).OnlyEnforceIf(g);
                }
                continue; // em feriado reduzido não se aplica a cobertura por turno
            }
            foreach (var sh in _s.Shifts)
            {
                if (sh.MinCoverage <= 0 || Authorized(RuleCodes.CoberturaTurno, null, d)) continue;
                var members = all.Where(e => _p.ShiftOf(e) == sh.Id).ToList();
                var g = Guard(RuleCodes.CoberturaTurno, $"O turno {sh.Name} precisa de pelo menos {sh.MinCoverage} pessoa(s) em {Text.DD(d)}.", null, d);
                _m.Add(Sum(members.Select(e => W(e, d))) >= sh.MinCoverage).OnlyEnforceIf(g);
            }
        }
    }

    private void SundayRules()
    {
        var sundays = _p.Days.Where(d => d.DayOfWeek == DayOfWeek.Sunday).ToList();
        foreach (var d in sundays)
        {
            if (!_p.SectorOpen(_s.Id, d)) continue;
            var q = _p.SundayRequired(_s, d);
            var all = _emps.Where(e => HasVar(e, d)).ToList();
            var lit = Guard(RuleCodes.DomingoQuantidade, $"O setor {_s.Name} trabalha com exatamente {q} pessoa(s) no domingo {Text.D(d)}.", null, d);
            _m.Add(Sum(all.Select(e => W(e, d))) == q).OnlyEnforceIf(lit);

            if (_duty.TryGetValue(d, out var team) && !Authorized(RuleCodes.RodizioDominical, null, d))
            {
                var avail = all.Where(e => e.SundayTeamId == team.Id && !_p.PinnedRest(e.Id, d)).ToList();
                var g = Guard(RuleCodes.RodizioDominical, $"No domingo {Text.D(d)} é a vez da equipe {team.Name}.", null, d);
                if (avail.Count >= q)
                    foreach (var e in all.Where(e => !avail.Contains(e)))
                        _m.Add(W(e, d) == 0).OnlyEnforceIf(g);
                else
                    foreach (var e in avail)
                        _m.Add(W(e, d) == 1).OnlyEnforceIf(g);
            }
        }

        if (_p.Request.Policies.MaxConsecutiveSundays is int n && n >= 0)
            foreach (var e in _emps)
            {
                if (Authorized(RuleCodes.DomingosSeguidos, e.Id, null)) continue;
                var before = _p.EmployeeContinuity.GetValueOrDefault(e.Id)?.ConsecutiveSundaysWorkedBeforeStart ?? 0;
                var g = Guard(RuleCodes.DomingosSeguidos, $"{e.Name} pode trabalhar no máximo {n} domingo(s) seguido(s).", e.Id, null);
                Windows(sundays.Select(d => W(e, d)).ToList(), n, before, g);
            }
    }

    /// <summary>Nenhuma sequência de mais de <paramref name="max"/> uns, contando <paramref name="before"/> uns antes do início.</summary>
    private void Windows(List<LinearExpr> seq, int max, int before, BoolVar g)
    {
        for (var i = 0; i + max < seq.Count; i++)
            _m.Add(Sum(seq.Skip(i).Take(max + 1)) <= max).OnlyEnforceIf(g);
        if (before > 0)
        {
            var len = max - before + 1; // os primeiros 'len' dias não podem ser todos trabalho
            if (len <= 0) _m.Add(seq.Count > 0 ? seq[0] == 0 : LinearExpr.Constant(0) == 0).OnlyEnforceIf(g);
            else if (len <= seq.Count) _m.Add(Sum(seq.Take(len)) <= len - 1).OnlyEnforceIf(g);
        }
    }

    private void ShiftBalance()
    {
        if (!_p.Request.Policies.BalanceRestsAcrossShifts || _s.Shifts.Count < 2) return;
        foreach (var d in _p.Days)
        {
            if (d.DayOfWeek == DayOfWeek.Sunday || !_p.SectorOpen(_s.Id, d) || _p.ReducedHeadcount(_s.Id, d) is not null) continue;
            if (Authorized(RuleCodes.EquilibrioTurnos, null, d)) continue;
            var byShift = _s.Shifts.Select(sh => _emps.Where(e => HasVar(e, d) && _p.ShiftOf(e) == sh.Id).ToList()).ToList();
            var n = byShift.Sum(x => x.Count);
            if (n == 0) continue;
            var total = Sum(byShift.SelectMany(x => x).Select(e => 1 - W(e, d)));
            var g = Guard(RuleCodes.EquilibrioTurnos, $"As folgas de {Text.DD(d)} devem se dividir entre os turnos do setor {_s.Name} na proporção das pessoas disponíveis.", null, d);
            foreach (var members in byShift)
            {
                var f = Sum(members.Select(e => 1 - W(e, d)));
                _m.Add(f * n - total * members.Count <= n - 1).OnlyEnforceIf(g);
                _m.Add(f * n - total * members.Count >= -(n - 1)).OnlyEnforceIf(g);
            }
        }
    }

    private void ConsecutiveDays()
    {
        if (_p.Request.Policies.MaxConsecutiveWorkDays is not int m || m <= 0) return;
        foreach (var e in _emps)
        {
            if (Authorized(RuleCodes.DiasConsecutivos, e.Id, null)) continue;
            var before = _p.EmployeeContinuity.GetValueOrDefault(e.Id)?.ConsecutiveWorkDaysBeforeStart ?? 0;
            var g = Guard(RuleCodes.DiasConsecutivos, $"{e.Name} pode trabalhar no máximo {m} dia(s) seguido(s).", e.Id, null);
            Windows(_p.Days.Select(d => W(e, d)).ToList(), m, before, g);
        }
    }

    private void PairRules()
    {
        foreach (var r in _p.Request.PairRules)
        {
            if (!_p.Employees.TryGetValue(r.EmployeeA, out var a) || !_p.Employees.TryGetValue(r.EmployeeB, out var b) || a.SectorId != _s.Id) continue;
            var code = r.Kind switch
            {
                PairRuleKind.NaoFolgamMesmoDia => RuleCodes.ParNaoFolgamJuntos,
                PairRuleKind.NaoTrabalhamMesmoTurno => RuleCodes.ParTurnosDiferentes,
                _ => RuleCodes.ParTrabalhamJuntas
            };
            var title = RuleCatalog.Find(code)!.Title.ToLowerInvariant();
            var g = Guard(code, $"Regra entre pessoas: {a.Name} e {b.Name} — {title}.", a.Id, null, $"Se a regra impedir a escala, você pode autorizar uma exceção pontual para um dia.", "colaboradores");
            foreach (var d in _p.Days)
            {
                if (Authorized(code, null, d) || Authorized(code, a.Id, d) || Authorized(code, b.Id, d)) continue;
                var ha = HasVar(a, d); var hb = HasVar(b, d);
                switch (r.Kind)
                {
                    case PairRuleKind.NaoFolgamMesmoDia when ha && hb:
                        _m.Add(W(a, d) + W(b, d) >= 1).OnlyEnforceIf(g); break;
                    case PairRuleKind.NaoTrabalhamMesmoTurno when ha && hb && (d.DayOfWeek == DayOfWeek.Sunday || _p.ShiftOf(a) == _p.ShiftOf(b)):
                        _m.Add(W(a, d) + W(b, d) <= 1).OnlyEnforceIf(g); break;
                    case PairRuleKind.TrabalhamJuntas when ha && hb:
                        _m.Add(W(a, d) == W(b, d)).OnlyEnforceIf(g); break;
                }
            }
        }
    }

    private void Pins()
    {
        foreach (var pin in _p.Pins.Values)
        {
            if (!_p.Employees.TryGetValue(pin.EmployeeId, out var e) || e.SectorId != _s.Id || !HasVar(e, pin.Date)) continue;
            if (pin.Kind is not (DayKind.Trabalho or DayKind.Folga or DayKind.FolgaRetroativa or DayKind.FolgaFeriado)) continue;
            var work = pin.Kind == DayKind.Trabalho;
            var g = Guard(RuleCodes.AlteracaoAdmin, $"Sua alteração: {e.Name} {(work ? "trabalha" : "folga")} em {Text.DD(pin.Date)}.", e.Id, pin.Date,
                "Desfaça ou mude esta alteração.", "gerar");
            _m.Add(W(e, pin.Date) == (work ? 1 : 0)).OnlyEnforceIf(g);
        }
    }

    // ------------------------------------------------------------------ preferências (nível 3)

    private void Preferences()
    {
        var anyPin = _pinWeeks.Count > 0;
        // 1. Mudar o mínimo em relação à base (primeiro na mesma semana da alteração).
        foreach (var ((emp, d), b) in _p.Baseline)
        {
            if (!_work.TryGetValue((emp, d), out var v)) continue;
            if (b.Kind is not (DayKind.Trabalho or DayKind.Folga or DayKind.FolgaRetroativa)) continue;
            var weight = !anyPin || _pinWeeks.Contains(RetroCycle.WeekStart(d)) ? 100 : 1000;
            _objective.Add(b.Kind == DayKind.Trabalho ? weight * (1 - v) : weight * (LinearExpr)v);
        }

        // 2. Domingos: equilibrar com o histórico; quem deve domingos extras tem prioridade de folga.
        var sundays = _p.Days.Where(d => d.DayOfWeek == DayOfWeek.Sunday).ToList();
        var sundayCounts = new List<IntVar>();
        foreach (var e in _emps)
        {
            var c = _p.EmployeeContinuity.GetValueOrDefault(e.Id);
            var cost = 2 + 2 * (c?.RecentSundaysWorked ?? 0) + 40 * (c?.ExtraSundaysOwed ?? 0);
            var terms = sundays.Where(d => HasVar(e, d)).Select(d => W(e, d)).ToList();
            if (terms.Count == 0) continue;
            foreach (var t in terms) _objective.Add(cost * t);
            var cnt = _m.NewIntVar(0, terms.Count, $"sun_{e.Id}");
            _m.Add(cnt == Sum(terms));
            sundayCounts.Add(cnt);
        }
        AddSpread(sundayCounts, 30, "sun");

        // 3. Sábados de folga: distribuir de forma equilibrada.
        var saturdays = _p.Days.Where(d => d.DayOfWeek == DayOfWeek.Saturday).ToList();
        var satCounts = new List<IntVar>();
        foreach (var e in _emps)
        {
            var terms = saturdays.Where(d => HasVar(e, d)).Select(d => 1 - W(e, d)).ToList();
            if (terms.Count == 0) continue;
            var cnt = _m.NewIntVar(0, terms.Count, $"sat_{e.Id}");
            _m.Add(cnt == Sum(terms));
            satCounts.Add(cnt);
            var hist = _p.EmployeeContinuity.GetValueOrDefault(e.Id)?.RecentSaturdaysOff ?? 0;
            if (hist > 0) _objective.Add(hist * (LinearExpr)cnt);
        }
        AddSpread(satCounts, 20, "sat");

        // 4. Evitar concentração de folgas no mesmo dia (soma dos quadrados).
        foreach (var d in _p.Days.Where(d => d.DayOfWeek != DayOfWeek.Sunday))
        {
            var all = _emps.Where(e => HasVar(e, d)).ToList();
            if (all.Count < 2) continue;
            var rests = _m.NewIntVar(0, all.Count, $"r_{d:yyyyMMdd}");
            _m.Add(rests == Sum(all.Select(e => 1 - W(e, d))));
            var sq = _m.NewIntVar(0, all.Count * all.Count, $"rq_{d:yyyyMMdd}");
            _m.AddMultiplicationEquality(sq, [rests, rests]);
            _objective.Add(3 * (LinearExpr)sq);
        }

        // 5. Dias seguidos acima do preferido: custo alto por janela de (preferido + 1) dias todos trabalhados,
        //    para que o motor só passe do preferido (até o limite máximo, que é regra) quando não houver alternativa.
        if (_p.Request.Policies.PreferredConsecutiveWorkDays is int pref && pref > 0
            && (_p.Request.Policies.MaxConsecutiveWorkDays is not int hard || pref < hard))
        {
            foreach (var e in _emps)
            {
                var before = Math.Min(_p.EmployeeContinuity.GetValueOrDefault(e.Id)?.ConsecutiveWorkDaysBeforeStart ?? 0, pref);
                var seq = Enumerable.Repeat(LinearExpr.Constant(1), before).Concat(_p.Days.Select(d => W(e, d))).ToList();
                for (var i = 0; i + pref < seq.Count; i++)
                {
                    var over = _m.NewBoolVar($"pref_{e.Id}_{i}");
                    _m.Add(Sum(seq.Skip(i).Take(pref + 1)) - pref <= over);
                    _objective.Add(PreferredStreakCost * (LinearExpr)over);
                }
            }
        }

        // 6. Feriados com equipe reduzida: rodízio e equilíbrio entre turnos.
        var lastWorkers = _p.SectorContinuity.GetValueOrDefault(_s.Id)?.LastReducedHolidayWorkers ?? [];
        foreach (var d in _p.Days.Where(d => _p.ReducedHeadcount(_s.Id, d) is not null))
        {
            foreach (var e in _emps.Where(e => lastWorkers.Contains(e.Id) && HasVar(e, d)))
                _objective.Add(200 * W(e, d));
            if (d.DayOfWeek == DayOfWeek.Sunday || _s.Shifts.Count < 2) continue;
            var perShift = _s.Shifts.Select(sh => Sum(_emps.Where(e => HasVar(e, d) && _p.ShiftOf(e) == sh.Id).Select(e => W(e, d)))).ToList();
            for (var i = 0; i + 1 < perShift.Count; i++)
            {
                var dev = _m.NewIntVar(0, _emps.Count, $"hb_{d:yyyyMMdd}_{i}");
                _m.Add(dev >= perShift[i] - perShift[i + 1]);
                _m.Add(dev >= perShift[i + 1] - perShift[i]);
                _objective.Add(50 * (LinearExpr)dev);
            }
        }
    }

    private void AddSpread(List<IntVar> counts, int weight, string name)
    {
        if (counts.Count < 2) return;
        var max = _m.NewIntVar(0, 100, $"{name}_max");
        var min = _m.NewIntVar(0, 100, $"{name}_min");
        _m.AddMaxEquality(max, counts);
        _m.AddMinEquality(min, counts);
        _objective.Add(weight * (max - min));
    }

    // ------------------------------------------------------------------ saída

    private List<ScheduledCell> Extract(CpSolver solver)
    {
        var cells = new List<ScheduledCell>();
        foreach (var e in _emps)
            foreach (var d in _p.Days)
            {
                var flags = CellFlags.None;
                if (!_p.Horizon.InMonth(d)) flags |= d < new DateOnly(_p.Horizon.Year, _p.Horizon.Month, 1) ? CellFlags.ForaDoMes : CellFlags.ForaDoMes | CellFlags.PrePlanejada;
                if (_p.Pins.ContainsKey((e.Id, d))) flags |= CellFlags.Fixada;
                var cls = _p.Classify(e, d);
                if (cls == DayClass.Absent)
                {
                    var a = _p.AbsenceOn(e.Id, d)!;
                    cells.Add(new(e.Id, d, DayKind.Ausencia, null, flags, a.Label ?? a.Kind.ToString()));
                    continue;
                }
                if (cls == DayClass.Closed)
                {
                    cells.Add(new(e.Id, d, DayKind.Fechado, null, flags, _p.Special(e.SectorId, d, HolidayMode.SemExpediente)?.Name));
                    continue;
                }
                var works = solver.BooleanValue(_work[(e.Id, d)]);
                if (works)
                {
                    var sunday = d.DayOfWeek == DayOfWeek.Sunday;
                    string? note = null;
                    if (sunday && _duty.TryGetValue(d, out var team) && e.SundayTeamId != team.Id)
                    {
                        flags |= CellFlags.DomingoExtraCobertura;
                        note = $"Cobre a equipe {team.Name}";
                    }
                    if (AuthorizedTouches(e.Id, d)) flags |= CellFlags.ExcecaoAutorizada;
                    cells.Add(new(e.Id, d, DayKind.Trabalho, sunday ? null : _p.ShiftOf(e), flags, note));
                }
                else
                {
                    var t = _p.Target(e.Id, RetroCycle.WeekStart(d));
                    var kind = t.RetroDate == d && t.RestsRequired > 0 ? DayKind.FolgaRetroativa
                        : _p.IsExtraRestHoliday(e, d) ? DayKind.FolgaFeriado : DayKind.Folga;
                    if (AuthorizedTouches(e.Id, d)) flags |= CellFlags.ExcecaoAutorizada;
                    cells.Add(new(e.Id, d, kind, null, flags));
                }
            }
        return cells;
    }

    private bool AuthorizedTouches(string emp, DateOnly d)
        => _p.Request.AuthorizedExceptions.Any(x => RuleCatalog.IsAuthorizable(x.RuleCode)
            && (x.SectorId is null || x.SectorId == _s.Id)
            && x.Date == d
            && (x.EmployeeId is null || x.EmployeeId == emp));

    // ------------------------------------------------------------------ explicação de inviabilidade

    private List<Diagnostic> Explain(CpSolver first, SolveOptions options)
    {
        var budget = Stopwatch.StartNew();
        var byIndex = _guards.ToDictionary(g => g.Literal.GetIndex());
        List<Guard> ToGuards(IEnumerable<int> idx) => idx.Where(byIndex.ContainsKey).Select(i => byIndex[i]).Distinct().ToList();

        var set = ToGuards(first.SufficientAssumptionsForInfeasibility());
        // Núcleo de um único trabalhador costuma ser bem menor.
        var single = new CpSolver { StringParameters = Params(Math.Max(2, Math.Min(5, options.TimeLimitSeconds)), 1, options.RandomSeed) };
        if (single.Solve(_m) == CpSolverStatus.Infeasible)
        {
            var c = ToGuards(single.SufficientAssumptionsForInfeasibility());
            if (c.Count > 0 && (set.Count == 0 || c.Count < set.Count)) set = c;
        }

        CpSolverStatus Check(IEnumerable<Guard> assumed, int seconds)
        {
            _m.ClearAssumptions();
            _m.AddAssumptions(assumed.Select(x => (ILiteral)x.Literal));
            var s = new CpSolver { StringParameters = Params(seconds, 8, options.RandomSeed) };
            return s.Solve(_m);
        }

        // 1. Diagnóstico por política: quais regras de nível 2, se flexibilizadas, permitiriam a escala.
        var culprits = new List<string>();
        if (options.ExplainInfeasibility)
            foreach (var code in _guards.Select(g => g.Code).Distinct().Where(c => RuleCatalog.LevelOf(c) == RuleLevel.Politica))
            {
                if (budget.Elapsed.TotalSeconds > 20) break;
                var st = Check(_guards.Where(g => g.Code != code), 3);
                if (st is CpSolverStatus.Optimal or CpSolverStatus.Feasible) culprits.Add(code);
            }

        // 2. Redução do conjunto por remoção em blocos (não garante conjunto mínimo; limite de tempo).
        if (options.ExplainInfeasibility && set.Count > 1)
        {
            var chunk = Math.Max(1, set.Count / 2);
            var i = 0;
            while (budget.Elapsed.TotalSeconds < 25 && set.Count > 1)
            {
                if (i >= set.Count)
                {
                    if (chunk == 1) break;
                    chunk = Math.Max(1, chunk / 2); i = 0; continue;
                }
                var removed = set.Skip(i).Take(chunk).ToHashSet();
                var trial = set.Where(g => !removed.Contains(g)).ToList();
                if (Check(trial, 2) == CpSolverStatus.Infeasible) set = trial; else i += chunk;
            }
        }
        _m.ClearAssumptions();

        var diags = new List<Diagnostic>();
        if (culprits.Count > 0)
        {
            var names = string.Join(" ou ", culprits.Select(c => $"\"{RuleCatalog.Find(c)!.Title}\""));
            diags.Add(new(DiagnosticSeverity.Erro, RuleCodes.Configuracao, RuleLevel.Politica,
                $"Setor {_s.Name}: não existe escala que cumpra todas as regras ao mesmo tempo. A escala seria possível flexibilizando a política {names}. Os pontos de conflito estão abaixo.",
                SectorId: _s.Id, Suggestion: "Ajuste a configuração indicada ou autorize uma exceção pontual nos dias listados.", ConfigTarget: RuleCatalog.Find(culprits[0])!.ConfigTarget));
        }
        else
            diags.Add(new(DiagnosticSeverity.Erro, RuleCodes.Configuracao, RuleLevel.Sistema,
                $"Setor {_s.Name}: não existe escala que cumpra as regras do sistema com estas pessoas, ausências e quantidades. Regras envolvidas no conflito (não necessariamente a causa única):",
                SectorId: _s.Id, Suggestion: "Revise quantidades por domingo, coberturas mínimas, ausências e alterações fixadas.", ConfigTarget: "setores"));

        // Ocorrências: primeiro as das políticas culpadas, depois as demais políticas, por último as do sistema.
        const int shown = 12;
        var ordered = set
            .OrderByDescending(g => culprits.Contains(g.Code))
            .ThenByDescending(g => RuleCatalog.LevelOf(g.Code))
            .ThenBy(g => g.Code == RuleCodes.Semana5x2 || g.Code == RuleCodes.CoberturaSetor)
            .ThenBy(g => g.Date).ToList();
        foreach (var code in culprits.Where(c => ordered.All(g => g.Code != c)))
        {
            var sample = _guards.FirstOrDefault(g => g.Code == code);
            if (sample is not null) ordered.Insert(0, sample);
        }
        if (ordered.Count > shown)
            diags.Add(new(DiagnosticSeverity.Info, RuleCodes.Configuracao, RuleLevel.Sistema,
                $"Mais {ordered.Count - shown} regra(s) também participam do conflito (folgas semanais, retroativas e quantidade de domingo das mesmas semanas).", SectorId: _s.Id));
        foreach (var g in ordered.Take(shown))
        {
            var level = RuleCatalog.LevelOf(g.Code);
            var suggestion = g.Suggestion ?? (level == RuleLevel.Politica
                ? "Você pode ajustar a configuração ou autorizar uma exceção pontual para esta regra."
                : "Regra do sistema: ajuste a configuração (pessoas, ausências, quantidades) para que ela possa ser cumprida.");
            diags.Add(new(DiagnosticSeverity.Erro, g.Code, level, g.Message, g.EmployeeId, g.Date, _s.Id, suggestion, g.Target));
        }
        return diags;
    }
}