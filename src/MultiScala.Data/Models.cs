using MultiScala.Scheduling;

namespace MultiScala.Data;

public enum ScheduleStatus { Rascunho, Publicada }

public sealed record SectorRow(long Id, string Name, int SundayHeadcount, int? MaxSimultaneousVacations, AlternationMode Alternation, IReadOnlyList<long> RotationOrder);
public sealed record ShiftRow(long Id, long SectorId, string Name, int MinCoverage, int SortOrder);
public sealed record GroupRow(long Id, long SectorId, string Name, int SortOrder);
public sealed record TeamRow(long Id, long SectorId, string Name, int SortOrder);
public sealed record EmployeeRow(long Id, long SectorId, string Name, string? Role, long? GroupId, long? SundayTeamId, DateOnly RetroWeekStart, DayOfWeek RetroDay, bool Active);
public sealed record SpecialAbsenceTypeRow(long Id, string Name, int DaysGranted);
public sealed record AbsenceRow(long Id, long EmployeeId, DateOnly Start, DateOnly End, AbsenceKind Kind, string? Label);
public sealed record SpecialDayRow(long Id, DateOnly Date, string Name, HolidayMode Mode, long? SectorId, int? ReducedHeadcount, string Source);
public sealed record PairRuleRow(long Id, PairRuleKind Kind, long EmployeeA, long EmployeeB);
public sealed record ExceptionRow(long Id, int Year, int Month, string RuleCode, long? EmployeeId, DateOnly? Date, long? SectorId, string Justification, string User, DateTime CreatedAt);
public sealed record ScheduleRow(long Id, int Year, int Month, ScheduleStatus Status, DateTime CreatedAt, DateTime UpdatedAt, DateTime? PublishedAt);
public sealed record SectorStateRow(long SectorId, long? LastSundayTeamId, IReadOnlyList<long> LastReducedHolidayWorkers);
public sealed record EmployeeStateRow(long EmployeeId, int ConsecutiveWorkDays, int ConsecutiveSundays, int RecentSundays, int RecentSaturdaysOff, int ExtraSundaysOwed);
/// <summary>Como foi um dia do mês anterior, informado no ajuste inicial (antes da primeira escala).</summary>
public enum InitialDayKind { Trabalho, Folga, FolgaRetroativa, Ferias, Licenca, Afastamento, AusenciaEspecial }
public sealed record InitialDayRow(long EmployeeId, DateOnly Date, InitialDayKind Kind);
public sealed record AuditRow(long Id, DateTime At, string User, string Action, string Details);

/// <summary>Escala gravada: cabeçalho, células e o que foi realmente cumprido (quando difere do planejado).</summary>
public sealed record ScheduleData(ScheduleRow Header, IReadOnlyList<ScheduledCell> Cells, IReadOnlyDictionary<(string EmployeeId, DateOnly Date), DayKind> Realized)
{
    /// <summary>Tipo de dia efetivo: o realizado substitui o planejado.</summary>
    public DayKind EffectiveKind(ScheduledCell c) => Realized.TryGetValue((c.EmployeeId, c.Date), out var k) ? k : c.Kind;
}
