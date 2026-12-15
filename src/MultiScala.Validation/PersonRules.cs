using MultiScala.Scheduling;

namespace MultiScala.Validation;

/// <summary>Seções 8 a 11: dias consecutivos, regras entre pessoas, férias simultâneas e alterações do administrador.</summary>
internal static class PersonRules
{
    public static void Check(ValidationContext ctx)
    {
        CheckConsecutiveDays(ctx);
        CheckPairs(ctx);
        CheckVacations(ctx);
        CheckFixed(ctx);
    }

    private static void CheckConsecutiveDays(ValidationContext ctx)
    {
        if (ctx.Policies.MaxConsecutiveWorkDays is not { } max) return;
        foreach (var e in ctx.ValidEmployees)
        {
            var streak = (ctx.Request.Continuity?.Employees ?? []).FirstOrDefault(c => c.EmployeeId == e.Id)?.ConsecutiveWorkDaysBeforeStart ?? 0;
            foreach (var d in ctx.Horizon.Days())
            {
                if (ValidationContext.IsWork(ctx.Cell(e.Id, d))) streak++; else streak = 0;
                if (streak == max + 1)
                    ctx.Add(RuleCodes.DiasConsecutivos, $"{e.Name} chega a {streak} dias seguidos de trabalho em {ValidationContext.Fmt(d)}; o limite é {max}.", e.Id, d, e.SectorId);
            }
        }
    }

    private static void CheckPairs(ValidationContext ctx)
    {
        foreach (var pair in ctx.Request.PairRules ?? [])
        {
            if (!ctx.Employees.TryGetValue(pair.EmployeeA, out var a) || !ctx.Employees.TryGetValue(pair.EmployeeB, out var b)
                || !ctx.ValidEmployees.Contains(a) || !ctx.ValidEmployees.Contains(b))
            {
                ctx.Add(RuleCodes.Configuracao, $"A regra entre pessoas '{pair.Id}' cita colaborador inexistente ou sem setor/grupo válido; não foi conferida.");
                continue;
            }
            if (a.SectorId != b.SectorId)
            {
                ctx.Add(RuleCodes.Configuracao, $"A regra entre pessoas '{pair.Id}' junta {a.Name} e {b.Name}, que são de setores diferentes; não foi conferida.", a.Id);
                continue;
            }

            foreach (var d in ctx.Horizon.Days())
            {
                var ca = ctx.Cell(a.Id, d);
                var cb = ctx.Cell(b.Id, d);
                if (ca is null || cb is null) continue;
                switch (pair.Kind)
                {
                    case PairRuleKind.NaoFolgamMesmoDia when ValidationContext.IsRest(ca) && ValidationContext.IsRest(cb):
                        ctx.Add(RuleCodes.ParNaoFolgamJuntos, $"{a.Name} e {b.Name} folgam juntos em {ValidationContext.Fmt(d)}, mas não podem folgar no mesmo dia.", a.Id, d, a.SectorId);
                        break;
                    case PairRuleKind.NaoTrabalhamMesmoTurno when ValidationContext.IsWork(ca) && ValidationContext.IsWork(cb) && ca.ShiftId == cb.ShiftId:
                        ctx.Add(RuleCodes.ParTurnosDiferentes, $"{a.Name} e {b.Name} trabalham no mesmo turno em {ValidationContext.Fmt(d)}, mas não podem.", a.Id, d, a.SectorId);
                        break;
                    case PairRuleKind.TrabalhamJuntas when ctx.IsOpen(a, d) && ctx.IsOpen(b, d):
                        var wa = ValidationContext.IsWork(ca);
                        var wb = ValidationContext.IsWork(cb);
                        if (wa != wb)
                            ctx.Add(RuleCodes.ParTrabalhamJuntas, $"Em {ValidationContext.Fmt(d)} {(wa ? a.Name : b.Name)} trabalha e {(wa ? b.Name : a.Name)} não, mas as duas devem trabalhar e folgar juntas.", a.Id, d, a.SectorId);
                        else if (wa && ca.ShiftId != cb.ShiftId)
                            ctx.Add(RuleCodes.ParTrabalhamJuntas, $"{a.Name} e {b.Name} trabalham em {ValidationContext.Fmt(d)} em turnos diferentes, mas devem estar no mesmo turno.", a.Id, d, a.SectorId);
                        break;
                }
            }
        }
    }

    private static void CheckVacations(ValidationContext ctx)
    {
        foreach (var sector in ctx.Sectors.Values)
        {
            if (sector.MaxSimultaneousVacations is not { } limit) continue;
            var members = ctx.BySector.GetValueOrDefault(sector.Id) ?? [];
            foreach (var d in ctx.Horizon.Days())
            {
                var count = members.Count(m => ctx.IsVacation(m.Id, d));
                if (count > limit)
                    ctx.Add(RuleCodes.FeriasSimultaneas, $"Em {ValidationContext.Fmt(d)} há {count} pessoas de férias no setor {sector.Name}; o limite é {limit}.", null, d, sector.Id);
            }
        }
    }

    private static void CheckFixed(ValidationContext ctx)
    {
        foreach (var f in ctx.Request.FixedCells ?? [])
        {
            if (!ctx.Employees.TryGetValue(f.EmployeeId, out var e))
            {
                ctx.Add(RuleCodes.AlteracaoAdmin, $"Uma alteração do administrador cita um colaborador que não existe (código '{f.EmployeeId}').", f.EmployeeId, f.Date);
                continue;
            }
            var c = ctx.Cell(f.EmployeeId, f.Date);
            if (c is null)
            {
                ctx.Add(RuleCodes.AlteracaoAdmin, $"A alteração do administrador para {e.Name} em {ValidationContext.Fmt(f.Date)} não tem célula correspondente na escala.", e.Id, f.Date, e.SectorId);
                continue;
            }
            var ok = f.Kind is DayKind.Folga or DayKind.FolgaRetroativa ? ValidationContext.IsRest(c) : c.Kind == f.Kind;
            if (!ok)
                ctx.Add(RuleCodes.AlteracaoAdmin, $"O administrador fixou '{f.Kind}' para {e.Name} em {ValidationContext.Fmt(f.Date)}, mas a escala marca '{c.Kind}'.", e.Id, f.Date, e.SectorId);
        }
    }
}
