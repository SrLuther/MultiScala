namespace MultiScala.Scheduling;

// Contrato fixo entre motor, validador e integração. Regras: docs/motor/REGRAS_FORMAIS.md.
// Nenhuma dependência de banco, HTTP ou interface.

/// <summary>
/// FolgaFeriado: quem não trabalha num feriado com equipe reduzida (segunda a sábado) com a política
/// "feriado é descanso a mais" ligada — descanso extra, não conta nas folgas da semana.
/// </summary>
public enum DayKind { Trabalho, Folga, FolgaRetroativa, Fechado, Ausencia, FolgaFeriado }

public enum AbsenceKind { Ferias, Licenca, Afastamento, AusenciaEspecial }

public enum HolidayMode { ExpedienteNormal, EquipeReduzida, SemExpediente }

public enum PairRuleKind { NaoFolgamMesmoDia, NaoTrabalhamMesmoTurno, TrabalhamJuntas }

public enum RuleLevel { Sistema = 1, Politica = 2, Preferencia = 3 }

public enum DiagnosticSeverity { Info, Aviso, Erro }

public enum ResultStatus
{
    /// <summary>Escala encontrada (o validador independente ainda deve aprová-la).</summary>
    Solucionado,
    /// <summary>Configuração incompatível detectada antes de gerar ou inviabilidade provada pelo solver.</summary>
    Inviavel,
    /// <summary>Tempo esgotado sem solução; inviabilidade NÃO provada.</summary>
    TempoEsgotado,
    /// <summary>Dados de entrada inconsistentes (referências quebradas etc.).</summary>
    ConfiguracaoInvalida,
    /// <summary>Erro do programa. Nenhum rascunho deve ser salvo.</summary>
    FalhaInterna
}

[Flags]
public enum CellFlags
{
    None = 0,
    Fixada = 1,
    ForaDoMes = 2,
    DomingoExtraCobertura = 4,
    ExcecaoAutorizada = 8,
    PrePlanejada = 16
}

public sealed record ShiftInput(string Id, string Name, int MinCoverage);

/// <summary>Grupo operacional. <see cref="ShiftId"/> é o turno que o grupo ocupa no mês inteiro.</summary>
public sealed record GroupInput(string Id, string Name, string ShiftId);

public sealed record SundayTeamInput(string Id, string Name, int Order);

public sealed record SectorInput(
    string Id,
    string Name,
    IReadOnlyList<ShiftInput> Shifts,
    IReadOnlyList<GroupInput> Groups,
    IReadOnlyList<SundayTeamInput> SundayTeams,
    int SundayHeadcount,
    int? MaxSimultaneousVacations = null);

public sealed record EmployeeInput(
    string Id,
    string Name,
    string SectorId,
    string GroupId,
    string? SundayTeamId,
    DateOnly RetroReferenceWeekStart,
    DayOfWeek RetroReferenceDay,
    string? Role = null);

public sealed record AbsenceInput(string Id, string EmployeeId, DateOnly Start, DateOnly End, AbsenceKind Kind, string? Label = null);

/// <summary>Feriado ou dia fechado. SectorId nulo = todos os setores.</summary>
public sealed record SpecialDayInput(DateOnly Date, string Name, HolidayMode Mode, string? SectorId = null, int? ReducedHeadcount = null);

public sealed record PolicySettings(
    bool ClosedDayIsExtraRest = true,
    bool PartialWeekKeepsTwoRests = true,
    bool BalanceRestsAcrossShifts = true,
    bool EnforceSundayTeamRotation = true,
    int? MaxConsecutiveWorkDays = null,
    int? MaxConsecutiveSundays = null,
    // Preferência (nível 3): o motor evita passar deste número de dias seguidos e só o faz quando
    // não houver outra forma de fechar a escala; o limite rígido continua sendo MaxConsecutiveWorkDays.
    int? PreferredConsecutiveWorkDays = null);

public sealed record PairRuleInput(string Id, PairRuleKind Kind, string EmployeeA, string EmployeeB);

public sealed record CellAssignment(string EmployeeId, DateOnly Date, DayKind Kind);

/// <summary>Simulação: quantidade exata de pessoas trabalhando no setor naquela data.</summary>
public sealed record StaffingOverride(string SectorId, DateOnly Date, int ExactHeadcount);

public sealed record AuthorizedException(string RuleCode, string? EmployeeId, DateOnly? Date, string? SectorId, string Justification);

public sealed record SectorContinuity(string SectorId, string? LastSundayTeamId, IReadOnlyList<string> LastReducedHolidayWorkers);

public sealed record EmployeeContinuity(
    string EmployeeId,
    int ConsecutiveWorkDaysBeforeStart = 0,
    int ConsecutiveSundaysWorkedBeforeStart = 0,
    int RecentSundaysWorked = 0,
    int RecentSaturdaysOff = 0,
    int ExtraSundaysOwed = 0);

public sealed record ContinuityState(IReadOnlyList<SectorContinuity> Sectors, IReadOnlyList<EmployeeContinuity> Employees)
{
    public static ContinuityState Empty { get; } = new([], []);
}

public sealed record SolveOptions(int TimeLimitSeconds = 10, bool ExplainInfeasibility = true, int? RandomSeed = null);

public sealed record ScheduleRequest(
    int Year,
    int Month,
    IReadOnlyList<SectorInput> Sectors,
    IReadOnlyList<EmployeeInput> Employees,
    IReadOnlyList<AbsenceInput> Absences,
    IReadOnlyList<SpecialDayInput> SpecialDays,
    PolicySettings Policies,
    IReadOnlyList<PairRuleInput> PairRules,
    IReadOnlyList<CellAssignment> FixedCells,
    IReadOnlyList<CellAssignment> Baseline,
    IReadOnlyList<StaffingOverride> StaffingOverrides,
    IReadOnlyList<AuthorizedException> AuthorizedExceptions,
    ContinuityState Continuity,
    SolveOptions Options)
{
    public ScheduleHorizon Horizon => ScheduleHorizon.For(Year, Month);
}

public sealed record ScheduledCell(string EmployeeId, DateOnly Date, DayKind Kind, string? ShiftId, CellFlags Flags = CellFlags.None, string? Note = null);

public sealed record WeeklyTarget(
    string EmployeeId,
    DateOnly WeekStart,
    int OpenDays,
    int ClosedDays,
    int AbsentDays,
    int RestsRequired,
    DateOnly RetroDate,
    string Explanation);

public sealed record Diagnostic(
    DiagnosticSeverity Severity,
    string RuleCode,
    RuleLevel Level,
    string Message,
    string? EmployeeId = null,
    DateOnly? Date = null,
    string? SectorId = null,
    string? Suggestion = null,
    string? ConfigTarget = null);

public sealed record CellChange(string EmployeeId, DateOnly Date, DayKind? Before, DayKind After);

public sealed record SolveStatistics(long ElapsedMilliseconds, string SolverStatus, double? Objective, int Variables);

public sealed record ScheduleResult(
    ResultStatus Status,
    DateOnly HorizonStart,
    DateOnly HorizonEnd,
    IReadOnlyList<ScheduledCell> Cells,
    IReadOnlyList<WeeklyTarget> WeeklyTargets,
    IReadOnlyList<Diagnostic> Diagnostics,
    IReadOnlyList<CellChange> Changes,
    SolveStatistics Statistics);

// ---- Validador independente ----

public sealed record Violation(string RuleCode, RuleLevel Level, string Message, string? EmployeeId, DateOnly? Date, string? SectorId, bool Authorized);

/// <summary>IsValid = nenhuma violação de nível 1 e nenhuma de nível 2 sem autorização.</summary>
public sealed record ValidationReport(bool IsValid, IReadOnlyList<Violation> Violations);

// ---- Alternância mensal de grupos ----

public enum AlternationMode { Fixa, Rotativa }

/// <param name="Sector">Setor com os grupos no turno do MÊS ANTERIOR.</param>
/// <param name="RotationOrder">Ordem do rodízio entre turnos (ids). Vazio = ordem de Shifts.</param>
public sealed record GroupRotationRequest(
    int Year,
    int Month,
    SectorInput Sector,
    AlternationMode Mode,
    IReadOnlyList<string> RotationOrder,
    IReadOnlyList<EmployeeInput> Employees,
    IReadOnlyList<AbsenceInput> Absences,
    IReadOnlyList<SpecialDayInput> SpecialDays);

/// <summary>Sugestão para o mês; nunca aplicada sem confirmação do administrador.</summary>
public sealed record GroupRotationSuggestion(
    IReadOnlyList<GroupInput> Groups,
    bool Viable,
    IReadOnlyList<Diagnostic> Warnings,
    IReadOnlyList<string> Alternatives);

/// <summary>Semanas completas (domingo a sábado) que cobrem o mês.</summary>
public readonly record struct ScheduleHorizon(int Year, int Month, DateOnly Start, DateOnly End)
{
    public static ScheduleHorizon For(int year, int month)
    {
        var first = new DateOnly(year, month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        return new(year, month, first.AddDays(-(int)first.DayOfWeek), last.AddDays(6 - (int)last.DayOfWeek));
    }

    public IEnumerable<DateOnly> Days()
    {
        for (var d = Start; d <= End; d = d.AddDays(1)) yield return d;
    }

    public IEnumerable<DateOnly> WeekStarts()
    {
        for (var d = Start; d <= End; d = d.AddDays(7)) yield return d;
    }

    public bool InMonth(DateOnly d) => d.Year == Year && d.Month == Month;
}
