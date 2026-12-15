using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MultiScala.Infrastructure.Pdf;

namespace MultiScala.Desktop;

internal sealed record FileInventoryEntryDto(string Path, string Category, bool Exists, long? SizeBytes, DateTimeOffset? LastModifiedUtc);
internal sealed record FileInventoryErrorDto(string Path, string Category, string Message);
internal sealed record SystemFileInventoryDto(string DatabasePath, DateTimeOffset GeneratedAtUtc, IReadOnlyList<FileInventoryEntryDto> Files, IReadOnlyList<FileInventoryErrorDto> Errors);

internal sealed class AdminApiClient : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http;

    public AdminApiClient(Uri baseAddress)
    {
        var cookies = new CookieContainer();
        var handler = new HttpClientHandler { CookieContainer = cookies, UseCookies = true };
        _http = new HttpClient(handler) { BaseAddress = EnsureSlash(baseAddress), Timeout = TimeSpan.FromSeconds(15) };
    }

    public async Task<ApiStatus> GetStatusAsync(CancellationToken cancellationToken = default) =>
        await GetAsync<ApiStatus>("api/status", cancellationToken);

    public async Task<DatabaseSchemaVersionDto> GetDatabaseSchemaVersionAsync(CancellationToken cancellationToken = default) =>
        await GetAsync<DatabaseSchemaVersionDto>("api/admin/database/schema-version", cancellationToken);

    public async Task<UserDto> SetupAsync(SetupRequest request, CancellationToken cancellationToken = default)
    {
        var result = await PostAsync<SetupRequest, SetupResult>("api/setup", request, cancellationToken);
        return result.User ?? throw new InvalidOperationException("O servidor não retornou a conta Master recém-criada.");
    }

    public Task<DatabaseInspectionDto> InspectSetupDatabaseAsync(string databasePath, CancellationToken cancellationToken = default) =>
        PostAsync<DatabasePathRequest, DatabaseInspectionDto>("api/setup/database/inspect", new DatabasePathRequest(databasePath), cancellationToken);

    public Task<DatabaseSelectionDto> SelectSetupDatabaseAsync(string databasePath, CancellationToken cancellationToken = default) =>
        PostAsync<DatabasePathRequest, DatabaseSelectionDto>("api/setup/database/select", new DatabasePathRequest(databasePath), cancellationToken);

    public Task<DatabaseSelectionDto> SelectMasterDatabaseAsync(string databasePath, CancellationToken cancellationToken = default) =>
        PostAsync<DatabasePathRequest, DatabaseSelectionDto>("api/master/database/select", new DatabasePathRequest(databasePath), cancellationToken);

    public async Task<UserDto> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default) =>
        await PostAsync<LoginRequest, LoginResult>("api/auth/login", request, cancellationToken) is { User: not null } result
            ? result.User
            : throw new InvalidOperationException("O servidor não retornou a conta autenticada.");

    public Task LogoutAsync(CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Post, "api/auth/logout", cancellationToken);

    public async Task<UserDto?> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        using var response = await _http.GetAsync("api/auth/me", cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized) return null;
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<UserDto>(JsonOptions, cancellationToken);
    }

    public Task<IReadOnlyList<DepartmentDto>> GetDepartmentsAsync(CancellationToken cancellationToken = default) =>
        GetAsync<IReadOnlyList<DepartmentDto>>("api/departments", cancellationToken);

    public Task<DepartmentDto> AddDepartmentAsync(string name, int? contractWeeklyMinutes = null, CancellationToken cancellationToken = default) =>
        PostAsync<DepartmentRequest, DepartmentDto>("api/departments", new DepartmentRequest(name, contractWeeklyMinutes), cancellationToken);

    public Task<DepartmentDto> UpdateDepartmentAsync(string id, string name, bool active, int? contractWeeklyMinutes = null, CancellationToken cancellationToken = default) =>
        SendJsonAsync<DepartmentUpdate, DepartmentDto>(HttpMethod.Put, $"api/departments/{Escape(id)}", new DepartmentUpdate(name, active, contractWeeklyMinutes), cancellationToken);

    public Task DeactivateDepartmentAsync(string id, CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Delete, $"api/departments/{Escape(id)}", cancellationToken);

    public async Task<IReadOnlyList<EmployeeDto>> GetEmployeesAsync(string? departmentId = null, CancellationToken cancellationToken = default)
    {
        var path = string.IsNullOrWhiteSpace(departmentId) ? "api/employees" : $"api/employees?departmentId={Escape(departmentId)}";
        return await GetAsync<IReadOnlyList<EmployeeDto>>(path, cancellationToken);
    }

    public Task<EmployeeDto> AddEmployeeAsync(string name, string? departmentId, int? weeklyMinutes, string? groupId = null, string? subgroupId = null, int? contractWeeklyMinutes = null, string? employmentStartDate = null, string? employmentEndDate = null, CancellationToken cancellationToken = default) =>
        PostAsync<EmployeeRequest, EmployeeDto>("api/employees", new EmployeeRequest(name, departmentId, weeklyMinutes, groupId, subgroupId, contractWeeklyMinutes, employmentStartDate, employmentEndDate), cancellationToken);

    public Task<EmployeeDto> UpdateEmployeeAsync(EmployeeDto employee, bool active, CancellationToken cancellationToken = default) =>
        SendJsonAsync<EmployeeUpdate, EmployeeDto>(HttpMethod.Put, $"api/employees/{Escape(employee.Id)}",
            new EmployeeUpdate(employee.Name, employee.DepartmentId, employee.WeeklyMinutes, active, employee.GroupId, employee.SubgroupId,
                employee.ContractWeeklyMinutes, employee.EmploymentStartDate, employee.EmploymentEndDate, employee.SundayGroupId), cancellationToken);

    public Task<EmployeeDto> UpdateEmployeeGroupAsync(string employeeId, EmployeeDto emp, string? groupId, CancellationToken cancellationToken = default) =>
        SendJsonAsync<EmployeeUpdate, EmployeeDto>(HttpMethod.Put, $"api/employees/{Escape(employeeId)}",
            new EmployeeUpdate(emp.Name, emp.DepartmentId, emp.WeeklyMinutes, emp.Active, groupId, emp.SubgroupId,
                emp.ContractWeeklyMinutes, emp.EmploymentStartDate, emp.EmploymentEndDate, emp.SundayGroupId), cancellationToken);

    public Task<EmployeeDto> UpdateEmployeeSundayGroupAsync(string employeeId, EmployeeDto emp, string? sundayGroupId, CancellationToken cancellationToken = default) =>
        SendJsonAsync<EmployeeUpdate, EmployeeDto>(HttpMethod.Put, $"api/employees/{Escape(employeeId)}",
            new EmployeeUpdate(emp.Name, emp.DepartmentId, emp.WeeklyMinutes, emp.Active, emp.GroupId, emp.SubgroupId,
                emp.ContractWeeklyMinutes, emp.EmploymentStartDate, emp.EmploymentEndDate, sundayGroupId), cancellationToken);

    public Task<IReadOnlyList<EmployeeHoursExceptionDto>> GetEmployeeHoursExceptionsAsync(string employeeId, CancellationToken cancellationToken = default) =>
        GetAsync<IReadOnlyList<EmployeeHoursExceptionDto>>($"api/employees/{Escape(employeeId)}/hours-exceptions", cancellationToken);

    public Task<EmployeeHoursExceptionDto> SaveEmployeeHoursExceptionAsync(string employeeId, string date, int weeklyMinutes, CancellationToken cancellationToken = default) =>
        SendJsonAsync<EmployeeHoursExceptionRequest, EmployeeHoursExceptionDto>(HttpMethod.Put,
            $"api/employees/{Escape(employeeId)}/hours-exceptions/{Escape(date)}", new EmployeeHoursExceptionRequest(weeklyMinutes), cancellationToken);

    public Task DeleteEmployeeHoursExceptionAsync(string employeeId, string date, CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Delete, $"api/employees/{Escape(employeeId)}/hours-exceptions/{Escape(date)}", cancellationToken);

    public Task DeactivateEmployeeAsync(string id, CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Delete, $"api/employees/{Escape(id)}", cancellationToken);

    public Task<IReadOnlyList<EmployeeConstraintDto>> GetEmployeeConstraintsAsync(CancellationToken cancellationToken = default) =>
        GetAsync<IReadOnlyList<EmployeeConstraintDto>>("api/employee-constraints", cancellationToken);

    public Task<EmployeeConstraintDto> AddEmployeeConstraintAsync(EmployeeConstraintRequest request, CancellationToken cancellationToken = default) =>
        PostAsync<EmployeeConstraintRequest, EmployeeConstraintDto>("api/employee-constraints", request, cancellationToken);

    public Task DeleteEmployeeConstraintAsync(string id, CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Delete, $"api/employee-constraints/{Escape(id)}", cancellationToken);

    public Task<IReadOnlyList<RetroactiveRestDto>> GetRetroactiveRestConfigsAsync(CancellationToken cancellationToken = default) =>
        GetAsync<IReadOnlyList<RetroactiveRestDto>>("api/retroactive-rest", cancellationToken);

    public Task<RetroactiveRestDto> SaveRetroactiveRestConfigAsync(string employeeId, RetroactiveRestRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<RetroactiveRestRequest, RetroactiveRestDto>(HttpMethod.Put, $"api/retroactive-rest/{Escape(employeeId)}", request, cancellationToken);

    public Task DeleteRetroactiveRestConfigAsync(string employeeId, CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Delete, $"api/retroactive-rest/{Escape(employeeId)}", cancellationToken);

    public Task<SchedulingConfigDto> GetSchedulingConfigAsync(CancellationToken cancellationToken = default) =>
        GetAsync<SchedulingConfigDto>("api/scheduling/config", cancellationToken);

    public Task<SchedulingConfigDto> SaveSchedulingConfigAsync(SchedulingConfigUpdate request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<SchedulingConfigUpdate, SchedulingConfigDto>(HttpMethod.Put, "api/scheduling/config", request, cancellationToken);

    public Task<IReadOnlyList<WorkGroupDto>> GetGroupsAsync(string? departmentId = null, CancellationToken cancellationToken = default) =>
        GetAsync<IReadOnlyList<WorkGroupDto>>(string.IsNullOrWhiteSpace(departmentId) ? "api/groups" : $"api/groups?departmentId={Escape(departmentId)}", cancellationToken);

    public Task<WorkGroupDto> AddGroupAsync(WorkGroupRequest request, CancellationToken cancellationToken = default) =>
        PostAsync<WorkGroupRequest, WorkGroupDto>("api/groups", request, cancellationToken);

    public Task<WorkGroupDto> UpdateGroupAsync(string id, WorkGroupRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<WorkGroupRequest, WorkGroupDto>(HttpMethod.Put, $"api/groups/{Escape(id)}", request, cancellationToken);

    public Task DeleteGroupAsync(string id, CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Delete, $"api/groups/{Escape(id)}", cancellationToken);

    public Task<IReadOnlyList<SubgroupDto>> GetSubgroupsAsync(string groupId, CancellationToken cancellationToken = default) =>
        GetAsync<IReadOnlyList<SubgroupDto>>($"api/groups/{Escape(groupId)}/subgroups", cancellationToken);

    public Task<SubgroupDto> AddSubgroupAsync(string groupId, SubgroupRequest request, CancellationToken cancellationToken = default) =>
        PostAsync<SubgroupRequest, SubgroupDto>($"api/groups/{Escape(groupId)}/subgroups", request, cancellationToken);

    public Task<SubgroupDto> UpdateSubgroupAsync(string id, SubgroupRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<SubgroupRequest, SubgroupDto>(HttpMethod.Put, $"api/subgroups/{Escape(id)}", request, cancellationToken);

    public Task DeleteSubgroupAsync(string id, CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Delete, $"api/subgroups/{Escape(id)}", cancellationToken);

    public Task<IReadOnlyList<SundayGroupDto>> GetSundayGroupsAsync(string? departmentId = null, CancellationToken cancellationToken = default) =>
        GetAsync<IReadOnlyList<SundayGroupDto>>(string.IsNullOrEmpty(departmentId) ? "api/sunday-groups" : $"api/sunday-groups?departmentId={Escape(departmentId)}", cancellationToken);

    public Task<SundayGroupDto> AddSundayGroupAsync(string departmentId, string name, int? sundayWorkers = null, CancellationToken cancellationToken = default) =>
        PostAsync<SundayGroupRequest, SundayGroupDto>("api/sunday-groups", new SundayGroupRequest(name, departmentId, sundayWorkers), cancellationToken);

    public Task<SundayGroupDto> UpdateSundayGroupAsync(string departmentId, string groupId, string name, int? sundayWorkers = null, CancellationToken cancellationToken = default) =>
        SendJsonAsync<SundayGroupRequest, SundayGroupDto>(HttpMethod.Put, $"api/sunday-groups/{Escape(groupId)}", new SundayGroupRequest(name, departmentId, sundayWorkers), cancellationToken);

    public Task DeleteSundayGroupAsync(string departmentId, string groupId, CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Delete, $"api/sunday-groups/{Escape(groupId)}", cancellationToken);

    public Task<IReadOnlyList<AvailabilityDto>> GetAvailabilityAsync(string? employeeId = null, CancellationToken cancellationToken = default) =>
        GetAsync<IReadOnlyList<AvailabilityDto>>(string.IsNullOrWhiteSpace(employeeId) ? "api/availability" : $"api/availability?employeeId={Escape(employeeId)}", cancellationToken);

    public Task<AvailabilityDto> AddAvailabilityAsync(AvailabilityRequest request, CancellationToken cancellationToken = default) =>
        PostAsync<AvailabilityRequest, AvailabilityDto>("api/availability", request, cancellationToken);

    public Task<AvailabilityDto> UpdateAvailabilityAsync(string id, AvailabilityRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<AvailabilityRequest, AvailabilityDto>(HttpMethod.Put, $"api/availability/{Escape(id)}", request, cancellationToken);

    public Task DeleteAvailabilityAsync(string id, CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Delete, $"api/availability/{Escape(id)}", cancellationToken);

    public Task<IReadOnlyList<AbsenceCategoryDto>> GetAbsenceCategoriesAsync(CancellationToken cancellationToken = default) =>
        GetAsync<IReadOnlyList<AbsenceCategoryDto>>("api/absence-categories", cancellationToken);

    public Task<AbsenceCategoryDto> AddAbsenceCategoryAsync(AbsenceCategoryRequest request, CancellationToken cancellationToken = default) =>
        PostAsync<AbsenceCategoryRequest, AbsenceCategoryDto>("api/absence-categories", request, cancellationToken);

    public Task<AbsenceCategoryDto> UpdateAbsenceCategoryAsync(string id, AbsenceCategoryRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<AbsenceCategoryRequest, AbsenceCategoryDto>(HttpMethod.Put, $"api/absence-categories/{Escape(id)}", request, cancellationToken);

    public Task DeleteAbsenceCategoryAsync(string id, CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Delete, $"api/absence-categories/{Escape(id)}", cancellationToken);

    public Task<IReadOnlyList<HolidayDto>> GetHolidaysAsync(int? year = null, CancellationToken cancellationToken = default) =>
        GetAsync<IReadOnlyList<HolidayDto>>(year is null ? "api/holidays" : $"api/holidays?year={year.Value}", cancellationToken);

    public Task<HolidayCatalogImportResult> ImportNationalHolidaysAsync(int year, CancellationToken cancellationToken = default) =>
        PostAsync<HolidayCatalogImportRequest, HolidayCatalogImportResult>("api/holidays/national/import", new HolidayCatalogImportRequest(year), cancellationToken);

    public Task<HolidayDto> AddHolidayAsync(HolidayRequest request, CancellationToken cancellationToken = default) =>
        PostAsync<HolidayRequest, HolidayDto>("api/holidays", request, cancellationToken);

    public Task<HolidayDto> UpdateHolidayAsync(string id, HolidayRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<HolidayRequest, HolidayDto>(HttpMethod.Put, $"api/holidays/{Escape(id)}", request, cancellationToken);

    public Task<HolidayDto> SetHolidayActiveAsync(HolidayDto holiday, bool isActive, CancellationToken cancellationToken = default) =>
        UpdateHolidayAsync(holiday.Id, new HolidayRequest(holiday.Date, holiday.Name, holiday.Kind, holiday.WorkAllowed,
            holiday.DepartmentId, isActive, holiday.RequiredWorkers, holiday.MaximumWorkers, holiday.SpecialStartTime,
            holiday.SpecialEndTime, holiday.SpecialBreakMinutes), cancellationToken);

    public Task DeleteHolidayAsync(string id, CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Delete, $"api/holidays/{Escape(id)}", cancellationToken);

    public Task<IReadOnlyList<AuditEventDto>> GetAuditAsync(int limit = 200, CancellationToken cancellationToken = default) =>
        GetAsync<IReadOnlyList<AuditEventDto>>($"api/audit?limit={Math.Clamp(limit, 1, 1000)}", cancellationToken);

    public Task<IReadOnlyList<ScheduleSummaryDto>> GetSchedulesAsync(CancellationToken cancellationToken = default) =>
        GetAsync<IReadOnlyList<ScheduleSummaryDto>>("api/schedules", cancellationToken);

    public Task<CompanyDto> GetCompanyAsync(CancellationToken cancellationToken = default) =>
        GetAsync<CompanyDto>("api/company", cancellationToken);

    public Task<CompanyDto> UpdateCompanyAsync(string companyName, CancellationToken cancellationToken = default) =>
        SendJsonAsync<CompanyUpdateRequest, CompanyDto>(HttpMethod.Put, "api/master/company", new CompanyUpdateRequest(companyName), cancellationToken);

    public async Task<byte[]?> GetCompanyLogoAsync(CancellationToken cancellationToken = default)
    {
        using var response = await _http.GetAsync("api/company/logo", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    public async Task UploadCompanyLogoAsync(byte[] image, string contentType, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, "api/master/company/logo")
        {
            Content = new ByteArrayContent(image)
        };
        request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        using var response = await _http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task DeleteCompanyLogoAsync(CancellationToken cancellationToken = default)
    {
        using var response = await _http.DeleteAsync("api/master/company/logo", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public Task<IReadOnlyList<AdminAccountDto>> GetAdministratorsAsync(CancellationToken cancellationToken = default) =>
        GetAsync<IReadOnlyList<AdminAccountDto>>("api/master/admins", cancellationToken);

    /// <summary>Gets a fresh Master-only inventory of package and MultiScala-managed file paths.</summary>
    public Task<SystemFileInventoryDto> GetSystemFileInventoryAsync(CancellationToken cancellationToken = default) =>
        GetAsync<SystemFileInventoryDto>("api/master/file-inventory", cancellationToken);

    public Task<AdminAccountDto> AddAdministratorAsync(AdminAccountRequest request, CancellationToken cancellationToken = default) =>
        PostAsync<AdminAccountRequest, AdminAccountDto>("api/master/admins", request, cancellationToken);

    public Task UpdateAdministratorAsync(string id, bool active, CancellationToken cancellationToken = default) =>
        SendNoContentJsonAsync(HttpMethod.Put, $"api/master/admins/{Escape(id)}", new AdminAccountStatusUpdate(active), cancellationToken);

    public Task ResetAdministratorPasswordAsync(string id, string newPassword, CancellationToken cancellationToken = default) =>
        SendNoContentJsonAsync(HttpMethod.Put, $"api/master/admins/{Escape(id)}/password", new AdminPasswordUpdate(newPassword), cancellationToken);

    public Task<IReadOnlyList<BackupInfoDto>> GetBackupsAsync(CancellationToken cancellationToken = default) =>
        GetAsync<IReadOnlyList<BackupInfoDto>>("api/master/backups", cancellationToken);

    public Task<BackupInfoDto> CreateBackupAsync(CancellationToken cancellationToken = default) =>
        PostAsync<object?, BackupInfoDto>("api/master/backups", null, cancellationToken);

    public Task<BackupVerifyDto> VerifyBackupAsync(string id, CancellationToken cancellationToken = default) =>
        PostAsync<object?, BackupVerifyDto>($"api/master/backups/{Escape(id)}/verify", null, cancellationToken);

    public Task<BackupRestoreChallengeDto> CreateBackupRestoreChallengeAsync(string id, CancellationToken cancellationToken = default) =>
        PostAsync<object?, BackupRestoreChallengeDto>($"api/master/backups/{Escape(id)}/restore-challenge", null, cancellationToken);

    public Task<BackupRestoreDto> RestoreBackupAsync(string id, string challenge, CancellationToken cancellationToken = default) =>
        PostAsync<BackupRestoreRequest, BackupRestoreDto>($"api/master/backups/{Escape(id)}/restore", new BackupRestoreRequest(challenge), cancellationToken);

    public async Task<NetworkInfoDto?> GetNetworkInfoAsync(CancellationToken cancellationToken = default)
    {
        using var response = await _http.GetAsync("api/network", cancellationToken);
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed) return null;
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<NetworkInfoDto>(JsonOptions, cancellationToken);
    }

    public Task<ScheduleDto> GetScheduleAsync(string id, CancellationToken cancellationToken = default) =>
        GetAsync<ScheduleDto>($"api/schedules/{Escape(id)}", cancellationToken);

    public Task<ScheduleHolidayDto[]> GetScheduleHolidaysAsync(string id, CancellationToken cancellationToken = default) =>
        GetAsync<ScheduleHolidayDto[]>($"api/schedules/{Escape(id)}/holidays", cancellationToken);

    public Task<ScheduleDto> GenerateScheduleAsync(int year, int month, string? departmentId, int patternOffset = 0, CancellationToken cancellationToken = default) =>
        PostAsync<GenerateScheduleRequest, ScheduleDto>("api/schedules/generate", new GenerateScheduleRequest(year, month, departmentId, patternOffset), cancellationToken);

    public async Task<ScheduleEntryDto> UpdateEntryAsync(string scheduleId, string entryId, string status, string? shiftId = null, CancellationToken cancellationToken = default)
    {
        var response = await SendJsonRawAsync(HttpMethod.Patch,
            $"api/schedules/{Escape(scheduleId)}/entries/{Escape(entryId)}", new ScheduleEntryUpdate(status, shiftId), cancellationToken);
        using (response)
        {
            await EnsureSuccessAsync(response, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<EntryResult>(JsonOptions, cancellationToken);
            return result?.Entry ?? throw new InvalidOperationException("A resposta não contém a entrada atualizada.");
        }
    }

    public async Task<ScheduleEntryDto> SetEntryLockAsync(string scheduleId, string entryId, bool isLocked, CancellationToken cancellationToken = default)
    {
        using var response = await SendJsonRawAsync(HttpMethod.Put,
            $"api/schedules/{Escape(scheduleId)}/entries/{Escape(entryId)}/lock", new ScheduleEntryLockUpdate(isLocked), cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        var result = await response.Content.ReadFromJsonAsync<EntryResult>(JsonOptions, cancellationToken);
        return result?.Entry ?? throw new InvalidOperationException("A resposta não contém a entrada atualizada.");
    }

    public Task<ScheduleDto> GenerateProposalAsync(string sourceScheduleId, int patternOffset = 0, CancellationToken cancellationToken = default) =>
        PostAsync<ScheduleProposalRequest, ScheduleDto>($"api/schedules/{Escape(sourceScheduleId)}/proposals", new ScheduleProposalRequest(patternOffset), cancellationToken);

    public Task<ScheduleValidationDto> ValidateScheduleAsync(string id, CancellationToken cancellationToken = default) =>
        PostAsync<object?, ScheduleValidationDto>($"api/schedules/{Escape(id)}/validate", null, cancellationToken);

    public Task<ScheduleDto> PublishScheduleAsync(string id, CancellationToken cancellationToken = default) =>
        PostAsync<object?, ScheduleDto>($"api/schedules/{Escape(id)}/publish", null, cancellationToken);

    public Task<ScheduleDto> CloseScheduleAsync(string id, CancellationToken cancellationToken = default) =>
        PostAsync<object?, ScheduleDto>($"api/schedules/{Escape(id)}/close", null, cancellationToken);

    public Task<ScheduleDto> RestoreScheduleAsync(string id, CancellationToken cancellationToken = default) =>
        PostAsync<object?, ScheduleDto>($"api/schedules/{Escape(id)}/restore-draft", null, cancellationToken);

    public async Task<byte[]> DownloadSchedulePdfAsync(string id, SchedulePdfFormat format, bool preview, CancellationToken cancellationToken = default)
    {
        var formatName = format == SchedulePdfFormat.Calendar ? "calendar" : "matrix";
        using var response = await _http.GetAsync(
            $"api/schedules/{Escape(id)}/pdf?format={formatName}&preview={preview.ToString().ToLowerInvariant()}", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    private async Task<T> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        using var response = await _http.GetAsync(path, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("O servidor retornou uma resposta vazia.");
    }

    private async Task<TResponse> PostAsync<TRequest, TResponse>(string path, TRequest? request, CancellationToken cancellationToken)
    {
        using var response = await SendJsonRawAsync(HttpMethod.Post, path, request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<TResponse>(JsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("O servidor retornou uma resposta vazia.");
    }

    private async Task<TResponse> SendJsonAsync<TRequest, TResponse>(HttpMethod method, string path, TRequest request, CancellationToken cancellationToken)
    {
        using var response = await SendJsonRawAsync(method, path, request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<TResponse>(JsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("O servidor retornou uma resposta vazia.");
    }

    private async Task<HttpResponseMessage> SendJsonRawAsync<TRequest>(HttpMethod method, string path, TRequest? request, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(method, path);
        if (request is not null) message.Content = JsonContent.Create(request, options: JsonOptions);
        return await _http.SendAsync(message, cancellationToken);
    }

    private async Task SendNoContentAsync(HttpMethod method, string path, CancellationToken cancellationToken)
    {
        using var response = await _http.SendAsync(new HttpRequestMessage(method, path), cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    private async Task SendNoContentJsonAsync<TRequest>(HttpMethod method, string path, TRequest request, CancellationToken cancellationToken)
    {
        using var response = await SendJsonRawAsync(method, path, request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode) return;
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var message = response.ReasonPhrase ?? "Falha na comunicação com o servidor.";
        try
        {
            using var json = JsonDocument.Parse(body);
            if (json.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String)
                message = error.GetString() ?? message;
        }
        catch (JsonException) { }
        throw new ApiException(response.StatusCode, message);
    }

    private static Uri EnsureSlash(Uri address) => address.AbsoluteUri.EndsWith('/') ? address : new Uri(address.AbsoluteUri + "/");
    private static string Escape(string value) => Uri.EscapeDataString(value);
    public void Dispose() => _http.Dispose();

    private sealed record LoginResult(UserDto? User);
    private sealed record SetupResult(UserDto? User);
    private sealed record EntryResult(ScheduleEntryDto? Entry);
}




