using System.Diagnostics;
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
    {
        var sw = Stopwatch.StartNew();
        var horizon = request.Horizon;
        try
        {
            var p = new Prepared(request);
            if (p.InputErrors.Count > 0)
                return Empty(ResultStatus.ConfiguracaoInvalida, horizon, [.. p.InputErrors, .. p.Notes], [], sw, "NotStarted");

            var targets = p.AllTargets.OrderBy(t => t.EmployeeId, StringComparer.Ordinal).ThenBy(t => t.WeekStart).ToList();
            var pre = PreChecker.Run(p);
            var diags = new List<Diagnostic>(p.Notes);
            diags.AddRange(pre);
            if (pre.Any(d => d.Severity == DiagnosticSeverity.Erro))
                return Empty(ResultStatus.Inviavel, horizon, diags, targets, sw, "PreCheck");

            var cells = new List<ScheduledCell>();
            var worst = ResultStatus.Solucionado;
            var solverStatus = new List<string>();
            double objective = 0; var anyObjective = false; var vars = 0;
            foreach (var s in p.Sectors.Values.Where(s => p.EmployeesBySector[s.Id].Count > 0))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var outcome = new SectorModel(p, s).Solve(request.Options, cancellationToken);
                diags.AddRange(outcome.Diagnostics);
                cells.AddRange(outcome.Cells);
                solverStatus.Add($"{s.Name}:{outcome.SolverStatus}");
                vars += outcome.Variables;
                if (outcome.Objective is double o) { objective += o; anyObjective = true; }
                worst = Worse(worst, outcome.Status);
            }
            if (worst == ResultStatus.FalhaInterna) cells.Clear();
            if (worst is ResultStatus.Solucionado or ResultStatus.TempoEsgotado) diags.AddRange(LongStreaks(p, cells));
            var changes = Diff(p, cells);
            if (worst == ResultStatus.Solucionado && p.Pins.Count > 0 && changes.Count > 0)
                diags.Add(ChangesSummary(p, changes));
            return new ScheduleResult(worst, horizon.Start, horizon.End, cells, targets, diags, changes,
                new SolveStatistics(sw.ElapsedMilliseconds, string.Join("; ", solverStatus), anyObjective ? objective : null, vars));
        }
        catch (OperationCanceledException)
        {
            return Empty(ResultStatus.TempoEsgotado, horizon,
                [new(DiagnosticSeverity.Erro, RuleCodes.TempoEsgotado, RuleLevel.Preferencia, "A geração foi cancelada antes de terminar. Isso não prova que seja impossível.", ConfigTarget: "gerar")], [], sw, "Cancelled");
        }
        catch (Exception ex)
        {
            Trace.TraceError("MultiScala.Engine falha interna: {0}", ex);
            return Empty(ResultStatus.FalhaInterna, horizon,
                [new(DiagnosticSeverity.Erro, RuleCodes.FalhaInterna, RuleLevel.Sistema,
                    $"Falha interna do motor: {ex.GetType().Name}: {ex.Message}. Nenhum rascunho foi salvo.", Suggestion: "Tente novamente; se persistir, envie o registro técnico ao suporte.")], [], sw, "Exception");
        }
    }

    /// <summary>
    /// Reotimização após edição manual: <paramref name="current"/> vira Baseline e as edições viram fixações
    /// (a alteração do administrador é uma ordem). Muda o mínimo possível, primeiro na mesma semana.
    /// </summary>
    public ScheduleResult Reoptimize(ScheduleRequest request, IReadOnlyList<ScheduledCell> current, IReadOnlyList<CellAssignment> edits, CancellationToken cancellationToken = default)
    {
        var editKeys = edits.Select(e => (e.EmployeeId, e.Date)).ToHashSet();
        var fixedCells = request.FixedCells.Where(f => !editKeys.Contains((f.EmployeeId, f.Date))).Concat(edits).ToList();
        var baseline = current.Select(c => new CellAssignment(c.EmployeeId, c.Date, c.Kind)).ToList();
        return Generate(request with { FixedCells = fixedCells, Baseline = baseline }, cancellationToken);
    }

    /// <summary>Simulação sobre uma cópia: nunca altera o publicado nem o rascunho de origem.</summary>
    public ScheduleResult Simulate(ScheduleRequest request, IReadOnlyList<ScheduledCell> current, StaffingOverride need, CancellationToken cancellationToken = default)
    {
        var baseline = current.Select(c => new CellAssignment(c.EmployeeId, c.Date, c.Kind)).ToList();
        var overrides = request.StaffingOverrides.Where(o => !(o.SectorId == need.SectorId && o.Date == need.Date)).Append(need).ToList();
        var result = Generate(request with { Baseline = baseline, StaffingOverrides = overrides }, cancellationToken);
        if (result.Status != ResultStatus.Solucionado) return result;
        var p = new Prepared(request);
        var sector = p.Sectors.GetValueOrDefault(need.SectorId)?.Name ?? need.SectorId;
        var weeks = result.Changes.Select(c => RetroCycle.WeekStart(c.Date)).Distinct().Count();
        var explanation = result.Changes.Count == 0
            ? $"A escala atual já tem {need.ExactHeadcount} pessoa(s) no setor {sector} em {Text.DD(need.Date)}; nada precisa mudar."
            : $"Proposta para ter exatamente {need.ExactHeadcount} pessoa(s) no setor {sector} em {Text.DD(need.Date)}: {result.Changes.Count} célula(s) mudam em {weeks} semana(s). " +
              "É a opção com menos mudanças que respeita todas as regras ativas; nada foi aplicado.";
        return result with { Diagnostics = [.. result.Diagnostics, new(DiagnosticSeverity.Info, RuleCodes.AjusteSimulado, RuleLevel.Politica, explanation, Date: need.Date, SectorId: need.SectorId, ConfigTarget: "gerar")] };
    }

    /// <summary>Pré-verificação de configuração (rápida, sem solver).</summary>
    public IReadOnlyList<Diagnostic> PreCheck(ScheduleRequest request)
    {
        try
        {
            var p = new Prepared(request);
            return p.InputErrors.Count > 0 ? [.. p.InputErrors, .. p.Notes] : [.. p.Notes, .. PreChecker.Run(p)];
        }
        catch (Exception ex)
        {
            return [new(DiagnosticSeverity.Erro, RuleCodes.FalhaInterna, RuleLevel.Sistema, $"Falha interna na verificação: {ex.Message}")];
        }
    }

    /// <summary>Sugere a disposição dos grupos no mês e verifica a viabilidade da cobertura.</summary>
    public GroupRotationSuggestion SuggestGroupShifts(GroupRotationRequest request) => GroupRotationPlanner.Suggest(request);

    private static ScheduleResult Empty(ResultStatus status, ScheduleHorizon h, List<Diagnostic> diags, List<WeeklyTarget> targets, Stopwatch sw, string solver)
        => new(status, h.Start, h.End, [], targets, diags, [], new SolveStatistics(sw.ElapsedMilliseconds, solver, null, 0));

    private static ResultStatus Worse(ResultStatus a, ResultStatus b)
    {
        static int Rank(ResultStatus s) => s switch
        {
            ResultStatus.Solucionado => 0,
            ResultStatus.TempoEsgotado => 1,
            ResultStatus.Inviavel => 2,
            ResultStatus.ConfiguracaoInvalida => 3,
            _ => 4
        };
        return Rank(b) > Rank(a) ? b : a;
    }

    private static List<CellChange> Diff(Prepared p, List<ScheduledCell> cells)
    {
        if (p.Baseline.Count == 0) return [];
        static bool Work(DayKind k) => k == DayKind.Trabalho;
        var list = new List<CellChange>();
        foreach (var c in cells)
            if (p.Baseline.TryGetValue((c.EmployeeId, c.Date), out var b) && (Work(b.Kind) != Work(c.Kind) || (b.Kind is DayKind.Ausencia or DayKind.Fechado) != (c.Kind is DayKind.Ausencia or DayKind.Fechado)))
                list.Add(new CellChange(c.EmployeeId, c.Date, b.Kind, c.Kind));
        return list;
    }

    /// <summary>Avisa cada sequência acima do número preferido de dias seguidos (preferência de nível 3).</summary>
    private static IEnumerable<Diagnostic> LongStreaks(Prepared p, List<ScheduledCell> cells)
    {
        if (p.Request.Policies.PreferredConsecutiveWorkDays is not int pref || pref <= 0) yield break;
        foreach (var g in cells.GroupBy(c => c.EmployeeId))
        {
            var run = p.EmployeeContinuity.GetValueOrDefault(g.Key)?.ConsecutiveWorkDaysBeforeStart ?? 0;
            DateOnly? first = run > 0 ? p.Horizon.Start.AddDays(-run) : null;
            var ordered = g.OrderBy(c => c.Date).ToList();
            for (var i = 0; i <= ordered.Count; i++)
            {
                var works = i < ordered.Count && ordered[i].Kind == DayKind.Trabalho;
                if (works) { first ??= ordered[i].Date; run++; continue; }
                if (run > pref && first is { } f)
                {
                    var last = ordered[i - 1].Date;
                    var sector = p.Employees.GetValueOrDefault(g.Key)?.SectorId;
                    yield return new Diagnostic(DiagnosticSeverity.Aviso, RuleCodes.DiasSeguidosAcimaPreferido, RuleLevel.Preferencia,
                        $"{p.Name(g.Key)} trabalha {run} dias seguidos ({Text.D(f)} a {Text.D(last)}), acima do preferido ({pref}). " +
                        "O motor só faz isso quando não há outra forma de fechar a escala (por exemplo, na virada da folga retroativa de segunda para sábado).",
                        g.Key, f, sector, "Se preferir evitar, ajuste a equipe de domingo ou a cobertura do turno, ou edite a célula e reorganize.", "politicas");
                }
                run = 0; first = null;
            }
        }
    }

    private static Diagnostic ChangesSummary(Prepared p, List<CellChange> changes)
    {
        var weeks = changes.GroupBy(c => RetroCycle.WeekStart(c.Date)).OrderBy(g => g.Key)
            .Select(g => $"semana de {Text.D(g.Key)}: " + string.Join(", ", g.Select(c => $"{p.Name(c.EmployeeId)} {Text.D(c.Date)} → {Label(c.After)}")));
        return new(DiagnosticSeverity.Info, RuleCodes.AlteracaoAdmin, RuleLevel.Politica,
            $"Para cumprir sua alteração, {changes.Count} célula(s) mudaram — " + string.Join("; ", weeks) + ".", ConfigTarget: "gerar");
    }

    internal static string Label(DayKind k) => k switch
    {
        DayKind.Trabalho => "trabalho",
        DayKind.Folga => "folga",
        DayKind.FolgaRetroativa => "folga retroativa",
        DayKind.Fechado => "sem expediente",
        DayKind.FolgaFeriado => "folga do feriado",
        _ => "ausência"
    };
}
