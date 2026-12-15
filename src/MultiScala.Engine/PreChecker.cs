using MultiScala.Scheduling;

namespace MultiScala.Engine;

/// <summary>
/// Pré-verificação rápida, sem solver: detecta configurações que tornam a escala impossível e
/// explica em linguagem simples. Erros não autorizáveis impedem a geração.
/// </summary>
internal static class PreChecker
{
    public static List<Diagnostic> Run(Prepared p)
    {
        var list = new List<Diagnostic>();
        if (p.InputErrors.Count > 0) return [.. p.InputErrors];

        foreach (var s in p.Sectors.Values)
        {
            var emps = p.EmployeesBySector[s.Id];
            if (emps.Count == 0) continue;
            var duty = p.DutyTeams(s);

            foreach (var d in p.Days)
            {
                if (!p.SectorOpen(s.Id, d)) continue;
                var open = emps.Where(e => p.IsOpen(e, d)).ToList();
                var canWork = open.Where(e => !p.PinnedRest(e.Id, d) && !IsRetroRest(p, e, d)).ToList();
                var pinnedWork = open.Count(e => p.PinnedWork(e.Id, d));

                if (d.DayOfWeek == DayOfWeek.Sunday)
                {
                    var q = p.SundayRequired(s, d);
                    if (canWork.Count < q)
                        list.Add(Error(RuleCodes.DomingoQuantidade, $"O setor {s.Name} precisa de {q} pessoa(s) no domingo {Text.D(d)}, mas só {canWork.Count} pode(m) trabalhar (as demais estão ausentes ou de folga fixada).",
                            date: d, sector: s.Id, suggestion: "Reduza a quantidade daquele domingo (feriado com equipe reduzida), revise as ausências ou desfaça uma folga fixada.", target: "setores"));
                    // Quem não pode folgar no domingo: a semana só admite a retroativa (ou nenhuma folga).
                    var forced = open.Where(e =>
                    {
                        var t = p.Target(e.Id, d);
                        return t.RestsRequired == 0 || (t.RestsRequired == 1 && p.IsOpen(e, t.RetroDate));
                    }).ToList();
                    if (forced.Count > q)
                        list.Add(Error(RuleCodes.Semana5x2,
                            $"No domingo {Text.D(d)}, {forced.Count} pessoa(s) do setor {s.Name} só têm direito à folga retroativa nessa semana ({string.Join(", ", forced.Select(e => e.Name))}) e por isso precisariam trabalhar no domingo, mas o domingo admite exatamente {q}. " +
                            p.Target(forced[0].Id, d).Explanation + ".",
                            date: d, sector: s.Id,
                            suggestion: p.Request.Policies.ClosedDayIsExtraRest
                                ? "Revise as ausências da semana ou a quantidade daquele domingo."
                                : "Ligue a política \"Feriado sem expediente é descanso a mais\" ou ajuste a quantidade daquele domingo.",
                            target: p.Request.Policies.ClosedDayIsExtraRest ? "setores" : "politicas"));
                    if (pinnedWork > q)
                        list.Add(Error(RuleCodes.DomingoQuantidade, $"No domingo {Text.D(d)} o setor {s.Name} admite exatamente {q} pessoa(s), mas {pinnedWork} foram fixadas para trabalhar. A alteração não pode ser aceita.",
                            date: d, sector: s.Id, suggestion: "Tire alguém do domingo antes de colocar outra pessoa.", target: "gerar"));
                    if (duty.TryGetValue(d, out var team))
                    {
                        var avail = open.Count(e => e.SundayTeamId == team.Id && !p.PinnedRest(e.Id, d));
                        if (avail < q && !p.IsAuthorized(RuleCodes.RodizioDominical, null, d, s.Id))
                            list.Add(new(DiagnosticSeverity.Info, RuleCodes.ExcecaoFormalDomingo, RuleLevel.Politica,
                                $"Domingo {Text.D(d)}: a equipe {team.Name} (de plantão) tem só {avail} de {q} pessoa(s) disponível(is). O sistema vai propor {q - avail} pessoa(s) de outra equipe para completar (exceção formal por ausência).",
                                Date: d, SectorId: s.Id, Suggestion: "Confira a sugestão na escala; você pode trocar a pessoa fixando outra.", ConfigTarget: "turnos-grupos"));
                    }
                    continue;
                }

                var reduced = p.ReducedHeadcount(s.Id, d);
                var ov = p.Override(s.Id, d);
                if (reduced is int r && ov is null && canWork.Count < r && !p.IsAuthorized(RuleCodes.FeriadoEquipeReduzida, null, d, s.Id))
                    list.Add(Error(RuleCodes.FeriadoEquipeReduzida, $"O feriado de {Text.D(d)} pede {r} pessoa(s) no setor {s.Name}, mas só {canWork.Count} pode(m) trabalhar.",
                        date: d, sector: s.Id, suggestion: "Reduza a quantidade do feriado para este setor.", target: "politicas"));
                if (ov is not null && canWork.Count < ov.ExactHeadcount)
                    list.Add(Error(RuleCodes.AjusteSimulado, $"A simulação pede {ov.ExactHeadcount} pessoa(s) no setor {s.Name} em {Text.D(d)}, mas só {canWork.Count} pode(m) trabalhar.",
                        date: d, sector: s.Id, target: "gerar"));
                if (reduced is null && ov is null)
                    foreach (var sh in s.Shifts)
                    {
                        var avail = canWork.Count(e => p.ShiftOf(e) == sh.Id);
                        if (avail < sh.MinCoverage && !p.IsAuthorized(RuleCodes.CoberturaTurno, null, d, s.Id))
                            list.Add(Error(RuleCodes.CoberturaTurno, $"O turno {sh.Name} do setor {s.Name} precisa de {sh.MinCoverage} pessoa(s) em {Text.DD(d)}, mas só {avail} pode(m) trabalhar nesse dia.",
                                date: d, sector: s.Id, suggestion: "Revise as ausências, a cobertura mínima do turno ou a disposição dos grupos do mês.", target: "turnos-grupos"));
                    }
            }

            // Férias simultâneas.
            if (s.MaxSimultaneousVacations is int lim)
                foreach (var d in p.Days)
                {
                    var n = emps.Count(e => p.AbsenceOn(e.Id, d)?.Kind == AbsenceKind.Ferias);
                    if (n > lim && !p.IsAuthorized(RuleCodes.FeriasSimultaneas, null, d, s.Id))
                    {
                        list.Add(Error(RuleCodes.FeriasSimultaneas, $"Em {Text.D(d)} o setor {s.Name} tem {n} pessoas de férias; o limite é {lim}.",
                            date: d, sector: s.Id, suggestion: "Ajuste as datas de férias ou autorize uma exceção pontual.", target: "colaboradores"));
                        break;
                    }
                }

            if (duty.Count > 0)
                foreach (var e in emps.Where(e => e.SundayTeamId is null))
                    list.Add(new(DiagnosticSeverity.Aviso, RuleCodes.RodizioDominical, RuleLevel.Politica,
                        $"{e.Name} não está em nenhuma equipe dominical; só trabalhará domingo para completar uma equipe desfalcada.", e.Id, SectorId: s.Id, ConfigTarget: "turnos-grupos"));
        }

        // Fixações do administrador contra regras de nível 1 (rejeitadas com explicação).
        foreach (var pin in p.Pins.Values)
        {
            var e = p.Employees[pin.EmployeeId];
            var cls = p.Classify(e, pin.Date);
            var work = pin.Kind == DayKind.Trabalho;
            if (cls == DayClass.Absent && pin.Kind != DayKind.Ausencia)
                list.Add(Error(RuleCodes.AusenciaNaoEFolga, $"{e.Name} está ausente ({p.AbsenceOn(e.Id, pin.Date)!.Kind}) em {Text.D(pin.Date)}; o dia não pode ser alterado para {(work ? "trabalho" : "folga")}.", e.Id, pin.Date, e.SectorId, target: "colaboradores"));
            else if (cls == DayClass.Closed && work)
                list.Add(Error(RuleCodes.DiaFechado, $"{Text.D(pin.Date)} é dia sem expediente; {e.Name} não pode trabalhar.", e.Id, pin.Date, e.SectorId, target: "politicas"));
            else if (cls == DayClass.Open && work && IsRetroRest(p, e, pin.Date))
                list.Add(Error(RuleCodes.FolgaRetroativa, $"{Text.DD(pin.Date)} é a folga retroativa de {e.Name}; ela é fixa e não pode virar trabalho.", e.Id, pin.Date, e.SectorId,
                    suggestion: "Escolha outro dia para a mudança.", target: "colaboradores"));
        }
        foreach (var g in p.Pins.Values.GroupBy(x => (x.EmployeeId, Week: RetroCycle.WeekStart(x.Date))))
        {
            var e = p.Employees[g.Key.EmployeeId];
            var t = p.Target(e.Id, g.Key.Week);
            var rests = g.Count(x => x.Kind is DayKind.Folga or DayKind.FolgaRetroativa && p.IsOpen(e, x.Date));
            var works = g.Count(x => x.Kind == DayKind.Trabalho && p.IsOpen(e, x.Date));
            if (rests > t.RestsRequired)
                list.Add(Error(RuleCodes.Semana5x2, $"{e.Name} ficaria com {rests} folgas na semana de {Text.D(g.Key.Week)}, mas a semana admite {t.RestsRequired}.", e.Id, g.Key.Week, e.SectorId,
                    suggestion: "Desfaça uma das folgas fixadas nessa semana.", target: "gerar"));
            if (works > t.OpenDays - t.RestsRequired)
                list.Add(Error(RuleCodes.Semana5x2, $"{e.Name} ficaria com {works} dias de trabalho fixados na semana de {Text.D(g.Key.Week)}, mas a semana tem {t.OpenDays - t.RestsRequired}.", e.Id, g.Key.Week, e.SectorId,
                    suggestion: "Desfaça um dos trabalhos fixados nessa semana.", target: "gerar"));
        }

        // Regras entre pessoas estruturalmente impossíveis.
        foreach (var r in p.Request.PairRules)
        {
            var a = p.Employees[r.EmployeeA]; var b = p.Employees[r.EmployeeB];
            if (r.Kind == PairRuleKind.TrabalhamJuntas && !p.IsAuthorized(RuleCodes.ParTrabalhamJuntas, null, null, a.SectorId) && p.ShiftOf(a) != p.ShiftOf(b))
                list.Add(Error(RuleCodes.ParTrabalhamJuntas, $"{a.Name} e {b.Name} devem trabalhar juntos, mas estão em grupos de turnos diferentes neste mês.", a.Id, sector: a.SectorId,
                    suggestion: "Coloque os dois no mesmo grupo ou remova a regra.", target: "turnos-grupos"));
            foreach (var w in p.Horizon.WeekStarts())
            {
                var ta = p.Target(a.Id, w); var tb = p.Target(b.Id, w);
                var bothRetro = ta.RetroDate == tb.RetroDate && ta.RestsRequired > 0 && tb.RestsRequired > 0 && p.IsOpen(a, ta.RetroDate) && p.IsOpen(b, tb.RetroDate);
                if (r.Kind == PairRuleKind.NaoFolgamMesmoDia && bothRetro && !p.IsAuthorized(RuleCodes.ParNaoFolgamJuntos, null, ta.RetroDate, a.SectorId))
                {
                    list.Add(Error(RuleCodes.ParNaoFolgamJuntos, $"{a.Name} e {b.Name} não podem folgar no mesmo dia, mas a folga retroativa dos dois cai em {Text.DD(ta.RetroDate)}.", a.Id, ta.RetroDate, a.SectorId,
                        suggestion: "Ajuste a referência da retroativa de um deles ou autorize uma exceção pontual para esse dia.", target: "colaboradores"));
                    break;
                }
                if (r.Kind == PairRuleKind.TrabalhamJuntas && ta.RetroDate != tb.RetroDate && p.IsOpen(a, ta.RetroDate) && p.IsOpen(b, ta.RetroDate) && ta.RestsRequired > 0
                    && !p.IsAuthorized(RuleCodes.ParTrabalhamJuntas, null, ta.RetroDate, a.SectorId))
                {
                    list.Add(Error(RuleCodes.ParTrabalhamJuntas, $"{a.Name} e {b.Name} devem trabalhar juntos, mas têm folgas retroativas em dias diferentes ({Text.DD(ta.RetroDate)} e {Text.DD(tb.RetroDate)}).", a.Id, ta.RetroDate, a.SectorId,
                        suggestion: "Use a mesma referência de retroativa para os dois ou remova a regra.", target: "colaboradores"));
                    break;
                }
            }
        }
        return list;
    }

    internal static bool IsRetroRest(Prepared p, EmployeeInput e, DateOnly d)
    {
        var t = p.Target(e.Id, RetroCycle.WeekStart(d));
        return t.RetroDate == d && t.RestsRequired > 0;
    }

    private static Diagnostic Error(string code, string msg, string? emp = null, DateOnly? date = null, string? sector = null, string? suggestion = null, string? target = null)
        => new(DiagnosticSeverity.Erro, code, RuleCatalog.LevelOf(code), msg, emp, date, sector, suggestion, target);
}
