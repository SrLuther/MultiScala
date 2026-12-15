using MultiScala.Scheduling;

namespace MultiScala.Validation;

/// <summary>Seção 5: domingo (quantidade, rodízio de equipes, domingos seguidos).</summary>
internal static class SundayRules
{
    public static int RequiredOnSunday(ValidationContext ctx, SectorInput sector, DateOnly d)
    {
        if (ctx.SectorClosed(sector.Id, d)) return 0;
        var ov = ctx.OverrideFor(sector.Id, d);
        if (ov is not null) return ov.ExactHeadcount;
        var reduced = ctx.ReducedDay(sector.Id, d);
        if (reduced?.ReducedHeadcount is { } r) return r;
        return sector.SundayHeadcount;
    }

    public static void Check(ValidationContext ctx)
    {
        var sundays = ctx.Horizon.Days().Where(d => d.DayOfWeek == DayOfWeek.Sunday).ToList();
        foreach (var sector in ctx.Sectors.Values)
        {
            foreach (var d in sundays)
            {
                var required = RequiredOnSunday(ctx, sector, d);
                var actual = ctx.WorkCount(sector.Id, d);
                if (actual != required)
                    ctx.Add(RuleCodes.DomingoQuantidade,
                        ctx.SectorClosed(sector.Id, d)
                            ? $"No domingo {ValidationContext.FmtPlain(d)} o setor {sector.Name} está fechado, mas há {actual} pessoa(s) trabalhando."
                            : $"No domingo {ValidationContext.FmtPlain(d)} o setor {sector.Name} exige {required} pessoa(s) trabalhando, mas a escala tem {actual}.",
                        null, d, sector.Id);
            }
            CheckRotation(ctx, sector, sundays);
        }
        CheckConsecutiveSundays(ctx, sundays);
    }

    private static void CheckRotation(ValidationContext ctx, SectorInput sector, List<DateOnly> sundays)
    {
        if (!ctx.Policies.EnforceSundayTeamRotation) return;
        var teams = (sector.SundayTeams ?? []).OrderBy(t => t.Order).ThenBy(t => t.Id, StringComparer.Ordinal).ToList();
        if (teams.Count == 0) return;
        var members = ctx.BySector.GetValueOrDefault(sector.Id) ?? [];

        var lastTeamId = (ctx.Request.Continuity?.Sectors ?? []).FirstOrDefault(s => s.SectorId == sector.Id)?.LastSundayTeamId;
        var p = lastTeamId is null ? -1 : teams.FindIndex(t => t.Id == lastTeamId);

        var k = 0;
        foreach (var d in sundays.Where(d => !ctx.SectorClosed(sector.Id, d)))
        {
            var team = teams[(((p + 1 + k) % teams.Count) + teams.Count) % teams.Count];
            k++;
            var q = RequiredOnSunday(ctx, sector, d);
            var available = members
                .Where(m => m.SundayTeamId == team.Id && ctx.IsOpen(m, d) && !HasFixedRest(ctx, m.Id, d))
                .ToList();
            var availableIds = available.Select(m => m.Id).ToHashSet();

            if (available.Count >= q)
            {
                foreach (var w in members.Where(m => ValidationContext.IsWork(ctx.Cell(m.Id, d)) && !availableIds.Contains(m.Id)))
                    ctx.Add(RuleCodes.RodizioDominical,
                        $"No domingo {ValidationContext.FmtPlain(d)} a equipe de plantão do setor {sector.Name} é '{team.Name}', mas {w.Name} (que não é dessa equipe ou não estava disponível) está escalado(a).",
                        w.Id, d, sector.Id);
            }
            else
            {
                foreach (var m in available.Where(m => !ValidationContext.IsWork(ctx.Cell(m.Id, d))))
                    ctx.Add(RuleCodes.RodizioDominical,
                        $"No domingo {ValidationContext.FmtPlain(d)} a equipe de plantão '{team.Name}' está desfalcada; {m.Name} está disponível e deveria trabalhar, e só então pessoas de fora completam o domingo.",
                        m.Id, d, sector.Id);
            }
        }
    }

    private static bool HasFixedRest(ValidationContext ctx, string employeeId, DateOnly d)
        => (ctx.Request.FixedCells ?? []).Any(f => f.EmployeeId == employeeId && f.Date == d && f.Kind is DayKind.Folga or DayKind.FolgaRetroativa);

    private static void CheckConsecutiveSundays(ValidationContext ctx, List<DateOnly> sundays)
    {
        if (ctx.Policies.MaxConsecutiveSundays is not { } max) return;
        foreach (var e in ctx.ValidEmployees)
        {
            var streak = (ctx.Request.Continuity?.Employees ?? []).FirstOrDefault(c => c.EmployeeId == e.Id)?.ConsecutiveSundaysWorkedBeforeStart ?? 0;
            foreach (var d in sundays)
            {
                if (ValidationContext.IsWork(ctx.Cell(e.Id, d))) streak++; else streak = 0;
                if (streak == max + 1)
                    ctx.Add(RuleCodes.DomingosSeguidos,
                        $"{e.Name} trabalha o domingo {ValidationContext.FmtPlain(d)}, o {streak}º domingo seguido; o limite é {max}.",
                        e.Id, d, e.SectorId);
            }
        }
    }
}
