using System.Net;

namespace MultiScala.Desktop;

internal sealed record ApiStatus(bool Configured, string Version, string? PublicUrl = null, int? PublicPort = null);
internal sealed record DatabaseSchemaVersionDto(int DatabaseSchemaVersion);
internal sealed record NetworkInfoDto(bool DualListenerEnabled, IReadOnlyList<string>? PublicUrls, int PublicPort, IReadOnlyList<string>? Bindings);
internal sealed record UserDto(string Id, string Username, string Role);
internal sealed record DepartmentDto(string Id, string Name, bool Active, int? ContractWeeklyMinutes = null);
internal sealed record EmployeeDto(string Id, string Name, string? DepartmentId, string? DepartmentName, int WeeklyMinutes, bool Active, string? GroupId = null, string? SubgroupId = null, int? ContractWeeklyMinutes = null, string? EmploymentStartDate = null, string? EmploymentEndDate = null, string? SundayGroupId = null, string? SundayGroupName = null);
internal sealed record ScheduleSummaryDto(string Id, int Year, int Month, string? DepartmentId, string? DepartmentName, string Status, string CreatedAt);
internal sealed record ScheduleEntryDto(string Id, string EmployeeId, string EmployeeName, string Date, string Status, string? StartTime = null, string? BreakStartTime = null, string? BreakEndTime = null, string? EndTime = null, int? BreakMinutes = null, int? ScheduledMinutes = null, bool IsLocked = false, string ShiftId = "default", bool IsManualAnchor = false, string? CategoryAbbreviation = null, string? CategoryColor = null);
internal sealed record ScheduleHolidayDto(string Date, string? Name, string? Kind);
internal sealed record ScheduleDto(string Id, int Year, int Month, string? DepartmentId, string? DepartmentName, string Status, string CreatedAt, IReadOnlyList<ScheduleEntryDto> Entries, string? SourceScheduleId = null);
internal sealed record ScheduleValidationIssue(string Code, string Severity, string Message, string? EmployeeId = null, string? Date = null);
internal sealed record ScheduleValidationDto(bool IsValid, int CheckedCompleteWeeks, int BoundaryWeeksNotFullyEvaluated, string Scope, IReadOnlyList<ScheduleValidationIssue> Issues, IReadOnlyList<EmployeeScheduleMetricsDto>? EmployeeMetrics = null);
internal sealed record EmployeeScheduleMetricsDto(string EmployeeId, string EmployeeName, int MinutesScheduledInMonth, int MinutesContractedPerWeek, int MinutesDifferenceFromMonthEstimate, int WorkDays, int OffDays, int SundaysWorked, int HolidaysWorked, int VacationDays, int SpecialOccurrenceDays, int MinimumRestMinutesObserved = 0, int? MinimumDailyRestMinutes = null, int? WeeklyRestMinutes = null, int MaximumDailyMinutes = 0, int MaximumWeeklyMinutes = 0);
internal sealed record SetupRequest(string MasterName, string Password, string CompanyName, string? DatabasePath);
internal sealed record DatabasePathRequest(string DatabasePath);
internal sealed record DatabaseInspectionDto(bool Valid, bool Configured, int UserVersion, string? Reason = null);
internal sealed record DatabaseSelectionDto(bool Selected, bool Configured, int UserVersion);
internal sealed record LoginRequest(string Username, string Password);
internal sealed record DepartmentRequest(string Name, int? ContractWeeklyMinutes = null);
internal sealed record DepartmentUpdate(string Name, bool Active, int? ContractWeeklyMinutes = null);
internal sealed record EmployeeRequest(string Name, string? DepartmentId, int? WeeklyMinutes, string? GroupId = null, string? SubgroupId = null, int? ContractWeeklyMinutes = null, string? EmploymentStartDate = null, string? EmploymentEndDate = null, string? SundayGroupId = null);
internal sealed record EmployeeUpdate(string Name, string? DepartmentId, int WeeklyMinutes, bool Active, string? GroupId = null, string? SubgroupId = null, int? ContractWeeklyMinutes = null, string? EmploymentStartDate = null, string? EmploymentEndDate = null, string? SundayGroupId = null);
internal sealed record EmployeeHoursExceptionDto(string EmployeeId, string Date, int WeeklyMinutes);
internal sealed record EmployeeHoursExceptionRequest(int WeeklyMinutes);
internal sealed record EmployeeConstraintDto(string Id, string EmployeeId, string RelatedEmployeeId, string Kind);
internal sealed record EmployeeConstraintRequest(string EmployeeId, string RelatedEmployeeId, string Kind);
internal sealed record RetroactiveRestDto(string EmployeeId, bool Enabled, int ReferenceDay, string ReferenceWeekStart, string? EffectiveFrom, string? EffectiveThrough, string UpdatedAt);
internal sealed record RetroactiveRestRequest(bool Enabled, int ReferenceDay, string ReferenceWeekStart, string? EffectiveFrom = null, string? EffectiveThrough = null);
internal sealed record GenerateScheduleRequest(int Year, int Month, string? DepartmentId, int PatternOffset = 0);
internal sealed record ScheduleEntryUpdate(string Status, string? ShiftId = null);
internal sealed record ScheduleEntryLockUpdate(bool IsLocked);
internal sealed record ScheduleProposalRequest(int PatternOffset = 0);
internal sealed record SchedulingConfigDto(int WeeklyMinutes, int DaysOffPerWeek, int TargetWorkMinutesPerShift, int? SundayStaffing, int? MaxConsecutiveWorkDays, IReadOnlyList<DailyStaffingDto> DailyStaffing, IReadOnlyList<ShiftRuleDto> Shifts, IReadOnlyList<ShiftExceptionDto>? ShiftExceptions = null, IReadOnlyList<RestDayRuleDto>? RestDayRules = null, bool StrictSundayRotation = false);
internal sealed record DailyStaffingDto(string? Date, int RequiredWorkers, string? DepartmentId = null, string? GroupId = null, string? SubgroupId = null, string? ShiftId = null, int? MaximumWorkers = null, int? DayOfWeek = null);
internal sealed record RestDayRuleDto(int DayOfWeek, int MaximumOff, string? DepartmentId = null, string? GroupId = null, string? SubgroupId = null, int? MinimumOff = null, string? ShiftId = null);
internal sealed record ShiftRuleDto(int DayOfWeek, string StartTime, string EndTime, int BreakMinutes, string? BreakStartTime = null, string? BreakEndTime = null, string ShiftId = "default", string? Name = null);
internal sealed record ShiftExceptionDto(string Date, string StartTime, string EndTime, int BreakMinutes, string? BreakStartTime = null, string? BreakEndTime = null, string ShiftId = "default", string? Name = null);
internal sealed record SchedulingConfigUpdate(int WeeklyMinutes, int DaysOffPerWeek, int TargetWorkMinutesPerShift, int? SundayStaffing, int? MaxConsecutiveWorkDays, IReadOnlyList<DailyStaffingDto>? DailyStaffing, IReadOnlyList<ShiftRuleDto>? Shifts, IReadOnlyList<ShiftExceptionDto>? ShiftExceptions = null, IReadOnlyList<RestDayRuleDto>? RestDayRules = null, bool StrictSundayRotation = false);
internal sealed record WorkGroupDto(string Id, string Name, string DepartmentId, int? MinStaff, int? MaxStaff, bool MonthlyInvert, string? ShiftId = null, string? AlternateShiftId = null, int? ContractWeeklyMinutes = null, bool SyncSchedules = false);
internal sealed record WorkGroupRequest(string Name, string DepartmentId, int? MinStaff, int? MaxStaff, bool MonthlyInvert, string? ShiftId = null, string? AlternateShiftId = null, int? ContractWeeklyMinutes = null, bool SyncSchedules = false);
internal sealed record SubgroupDto(string Id, string Name, string GroupId, int? MinStaff, int? MaxStaff, bool SyncSunday = false);
internal sealed record SubgroupRequest(string Name, int? MinStaff, int? MaxStaff, bool SyncSunday = false);
internal sealed record SundayGroupDto(string Id, string Name, string DepartmentId, int? SundayWorkers);
internal sealed record SundayGroupRequest(string Name, string? DepartmentId = null, int? SundayWorkers = null);
internal sealed record AvailabilityDto(string Id, string EmployeeId, string StartDate, string EndDate, string Kind, bool BlocksWork, string? PublicNote, string? CategoryId = null, string? CategoryName = null, string? PrivateAdminNote = null);
internal sealed record AvailabilityRequest(string EmployeeId, string StartDate, string EndDate, string Kind, bool BlocksWork, string? PublicNote, string? CategoryId = null, string? PrivateAdminNote = null);
internal sealed record AbsenceCategoryDto(string Id, string Name, string Abbreviation, string Description, string Color, bool IsActive, bool BlocksWork, bool CountsAsOrdinaryDayOff, bool IncludedInScheduledHours, bool AffectsRotation, bool PubliclyVisible, string? PublicNote, string? PrivateAdminNote);
internal sealed record AbsenceCategoryRequest(string Name, string Abbreviation, string Description, string Color, bool IsActive, bool BlocksWork, bool CountsAsOrdinaryDayOff, bool IncludedInScheduledHours, bool AffectsRotation, bool PubliclyVisible, string? PublicNote = null, string? PrivateAdminNote = null);
internal sealed record HolidayDto(string Id, string Date, string Name, string Kind, bool WorkAllowed, string? DepartmentId = null, string? DepartmentName = null, bool IsActive = true, int? RequiredWorkers = null, int? MaximumWorkers = null, string? SpecialStartTime = null, string? SpecialEndTime = null, int? SpecialBreakMinutes = null);
internal sealed record HolidayRequest(string Date, string Name, string Kind, bool WorkAllowed, string? DepartmentId = null, bool IsActive = true, int? RequiredWorkers = null, int? MaximumWorkers = null, string? SpecialStartTime = null, string? SpecialEndTime = null, int? SpecialBreakMinutes = null);
internal sealed record HolidayCatalogImportRequest(int Year);
internal sealed record HolidayCatalogImportResult(int Year, int AddedCount, int SkippedCount);
internal sealed record AuditEventDto(string Id, string? UserId, string? Username, string EventType, string? EntityId, string CreatedAt, string Details);
internal sealed record CompanyDto(string CompanyName, string? LogoUrl = null);
internal sealed record CompanyUpdateRequest(string CompanyName);
internal sealed record AdminAccountDto(string Id, string Username, bool Active, string CreatedAt);
internal sealed record AdminAccountRequest(string Username, string Password);
internal sealed record AdminAccountStatusUpdate(bool Active);
internal sealed record AdminPasswordUpdate(string NewPassword);
internal sealed record BackupInfoDto(string Id, DateTimeOffset CreatedAtUtc, long SizeBytes);
internal sealed record BackupVerifyDto(bool IsValid, string Result);
internal sealed record BackupRestoreChallengeDto(string Challenge, DateTimeOffset ExpiresAt);
internal sealed record BackupRestoreRequest(string Challenge);
internal sealed record BackupRestoreDto(bool Restored, string PreRestoreBackupId);

internal sealed class ApiException(HttpStatusCode statusCode, string message) : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}

internal sealed record ServerConnection(Uri AdminBaseUri, Uri PublicBaseUri, bool IsOwnedProcess);

