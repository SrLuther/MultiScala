using MultiScala.Scheduling;

namespace MultiScala.Validation;

/// <summary>Validador independente: reconfere uma escala contra todas as regras ativas (docs/motor/REGRAS_FORMAIS.md).
/// Escrito apenas a partir da especificação e dos contratos; não depende do motor.</summary>
public static class ScheduleValidator
{
    public static ValidationReport Validate(ScheduleRequest request, IReadOnlyList<ScheduledCell> cells)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidationContext? ctx = null;
        try
        {
            ctx = new ValidationContext(request, request.Horizon, cells);
            ctx.Index();
            WeeklyRules.Check(ctx);
            SundayRules.Check(ctx);
            CoverageRules.Check(ctx);
            PersonRules.Check(ctx);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Entrada tão quebrada que uma regra não conseguiu rodar: nunca aprovar em silêncio.
            var list = ctx?.Violations.ToList() ?? [];
            list.Add(new Violation(RuleCodes.Configuracao, RuleLevel.Sistema,
                $"A escala não pôde ser conferida por completo porque os dados de entrada são inconsistentes ({ex.GetType().Name}: {ex.Message}).",
                null, null, null, false));
            return new ValidationReport(false, list);
        }

        var exceptions = request.AuthorizedExceptions ?? [];
        var final = ctx.Violations.Select(v => v with { Authorized = IsAuthorized(v, exceptions) }).ToList();
        var valid = !final.Any(v => v.Level == RuleLevel.Sistema || (v.Level == RuleLevel.Politica && !v.Authorized));
        return new ValidationReport(valid, final);
    }

    private static bool IsAuthorized(Violation v, IReadOnlyList<AuthorizedException> exceptions)
    {
        if (v.Level != RuleLevel.Politica) return false; // nível 1 nunca é autorizável
        return exceptions.Any(x =>
            x.RuleCode == v.RuleCode
            && (x.EmployeeId is null || x.EmployeeId == v.EmployeeId)
            && (x.Date is null || x.Date == v.Date)
            && (x.SectorId is null || x.SectorId == v.SectorId));
    }
}
