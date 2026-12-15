using MultiScala.Scheduling;

namespace MultiScala.Validation;

/// <summary>Validador independente: reconfere uma escala contra todas as regras ativas (docs/motor/REGRAS_FORMAIS.md).</summary>
public static class ScheduleValidator
{
    public static ValidationReport Validate(ScheduleRequest request, IReadOnlyList<ScheduledCell> cells)
        => throw new NotImplementedException("Validador em construção.");
}
