using MultiScala.Scheduling;

namespace MultiScala.Engine;

/// <summary>
/// Alternância mensal inteligente: sugere a disposição grupo→turno do mês e verifica, antes de sugerir,
/// se todo turno alcança a cobertura mínima. Nunca decide sozinho quando não é viável.
/// </summary>
internal static class GroupRotationPlanner
{
    public static GroupRotationSuggestion Suggest(GroupRotationRequest r)
    {
        var s = r.Sector;
        var order = r.RotationOrder.Count > 0 ? r.RotationOrder.ToList() : s.Shifts.Select(x => x.Id).ToList();
        var previous = s.Groups.ToList();
        List<GroupInput> proposed;
        if (r.Mode == AlternationMode.Fixa || s.Groups.Count <= 1 || order.Count <= 1)
            proposed = previous;
        else
            proposed = previous.Select(g =>
            {
                var i = order.IndexOf(g.ShiftId);
                return g with { ShiftId = i < 0 ? order[0] : order[(i + 1) % order.Count] };
            }).ToList();

        var problems = Check(r, proposed);
        if (problems.Count == 0)
            return new GroupRotationSuggestion(proposed, true, [], []);

        var alternatives = new List<string>();
        if (!ReferenceEquals(proposed, previous) && Check(r, previous).Count == 0)
            alternatives.Add("Manter a disposição do mês anterior (os grupos não trocam de turno neste mês).");
        alternatives.AddRange(MoveSuggestions(r, proposed));
        if (alternatives.Count == 0)
            alternatives.Add("Rever a cobertura mínima dos turnos ou as ausências do mês.");
        return new GroupRotationSuggestion(proposed, false, problems, alternatives);
    }

    private static List<Diagnostic> Check(GroupRotationRequest r, List<GroupInput> groups)
    {
        var s = r.Sector;
        var h = ScheduleHorizon.For(r.Year, r.Month);
        var emps = r.Employees.Where(e => e.SectorId == s.Id).ToList();
        var shiftOf = groups.ToDictionary(g => g.Id, g => g.ShiftId);
        var problems = new List<Diagnostic>();
        bool Absent(EmployeeInput e, DateOnly d) => r.Absences.Any(a => a.EmployeeId == e.Id && a.Start <= d && d <= a.End);
        bool Closed(DateOnly d) => r.SpecialDays.Any(x => x.Date == d && x.Mode == HolidayMode.SemExpediente && (x.SectorId is null || x.SectorId == s.Id));
        bool Reduced(DateOnly d) => r.SpecialDays.Any(x => x.Date == d && x.Mode == HolidayMode.EquipeReduzida && (x.SectorId is null || x.SectorId == s.Id));

        foreach (var sh in s.Shifts.Where(x => x.MinCoverage > 0))
        {
            var members = emps.Where(e => shiftOf.GetValueOrDefault(e.GroupId) == sh.Id).ToList();
            // 1. Disponibilidade diária.
            foreach (var d in h.Days().Where(d => h.InMonth(d) && d.DayOfWeek != DayOfWeek.Sunday && !Closed(d) && !Reduced(d)))
            {
                // Quem está de folga retroativa nesse dia também não cobre o turno.
                var avail = members.Count(e => !Absent(e, d) && RetroCycle.RetroDate(RetroCycle.WeekStart(d), e.RetroReferenceWeekStart, e.RetroReferenceDay) != d);
                if (avail < sh.MinCoverage)
                {
                    problems.Add(new(DiagnosticSeverity.Aviso, RuleCodes.CoberturaTurno, RuleLevel.Politica,
                        $"Com esta disposição, o turno {sh.Name} teria só {avail} pessoa(s) disponível(is) em {Text.DD(d)} (descontadas ausências e folgas retroativas), abaixo do mínimo de {sh.MinCoverage}.",
                        Date: d, SectorId: s.Id, ConfigTarget: "turnos-grupos"));
                    break;
                }
            }
            // 2. Capacidade semanal: cada pessoa trabalha ~5 de 7 dias; descontada a parte dos domingos.
            var sundayShare = emps.Count == 0 ? 0 : (double)s.SundayHeadcount / emps.Count;
            foreach (var w in h.WeekStarts())
            {
                var days = Enumerable.Range(1, 6).Select(i => w.AddDays(i)).Where(d => !Closed(d) && !Reduced(d)).ToList();
                var need = days.Count * sh.MinCoverage;
                var capacity = members.Sum(e =>
                {
                    var avail = Enumerable.Range(0, 7).Select(i => w.AddDays(i)).Count(d => !Absent(e, d) && !Closed(d));
                    return Math.Max(0, avail - 2) - sundayShare;
                });
                if (need > capacity + 1e-9)
                {
                    problems.Add(new(DiagnosticSeverity.Aviso, RuleCodes.CoberturaTurno, RuleLevel.Politica,
                        $"Com esta disposição, o turno {sh.Name} não tem gente suficiente na semana de {Text.D(w)} para manter {sh.MinCoverage} pessoa(s) por dia e dar as folgas.",
                        Date: w, SectorId: s.Id, ConfigTarget: "turnos-grupos"));
                    break;
                }
            }
        }
        return problems;
    }

    private static IEnumerable<string> MoveSuggestions(GroupRotationRequest r, List<GroupInput> proposed)
    {
        var s = r.Sector;
        var emps = r.Employees.Where(e => e.SectorId == s.Id).ToList();
        foreach (var from in proposed)
            foreach (var to in proposed.Where(g => g.Id != from.Id && g.ShiftId != from.ShiftId))
                foreach (var e in emps.Where(e => e.GroupId == from.Id))
                {
                    var moved = r with { Employees = r.Employees.Select(x => x.Id == e.Id ? x with { GroupId = to.Id } : x).ToList() };
                    if (Check(moved, proposed).Count == 0)
                    {
                        yield return $"Mover {e.Name} do grupo {from.Name} para o grupo {to.Name} neste mês.";
                        yield break;
                    }
                }
    }
}
