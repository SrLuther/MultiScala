using MultiScala.Scheduling;

namespace MultiScala.Engine;

/// <summary>
/// Fachada pública do motor. Um único modelo de restrições atende gerar, reotimizar após edição e simular.
/// Puro: sem banco, HTTP ou interface. Nunca altera a entrada.
/// </summary>
public sealed class SchedulingEngine
{
    /// <summary>Gera (ou reotimiza, quando a entrada traz Baseline/FixedCells) a escala do horizonte.</summary>
    public ScheduleResult Generate(ScheduleRequest request, CancellationToken cancellationToken = default)
        => throw new NotImplementedException("Motor em construção.");

    /// <summary>
    /// Reotimização após edição manual: <paramref name="current"/> vira Baseline e as edições viram fixações.
    /// </summary>
    public ScheduleResult Reoptimize(ScheduleRequest request, IReadOnlyList<ScheduledCell> current, IReadOnlyList<CellAssignment> edits, CancellationToken cancellationToken = default)
        => throw new NotImplementedException("Motor em construção.");

    /// <summary>Simulação sobre uma cópia: nunca altera o publicado nem o rascunho de origem.</summary>
    public ScheduleResult Simulate(ScheduleRequest request, IReadOnlyList<ScheduledCell> current, StaffingOverride need, CancellationToken cancellationToken = default)
        => throw new NotImplementedException("Motor em construção.");

    /// <summary>Pré-verificação de configuração (rápida, sem solver).</summary>
    public IReadOnlyList<Diagnostic> PreCheck(ScheduleRequest request)
        => throw new NotImplementedException("Motor em construção.");

    /// <summary>Sugere a disposição dos grupos no mês e verifica a viabilidade da cobertura.</summary>
    public GroupRotationSuggestion SuggestGroupShifts(GroupRotationRequest request)
        => throw new NotImplementedException("Motor em construção.");
}
