using MultiScala.Scheduling;

namespace MultiScala.Validation;

/// <summary>Seções 6 e 7: cobertura do setor e dos turnos, equipe reduzida, ajuste simulado, turno do grupo e equilíbrio.</summary>
internal static class CoverageRules
{
    public static void Check(ValidationContext ctx)
    {
        foreach (var sector in ctx.Sectors.Values)
        {
            var members = ctx.BySector.GetValueOrDefault(sector.Id) ?? [];
            foreach (var d in ctx.Horizon.Days())
            {
                var weekday = d.DayOfWeek != DayOfWeek.Sunday;
                var work = ctx.WorkCount(sector.Id, d);

                if (members.Any(m => ctx.IsOpen(m, d)) && work < 1)
                    ctx.Add(RuleCodes.CoberturaSetor, $"Em {ValidationContext.Fmt(d)} o setor {sector.Name} está aberto e ninguém está trabalhando.", null, d, sector.Id);

                if (!weekday || ctx.SectorClosed(sector.Id, d)) continue;

                var reduced = ctx.ReducedDay(sector.Id, d);
                var ov = ctx.OverrideFor(sector.Id, d);

                if (ov is not null)
                {
                    if (work != ov.ExactHeadcount)
                        ctx.Add(RuleCodes.AjusteSimulado, $"Em {ValidationContext.Fmt(d)} a simulação pede exatamente {ov.ExactHeadcount} pessoa(s) trabalhando no setor {sector.Name}, mas a escala tem {work}.", null, d, sector.Id);
                }
                else if (reduced is not null)
                {
                    if (reduced.ReducedHeadcount is not { } rh)
                        ctx.Add(RuleCodes.Configuracao, $"O feriado '{reduced.Name}' de {ValidationContext.Fmt(d)} é de equipe reduzida, mas não informa a quantidade de pessoas.", null, d, sector.Id);
                    else if (work != rh)
                        ctx.Add(RuleCodes.FeriadoEquipeReduzida, $"No feriado '{reduced.Name}' ({ValidationContext.Fmt(d)}) o setor {sector.Name} deve ter exatamente {rh} pessoa(s) trabalhando, mas a escala tem {work}.", null, d, sector.Id);
                }

                if (ov is null && reduced is null)
                    foreach (var shift in sector.Shifts)
                    {
                        var inShift = members.Count(m => ctx.ShiftOf(m.Id) == shift.Id && ValidationContext.IsWork(ctx.Cell(m.Id, d)));
                        if (inShift < shift.MinCoverage)
                            ctx.Add(RuleCodes.CoberturaTurno, $"Em {ValidationContext.Fmt(d)} o turno {shift.Name} do setor {sector.Name} tem {inShift} pessoa(s) trabalhando, mas o mínimo é {shift.MinCoverage}.", null, d, sector.Id);
                    }

                if (ctx.Policies.BalanceRestsAcrossShifts && sector.Shifts.Count >= 2 && reduced is null)
                    CheckBalance(ctx, sector, members, d);
            }
        }

        CheckShiftOfGroup(ctx);
    }

    private static void CheckBalance(ValidationContext ctx, SectorInput sector, List<EmployeeInput> members, DateOnly d)
    {
        var a = new Dictionary<string, int>();
        var f = new Dictionary<string, int>();
        foreach (var t in sector.Shifts) { a[t.Id] = 0; f[t.Id] = 0; }
        foreach (var m in members.Where(m => ctx.IsOpen(m, d)))
        {
            var s = ctx.ShiftOf(m.Id)!;
            a[s]++;
            if (ValidationContext.IsRest(ctx.Cell(m.Id, d))) f[s]++;
        }
        var n = a.Values.Sum();
        var total = f.Values.Sum();
        if (n == 0) return;
        foreach (var t in sector.Shifts)
            if (Math.Abs(f[t.Id] * n - total * a[t.Id]) > n - 1)
                ctx.Add(RuleCodes.EquilibrioTurnos,
                    $"Em {ValidationContext.Fmt(d)} as folgas do setor {sector.Name} estão mal distribuídas entre os turnos: o turno {t.Name} tem {f[t.Id]} folga(s) entre {a[t.Id]} pessoa(s) disponíveis, de um total de {total} folga(s) para {n} pessoa(s).",
                    null, d, sector.Id);
    }

    private static void CheckShiftOfGroup(ValidationContext ctx)
    {
        foreach (var e in ctx.ValidEmployees)
        {
            var expected = ctx.ShiftOf(e.Id);
            foreach (var d in ctx.Horizon.Days())
            {
                var c = ctx.Cell(e.Id, d);
                if (!ValidationContext.IsWork(c)) continue;
                if (d.DayOfWeek == DayOfWeek.Sunday)
                {
                    if (c!.ShiftId is not null)
                        ctx.Add(RuleCodes.TurnoDoGrupo, $"{e.Name} trabalha no domingo {ValidationContext.FmtPlain(d)} com turno '{c.ShiftId}', mas o domingo tem turno único.", e.Id, d, e.SectorId);
                }
                else if (c!.ShiftId != expected)
                    ctx.Add(RuleCodes.TurnoDoGrupo, $"{e.Name} trabalha em {ValidationContext.Fmt(d)} no turno '{c.ShiftId ?? "(nenhum)"}', mas o grupo dele(a) está no turno {ctx.ShiftName(e.SectorId, expected)} neste mês.", e.Id, d, e.SectorId);
            }
        }
    }
}
