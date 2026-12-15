using MultiScala.Api;
using Microsoft.Data.Sqlite;
using MultiScala.Infrastructure;
using System.Text.Json;
using MultiScala.Infrastructure.Backups;
using MultiScala.Infrastructure.Pdf;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException($"FAIL: {message}");
    Console.WriteLine($"PASS: {message}");
}

static int GetFreePort()
{
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    return ((IPEndPoint)listener.LocalEndpoint).Port;
}

static async Task<HttpResponseMessage> SendJsonAsync(HttpClient client, HttpMethod method, string path, object? body = null)
{
    using var request = new HttpRequestMessage(method, path);
    if (body is not null) request.Content = JsonContent.Create(body);
    return await client.SendAsync(request);
}

var dataDirectory = Path.Combine(Path.GetTempPath(), "MultiScala-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dataDirectory);
Environment.SetEnvironmentVariable("MULTISCALA_DATA_DIR", dataDirectory);

try
{
    var nationalHolidayCatalog = NationalHolidayCatalog.ForYear(2027);
    Check(nationalHolidayCatalog.Count == 9
        && nationalHolidayCatalog.Select(item => item.Date).SequenceEqual(["2027-01-01", "2027-04-21", "2027-05-01", "2027-09-07", "2027-10-12", "2027-11-02", "2027-11-15", "2027-11-20", "2027-12-25"]),
        "Brazil statutory national holiday catalog uses the nine currently declared fixed dates");
    Check(nationalHolidayCatalog.All(item => item.Kind == "national" && item.Basis == "federal-statutory" && Uri.IsWellFormedUriString(item.SourceUrl, UriKind.Absolute))
        && nationalHolidayCatalog.Single(item => item.Date == "2027-10-12").SourceUrl == NationalHolidayCatalog.Law6802Source
        && nationalHolidayCatalog.Single(item => item.Date == "2027-11-20").SourceUrl == NationalHolidayCatalog.Law140759Source,
        "national holiday entries identify federal legal basis and official source URLs");
    Check(nationalHolidayCatalog.All(item => item.Date is not "2027-02-08" and not "2027-02-09" and not "2027-06-03" and not "2027-04-02"),
        "catalog does not silently classify Carnival, Corpus Christi or locally declared Good Friday as national holidays");
    var invalidNationalHolidayYearRejected = false;
    try { _ = NationalHolidayCatalog.ForYear(9999); }
    catch (ArgumentOutOfRangeException) { invalidNationalHolidayYearRejected = true; }
    Check(invalidNationalHolidayYearRejected, "national holiday catalog validates the DateOnly year boundary");

    Check(ListenerSurfacePolicy.AllowsPublicRequest("GET", "/public") && ListenerSurfacePolicy.AllowsPublicRequest("HEAD", "/public/index.html"), "public listener allows only safe public page methods");
    Check(ListenerSurfacePolicy.AllowsPublicRequest("GET", "/public/assets/logo.svg"), "public listener permits isolated public assets");
    Check(ListenerSurfacePolicy.AllowsPublicRequest("GET", "/public/public-enhancements.css"), "public listener permits the responsive public-page stylesheet");
    Check(!ListenerSurfacePolicy.AllowsPublicRequest("GET", "/public/assets/%2e%2e/app.js"), "public asset whitelist rejects path traversal");
    Check(ListenerSurfacePolicy.AllowsPublicRequest("GET", "/api/public/schedules/2026/12") && ListenerSurfacePolicy.AllowsPublicRequest("HEAD", "/api/public/schedules/2026/12"), "public listener permits read-only public schedule requests");
    Check(ListenerSurfacePolicy.AllowsPublicRequest("GET", "/api/public/version") && ListenerSurfacePolicy.AllowsPublicRequest("HEAD", "/api/public/version") && !ListenerSurfacePolicy.AllowsPublicRequest("POST", "/api/public/version"), "public listener exposes only safe reads for the minimal version contract");
    Check(!ListenerSurfacePolicy.AllowsPublicRequest("POST", "/api/public/schedules/2026/12") && !ListenerSurfacePolicy.AllowsPublicRequest("GET", "/api/public/schedules/2026/13"), "public listener rejects writes and invalid schedule paths");
    Check(!ListenerSurfacePolicy.AllowsPublicRequest("GET", "/api/status") && !ListenerSurfacePolicy.AllowsPublicRequest("GET", "/api/admin/database/schema-version") && !ListenerSurfacePolicy.AllowsPublicRequest("GET", "/api/auth/me") && !ListenerSurfacePolicy.AllowsPublicRequest("POST", "/api/auth/logout"), "public listener denies status, schema-version, auth, and admin API paths");
    Check(!ListenerSurfacePolicy.AllowsPublicRequest("GET", "/") && !ListenerSurfacePolicy.AllowsPublicRequest("GET", "/index.html") && !ListenerSurfacePolicy.AllowsPublicRequest("GET", "/styles.css"), "public listener denies the root and admin static UI");
    Check(ListenerSurfacePolicy.AllowsDesktopListenerRequest("POST", "/api/schedules/generate") && ListenerSurfacePolicy.AllowsDesktopListenerRequest("GET", "/public/") && !ListenerSurfacePolicy.AllowsDesktopListenerRequest("GET", "/") && !ListenerSurfacePolicy.AllowsDesktopListenerRequest("GET", "/index.html") && !ListenerSurfacePolicy.AllowsDesktopListenerRequest("GET", "/styles.css"), "desktop listener serves only API routes and the public page, never admin HTML");
    var originalAdminPort = Environment.GetEnvironmentVariable("MULTISCALA_ADMIN_PORT");
    var originalPublicPort = Environment.GetEnvironmentVariable("MULTISCALA_PUBLIC_PORT");
    var originalPublicBindAddress = Environment.GetEnvironmentVariable("MULTISCALA_PUBLIC_BIND_ADDRESS");
    try
    {
        Environment.SetEnvironmentVariable("MULTISCALA_ADMIN_PORT", "43111");
        Environment.SetEnvironmentVariable("MULTISCALA_PUBLIC_PORT", "43112");
        Environment.SetEnvironmentVariable("MULTISCALA_PUBLIC_BIND_ADDRESS", "0.0.0.0");
        var configuredListeners = ServerListenerOptions.FromEnvironment();
        Check(configuredListeners.DualListenerEnabled && configuredListeners.AdminPort == 43111 && configuredListeners.PublicPort == 43112 && configuredListeners.PublicBindAddress == "0.0.0.0", "dual-listener contract parses decimal ports and retains the default all-interface public binding");
        Environment.SetEnvironmentVariable("MULTISCALA_PUBLIC_BIND_ADDRESS", "127.0.0.1");
        Check(ServerListenerOptions.FromEnvironment().PublicBindAddress == "127.0.0.1", "dual-listener contract accepts an IPv4 address assigned to a local interface");
        Environment.SetEnvironmentVariable("MULTISCALA_PUBLIC_BIND_ADDRESS", "192.0.2.123");
        var nonLocalAddressRejected = false;
        try { _ = ServerListenerOptions.FromEnvironment(); }
        catch (InvalidOperationException) { nonLocalAddressRejected = true; }
        Check(nonLocalAddressRejected, "dual-listener contract rejects public bind addresses not assigned locally");
        Environment.SetEnvironmentVariable("MULTISCALA_PUBLIC_BIND_ADDRESS", "::1");
        var nonIpv4AddressRejected = false;
        try { _ = ServerListenerOptions.FromEnvironment(); }
        catch (InvalidOperationException) { nonIpv4AddressRejected = true; }
        Check(nonIpv4AddressRejected, "dual-listener contract rejects non-IPv4 bind addresses");
        Environment.SetEnvironmentVariable("MULTISCALA_PUBLIC_PORT", "43111");
        var invalidListenerPortsRejected = false;
        try { _ = ServerListenerOptions.FromEnvironment(); }
        catch (InvalidOperationException) { invalidListenerPortsRejected = true; }
        Check(invalidListenerPortsRejected, "dual listener rejects duplicate ports");
    }
    finally
    {
        Environment.SetEnvironmentVariable("MULTISCALA_ADMIN_PORT", originalAdminPort);
        Environment.SetEnvironmentVariable("MULTISCALA_PUBLIC_PORT", originalPublicPort);
        Environment.SetEnvironmentVariable("MULTISCALA_PUBLIC_BIND_ADDRESS", originalPublicBindAddress);
    }

    var expectedWebRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "MultiScala.Api", "wwwroot"));
    var webRootFromTestDirectory = WebRootLocator.Resolve(AppContext.BaseDirectory);
    var webRootFromReleaseBinaries = WebRootLocator.Resolve(Path.Combine(expectedWebRoot, "..", "bin", "Release", "net10.0"));
    Check(Path.GetFullPath(webRootFromTestDirectory) == expectedWebRoot && File.Exists(Path.Combine(webRootFromTestDirectory, "index.html")), "dev web root resolves without using the process current directory");
    Check(Path.GetFullPath(webRootFromReleaseBinaries) == expectedWebRoot && File.Exists(Path.Combine(webRootFromReleaseBinaries, "index.html")), "Release binary launch resolves source web assets when publish assets are absent");

    var configuration = new AppConfiguration();
    var store = new AppStore(configuration);
    Check(!store.IsConfigured(), "first run is unconfigured");

    const string password = "Correct-Horse-Battery-2026!";
    var selectedDatabaseStateDirectory = Path.Combine(dataDirectory, "selected-database-state");
    var selectedDatabaseFile = Path.Combine(dataDirectory, "Pasta escolhida", "multiscala.db");
    var originalDataDirectory = Environment.GetEnvironmentVariable("MULTISCALA_DATA_DIR");
    try
    {
        Environment.SetEnvironmentVariable("MULTISCALA_DATA_DIR", selectedDatabaseStateDirectory);
        var selectedDatabaseConfiguration = new AppConfiguration();
        var selectedDatabaseStore = new AppStore(selectedDatabaseConfiguration);
        var selectedMaster = selectedDatabaseStore.CreateInitialMaster("selected-master", password, "Empresa em pasta escolhida", selectedDatabaseFile);
        var reopenedSelection = new AppConfiguration();
        Check(Path.GetFullPath(selectedDatabaseConfiguration.GetDatabasePath()) == Path.GetFullPath(selectedDatabaseFile)
            && Path.GetFullPath(reopenedSelection.GetDatabasePath()) == Path.GetFullPath(selectedDatabaseFile)
            && new AppStore(reopenedSelection).IsConfigured()
            && selectedDatabaseStore.GetUser(selectedMaster.Username)?.Role == "Master",
            "initial setup creates the SQLite database in the selected folder and retains that path after configuration is reopened");

        var selectedPathOverwriteRejected = false;
        try { selectedDatabaseStore.CreateInitialMaster("another-master", password, "Outra empresa", selectedDatabaseFile); }
        catch (InvalidOperationException) { selectedPathOverwriteRejected = true; }
        Check(selectedPathOverwriteRejected
            && selectedDatabaseStore.IsConfigured()
            && selectedDatabaseStore.GetUser(selectedMaster.Username)?.Id == selectedMaster.Id,
            "initial setup refuses to overwrite a selected custom path and preserves its original Master account");

        var configuredPreflight = selectedDatabaseStore.InspectDatabasePath(selectedDatabaseFile);
        Check(configuredPreflight is { Valid: true, Configured: true, UserVersion: DatabaseSchemaVersion.Current, Reason: "valid" },
            "read-only database preflight recognizes a valid configured MultiScala database");
        var emptyDatabaseFile = Path.Combine(dataDirectory, "preflight-empty", "multiscala.db");
        Directory.CreateDirectory(Path.GetDirectoryName(emptyDatabaseFile)!);
        SqliteConnection.ClearAllPools();
        File.Copy(selectedDatabaseFile, emptyDatabaseFile);
        using (var emptyConnection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = emptyDatabaseFile }.ToString()))
        {
            emptyConnection.Open();
            using var empty = emptyConnection.CreateCommand();
            empty.CommandText = "DELETE FROM sessions; DELETE FROM users;";
            empty.ExecuteNonQuery();
        }
        var emptyPreflight = selectedDatabaseStore.InspectDatabasePath(emptyDatabaseFile);
        Check(emptyPreflight is { Valid: true, Configured: false, UserVersion: DatabaseSchemaVersion.Current, Reason: "valid" },
            "read-only preflight recognizes an existing schema-valid database with no Master");
        var invalidSqliteFile = Path.Combine(dataDirectory, "preflight-invalid.db");
        File.WriteAllText(invalidSqliteFile, "not a sqlite database");
        Check(!selectedDatabaseStore.InspectDatabasePath(invalidSqliteFile).Valid,
            "database preflight rejects non-SQLite input without altering it");
        var futureSchemaFile = Path.Combine(dataDirectory, "preflight-future.db");
        File.Copy(emptyDatabaseFile, futureSchemaFile);
        using (var futureConnection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = futureSchemaFile }.ToString()))
        {
            futureConnection.Open();
            using var future = futureConnection.CreateCommand();
            future.CommandText = $"PRAGMA user_version={DatabaseSchemaVersion.Current + 1};";
            future.ExecuteNonQuery();
        }
        Check(selectedDatabaseStore.InspectDatabasePath(futureSchemaFile) is { Valid: false, Reason: "future_schema" },
            "database preflight rejects future schemas without migration");
        var missingDatabaseFile = Path.Combine(dataDirectory, "does-not-exist", "multiscala.db");
        Check(selectedDatabaseStore.InspectDatabasePath(missingDatabaseFile) is { Valid: false, Reason: "missing_file" },
            "database preflight rejects a missing file instead of creating it");

        var setupStateDirectory = Path.Combine(dataDirectory, "preflight-setup-state");
        Environment.SetEnvironmentVariable("MULTISCALA_DATA_DIR", setupStateDirectory);
        var setupStateConfiguration = new AppConfiguration();
        var setupStateStore = new AppStore(setupStateConfiguration);
        var lastGoodSetupPath = setupStateStore.DatabasePath;
        var invalidSelectionRejected = false;
        try { setupStateStore.SelectDatabaseDuringSetup(invalidSqliteFile); }
        catch (ArgumentException) { invalidSelectionRejected = true; }
        Check(invalidSelectionRejected && Path.GetFullPath(setupStateStore.DatabasePath) == Path.GetFullPath(lastGoodSetupPath),
            "failed setup selection preserves the previous configured path");
        var acceptedEmptySelection = setupStateStore.SelectDatabaseDuringSetup(emptyDatabaseFile);
        var firstMasterOnExisting = setupStateStore.CreateInitialMaster("first-existing-master", password, "Banco existente", null);
        Check(acceptedEmptySelection is { Selected: true, Configured: false } && setupStateStore.IsConfigured()
            && setupStateStore.GetUser(firstMasterOnExisting.Username)?.Role == "Master",
            "setup can add the first Master to a preflighted empty existing database without replacing the file");

        Environment.SetEnvironmentVariable("MULTISCALA_DATA_DIR", selectedDatabaseStateDirectory);
        var switchTargetDirectory = Path.Combine(dataDirectory, "switch-target-state");
        Environment.SetEnvironmentVariable("MULTISCALA_DATA_DIR", switchTargetDirectory);
        var switchTargetStore = new AppStore(new AppConfiguration());
        _ = switchTargetStore.CreateInitialMaster("switch-target-master", password, "Banco alvo", null);
        Environment.SetEnvironmentVariable("MULTISCALA_DATA_DIR", selectedDatabaseStateDirectory);
        var priorPathBeforeFailedSwitch = selectedDatabaseStore.DatabasePath;
        var failedSwitchRejected = false;
        try { selectedDatabaseStore.SelectDatabaseAsMaster(invalidSqliteFile, selectedMaster); }
        catch (ArgumentException) { failedSwitchRejected = true; }
        Check(failedSwitchRejected && Path.GetFullPath(selectedDatabaseStore.DatabasePath) == Path.GetFullPath(priorPathBeforeFailedSwitch),
            "failed Master switch preserves the previous configured path");
        const string oldDatabaseSessionToken = "selection-test-session-token";
        selectedDatabaseStore.CreateSession(selectedMaster, oldDatabaseSessionToken);
        var successfulSwitch = selectedDatabaseStore.SelectDatabaseAsMaster(switchTargetStore.DatabasePath, selectedMaster);
        using (var oldConnection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = selectedDatabaseFile }.ToString()))
        {
            oldConnection.Open();
            using var switchAudit = oldConnection.CreateCommand();
            switchAudit.CommandText = "SELECT COUNT(*) FROM audit_events WHERE event_type='database.selection_completed'";
            Check(successfulSwitch is { Selected: true, Configured: true }
                && Path.GetFullPath(selectedDatabaseStore.DatabasePath) == Path.GetFullPath(switchTargetStore.DatabasePath)
                && Convert.ToInt64(switchAudit.ExecuteScalar()) == 1,
                "successful Master switch validates, audits in the old database, and changes the selected path");
            using var sessions = oldConnection.CreateCommand();
            sessions.CommandText = "SELECT COUNT(*) FROM sessions";
            Check(Convert.ToInt64(sessions.ExecuteScalar()) == 0, "successful Master switch revokes all sessions in the previous database");
        }
    }
    finally
    {
        Environment.SetEnvironmentVariable("MULTISCALA_DATA_DIR", originalDataDirectory);
    }

    var master = store.CreateInitialMaster("master", password, "Empresa de Teste", null);
    Check(store.IsConfigured(), "setup persists configuration");
    Check(store.GetUser("MASTER")?.Role == "Master", "username lookup is case-insensitive");
    var hash = store.GetPasswordHash("master");
    Check(hash is not null && !hash.Contains(password, StringComparison.Ordinal) && PasswordHash.Verify(password, hash), "password uses a salted hash");
    Check(!PasswordHash.Verify("wrong-password", hash!), "wrong password is rejected");
    Check(store.FindSession(null) is null, "missing session cannot authenticate");

    var throttle = new LoginThrottle();
    for (var i = 0; i < 5; i++) throttle.Failure("test-client");
    Check(throttle.IsLocked("test-client"), "repeated failed logins trigger temporary lockout");
    throttle.Success("test-client");
    Check(!throttle.IsLocked("test-client"), "successful login clears lockout state");

    var department = store.AddDepartment("Padaria", master);
    var hoursDepartment = store.AddDepartment("Precedência de jornada", master, 2400);
    var hoursGroup = store.AddWorkGroup(new WorkGroupRequest("Grupo 38h", hoursDepartment.Id, null, null, ContractWeeklyMinutes: 2280), master);
    var inheritedHoursEmployee = store.AddEmployee("Herda jornada do grupo", hoursDepartment.Id, 2520, master, hoursGroup.Id);
    var individualHoursEmployee = store.AddEmployee("Jornada individual", hoursDepartment.Id, 2520, master, hoursGroup.Id, contractWeeklyMinutes: 2100);
    var departmentHoursEmployee = store.AddEmployee("Herda jornada do setor", hoursDepartment.Id, 2520, master);
    var inheritedHours = store.ListEmployees(hoursDepartment.Id).ToDictionary(item => item.Id);
    Check(inheritedHours[inheritedHoursEmployee.Id].WeeklyMinutes == 2280 && inheritedHours[individualHoursEmployee.Id].WeeklyMinutes == 2100
        && inheritedHours[departmentHoursEmployee.Id].WeeklyMinutes == 2400,
        "weekly contract minutes resolve in the order employee, group, department, then global configuration");
    var savedHoursException = store.SaveEmployeeHoursException(inheritedHoursEmployee.Id, "2027-02-03", 1800, master);
    Check(savedHoursException.WeeklyMinutes == 1800 && store.ListEmployeeHoursExceptions(inheritedHoursEmployee.Id).Single().Date == "2027-02-03"
        && store.DeleteEmployeeHoursException(inheritedHoursEmployee.Id, "2027-02-03", master),
        "individual dated contract-hours exceptions persist and can be removed using ISO dates and integer minutes");
    var employmentDepartment = store.AddDepartment("Vínculo efetivo", master);
    var datedEmployee = store.AddEmployee("Admissão e desligamento", employmentDepartment.Id, 2520, master,
        employmentStartDate: "2027-01-15", employmentEndDate: "2027-01-22");
    var datedSchedule = store.GenerateSchedule(2027, 1, employmentDepartment.Id, master);
    Check(datedSchedule.Entries.Where(item => item.EmployeeId == datedEmployee.Id && (item.Date.CompareTo("2027-01-15") < 0 || item.Date.CompareTo("2027-01-22") > 0))
        .All(item => item.Status == "off") && datedSchedule.Entries.Any(item => item.EmployeeId == datedEmployee.Id && item.Status == "work"),
        "employment dates remove out-of-contract days from work assignments while retaining the employee in overlapping schedule periods");
    store.SaveEmployeeHoursException(datedEmployee.Id, "2027-01-16", 1800, master);
    var datedHoursValidation = store.ValidateSchedule(datedSchedule.Id)!;
    var datedHoursMetric = datedHoursValidation.EmployeeMetrics!.Single(item => item.EmployeeId == datedEmployee.Id);
    Check(datedHoursMetric.MinutesContractedPerWeek == 2520 && datedHoursMetric.MinutesScheduledInMonth - datedHoursMetric.MinutesDifferenceFromMonthEstimate == 11057,
        "a one-date weekly-hours exception changes the proportional contract estimate while retaining the base weekly contract metric");
    var deletionDepartment = store.AddDepartment("Exclusão segura de grupos", master);
    var populatedDeletionGroup = store.AddWorkGroup(new WorkGroupRequest("Grupo preenchido", deletionDepartment.Id, null, null), master);
    var populatedDeletionSubgroup = store.AddSubgroup(populatedDeletionGroup.Id, new SubgroupRequest("Subgrupo preservado", null, null), master);
    var employeeInDeletedGroup = store.AddEmployee("Colaborador preservado ao excluir grupo", deletionDepartment.Id, 2520, master, populatedDeletionGroup.Id, populatedDeletionSubgroup.Id);
    var deletionSchedule = store.GenerateSchedule(2027, 3, deletionDepartment.Id, master);
    Check(store.DeleteWorkGroup(populatedDeletionGroup.Id, master)
        && store.ListEmployees(deletionDepartment.Id).Single(item => item.Id == employeeInDeletedGroup.Id) is { Active: true, GroupId: null, SubgroupId: null }
        && store.GetSchedule(deletionSchedule.Id)?.Entries.Count(item => item.EmployeeId == employeeInDeletedGroup.Id) == DateTime.DaysInMonth(2027, 3),
        "deleting a populated group unassigns but never deletes employees or their frozen schedule history");
    var emptyDeletionGroup = store.AddWorkGroup(new WorkGroupRequest("Grupo vazio", deletionDepartment.Id, null, null), master);
    Check(store.DeleteWorkGroup(emptyDeletionGroup.Id, master) && store.ListWorkGroups(deletionDepartment.Id).All(item => item.Id != emptyDeletionGroup.Id),
        "deleting an empty group succeeds");
    var workers = Enumerable.Range(1, 7).Select(i => store.AddEmployee($"Colaborador {i}", department.Id, 2520, master)).ToArray();
    using (var stableIdsConnection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = configuration.GetDatabasePath() }.ToString()))
    {
        stableIdsConnection.Open();
        using var stableIdsTransaction = stableIdsConnection.BeginTransaction();
        for (var index = 0; index < workers.Length; index++)
        {
            var stableId = Guid.Parse($"10000000-0000-0000-0000-{index + 1:D12}").ToString("D");
            using var updateId = stableIdsConnection.CreateCommand();
            updateId.Transaction = stableIdsTransaction;
            updateId.CommandText = "UPDATE employees SET id=$newId WHERE id=$oldId";
            updateId.Parameters.AddWithValue("$newId", stableId);
            updateId.Parameters.AddWithValue("$oldId", workers[index].Id);
            updateId.ExecuteNonQuery();
            workers[index] = workers[index] with { Id = stableId };
        }
        stableIdsTransaction.Commit();
    }
    var group = store.AddWorkGroup(new WorkGroupRequest("Abertura", department.Id, 1, 3, true), master);
    var subgroup = store.AddSubgroup(group.Id, new SubgroupRequest("Equipe 1", 1, 3), master);
    foreach (var worker in workers.Take(3)) store.UpdateEmployee(worker.Id, worker.Name, department.Id, worker.WeeklyMinutes, true, master, group.Id, subgroup.Id);
    Check(store.ListWorkGroups(department.Id).Single().MonthlyInvert && store.ListSubgroups(group.Id).Single().Id == subgroup.Id, "groups and subgroups persist staffing bounds and monthly inversion settings");
    var relation = store.AddEmployeeConstraint(new EmployeeConstraintRequest(workers[0].Id, workers[1].Id, "must_not_work_together"), master);
    Check(store.ListEmployeeConstraints(workers[0].Id).Single().Id == relation.Id && store.DeleteEmployeeConstraint(relation.Id, master), "required employee-pair constraints persist and can be managed");
    var sameWorkPattern = store.AddEmployeeConstraint(new EmployeeConstraintRequest(workers[0].Id, workers[1].Id, "must_work_together"), master);
    var separateDaysOff = store.AddEmployeeConstraint(new EmployeeConstraintRequest(workers[2].Id, workers[3].Id, "cannot_share_day_off"), master);
    Check(store.ListEmployeeConstraints(workers[2].Id).Single().Kind == "cannot_share_day_off", "cannot-share-day-off relation is accepted and returned by the existing relationship API");
    var invalidRegimeRejected = false;
    try { store.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 1, 504, null, null, [], []), master); }
    catch (ArgumentException) { invalidRegimeRejected = true; }
    Check(invalidRegimeRejected, "the first scheduling regime rejects changes away from five-by-two");
    var cancellationDepartment = store.AddDepartment("Cancelamento de geração", master);
    using (var bulkEmployees = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = configuration.GetDatabasePath() }.ToString()))
    {
        bulkEmployees.Open();
        using var bulkTransaction = bulkEmployees.BeginTransaction();
        using var insertEmployee = bulkEmployees.CreateCommand();
        insertEmployee.Transaction = bulkTransaction;
        insertEmployee.CommandText = "INSERT INTO employees(id,name,department_id,weekly_minutes,created_at) VALUES($id,$name,$department,2520,$created)";
        var employeeId = insertEmployee.Parameters.Add("$id", SqliteType.Text);
        var employeeName = insertEmployee.Parameters.Add("$name", SqliteType.Text);
        insertEmployee.Parameters.AddWithValue("$department", cancellationDepartment.Id);
        insertEmployee.Parameters.AddWithValue("$created", DateTimeOffset.UtcNow.ToString("O"));
        for (var index = 0; index < 3000; index++)
        {
            employeeId.Value = Guid.NewGuid().ToString("D");
            employeeName.Value = $"Cancelamento {index:D4}";
            insertEmployee.ExecuteNonQuery();
        }
        bulkTransaction.Commit();
    }
    var canceledGeneration = false;
    using (var cancellationSource = new CancellationTokenSource(TimeSpan.FromMilliseconds(25)))
    {
        try
        {
            await Task.Run(() => store.GenerateSchedule(2029, 2, cancellationDepartment.Id, master, cancellationToken: cancellationSource.Token));
        }
        catch (OperationCanceledException) { canceledGeneration = true; }
    }
    Check(canceledGeneration && store.ListSchedules(year: 2029, month: 2).Count == 0,
        "canceled in-progress generation exits without committing its draft");
    var december = store.GenerateSchedule(2026, 12, department.Id, master);
    Check(december.Status == "draft" && december.Entries.Count == 7 * 31, "generation creates a complete draft month for active workers");
    var entryToLock = december.Entries.First(entry => entry.EmployeeId == workers[1].Id && entry.Status == "off");
    Check(store.SetScheduleEntryLock(december.Id, entryToLock.Id, true, master)?.IsLocked == true, "a source draft cell can be explicitly locked before reproposal");
    var sourceBeforeProposal = store.GetSchedule(december.Id)!;
    var proposal = store.GenerateScheduleProposal(december.Id, master, patternOffset: 3)!;
    var sourceAfterProposal = store.GetSchedule(december.Id)!;
    var preservedLock = proposal.Entries.Single(entry => entry.EmployeeId == entryToLock.EmployeeId && entry.Date == entryToLock.Date);
    Check(proposal.Id != december.Id && proposal.Status == "draft" && proposal.SourceScheduleId == december.Id && proposal.Entries.Count == december.Entries.Count,
        "reproposal creates a separate editable draft linked to its source");
    Check(preservedLock.IsLocked && preservedLock.Status == entryToLock.Status && proposal.Entries.Count(entry => entry.IsLocked) == 1,
        "reproposal copies exactly the locked work/off status and lock state into the new draft");
    Check(sourceAfterProposal.Status == "draft" && sourceAfterProposal.SourceScheduleId is null
        && sourceBeforeProposal.Entries.Select(entry => (entry.Id, entry.Status, entry.IsLocked)).SequenceEqual(sourceAfterProposal.Entries.Select(entry => (entry.Id, entry.Status, entry.IsLocked))),
        "reproposal leaves the source draft and its entries unchanged");
    Check(store.ValidateSchedule(proposal.Id)?.IsValid == true && store.ListSchedules(year: 2026, month: 12).Any(schedule => schedule.Id == proposal.Id && schedule.SourceScheduleId == december.Id),
        "valid reproposal is listed with its source and passes schedule validation");

    var manualSundayDepartment = store.AddDepartment("Âncora de domingo", master);
    var manualSundayEmployees = Enumerable.Range(1, 6)
        .Select(index => store.AddEmployee($"Âncora domingo {index}", manualSundayDepartment.Id, 2520, master))
        .ToArray();
    var manualSundaySource = store.GenerateSchedule(2027, 1, manualSundayDepartment.Id, master);
    var manualSundayDate = "2027-01-03";
    var employeeWorkingSunday = manualSundayEmployees.First(employee => manualSundaySource.Entries.Single(entry => entry.EmployeeId == employee.Id && entry.Date == manualSundayDate).Status == "work");
    var manualSundayEntry = manualSundaySource.Entries.Single(entry => entry.EmployeeId == employeeWorkingSunday.Id && entry.Date == manualSundayDate);
    var manualSundayEdit = store.UpdateScheduleEntry(manualSundaySource.Id, manualSundayEntry.Id, "off", master);
    Check(manualSundayEdit is { Status: "off", IsLocked: false, IsManualAnchor: true },
        "changing a Sunday work cell to rest automatically marks that manual choice as an anchor");
    var manualSundaySourceAfterEdit = store.GetSchedule(manualSundaySource.Id)!;
    var manualSundayProposal = store.GenerateScheduleProposal(manualSundaySource.Id, master)!;
    var manualSundayWeekStart = new DateOnly(2027, 1, 3);
    var manualSundayWeekEnd = manualSundayWeekStart.AddDays(6);
    var manualSundayProposalWeek = manualSundayProposal.Entries
        .Where(entry => DateOnly.Parse(entry.Date) >= manualSundayWeekStart && DateOnly.Parse(entry.Date) <= manualSundayWeekEnd)
        .ToArray();
    var manualSundayWeeklyOffCounts = manualSundayEmployees.ToDictionary(employee => employee.Id,
        employee => manualSundayProposalWeek.Count(entry => entry.EmployeeId == employee.Id && entry.Status == "off"));
    var minimalSundayChanges = manualSundaySourceAfterEdit.Entries
        .Join(manualSundayProposal.Entries, source => (source.EmployeeId, source.Date), proposalEntry => (proposalEntry.EmployeeId, proposalEntry.Date),
            (source, proposalEntry) => (source, proposalEntry))
        .Where(pair => pair.source.Status != pair.proposalEntry.Status)
        .ToArray();
    var preservedManualSunday = manualSundayProposal.Entries.Single(entry => entry.EmployeeId == employeeWorkingSunday.Id && entry.Date == manualSundayDate);
    Check(preservedManualSunday is { Status: "off", IsLocked: false, IsManualAnchor: true }
        && manualSundayProposal.SourceScheduleId == manualSundaySource.Id
        && minimalSundayChanges.Length == 1
        && minimalSundayChanges.All(pair => pair.source.EmployeeId == employeeWorkingSunday.Id
            && DateOnly.Parse(pair.source.Date) >= manualSundayWeekStart && DateOnly.Parse(pair.source.Date) <= manualSundayWeekEnd),
        "Sunday work-to-rest reproposal preserves the manual anchor and flips only one existing rest to work to restore 5x2");
    var allCompleteJanuaryWeeksValid = Enumerable.Range(0, 4).All(weekIndex =>
    {
        var weekStart = new DateOnly(2027, 1, 3).AddDays(weekIndex * 7);
        var weekEntries = manualSundayProposal.Entries
            .Where(entry => DateOnly.Parse(entry.Date) >= weekStart && DateOnly.Parse(entry.Date) <= weekStart.AddDays(6))
            .ToArray();
        return weekEntries.Count(entry => entry.Status == "off") == 12
            && manualSundayEmployees.All(employee => weekEntries.Count(entry => entry.EmployeeId == employee.Id && entry.Status == "off") == 2);
    });
    Check(allCompleteJanuaryWeeksValid && store.ValidateSchedule(manualSundayProposal.Id)?.IsValid == true,
        "Sunday reproposal keeps all four complete January weeks at twelve rests and exactly two per each of six employees");

    var proposalRedistributionDepartment = store.AddDepartment("Redistribuição de folgas", master);
    var redistributionEmployees = Enumerable.Range(1, 6)
        .Select(index => store.AddEmployee($"Redistribuição {index}", proposalRedistributionDepartment.Id, 2520, master))
        .ToArray();
    var originalProposalConfig = store.GetSchedulingConfig();
    var redistributionSource = store.GenerateSchedule(2027, 1, proposalRedistributionDepartment.Id, master);
    var selectedRestDay = redistributionSource.Entries
        .Where(entry => DateOnly.Parse(entry.Date) >= new DateOnly(2027, 1, 3) && DateOnly.Parse(entry.Date) <= new DateOnly(2027, 1, 9))
        .GroupBy(entry => entry.Date)
        .Select(group => new { Date = group.Key, OffCount = group.Count(entry => entry.Status == "off") })
        .Where(group => group.OffCount > 1)
        .OrderBy(group => group.Date, StringComparer.Ordinal)
        .First();
    var manuallyOffEmployee = redistributionEmployees.First();
    var selectedDayOfWeek = (int)DateOnly.Parse(selectedRestDay.Date).DayOfWeek;
    store.SaveSchedulingConfig(new SchedulingConfigUpdate(originalProposalConfig.WeeklyMinutes, originalProposalConfig.DaysOffPerWeek,
        originalProposalConfig.TargetWorkMinutesPerShift, originalProposalConfig.SundayStaffing, originalProposalConfig.MaxConsecutiveWorkDays,
        originalProposalConfig.DailyStaffing, originalProposalConfig.Shifts, originalProposalConfig.ShiftExceptions,
        [new RestDayRuleDto(selectedDayOfWeek, 1, proposalRedistributionDepartment.Id)], originalProposalConfig.StrictSundayRotation), master);
    foreach (var employee in redistributionEmployees)
    {
        var dayEntry = redistributionSource.Entries.Single(entry => entry.EmployeeId == employee.Id && entry.Date == selectedRestDay.Date);
        var desiredStatus = employee.Id == manuallyOffEmployee.Id ? "off" : "work";
        if (dayEntry.Status != desiredStatus)
        {
            store.UpdateScheduleEntry(redistributionSource.Id, dayEntry.Id, desiredStatus, master);
            if (employee.Id != manuallyOffEmployee.Id)
                store.SetScheduleEntryLock(redistributionSource.Id, dayEntry.Id, false, master);
        }
    }
    var manuallyEditedOff = store.GetSchedule(redistributionSource.Id)!.Entries
        .Single(entry => entry.EmployeeId == manuallyOffEmployee.Id && entry.Date == selectedRestDay.Date);
    store.SetScheduleEntryLock(redistributionSource.Id, manuallyEditedOff.Id, true, master);
    var manuallyEditedSource = store.GetSchedule(redistributionSource.Id)!;
    Check(manuallyEditedSource.Entries.Count(entry => entry.Date == selectedRestDay.Date && entry.Status == "off") == 1,
        "manual redistribution fixture reduces an initially multi-rest day to exactly one employee resting");
    var redistributedProposal = store.GenerateScheduleProposal(redistributionSource.Id, master)!;
    var redistributedWeek = redistributedProposal.Entries
        .Where(entry => DateOnly.Parse(entry.Date) >= new DateOnly(2027, 1, 3) && DateOnly.Parse(entry.Date) <= new DateOnly(2027, 1, 9))
        .ToArray();
    var redistributedWeeklyOffCounts = redistributionEmployees.ToDictionary(employee => employee.Id,
        employee => redistributedWeek.Count(entry => entry.EmployeeId == employee.Id && entry.Status == "off"));
    var unlockedCellsWereRebalanced = manuallyEditedSource.Entries
        .Join(redistributedProposal.Entries, source => (source.EmployeeId, source.Date), proposalEntry => (proposalEntry.EmployeeId, proposalEntry.Date),
            (source, proposalEntry) => (source, proposalEntry))
        .Where(pair => !pair.source.IsLocked && !pair.source.IsManualAnchor)
        .Any(pair => pair.source.Status != pair.proposalEntry.Status);
    var preservedManualLock = redistributedProposal.Entries.Single(entry => entry.EmployeeId == manuallyOffEmployee.Id && entry.Date == selectedRestDay.Date);
    Check(preservedManualLock is { Status: "off", IsLocked: true }
        && !preservedManualLock.IsManualAnchor
        && redistributedProposal.SourceScheduleId == redistributionSource.Id
        && unlockedCellsWereRebalanced
        && redistributedProposal.Entries.Count(entry => entry.Date == selectedRestDay.Date && entry.Status == "off") == 1,
        "reproposal preserves the explicit rest lock, redistributes unlocked cells and applies the one-rest-per-day limit");
    Check(redistributedWeek.Count(entry => entry.Status == "off") == 12
        && redistributedWeeklyOffCounts.Values.All(count => count == 2)
        && store.ValidateSchedule(redistributedProposal.Id)?.IsValid == true,
        "reproposal returns a valid complete 5x2 week with twelve total rest days and two per each of six employees");
    store.SaveSchedulingConfig(new SchedulingConfigUpdate(originalProposalConfig.WeeklyMinutes, originalProposalConfig.DaysOffPerWeek,
        originalProposalConfig.TargetWorkMinutesPerShift, originalProposalConfig.SundayStaffing, originalProposalConfig.MaxConsecutiveWorkDays,
        originalProposalConfig.DailyStaffing, originalProposalConfig.Shifts, originalProposalConfig.ShiftExceptions,
        originalProposalConfig.RestDayRules, originalProposalConfig.StrictSundayRotation), master);

    var impossibleProposalDepartment = store.AddDepartment("Cobertura impossível bloqueada", master);
    var impossibleProposalGroup = store.AddWorkGroup(new WorkGroupRequest("Equipe mínima", impossibleProposalDepartment.Id, null, null, false), master);
    var impossibleProposalEmployees = Enumerable.Range(1, 3)
        .Select(index => store.AddEmployee($"Equipe mínima {index}", impossibleProposalDepartment.Id, 2520, master))
        .ToArray();
    foreach (var employee in impossibleProposalEmployees)
        store.UpdateEmployee(employee.Id, employee.Name, impossibleProposalDepartment.Id, employee.WeeklyMinutes, true, master, impossibleProposalGroup.Id);
    var impossibleProposalSource = store.GenerateSchedule(2027, 2, impossibleProposalDepartment.Id, master);
    var impossibleDate = "2027-02-07";
    store.UpdateWorkGroup(impossibleProposalGroup.Id, new WorkGroupRequest("Equipe mínima", impossibleProposalDepartment.Id, 3, 3, false), master);
    var impossibleEntry = impossibleProposalSource.Entries.First(entry => entry.Date == impossibleDate && entry.Status == "off");
    store.SetScheduleEntryLock(impossibleProposalSource.Id, impossibleEntry.Id, true, master);
    store.SaveSchedulingConfig(new SchedulingConfigUpdate(originalProposalConfig.WeeklyMinutes, originalProposalConfig.DaysOffPerWeek,
        originalProposalConfig.TargetWorkMinutesPerShift, originalProposalConfig.SundayStaffing, originalProposalConfig.MaxConsecutiveWorkDays,
        originalProposalConfig.DailyStaffing, originalProposalConfig.Shifts, originalProposalConfig.ShiftExceptions,
        originalProposalConfig.RestDayRules, originalProposalConfig.StrictSundayRotation), master);
    var impossibleProposalCount = store.ListSchedules(year: 2027, month: 2).Count(schedule => schedule.DepartmentId == impossibleProposalDepartment.Id);
    var impossibleProposalDiagnostic = "";
    try { store.GenerateScheduleProposal(impossibleProposalSource.Id, master); }
    catch (InvalidOperationException exception) { impossibleProposalDiagnostic = exception.Message; }
    Check(impossibleProposalDiagnostic.Contains("5×2", StringComparison.OrdinalIgnoreCase)
        && (impossibleProposalDiagnostic.Contains("bloque", StringComparison.OrdinalIgnoreCase)
            || impossibleProposalDiagnostic.Contains("dimens", StringComparison.OrdinalIgnoreCase))
        && store.ListSchedules(year: 2027, month: 2).Count(schedule => schedule.DepartmentId == impossibleProposalDepartment.Id) == impossibleProposalCount,
        "proposal clearly diagnoses impossible locked 5x2 coverage and leaves no partial schedule");
    store.SaveSchedulingConfig(new SchedulingConfigUpdate(originalProposalConfig.WeeklyMinutes, originalProposalConfig.DaysOffPerWeek,
        originalProposalConfig.TargetWorkMinutesPerShift, originalProposalConfig.SundayStaffing, originalProposalConfig.MaxConsecutiveWorkDays,
        originalProposalConfig.DailyStaffing, originalProposalConfig.Shifts, originalProposalConfig.ShiftExceptions,
        originalProposalConfig.RestDayRules, originalProposalConfig.StrictSundayRotation), master);

    var conflictingProposalDepartment = store.AddDepartment("Conflito de bloqueio", master);
    var conflictingProposalEmployee = store.AddEmployee("Colaborador bloqueado", conflictingProposalDepartment.Id, 2520, master);
    var conflictingSource = store.GenerateSchedule(2027, 7, conflictingProposalDepartment.Id, master);
    var lockedWork = conflictingSource.Entries.First(entry => entry.Status == "work");
    store.SetScheduleEntryLock(conflictingSource.Id, lockedWork.Id, true, master);
    store.AddAvailability(new AvailabilityRequest(conflictingProposalEmployee.Id, lockedWork.Date, lockedWork.Date, "required_off", true), master);
    var failedProposal = false;
    try { store.GenerateScheduleProposal(conflictingSource.Id, master, patternOffset: 2); }
    catch (InvalidOperationException) { failedProposal = true; }
    Check(failedProposal && store.ListSchedules(year: 2027, month: 7).Count(schedule => schedule.DepartmentId == conflictingProposalDepartment.Id) == 1,
        "conflicting locked cells reject a proposal atomically without leaving a partial schedule");
    Check(december.Entries.Where(entry => entry.EmployeeId == workers[0].Id).Join(december.Entries.Where(entry => entry.EmployeeId == workers[1].Id), firstEntry => firstEntry.Date, secondEntry => secondEntry.Date, (firstEntry, secondEntry) => firstEntry.Status == secondEntry.Status).All(equal => equal), "must-work-together employees receive the same weekly work/off assignments");
    Check(!december.Entries.Where(entry => entry.EmployeeId == workers[2].Id && entry.Status == "off").Select(entry => entry.Date).Intersect(december.Entries.Where(entry => entry.EmployeeId == workers[3].Id && entry.Status == "off").Select(entry => entry.Date)).Any(), "cannot-share-day-off employees never receive overlapping days off");
    var initialValidation = store.ValidateSchedule(december.Id)!;
    Check(initialValidation.IsValid && initialValidation.CheckedCompleteWeeks == 3 && initialValidation.BoundaryWeeksNotFullyEvaluated == 2,
        "validator checks complete weeks and reports both partial December boundary weeks");
    var completeWeeks = december.Entries.Select(entry => entry.Date).Distinct().GroupBy(date =>
    {
        var parsedDate = DateOnly.Parse(date);
        return parsedDate.AddDays(-(int)parsedDate.DayOfWeek);
    }).Where(week => week.Count() == 7).Select(week => week.Key).ToHashSet();
    Check(completeWeeks.Count == 3, "December 2026 has three complete in-month operational weeks");
    Check(december.Entries.GroupBy(entry => (entry.EmployeeId, WeekStart: DateOnly.Parse(entry.Date).AddDays(-(int)DateOnly.Parse(entry.Date).DayOfWeek)))
        .Where(employeeWeek => completeWeeks.Contains(employeeWeek.Key.WeekStart))
        .All(employeeWeek => employeeWeek.Count(entry => entry.Status == "off") == 2 && employeeWeek.Count(entry => entry.Status == "work") == 5),
        "each employee receives exactly five workdays and two off-days in complete Sunday–Saturday weeks");

    var collisionDetected = false;
    try { store.GenerateSchedule(2026, 12, department.Id, master); }
    catch (InvalidOperationException) { collisionDetected = true; }
    Check(collisionDetected, "generation refuses to overwrite an existing period");

    // Exercise the additive schema migration from v1, which derives roster membership from entries.
    using (var legacyConnection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = configuration.GetDatabasePath() }.ToString()))
    {
        legacyConnection.Open();
        using var legacy = legacyConnection.CreateCommand();
        legacy.CommandText = "PRAGMA foreign_keys=OFF; DROP TABLE schedule_employees; DROP INDEX ix_schedules_active_drafts; ALTER TABLE schedules DROP COLUMN is_closed; ALTER TABLE work_groups DROP COLUMN alternate_shift_id; ALTER TABLE work_groups DROP COLUMN shift_id; ALTER TABLE schedule_entries DROP COLUMN shift_id; PRAGMA user_version=1;";
        legacy.ExecuteNonQuery();
    }

    var restoredStore = new AppStore(new AppConfiguration());
    Check(restoredStore.ListEmployees(department.Id).Count == 7, "employees persist across store re-open");
    var persistedAssignment = restoredStore.ListEmployees(department.Id).Single(item => item.Id == workers[0].Id);
    Check(persistedAssignment.DepartmentId == department.Id && persistedAssignment.WeeklyMinutes == 2520 && persistedAssignment.GroupId == group.Id && persistedAssignment.SubgroupId == subgroup.Id,
        "employee sector, weekly minutes, group and subgroup persist across store re-open");
    var persistedSchedules = restoredStore.ListSchedules();
    Check(persistedSchedules.Any(schedule => schedule.Id == december.Id && schedule.Status == "draft")
        && persistedSchedules.Any(schedule => schedule.Id == proposal.Id && schedule.SourceScheduleId == december.Id),
        "source and reproposal persist across store re-open and additive migration");
    using (var v9Connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = configuration.GetDatabasePath() }.ToString()))
    {
        v9Connection.Open();
        using var v9Shape = v9Connection.CreateCommand();
        v9Shape.CommandText = "ALTER TABLE schedule_entries DROP COLUMN is_manual_anchor; UPDATE settings SET value='9' WHERE key='schema_version'; PRAGMA user_version=9;";
        v9Shape.ExecuteNonQuery();
    }
    var migratedV9Schedule = restoredStore.GetSchedule(december.Id)!;
    Check(migratedV9Schedule.Entries.Count == december.Entries.Count
        && migratedV9Schedule.Entries.All(entry => !entry.IsManualAnchor)
        && migratedV9Schedule.Entries.Single(entry => entry.Id == entryToLock.Id).IsLocked,
        "schema v9-to-v13 migrations add manual-anchor, contract-hours, employment-date, absence snapshots and holiday scope without changing schedule entries or explicit locks");
    using (var migratedConnection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = configuration.GetDatabasePath() }.ToString()))
    {
        migratedConnection.Open();
        using var migrationCheck = migratedConnection.CreateCommand();
        migrationCheck.CommandText = "SELECT (SELECT user_version FROM pragma_user_version),COUNT(*) FROM schedule_employees WHERE schedule_id=$id";
        migrationCheck.Parameters.AddWithValue("$id", december.Id);
        using var reader = migrationCheck.ExecuteReader();
        Check(reader.Read() && reader.GetInt32(0) == 13 && reader.GetInt32(1) == 7, "schema v1 migrates to v13 with frozen shift IDs and preserves the roster");
    }
    using (var legacyConnection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = configuration.GetDatabasePath() }.ToString()))
    {
        legacyConnection.Open();
        using var legacy = legacyConnection.CreateCommand();
        legacy.CommandText = "ALTER TABLE work_groups DROP COLUMN alternate_shift_id; ALTER TABLE work_groups DROP COLUMN shift_id; ALTER TABLE schedule_entries DROP COLUMN shift_id; PRAGMA user_version=6;";
        legacy.ExecuteNonQuery();
    }
    Check(restoredStore.GetSchedule(december.Id)?.Entries.All(entry => entry.ShiftId == "default") == true,
        "schema v6 to v13 migration backfills legacy schedule entries to the stable default shift without losing schedule rows");
    using (var v7CheckConnection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = configuration.GetDatabasePath() }.ToString()))
    {
        v7CheckConnection.Open();
        using var v7Check = v7CheckConnection.CreateCommand();
        v7Check.CommandText = "SELECT (SELECT user_version FROM pragma_user_version),(SELECT value FROM settings WHERE key='schema_version')";
        using var reader = v7Check.ExecuteReader();
        Check(reader.Read() && reader.GetInt32(0) == 13 && reader.GetString(1) == "13", "schema v6 upgrades atomically to v13 and keeps the reported schema version consistent");
    }
    Check(restoredStore.ListAbsenceCategories().Count >= 28 && restoredStore.ListAbsenceCategories().All(category => category.PrivateAdminNote is null),
        "schema v13 migration includes absence policy snapshots, holiday sector scope, retroactive-rest, contract-hours and employment-date storage without default private notes");
    Check(restoredStore.ListEmployeeConstraints().Any(item => item.Id == sameWorkPattern.Id && item.Kind == "must_work_together")
    && restoredStore.ListEmployeeConstraints().Any(item => item.Id == separateDaysOff.Id && item.Kind == "cannot_share_day_off"), "schema v1 migration preserves existing relationships and the new no-overlapping-days-off kind");
    Check(restoredStore.ListSchedules(publicOnly: true).Count == 0, "draft schedules are hidden from public listing");

    var weekOffEntry = december.Entries.First(entry => entry.Status == "off" && DateOnly.Parse(entry.Date) >= new DateOnly(2026, 12, 6) && DateOnly.Parse(entry.Date) <= new DateOnly(2026, 12, 12));
    var editedEntry = restoredStore.UpdateScheduleEntry(december.Id, weekOffEntry.Id, "work", master);
    Check(editedEntry is { Status: "work", IsLocked: false, IsManualAnchor: true }, "manual draft edits are automatically anchored for a later proposal without becoming explicit admin locks");
    var invalidValidation = restoredStore.ValidateSchedule(december.Id)!;
    Check(!invalidValidation.IsValid && invalidValidation.Issues.Any(issue => issue.Code == "weekly_balance"), "manual edit that breaks a complete 5x2 week is reported");
    var blockedPublish = restoredStore.PublishSchedule(december.Id, master);
    Check(blockedPublish is { Published: false } && blockedPublish.Validation.Issues.Any(issue => issue.Code == "weekly_balance"), "invalid structural schedule cannot be published");
    restoredStore.SetScheduleEntryLock(december.Id, weekOffEntry.Id, false, master);
    Check(restoredStore.UpdateScheduleEntry(december.Id, weekOffEntry.Id, "off", master) is { Status: "off", IsLocked: false, IsManualAnchor: true }, "a manually anchored draft cell can be unlocked and edited again");
    Check(restoredStore.ValidateSchedule(december.Id)?.IsValid == true, "repaired 5x2 pattern validates again");
    Check(restoredStore.PublishSchedule(december.Id, master)?.Published == true, "valid draft can be published");
    Check(restoredStore.ListSchedules(publicOnly: true, 2026, 12).Count == 1, "only published schedules appear publicly");
    var publicJson = JsonSerializer.Serialize(restoredStore.ListPublicSchedules(2026, 12), new JsonSerializerOptions(JsonSerializerDefaults.Web));
    Check(publicJson.Contains("employeeName", StringComparison.Ordinal) && !publicJson.Contains("employeeId", StringComparison.Ordinal) && !publicJson.Contains("departmentId", StringComparison.Ordinal) && !publicJson.Contains("password", StringComparison.Ordinal), "public schedule DTO omits employee IDs, department IDs, credentials and admin-only fields");
    Check(restoredStore.UpdateScheduleEntry(december.Id, weekOffEntry.Id, "work", master) is null, "published schedule entries are immutable");
    Check(restoredStore.DeactivateEmployee(workers[0].Id, master), "employee can be soft-deactivated");
    var publicSchedule = restoredStore.GetSchedule(december.Id, publicOnly: true)!;
    Check(publicSchedule.Entries.Count == 6 * 31, "public schedule excludes inactive collaborator records");
    var restoredDraft = restoredStore.RestoreSchedule(december.Id, master);
    Check(restoredDraft?.Status == "draft", "published schedule restores as a separate draft");
    Check(restoredDraft is not null && restoredStore.ValidateSchedule(restoredDraft.Id)?.IsValid == true, "restored draft preserves employee roster and validation");
    Check(restoredDraft is not null && restoredStore.PublishSchedule(restoredDraft.Id, master)?.Published == true,
        "a restored revision can be published as the new official schedule");
    Check(restoredStore.GetSchedule(december.Id)?.Status == "closed"
        && restoredStore.ListSchedules(publicOnly: true, 2026, 12).Single().Id == restoredDraft!.Id,
        "publishing a replacement atomically closes the previous revision and leaves only the current one public");

    var january = restoredStore.GenerateSchedule(2027, 1, department.Id, master);
    var januaryContinuity = restoredStore.ValidateSchedule(january.Id)!;
    Check(januaryContinuity.IsValid && januaryContinuity.BoundaryWeeksNotFullyEvaluated == 1, "January 2027 generation honors the frozen December roster across New Year and leaves only February unevaluated");
    var removedEntry = january.Entries.First(entry => entry.EmployeeId == workers[1].Id && entry.Date == "2027-01-04");
    using (var corruptConnection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = configuration.GetDatabasePath() }.ToString()))
    {
        corruptConnection.Open();
        using var removeEntry = corruptConnection.CreateCommand();
        removeEntry.CommandText = "DELETE FROM schedule_entries WHERE id=$id";
        removeEntry.Parameters.AddWithValue("$id", removedEntry.Id);
        removeEntry.ExecuteNonQuery();
    }
    var missingEntryValidation = restoredStore.ValidateSchedule(january.Id)!;
    Check(!missingEntryValidation.IsValid && missingEntryValidation.Issues.Any(issue => issue.Code == "missing_entry" && issue.Date == "2027-01-04"), "validator detects missing entries against frozen roster membership");
    Check(missingEntryValidation.BoundaryWeeksNotFullyEvaluated == 1, "January carries the saved December 2026 roster through the year boundary and reports only the unevaluated February edge");
    Check(restoredStore.PublishSchedule(january.Id, master)?.Published == false, "missing calendar entry blocks publication");

    var february = restoredStore.GenerateSchedule(2027, 2, department.Id, master);
    Check(restoredStore.CloseSchedule(february.Id, master), "draft schedule can be closed without deleting its history");
    Check(restoredStore.GetSchedule(february.Id)?.Status == "closed", "closed draft is retained with a closed status");
    var differentFebruary = restoredStore.GenerateSchedule(2027, 2, department.Id, master, patternOffset: 3);
    Check(differentFebruary.Status == "draft" && restoredStore.ValidateSchedule(differentFebruary.Id)?.IsValid == true, "a different valid 5x2 variation can be generated after closing a draft");
    Check(february.Entries.Where(entry => entry.EmployeeId == workers[1].Id).Select(entry => (entry.Date, entry.Status))
        .SequenceEqual(differentFebruary.Entries.Where(entry => entry.EmployeeId == workers[1].Id).Select(entry => (entry.Date, entry.Status))) == false,
        "schedule variations produce a different off-day distribution");
    Check(restoredStore.CloseSchedule(restoredDraft!.Id, master), "current published schedule can be closed from administration");
    Check(restoredStore.GetSchedule(december.Id, publicOnly: true) is null && restoredStore.GetSchedule(restoredDraft.Id, publicOnly: true) is null
        && restoredStore.ListSchedules(publicOnly: true, 2026, 12).Count == 0,
        "closing the current published schedule removes public access while preserving all historical revisions");

    var rules = restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 504, 3, 5,
        [new DailyStaffingDto("2027-03-03", 5, department.Id), new DailyStaffingDto("2027-03-04", 7, department.Id)],
        Enumerable.Range(0, 7).Select(day => new ShiftRuleDto(day, "09:00", "19:24", 120, "13:00", "15:00")).ToArray()), master);
    Check(restoredStore.GetSchedulingConfig().Shifts.Count == 7 && restoredStore.GetSchedulingConfig().Shifts.All(shift => shift.StartTime == "09:00") && rules.Shifts.Single(shift => shift.DayOfWeek == 3).BreakEndTime == "15:00", "weekly schedule rules persist split shifts using integer minutes");
    var vacation = restoredStore.AddAvailability(new AvailabilityRequest(workers[1].Id, "2027-03-08", "2027-03-08", "vacation", true), master);
    var requiredOff = restoredStore.AddAvailability(new AvailabilityRequest(workers[2].Id, "2027-03-10", "2027-03-10", "required_off", true), master);
    var occurrence = restoredStore.AddAvailability(new AvailabilityRequest(workers[3].Id, "2027-03-06", "2027-03-06", "special_occurrence", false, "Evento especial"), master);
    var restoreOccurrenceCategory = restoredStore.AddAbsenceCategory(new AbsenceCategoryRequest("Anotação pública de auditoria", "APA", "Snapshot de política pública", "#4477AA", true, false, false, false, true, true, "Evento público congelado"), master);
    var snapshottedOccurrence = restoredStore.AddAvailability(new AvailabilityRequest(workers[4].Id, "2027-03-07", "2027-03-07", "special_occurrence", false, null, restoreOccurrenceCategory.Id), master);
    var workingHoliday = restoredStore.AddHoliday(new HolidayRequest("2027-03-03", "Feriado com expediente", "optional", true), master);
    var holiday = restoredStore.AddHoliday(new HolidayRequest("2027-03-04", "Feriado sem expediente", "national", false), master);
    var sundayHoliday = restoredStore.AddHoliday(new HolidayRequest("2027-03-07", "Domingo sem expediente", "municipal", false), master);
    var march = restoredStore.GenerateSchedule(2027, 3, department.Id, master);
    Check(march.Entries.Where(entry => entry.Date == vacation.StartDate && entry.EmployeeId == workers[1].Id).All(entry => entry.Status == "off"), "generation honors an employee vacation as a hard work block");
    Check(march.Entries.Where(entry => entry.Date == requiredOff.StartDate && entry.EmployeeId == workers[2].Id).All(entry => entry.Status == "off"), "generation honors mandatory employee-specific days off");
    Check(restoredStore.ListAvailability(workers[3].Id).Any(item => item.Id == occurrence.Id && item.Kind == "special_occurrence"), "special occurrences remain distinct from ordinary days off");
    Check(march.Entries.Where(entry => entry.Date == holiday.Date).All(entry => entry.Status == "off"), "generation honors an explicitly non-working holiday");
    Check(march.Entries.Where(entry => entry.Date == holiday.Date).All(entry => entry.Status == "off") && march.Entries.Where(entry => entry.Date == sundayHoliday.Date).All(entry => entry.Status == "off"), "closed holidays force every scheduled employee to rest, including a Sunday holiday");
    Check(march.Entries.Count(entry => entry.Date == holiday.Date && entry.Status == "work") == 0 && march.Entries.Count(entry => entry.Date == sundayHoliday.Date && entry.Status == "work") == 0, "no-expediente holiday dates have zero scheduled coverage");
    Check(march.Entries.Count(entry => entry.Date == "2027-03-03" && entry.Status == "work") >= 5, "generation satisfies feasible per-date staffing demand");
    Check(march.Entries.Count(entry => entry.Date == workingHoliday.Date && entry.Status == "work") >= 5, "a holiday configured with work allowed keeps the regular daily coverage demand");
    Check(march.Entries.Where(entry => entry.Date == "2027-03-03" && entry.Status == "work").All(entry => entry.StartTime == "09:00" && entry.BreakStartTime == "13:00" && entry.BreakEndTime == "15:00" && entry.EndTime == "19:24" && entry.ScheduledMinutes == 504), "generated entries freeze the 09:00–13:00 / 15:00–19:24 split shift as 504 minutes");
    var metricValidation = restoredStore.ValidateSchedule(march.Id)!;
    Check(!metricValidation.Issues.Any(issue => (issue.Date == holiday.Date || issue.Date == sundayHoliday.Date) && issue.Code is "daily_staffing_shortage" or "daily_staffing_excess" or "shift_staffing_shortage" or "shift_staffing_excess" or "sunday_staffing_shortage" or "group_min_staff" or "group_max_staff" or "subgroup_min_staff" or "subgroup_max_staff" or "rest_day_limit"), "closed holidays suppress ordinary daily, Sunday, group, subgroup and rest-day-limit validation");
    Check(!metricValidation.Issues.Any(issue => issue.EmployeeId == workers[2].Id && issue.Date == holiday.Date && issue.Code == "employee_relationship"), "an enterprise closure does not violate a pairwise prohibition on ordinary shared rest days");
    Check(!metricValidation.Issues.Any(issue => issue.Code == "weekly_balance" && issue.Date == "2027-03-07"), "5x2 validation counts the Sunday enterprise closure as one of the two weekly rest days without a false balance error");
    Check(metricValidation.EmployeeMetrics is { Count: 6 } && metricValidation.EmployeeMetrics.All(metric => metric.MinutesScheduledInMonth >= 0 && metric.MinutesContractedPerWeek == 2520 && metric.MaximumDailyMinutes == 504 && metric.MaximumWeeklyMinutes == 2520), "validation reports daily, weekly and monthly metrics alongside the 2,520-minute contract");
    Check(metricValidation.EmployeeMetrics!.All(metric => metric.OffDays == march.Entries.Count(entry => entry.EmployeeId == metric.EmployeeId && entry.Status == "off" && entry.Date != holiday.Date && entry.Date != sundayHoliday.Date)), "ordinary off-day metrics exclude company-closure dates");
    Check(metricValidation.EmployeeMetrics!.All(metric => metric.HolidaysWorked == march.Entries.Count(entry => entry.EmployeeId == metric.EmployeeId && entry.Status == "work" && new[] { workingHoliday.Date, holiday.Date, sundayHoliday.Date }.Contains(entry.Date))), "HolidaysWorked counts only actual work entries on configured holidays and excludes no-work closure dates");
    Check(metricValidation.EmployeeMetrics!.All(metric => metric.WeeklyRestMinutesObserved is >= 1440), "continuous weekly rest is measured from adjacent shift snapshots when the full week is available");
    var standardWeekTotals = march.Entries.Where(entry => DateOnly.Parse(entry.Date) >= new DateOnly(2027, 3, 14) && DateOnly.Parse(entry.Date) <= new DateOnly(2027, 3, 20)).GroupBy(entry => entry.EmployeeId)
        .Select(grouping => grouping.Where(entry => entry.Status == "work").Sum(entry => entry.ScheduledMinutes ?? 0)).ToArray();
    Check(standardWeekTotals.Length == 6 && standardWeekTotals.All(minutes => minutes == 2520), "a regular week without a company closure keeps five workdays at 504 minutes (2,520 minutes total)");
    Check(march.Entries.Count(entry => DateOnly.Parse(entry.Date).DayOfWeek == DayOfWeek.Sunday && entry.Status == "work") >= 3, "generation applies the configured Sunday staffing floor");
    Check(restoredStore.ValidateSchedule(march.Id)?.IsValid == true, "generated schedule validates configured blocked dates and staffing demand");
    var marchDocument = new SchedulePdfDocument(restoredStore.GetCompanyName()!, march.Year, march.Month, march.DepartmentName, march.Status, true,
        march.Entries.Select(entry => new SchedulePdfEntry(DateOnly.Parse(entry.Date), entry.EmployeeName, entry.Status, entry.StartTime, entry.EndTime)).ToArray());
    var pdfBytes = new SchedulePdfExportService().Render(marchDocument, SchedulePdfFormat.Matrix);
    Check(System.Text.Encoding.ASCII.GetString(pdfBytes, 0, 8).StartsWith("%PDF-", StringComparison.Ordinal), "matrix export renders a standalone PDF with a preview-marked draft");
    Check(restoredStore.PublishSchedule(march.Id, master)?.Published == true, "a schedule satisfying configured, 5x2 and staffing rules can be published");
    restoredStore.DeleteAbsenceCategory(restoreOccurrenceCategory.Id, master);
    restoredStore.DeleteHoliday(workingHoliday.Id, master);
    using (var livePolicyConnection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = configuration.GetDatabasePath() }.ToString()))
    {
        livePolicyConnection.Open();
        using var mutateLivePolicy = livePolicyConnection.CreateCommand();
        mutateLivePolicy.CommandText = "UPDATE availability_records SET included_in_scheduled_hours_snapshot=1,affects_rotation_snapshot=0,publicly_visible_snapshot=0,public_note_snapshot='Política atualizada após geração' WHERE id=$occurrence; UPDATE holidays SET name='Nome atual alterado' WHERE id=$holiday;";
        mutateLivePolicy.Parameters.AddWithValue("$occurrence", snapshottedOccurrence.Id);
        mutateLivePolicy.Parameters.AddWithValue("$holiday", workingHoliday.Id);
        mutateLivePolicy.ExecuteNonQuery();
    }
    var restoredMarch = restoredStore.RestoreSchedule(march.Id, master)!;
    using (var snapshotConnection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = configuration.GetDatabasePath() }.ToString()))
    {
        snapshotConnection.Open();
        using var compareSnapshots = snapshotConnection.CreateCommand();
        compareSnapshots.CommandText = "SELECT original.occurrence_included_hours,original.occurrence_affects_rotation,original.public_occurrence_note,copy.occurrence_included_hours,copy.occurrence_affects_rotation,copy.public_occurrence_note,(SELECT holiday_name FROM schedule_holiday_snapshots WHERE schedule_id=$copy AND holiday_date='2027-03-03'),(SELECT holiday_name FROM schedule_holiday_snapshots WHERE schedule_id=$original AND holiday_date='2027-03-03') FROM schedule_entries original JOIN schedule_entries copy ON copy.employee_id=original.employee_id AND copy.work_date=original.work_date WHERE original.schedule_id=$original AND copy.schedule_id=$copy AND original.employee_id=$employee AND original.work_date='2027-03-07'";
        compareSnapshots.Parameters.AddWithValue("$original", march.Id);
        compareSnapshots.Parameters.AddWithValue("$copy", restoredMarch.Id);
        compareSnapshots.Parameters.AddWithValue("$employee", workers[4].Id);
        using var reader = compareSnapshots.ExecuteReader();
        Check(reader.Read() && reader.GetInt32(0) == 0 && reader.GetInt32(1) == 1 && reader.GetString(2) == "Evento público congelado"
            && reader.GetInt32(3) == 0 && reader.GetInt32(4) == 1 && reader.GetString(5) == "Evento público congelado"
            && reader.GetString(6) == "Feriado com expediente" && reader.GetString(7) == "Feriado com expediente",
            "restore-as-draft preserves v12 occurrence policy/public-note snapshots and v13 holiday labels after live policies change");
    }
    restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 504, 3, 5, [], [new ShiftRuleDto(3, "10:00", "20:24", 120)]), master);
    var immutablePublicSnapshot = restoredStore.ListPublicSchedules(2027, 3).Single().Entries.First(entry => entry.Date == "2027-03-03" && entry.Status == "work");
    Check(immutablePublicSnapshot.StartTime == "09:00" && immutablePublicSnapshot.EndTime == "19:24", "published public hours remain frozen after current shift rules change");

    restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 504, 3, 5,
        [new DailyStaffingDto("2027-04-06", 99, department.Id)],
        [new ShiftRuleDto(3, "09:00", "19:24", 120, "13:00", "15:00")]), master);
    var impossible = false;
    try { restoredStore.GenerateSchedule(2027, 4, department.Id, master); }
    catch (InvalidOperationException exception) { impossible = exception.Message.Contains("Dimensionamento", StringComparison.OrdinalIgnoreCase); }
    Check(impossible && !restoredStore.ListSchedules().Any(item => item.Year == 2027 && item.Month == 4 && item.DepartmentId == department.Id), "intentionally impossible staffing is diagnosed and leaves no falsely valid draft");

    restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 504, 3, 5, [], [new ShiftRuleDto(3, "09:00", "19:24", 120, "13:00", "15:00")], [new ShiftExceptionDto("2027-05-12", "10:00", "18:24", 60)]), master);
    var may = restoredStore.GenerateSchedule(2027, 5, department.Id, master);
    var exceptionEntries = may.Entries.Where(entry => entry.Date == "2027-05-12" && entry.Status == "work").ToArray();
    Check(exceptionEntries.Length > 0 && exceptionEntries.All(entry => entry.StartTime == "10:00" && entry.EndTime == "18:24" && entry.ScheduledMinutes == 444), "dated shift exceptions override the weekly shift and persist their minute totals in schedule entries");

    var constrainedDepartment = restoredStore.AddDepartment("Equipes com folgas incompatíveis", master);
    var constrainedWorkers = Enumerable.Range(1, 4).Select(index => restoredStore.AddEmployee($"Equipe restrita {index}", constrainedDepartment.Id, 2520, master)).ToArray();
    for (var a = 0; a < constrainedWorkers.Length; a++)
        for (var b = a + 1; b < constrainedWorkers.Length; b++)
            restoredStore.AddEmployeeConstraint(new EmployeeConstraintRequest(constrainedWorkers[a].Id, constrainedWorkers[b].Id, "cannot_share_day_off"), master);
    var incompatibleDaysOffRejected = false;
    try { restoredStore.GenerateSchedule(2027, 6, constrainedDepartment.Id, master); }
    catch (InvalidOperationException exception) { incompatibleDaysOffRejected = exception.Message.Contains("5×2", StringComparison.Ordinal); }
    Check(incompatibleDaysOffRejected && !restoredStore.ListSchedules().Any(item => item.Year == 2027 && item.Month == 6 && item.DepartmentId == constrainedDepartment.Id), "pairwise no-overlapping-days-off constraints with eight rest-days for seven dates are diagnosed and leave no draft");

    // Fair Sunday rotation is scoped to a sector and derives its persisted state
    // only from published schedules. Five workers with two required each Sunday
    // exercises the non-divisible team-size transition over consecutive months.
    var rotationDepartment = restoredStore.AddDepartment("Rodízio de domingos", master);
    var rotationWorkers = Enumerable.Range(1, 5).Select(index => restoredStore.AddEmployee($"Rodízio {index}", rotationDepartment.Id, 2520, master)).ToArray();
    var rotationVacation = restoredStore.AddAvailability(new AvailabilityRequest(rotationWorkers[0].Id, "2028-04-02", "2028-04-02", "vacation", true), master);
    var rotationCountingCategory = restoredStore.AddAbsenceCategory(new AbsenceCategoryRequest("Ausência que consome rodízio", "ACR", "", "#EAB308", true, true, false, false, true, false), master);
    var rotationCountingAbsence = restoredStore.AddAvailability(new AvailabilityRequest(rotationWorkers[1].Id, "2028-04-02", "2028-04-02", "special_occurrence", false, CategoryId: rotationCountingCategory.Id), master);
    var strictRotationConfig = restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 504, 2, 5, [], [], StrictSundayRotation: true), master);
    Check(strictRotationConfig.StrictSundayRotation && restoredStore.GetSchedulingConfig().StrictSundayRotation,
        "strict Sunday rotation setting persists through the API store");
    var aprilRotation = restoredStore.GenerateSchedule(2028, 4, rotationDepartment.Id, master);
    Check(aprilRotation.Entries.Single(entry => entry.EmployeeId == rotationVacation.EmployeeId && entry.Date == "2028-04-02").Status == "off",
        "an employee vacation suspends Sunday eligibility without consuming that participant's turn");
    using (var rotationSnapshotConnection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = restoredStore.DatabasePath }.ToString()))
    {
        rotationSnapshotConnection.Open();
        using var rotationSnapshot = rotationSnapshotConnection.CreateCommand();
        rotationSnapshot.CommandText = "SELECT occurrence_affects_rotation FROM schedule_entries WHERE schedule_id=$schedule AND employee_id=$employee AND work_date='2028-04-02'";
        rotationSnapshot.Parameters.AddWithValue("$schedule", aprilRotation.Id);
        rotationSnapshot.Parameters.AddWithValue("$employee", rotationCountingAbsence.EmployeeId);
        Check(Convert.ToInt32(rotationSnapshot.ExecuteScalar()) == 1, "affectsRotation is frozen onto the schedule's Sunday cell for subsequent published rotation history");
    }
    Check(restoredStore.PublishSchedule(aprilRotation.Id, master)?.Published == true, "first sector schedule can be published to establish Sunday rotation history");
    var mayRotationDraft = restoredStore.GenerateSchedule(2028, 5, rotationDepartment.Id, master);
    Check(restoredStore.CloseSchedule(mayRotationDraft.Id, master), "closing an unpublished schedule leaves the Sunday rotation eligible for regeneration");
    var mayRotation = restoredStore.GenerateSchedule(2028, 5, rotationDepartment.Id, master);
    Check(mayRotation.Entries.Select(entry => (entry.EmployeeId, entry.Date, entry.Status)).SequenceEqual(mayRotationDraft.Entries.Select(entry => (entry.EmployeeId, entry.Date, entry.Status))), "discarded drafts do not advance or perturb deterministic Sunday rotation");
    Check(restoredStore.PublishSchedule(mayRotation.Id, master)?.Published == true,
        "next sector schedule can be published after continuing the prior month's Sunday rotation");
    var juneRotation = restoredStore.GenerateSchedule(2028, 6, rotationDepartment.Id, master);
    var cumulativeSundayWork = aprilRotation.Entries.Concat(mayRotation.Entries).Concat(juneRotation.Entries)
        .Where(entry => entry.Status == "work" && DateOnly.Parse(entry.Date).DayOfWeek == DayOfWeek.Sunday)
        .GroupBy(entry => entry.EmployeeId).ToDictionary(grouping => grouping.Key, grouping => grouping.Count());
    Check(rotationWorkers.All(worker => cumulativeSundayWork.ContainsKey(worker.Id)) && cumulativeSundayWork.Values.Max() - cumulativeSundayWork.Values.Min() <= 2,
        "uneven Sunday staffing stays balanced across published periods when the eligible team is not divisible by the Sunday target");
    var strictCounts = rotationWorkers.ToDictionary(worker => worker.Id, _ => 0, StringComparer.Ordinal);
    var strictCycleValid = true;
    var strictScheduleEntries = aprilRotation.Entries.Concat(mayRotation.Entries).Concat(juneRotation.Entries).ToArray();
    var strictSundays = strictScheduleEntries
        .Where(entry => entry.Status == "work" && DateOnly.Parse(entry.Date).DayOfWeek == DayOfWeek.Sunday)
        .GroupBy(entry => entry.Date).OrderBy(grouping => grouping.Key, StringComparer.Ordinal);
    foreach (var sunday in strictSundays)
    {
        var selected = sunday.Select(entry => entry.EmployeeId).ToHashSet(StringComparer.Ordinal);
        var sundayDate = DateOnly.Parse(sunday.Key);
        var eligibleIds = rotationWorkers.Select(worker => worker.Id).Where(employeeId =>
        {
            if (sunday.Key == "2028-04-02" && employeeId == rotationVacation.EmployeeId) return false;
            var consecutive = 0;
            for (var previous = sundayDate.AddDays(-1); consecutive < 5; previous = previous.AddDays(-1))
            {
                var status = strictScheduleEntries.FirstOrDefault(entry => entry.EmployeeId == employeeId && entry.Date == previous.ToString("yyyy-MM-dd"))?.Status;
                if (status != "work") break;
                consecutive++;
            }
            return consecutive < 5;
        }).ToHashSet(StringComparer.Ordinal);
        if (selected.Count != 2 || selected.Any(employeeId => eligibleIds.Where(id => id != employeeId && !selected.Contains(id)).Any(id => strictCounts[id] < strictCounts[employeeId])))
            strictCycleValid = false;
        foreach (var employeeId in selected) strictCounts[employeeId]++;
        if (sunday.Key == "2028-04-02" && !selected.Contains(rotationCountingAbsence.EmployeeId)) strictCounts[rotationCountingAbsence.EmployeeId]++;
    }
    Check(strictCycleValid, "strict Sunday rotation assigns the exact target without repeating before all eligible employees participate");

    var shiftDepartment = restoredStore.AddDepartment("Turnos por equipe", master);
    var openingGroup = restoredStore.AddWorkGroup(new WorkGroupRequest("Abertura", shiftDepartment.Id, null, null, true, "opening", "closing"), master);
    var closingGroup = restoredStore.AddWorkGroup(new WorkGroupRequest("Fechamento", shiftDepartment.Id, null, null, true, "closing", "opening"), master);
    var openingWorkers = Enumerable.Range(1, 2).Select(index => restoredStore.AddEmployee($"Abertura {index}", shiftDepartment.Id, 2520, master)).ToArray();
    var closingWorkers = Enumerable.Range(1, 2).Select(index => restoredStore.AddEmployee($"Fechamento {index}", shiftDepartment.Id, 2520, master)).ToArray();
    foreach (var worker in openingWorkers) restoredStore.UpdateEmployee(worker.Id, worker.Name, shiftDepartment.Id, worker.WeeklyMinutes, true, master, openingGroup.Id);
    foreach (var worker in closingWorkers) restoredStore.UpdateEmployee(worker.Id, worker.Name, shiftDepartment.Id, worker.WeeklyMinutes, true, master, closingGroup.Id);
    var twoShiftRules = Enumerable.Range(0, 7)
        .SelectMany(day => new[]
        {
            new ShiftRuleDto(day, "08:00", "16:00", 60, ShiftId: "opening", Name: "Abertura"),
            new ShiftRuleDto(day, "12:00", "20:00", 60, ShiftId: "closing", Name: "Fechamento")
        }).ToArray();
    var crossDepartmentDemandRejected = false;
    try
    {
        restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 420, null, 5,
            [new DailyStaffingDto("2031-01-06", 1, department.Id, openingGroup.Id, ShiftId: "opening")], twoShiftRules), master);
    }
    catch (ArgumentException exception) { crossDepartmentDemandRejected = exception.Message.Contains("setor", StringComparison.OrdinalIgnoreCase); }
    Check(crossDepartmentDemandRejected, "daily staffing cannot pair a department with a group owned by another department");
    var unknownShiftDemandRejected = false;
    try
    {
        restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 420, null, 5,
            [new DailyStaffingDto("2031-01-06", 0, shiftDepartment.Id, ShiftId: "missing-shift")], twoShiftRules), master);
    }
    catch (ArgumentException exception) { unknownShiftDemandRejected = exception.Message.Contains("não possui horário", StringComparison.OrdinalIgnoreCase); }
    Check(unknownShiftDemandRejected, "per-shift demand rejects an unknown shift during configuration instead of failing only at generation time");
    var exceptionBackedShiftAccepted = true;
    try
    {
        restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 420, null, 5,
            [new DailyStaffingDto("2031-01-05", 0, shiftDepartment.Id, ShiftId: "special")], [],
            [new ShiftExceptionDto("2031-01-05", "10:00", "18:00", 0, ShiftId: "special")]), master);
    }
    catch (ArgumentException) { exceptionBackedShiftAccepted = false; }
    Check(exceptionBackedShiftAccepted, "a matching dated shift exception can define a shift-specific staffing demand without a weekly rule");
    restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 420, null, 5,
        [new DailyStaffingDto("2031-01-06", 1, shiftDepartment.Id, openingGroup.Id, ShiftId: "opening", MaximumWorkers: 1),
         new DailyStaffingDto("2031-01-06", 1, shiftDepartment.Id, closingGroup.Id, ShiftId: "closing", MaximumWorkers: 1)], twoShiftRules), master);
    var oddMonthShifts = restoredStore.GenerateSchedule(2031, 1, shiftDepartment.Id, master);
    Check(oddMonthShifts.Entries.Where(entry => entry.Status == "work" && openingWorkers.Any(worker => worker.Id == entry.EmployeeId)).All(entry => entry.ShiftId == "opening" && entry.StartTime == "08:00")
        && oddMonthShifts.Entries.Where(entry => entry.Status == "work" && closingWorkers.Any(worker => worker.Id == entry.EmployeeId)).All(entry => entry.ShiftId == "closing" && entry.StartTime == "12:00"),
        "multiple daily shift rules assign each group to its configured shift and freeze the matching hours");
    Check(oddMonthShifts.Entries.Count(entry => entry.Date == "2031-01-06" && entry.Status == "work" && openingWorkers.Any(worker => worker.Id == entry.EmployeeId)) == 1
        && oddMonthShifts.Entries.Count(entry => entry.Date == "2031-01-06" && entry.Status == "work" && closingWorkers.Any(worker => worker.Id == entry.EmployeeId)) == 1,
        "generation satisfies exact per-date/per-shift coverage bounds");
    var evenMonthShifts = restoredStore.GenerateSchedule(2031, 2, shiftDepartment.Id, master);
    Check(evenMonthShifts.Entries.Where(entry => entry.Status == "work" && openingWorkers.Any(worker => worker.Id == entry.EmployeeId)).All(entry => entry.ShiftId == "closing" && entry.StartTime == "12:00")
        && evenMonthShifts.Entries.Where(entry => entry.Status == "work" && closingWorkers.Any(worker => worker.Id == entry.EmployeeId)).All(entry => entry.ShiftId == "opening" && entry.StartTime == "08:00"),
        "monthly inversion alternates configured group shifts by month parity while preserving group membership");
    var shiftOverrideSource = oddMonthShifts.Entries.First(entry => entry.EmployeeId == openingWorkers[1].Id && entry.Status == "work" && entry.Date != "2031-01-06");
    var shiftOverride = restoredStore.UpdateScheduleEntry(oddMonthShifts.Id, shiftOverrideSource.Id, "work", master, "closing");
    Check(shiftOverride?.ShiftId == "closing" && shiftOverride.StartTime == "12:00" && shiftOverride.IsManualAnchor && !shiftOverride.IsLocked && restoredStore.ListWorkGroups(shiftDepartment.Id).Single(groupItem => groupItem.Id == openingGroup.Id).ShiftId == "opening",
        "a date-specific shift override snapshots the selected hours on one entry without changing the group's permanent assignment");
    var proposalSource = restoredStore.GenerateSchedule(2031, 3, shiftDepartment.Id, master);
    var proposalRemapSource = proposalSource.Entries.First(entry => entry.EmployeeId == openingWorkers[0].Id && entry.Status == "work");
    var proposalRemap = restoredStore.UpdateScheduleEntry(proposalSource.Id, proposalRemapSource.Id, "work", master, "closing")!;
    restoredStore.SetScheduleEntryLock(proposalSource.Id, proposalRemap.Id, true, master);
    restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 420, null, 5,
        [new DailyStaffingDto(proposalRemap.Date, 1, shiftDepartment.Id, openingGroup.Id, ShiftId: "closing", MaximumWorkers: 1)], twoShiftRules), master);
    var remapProposal = restoredStore.GenerateScheduleProposal(proposalSource.Id, master)!;
    var preservedRemap = remapProposal.Entries.Single(entry => entry.EmployeeId == proposalRemap.EmployeeId && entry.Date == proposalRemap.Date);
    Check(preservedRemap is { Status: "work", IsLocked: true, ShiftId: "closing", StartTime: "12:00" }
        && restoredStore.ValidateSchedule(remapProposal.Id)?.IsValid == true,
        "reproposal preserves a manually overridden locked turn, and per-shift demand counts the locked override rather than the group default");
    var lockedOpeningEntry = oddMonthShifts.Entries.First(entry => entry.EmployeeId == openingWorkers[0].Id && entry.Status == "work");
    restoredStore.SetScheduleEntryLock(oddMonthShifts.Id, lockedOpeningEntry.Id, true, master);
    restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 420, null, 5,
        [new DailyStaffingDto(lockedOpeningEntry.Date, 0, shiftDepartment.Id, openingGroup.Id, ShiftId: "opening", MaximumWorkers: 0)], twoShiftRules), master);
    var rejectedOverMaximumProposal = false;
    try { restoredStore.GenerateScheduleProposal(oddMonthShifts.Id, master); }
    catch (InvalidOperationException exception) { rejectedOverMaximumProposal = exception.Message.Contains("5×2", StringComparison.Ordinal) || exception.Message.Contains("dimensionamento", StringComparison.OrdinalIgnoreCase); }
    Check(rejectedOverMaximumProposal && restoredStore.ListSchedules(year: 2031, month: 1).Count(schedule => schedule.DepartmentId == shiftDepartment.Id) == 1,
        "locked work conflicting with a per-shift maximum rejects a proposal without persisting a partial draft");
    restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 420, null, 5,
        [new DailyStaffingDto("2031-04-08", 3, shiftDepartment.Id, openingGroup.Id, ShiftId: "opening", MaximumWorkers: 3)], twoShiftRules), master);
    var impossibleShiftDemand = false;
    try { restoredStore.GenerateSchedule(2031, 4, shiftDepartment.Id, master); }
    catch (InvalidOperationException exception) { impossibleShiftDemand = exception.Message.Contains("Dimensionamento", StringComparison.OrdinalIgnoreCase); }
    Check(impossibleShiftDemand && !restoredStore.ListSchedules(year: 2031, month: 4).Any(schedule => schedule.DepartmentId == shiftDepartment.Id),
        "impossible minimum staffing for a specific shift is diagnosed and rolls back draft creation");

    var restDayRules = new[]
    {
        new RestDayRuleDto((int)DayOfWeek.Tuesday, 1, shiftDepartment.Id),
        new RestDayRuleDto((int)DayOfWeek.Wednesday, 0, shiftDepartment.Id, openingGroup.Id)
    };
    var restConfig = restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 420, null, 5, [], twoShiftRules, RestDayRules: restDayRules), master);
    Check(restConfig.RestDayRules?.Count == 2 && restoredStore.GetSchedulingConfig().RestDayRules?.SequenceEqual(restDayRules) == true,
        "weekly rest-day limits persist with Sunday=0 through Saturday=6 and department/group scopes");
    var closingGroupWednesdayOff = restoredStore.AddAvailability(new AvailabilityRequest(closingWorkers[0].Id, "2031-05-07", "2031-05-07", "required_off", true), master);
    var restDaySchedule = restoredStore.GenerateSchedule(2031, 5, shiftDepartment.Id, master);
    var restDayTuesdayDates = restDaySchedule.Entries.Select(entry => DateOnly.Parse(entry.Date)).Distinct().Where(date => date.DayOfWeek == DayOfWeek.Tuesday);
    Check(restDayTuesdayDates.All(date => restDaySchedule.Entries.Count(entry => entry.Date == date.ToString("yyyy-MM-dd") && entry.Status == "off") <= 1),
        "weekly generation enforces a department-wide maximum of one Tuesday off");
    var restDayWednesdayDates = restDaySchedule.Entries.Select(entry => DateOnly.Parse(entry.Date)).Distinct().Where(date => date.DayOfWeek == DayOfWeek.Wednesday);
    Check(restDayWednesdayDates.All(date => restDaySchedule.Entries.Count(entry => entry.Date == date.ToString("yyyy-MM-dd") && entry.Status == "off" && openingWorkers.Any(worker => worker.Id == entry.EmployeeId)) == 0),
        "group-scoped zero Wednesday limit prohibits opening-group days off without constraining other groups");
    Check(restDaySchedule.Entries.Any(entry => entry.EmployeeId == closingGroupWednesdayOff.EmployeeId && entry.Date == "2031-05-07" && entry.Status == "off"),
        "a group-specific weekday rest limit does not leak into another group with a mandatory off-day");
    var exactTuesday = new RestDayRuleDto((int)DayOfWeek.Tuesday, 1, shiftDepartment.Id, MinimumOff: 1);
    var openingThursdayBan = new RestDayRuleDto((int)DayOfWeek.Thursday, 0, shiftDepartment.Id, openingGroup.Id, ShiftId: "opening");
    restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 420, null, 5, [], twoShiftRules,
        RestDayRules: [exactTuesday, openingThursdayBan]), master);
    var closingThursdayOff = restoredStore.AddAvailability(new AvailabilityRequest(closingWorkers[0].Id, "2031-07-03", "2031-07-03", "required_off", true), master);
    var exactRestSchedule = restoredStore.GenerateSchedule(2031, 7, shiftDepartment.Id, master);
    var exactMonthStart = new DateOnly(2031, 7, 1);
    var exactMonthEnd = new DateOnly(2031, 7, DateTime.DaysInMonth(2031, 7));
    var tuesdaysInExactSchedule = exactRestSchedule.Entries.Select(entry => DateOnly.Parse(entry.Date)).Distinct()
        .Where(date => date.DayOfWeek == DayOfWeek.Tuesday
            && date.AddDays(-(int)date.DayOfWeek) >= exactMonthStart
            && date.AddDays(-(int)date.DayOfWeek).AddDays(6) <= exactMonthEnd);
    Check(tuesdaysInExactSchedule.All(date => exactRestSchedule.Entries.Count(entry => entry.Date == date.ToString("yyyy-MM-dd") && entry.Status == "off") == 1),
        "minimum and maximum of one enforce exactly one department-wide Tuesday off per date");
    Check(exactRestSchedule.Entries.All(entry => entry.Date != "2031-07-03" || entry.Status != "off" || !openingWorkers.Any(worker => worker.Id == entry.EmployeeId))
        && exactRestSchedule.Entries.Any(entry => entry.EmployeeId == closingThursdayOff.EmployeeId && entry.Date == "2031-07-03" && entry.Status == "off"),
        "shift-scoped maximum zero prohibits opening-shift Thursday rest without affecting a closing-shift required rest");

    restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 420, null, 5, [], twoShiftRules,
        RestDayRules: [new RestDayRuleDto((int)DayOfWeek.Tuesday, 3, shiftDepartment.Id, MinimumOff: 2)]), master);
    var minimumRestSchedule = restoredStore.GenerateSchedule(2031, 8, shiftDepartment.Id, master);
    var minimumViolationDate = minimumRestSchedule.Entries.Select(entry => DateOnly.Parse(entry.Date)).Distinct()
        .Where(date => date.DayOfWeek == DayOfWeek.Tuesday)
        .First(date => minimumRestSchedule.Entries.Count(entry => entry.Date == date.ToString("yyyy-MM-dd") && entry.Status == "off") >= 2);
    var toWork = minimumRestSchedule.Entries.First(entry => entry.Date == minimumViolationDate.ToString("yyyy-MM-dd") && entry.Status == "off");
    var compensate = minimumRestSchedule.Entries.First(entry => entry.EmployeeId == toWork.EmployeeId && entry.Status == "work"
        && DateOnly.Parse(entry.Date).DayOfWeek != DayOfWeek.Tuesday
        && DateOnly.Parse(entry.Date) >= minimumViolationDate.AddDays(-(int)minimumViolationDate.DayOfWeek)
        && DateOnly.Parse(entry.Date) <= minimumViolationDate.AddDays(6 - (int)minimumViolationDate.DayOfWeek));
    restoredStore.UpdateScheduleEntry(minimumRestSchedule.Id, toWork.Id, "work", master);
    restoredStore.UpdateScheduleEntry(minimumRestSchedule.Id, compensate.Id, "off", master);
    Check(restoredStore.ValidateSchedule(minimumRestSchedule.Id)?.Issues.Any(issue => issue.Code == "rest_day_limit"
            && issue.Date == minimumViolationDate.ToString("yyyy-MM-dd") && issue.Message.Contains("mínimo configurado 2", StringComparison.Ordinal)) == true,
        "manual validation reports a dated minimum-rest violation while using the configured scope");
    var selectedShiftDays = new[] { (int)DayOfWeek.Monday, (int)DayOfWeek.Wednesday, (int)DayOfWeek.Friday };
    var selectedShiftRules = selectedShiftDays.Select(day => new ShiftRuleDto(day, "08:00", "16:00", 60,
        ShiftId: "opening", Name: "Abertura")).ToArray();
    var multiWeekdayConfig = restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 420, null, 5, [],
        selectedShiftRules, RestDayRules: [exactTuesday]), master);
    Check(multiWeekdayConfig.Shifts.Count == 3 && multiWeekdayConfig.Shifts.Select(item => item.DayOfWeek).Order().SequenceEqual(selectedShiftDays)
        && multiWeekdayConfig.Shifts.All(item => item.ShiftId == "opening" && item.Name == "Abertura" && item.StartTime == "08:00" && item.EndTime == "16:00"),
        "multi-weekday shift selection persists equivalent schedules only for the selected weekdays");
    restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 420, null, 5, [], twoShiftRules, RestDayRules: [exactTuesday]), master);
    var violationDate = restDayTuesdayDates.First();
    var editedSchedule = restoredStore.GetSchedule(restDaySchedule.Id)!;
    while (editedSchedule.Entries.Count(entry => entry.Date == violationDate.ToString("yyyy-MM-dd") && entry.Status == "off") < 2)
    {
        var changedEmployee = editedSchedule.Entries.First(entry => entry.Date == violationDate.ToString("yyyy-MM-dd") && entry.Status == "work");
        var weekStart = violationDate.AddDays(-(int)violationDate.DayOfWeek);
        var compensationOff = editedSchedule.Entries.First(entry => entry.EmployeeId == changedEmployee.EmployeeId && entry.Status == "off"
            && DateOnly.Parse(entry.Date) >= weekStart && DateOnly.Parse(entry.Date) <= weekStart.AddDays(6));
        restoredStore.UpdateScheduleEntry(restDaySchedule.Id, changedEmployee.Id, "off", master);
        restoredStore.UpdateScheduleEntry(restDaySchedule.Id, compensationOff.Id, "work", master);
        editedSchedule = restoredStore.GetSchedule(restDaySchedule.Id)!;
    }
    Check(restoredStore.ValidateSchedule(restDaySchedule.Id)?.Issues.Any(issue => issue.Code == "rest_day_limit" && issue.Date == violationDate.ToString("yyyy-MM-dd")) == true,
        "validation detects a manually edited schedule that exceeds a weekday rest-day limit");
    var impossibleRestRules = Enumerable.Range(0, 7).Select(day => new RestDayRuleDto(day, 0, shiftDepartment.Id)).ToArray();
    restoredStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 420, null, 5, [], twoShiftRules, RestDayRules: impossibleRestRules), master);
    var impossibleRestRuleSchedule = false;
    try { restoredStore.GenerateSchedule(2031, 6, shiftDepartment.Id, master); }
    catch (InvalidOperationException exception) { impossibleRestRuleSchedule = exception.Message.Contains("folgas por dia", StringComparison.OrdinalIgnoreCase); }
    Check(impossibleRestRuleSchedule && !restoredStore.ListSchedules(year: 2031, month: 6).Any(schedule => schedule.DepartmentId == shiftDepartment.Id),
        "mathematically impossible weekday rest-day limits fail explicitly without persisting a partial draft");

    var overwriteDetected = false;
    try { store.CreateInitialMaster("another", password, "Another Co", null); }
    catch (InvalidOperationException) { overwriteDetected = true; }
    Check(overwriteDetected, "initial setup refuses to overwrite the existing database");

    var backups = new DatabaseBackupService(configuration.GetDatabasePath(), configuration.GetBackupDirectory());
    restoredStore.SetCompanyName("Empresa de backup", master);
    var backup = await backups.CreateAsync();
    Check(backups.List().Any(item => item.Id == backup.Id && item.SizeBytes > 0), "managed SQLite backups list safe metadata without revealing paths");
    Check((await backups.VerifyAsync(backup.Id)).IsValid, "managed backup passes SQLite integrity verification");
    restoredStore.SetCompanyName("Empresa alterada", master);
    SqliteConnection.ClearAllPools();
    var restore = await backups.RestoreAsync(backup.Id);
    SqliteConnection.ClearAllPools();
    restoredStore.InvalidateAllSessions();
    Check(restoredStore.GetCompanyName() == "Empresa de backup" && backups.List().Any(item => item.Id == restore.PreRestoreBackup.Id), "restore replaces the database atomically and retains a pre-restore safety backup");

    var serverDll = Path.Combine(AppContext.BaseDirectory, "MultiScala.Server.dll");
    Check(File.Exists(serverDll), "API integration harness can launch the built server assembly");
    var httpDataDirectory = Path.Combine(dataDirectory, "HttpIntegration");
    Directory.CreateDirectory(httpDataDirectory);
    var priorDataDirectory = Environment.GetEnvironmentVariable("MULTISCALA_DATA_DIR");
    Environment.SetEnvironmentVariable("MULTISCALA_DATA_DIR", httpDataDirectory);
    var httpConfiguration = new AppConfiguration();
    var httpStore = new AppStore(httpConfiguration);
    const string httpMasterPassword = "HTTP-Master-Password-2026!";
    var httpMaster = httpStore.CreateInitialMaster("httpmaster", httpMasterPassword, "HTTP Test Company", null);
    var httpDepartment = httpStore.AddDepartment("HTTP Department", httpMaster);
    var httpEmployee = httpStore.AddEmployee("Published Test Employee", httpDepartment.Id, 2520, httpMaster);
    var httpCategoryRequest = new AbsenceCategoryRequest("Compromisso sigiloso", "SIG", "Categoria privada de teste", "#EAB308", true,
        true, true, false, false, false, null, "SEGREDO-ADMIN-ABSENCE-42");
    var httpShiftGroup = httpStore.AddWorkGroup(new WorkGroupRequest("Equipe HTTP", httpDepartment.Id, null, null, false, "opening"), httpMaster);
    httpStore.UpdateEmployee(httpEmployee.Id, httpEmployee.Name, httpDepartment.Id, httpEmployee.WeeklyMinutes, true, httpMaster, httpShiftGroup.Id);
    httpStore.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 420, null, 5, [],
        Enumerable.Range(0, 7).SelectMany(day => new[]
        {
            new ShiftRuleDto(day, "08:00", "16:00", 60, ShiftId: "opening"),
            new ShiftRuleDto(day, "12:00", "20:00", 60, ShiftId: "closing")
        }).ToArray()), httpMaster);
    var publicOccurrenceCategory = httpStore.AddAbsenceCategory(new AbsenceCategoryRequest("Afastamento publico de teste", "APT", "interno nao projetado", "#EAB308", true,
        true, false, true, true, true, "Atendimento externo", "SEGREDO-ADMIN-CATEGORIA-99"), httpMaster);
    var publicOccurrence = httpStore.AddAvailability(new AvailabilityRequest(httpEmployee.Id, "2028-05-07", "2028-05-07", "special_occurrence", false,
        null, publicOccurrenceCategory.Id, "SEGREDO-ADMIN-OCORRENCIA-99"), httpMaster);
    httpStore.AddHoliday(new HolidayRequest("2028-05-01", "Dia de teste", "custom", true), httpMaster);
    var httpPublicSchedule = httpStore.GenerateSchedule(2028, 5, httpDepartment.Id, httpMaster);
    Check(httpStore.PublishSchedule(httpPublicSchedule.Id, httpMaster)?.Published == true, "isolated HTTP fixture has one published schedule for public projection checks");
    var publicOccurrenceValidation = httpStore.ValidateSchedule(httpPublicSchedule.Id);
    var publicOccurrenceMetric = publicOccurrenceValidation!.EmployeeMetrics!.Single(metric => metric.EmployeeId == httpEmployee.Id);
    Check(httpPublicSchedule.Entries.Single(entry => entry.Date == "2028-05-07").Status == "off"
        && httpPublicSchedule.Entries.Single(entry => entry.Date == "2028-05-07").ScheduledMinutes is > 0
        && publicOccurrenceMetric.MinutesScheduledInMonth >= httpPublicSchedule.Entries.Single(entry => entry.Date == "2028-05-07").ScheduledMinutes,
        "includedInScheduledHours credits frozen shift minutes for an off-day occurrence without converting it to work");
    var publicProjected = httpStore.ListPublicSchedules(2028, 5).Single().Entries.Single(entry => entry.Date == "2028-05-07");
    Check(publicProjected.OccurrenceNote == "Atendimento externo", "published public projection includes only the snapshotted public occurrence note");
    var publicHolidayProjected = httpStore.ListPublicSchedules(2028, 5).Single().Entries.Single(entry => entry.Date == "2028-05-01");
    Check(publicHolidayProjected.HolidayName == "Dia de teste" && publicHolidayProjected.HolidayKind == "custom",
        "public published projection includes only the snapshotted holiday name and operational kind");
    var httpSourceDraft = httpStore.GenerateSchedule(2028, 6, httpDepartment.Id, httpMaster);
    var httpLockedEntry = httpSourceDraft.Entries.First(entry => entry.Status == "off");
    httpStore.SetScheduleEntryLock(httpSourceDraft.Id, httpLockedEntry.Id, true, httpMaster);
    var httpSwitchTargetDirectory = Path.Combine(dataDirectory, "http-switch-target");
    Environment.SetEnvironmentVariable("MULTISCALA_DATA_DIR", httpSwitchTargetDirectory);
    var httpSwitchTargetStore = new AppStore(new AppConfiguration());
    _ = httpSwitchTargetStore.CreateInitialMaster("http-target-master", httpMasterPassword, "HTTP Target Company", null);
    var httpSwitchTargetPath = httpSwitchTargetStore.DatabasePath;
    Environment.SetEnvironmentVariable("MULTISCALA_DATA_DIR", httpDataDirectory);
    Environment.SetEnvironmentVariable("MULTISCALA_DATA_DIR", priorDataDirectory);
    var adminPort = GetFreePort();
    var publicPort = GetFreePort();
    while (publicPort == adminPort) publicPort = GetFreePort();
    var startInfo = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
    startInfo.ArgumentList.Add(serverDll);
    startInfo.Environment["MULTISCALA_DATA_DIR"] = httpDataDirectory;
    startInfo.Environment["MULTISCALA_ADMIN_PORT"] = adminPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
    startInfo.Environment["MULTISCALA_PUBLIC_PORT"] = publicPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
    startInfo.Environment["MULTISCALA_PUBLIC_BIND_ADDRESS"] = "0.0.0.0";
    using var apiProcess = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not launch the API process for HTTP authorization checks.");
    try
    {
        using var masterHandler = new HttpClientHandler { UseCookies = true, CookieContainer = new CookieContainer() };
        using var masterClient = new HttpClient(masterHandler) { BaseAddress = new Uri($"http://127.0.0.1:{adminPort}/") };
        var ready = false;
        for (var attempt = 0; attempt < 80 && !apiProcess.HasExited; attempt++)
        {
            try
            {
                using var response = await masterClient.GetAsync("api/status");
                if (response.IsSuccessStatusCode) { ready = true; break; }
            }
            catch (HttpRequestException) { }
            await Task.Delay(100);
        }
        Check(ready, "dual-listener API starts for HTTP authorization tests");
        using (var noSession = new HttpClient { BaseAddress = masterClient.BaseAddress })
        {
            using var unauthenticatedCompany = await noSession.GetAsync("api/company");
            using var unauthenticatedSchemaVersion = await noSession.GetAsync("api/admin/database/schema-version");
            using var unauthenticatedAudit = await noSession.GetAsync("api/audit");
            using var unauthenticatedNationalImport = await SendJsonAsync(noSession, HttpMethod.Post, "api/holidays/national/import", new HolidayCatalogImportRequest(2030));
            using var unauthenticatedSchedulingConfig = await noSession.GetAsync("api/scheduling/config");
            using var unauthenticatedRetroactiveRest = await noSession.GetAsync("api/retroactive-rest");
            using var unauthenticatedAbsenceCategories = await noSession.GetAsync("api/absence-categories");
            using var unauthenticatedFileInventory = await noSession.GetAsync("api/master/file-inventory");
            using var unauthenticatedProposal = await SendJsonAsync(noSession, HttpMethod.Post, $"api/schedules/{httpSourceDraft.Id}/proposals", new ScheduleProposalRequest(1));
            using var unauthenticatedDatabaseSwitch = await SendJsonAsync(noSession, HttpMethod.Post, "api/master/database/select", new DatabasePathRequest(httpSwitchTargetPath));
            using var unauthenticatedLogoUpload = new HttpRequestMessage(HttpMethod.Put, "api/master/company/logo") { Content = new ByteArrayContent([1, 2, 3]) };
            using var logoResponse = await noSession.SendAsync(unauthenticatedLogoUpload);
            Check(unauthenticatedCompany.StatusCode == HttpStatusCode.Unauthorized && unauthenticatedSchemaVersion.StatusCode == HttpStatusCode.Unauthorized && unauthenticatedAudit.StatusCode == HttpStatusCode.Unauthorized
                && unauthenticatedNationalImport.StatusCode == HttpStatusCode.Unauthorized && unauthenticatedSchedulingConfig.StatusCode == HttpStatusCode.Unauthorized
                && unauthenticatedRetroactiveRest.StatusCode == HttpStatusCode.Unauthorized
                && unauthenticatedProposal.StatusCode == HttpStatusCode.Unauthorized && logoResponse.StatusCode == HttpStatusCode.Unauthorized
                && unauthenticatedDatabaseSwitch.StatusCode == HttpStatusCode.Unauthorized
                && unauthenticatedAbsenceCategories.StatusCode == HttpStatusCode.Unauthorized
                && unauthenticatedFileInventory.StatusCode == HttpStatusCode.Unauthorized,
                "company, audit, national-holiday import, absence catalog and logo upload APIs reject requests without a session");
        }
        using (var login = await SendJsonAsync(masterClient, HttpMethod.Post, "api/auth/login", new LoginRequest("httpmaster", httpMasterPassword)))
            Check(login.StatusCode == HttpStatusCode.OK, "Master can authenticate over the loopback API");
        using (var schemaVersionResponse = await masterClient.GetAsync("api/admin/database/schema-version"))
        {
            using var schemaVersionJson = JsonDocument.Parse(await schemaVersionResponse.Content.ReadAsStringAsync());
            Check(schemaVersionResponse.StatusCode == HttpStatusCode.OK
                && schemaVersionJson.RootElement.GetProperty("databaseSchemaVersion").GetInt32() == DatabaseSchemaVersion.Current,
                "authenticated admin schema-version endpoint returns the migrated PRAGMA user_version");
        }
        using (var setupInspectAfterConfiguration = await SendJsonAsync(masterClient, HttpMethod.Post, "api/setup/database/inspect", new DatabasePathRequest(httpSwitchTargetPath)))
        using (var setupSelectAfterConfiguration = await SendJsonAsync(masterClient, HttpMethod.Post, "api/setup/database/select", new DatabasePathRequest(httpSwitchTargetPath)))
            Check(setupInspectAfterConfiguration.StatusCode == HttpStatusCode.Conflict && setupSelectAfterConfiguration.StatusCode == HttpStatusCode.Conflict,
                "unauthenticated setup database inspection/selection is disabled once a Master exists");
        var httpPathBeforeRejectedSwitch = httpStore.DatabasePath;
        using (var invalidMasterSwitch = await SendJsonAsync(masterClient, HttpMethod.Post, "api/master/database/select", new DatabasePathRequest(Path.Combine(dataDirectory, "missing-http-target.db"))))
            Check(invalidMasterSwitch.StatusCode == HttpStatusCode.BadRequest && Path.GetFullPath(httpStore.DatabasePath) == Path.GetFullPath(httpPathBeforeRejectedSwitch),
                "Master database-select endpoint rejects a missing file and preserves the configured path");
        using (var inventoryResponse = await masterClient.GetAsync("api/master/file-inventory"))
        {
            using var inventoryJson = JsonDocument.Parse(await inventoryResponse.Content.ReadAsStringAsync());
            var databasePath = inventoryJson.RootElement.GetProperty("databasePath").GetString();
            var fileEntries = inventoryJson.RootElement.GetProperty("files").EnumerateArray().ToArray();
            Check(inventoryResponse.StatusCode == HttpStatusCode.OK
                && string.Equals(databasePath, Path.GetFullPath(httpStore.DatabasePath), StringComparison.OrdinalIgnoreCase)
                && fileEntries.All(file => !file.TryGetProperty("content", out _) && !file.TryGetProperty("contents", out _)),
                "Master-only file inventory returns the absolute configured database path as metadata without database contents");
        }

        var httpRetroactiveRestUri = $"api/retroactive-rest?employeeId={Uri.EscapeDataString(httpEmployee.Id)}";
        var priorRetroactiveRestConfigs = await masterClient.GetFromJsonAsync<RetroactiveRestDto[]>(httpRetroactiveRestUri,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [];
        try
        {
            using (var initialRetroactiveList = await masterClient.GetAsync(httpRetroactiveRestUri))
            {
                var rows = await initialRetroactiveList.Content.ReadFromJsonAsync<RetroactiveRestDto[]>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
                Check(initialRetroactiveList.StatusCode == HttpStatusCode.OK && rows is not null
                    && rows.All(row => row.EmployeeId == httpEmployee.Id),
                    "authenticated HTTP GET lists retroactive-rest configuration filtered by collaborator");
            }

            var createdRetroactiveConfig = new RetroactiveRestRequest(true, 3, "2043-01-04", "2043-01-15", "2043-01-31");
            using (var createRetroactive = await SendJsonAsync(masterClient, HttpMethod.Put,
                       $"api/retroactive-rest/{Uri.EscapeDataString(httpEmployee.Id)}", createdRetroactiveConfig))
            {
                var saved = await createRetroactive.Content.ReadFromJsonAsync<RetroactiveRestDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
                Check(createRetroactive.StatusCode == HttpStatusCode.OK
                    && saved is { Enabled: true, ReferenceDay: 3, ReferenceWeekStart: "2043-01-04", EffectiveFrom: "2043-01-15", EffectiveThrough: "2043-01-31" },
                    "authenticated HTTP PUT creates retroactive-rest configuration with an inclusive effective period");
            }
            using (var roundTrip = await masterClient.GetAsync(httpRetroactiveRestUri))
            {
                var rows = await roundTrip.Content.ReadFromJsonAsync<RetroactiveRestDto[]>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
                Check(roundTrip.StatusCode == HttpStatusCode.OK && rows?.SingleOrDefault(row => row.EmployeeId == httpEmployee.Id) is
                { Enabled: true, ReferenceDay: 3, ReferenceWeekStart: "2043-01-04", EffectiveFrom: "2043-01-15", EffectiveThrough: "2043-01-31" },
                    "retroactive-rest HTTP GET round-trips the saved collaborator configuration and period");
            }
            var updatedRetroactiveConfig = createdRetroactiveConfig with { Enabled = false, ReferenceDay = 2, EffectiveThrough = "2043-02-15" };
            using (var updateRetroactive = await SendJsonAsync(masterClient, HttpMethod.Put,
                       $"api/retroactive-rest/{Uri.EscapeDataString(httpEmployee.Id)}", updatedRetroactiveConfig))
            {
                var saved = await updateRetroactive.Content.ReadFromJsonAsync<RetroactiveRestDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
                Check(updateRetroactive.StatusCode == HttpStatusCode.OK
                    && saved is { Enabled: false, ReferenceDay: 2, EffectiveThrough: "2043-02-15" },
                    "authenticated HTTP PUT updates an existing retroactive-rest configuration");
            }

            var invalidRetroactiveConfigs = new (string Name, RetroactiveRestRequest Payload)[]
            {
                ("Sunday as reference day", new RetroactiveRestRequest(true, 0, "2043-01-04")),
                ("weekday outside the Monday–Saturday cycle", new RetroactiveRestRequest(true, 7, "2043-01-04")),
                ("inverted effective period", new RetroactiveRestRequest(true, 3, "2043-01-04", "2043-02-01", "2043-01-31"))
            };
            foreach (var invalid in invalidRetroactiveConfigs)
            {
                using var invalidResponse = await SendJsonAsync(masterClient, HttpMethod.Put,
                    $"api/retroactive-rest/{Uri.EscapeDataString(httpEmployee.Id)}", invalid.Payload);
                Check(invalidResponse.StatusCode == HttpStatusCode.BadRequest,
                    $"retroactive-rest HTTP API rejects {invalid.Name}");
            }

            using (var deleteRetroactive = await masterClient.DeleteAsync($"api/retroactive-rest/{Uri.EscapeDataString(httpEmployee.Id)}"))
                Check(deleteRetroactive.StatusCode == HttpStatusCode.NoContent, "authenticated HTTP DELETE removes retroactive-rest configuration");
            using (var afterDelete = await masterClient.GetAsync(httpRetroactiveRestUri))
            {
                var rows = await afterDelete.Content.ReadFromJsonAsync<RetroactiveRestDto[]>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
                Check(afterDelete.StatusCode == HttpStatusCode.OK && rows?.All(row => row.EmployeeId != httpEmployee.Id) == true,
                    "retroactive-rest HTTP GET confirms configuration absence after deletion");
            }
        }
        finally
        {
            foreach (var previous in priorRetroactiveRestConfigs)
            {
                await SendJsonAsync(masterClient, HttpMethod.Put, $"api/retroactive-rest/{Uri.EscapeDataString(previous.EmployeeId)}",
                    new RetroactiveRestRequest(previous.Enabled, previous.ReferenceDay, previous.ReferenceWeekStart, previous.EffectiveFrom, previous.EffectiveThrough));
            }
            if (priorRetroactiveRestConfigs.All(row => row.EmployeeId != httpEmployee.Id))
                using (var cleanup = await masterClient.DeleteAsync($"api/retroactive-rest/{Uri.EscapeDataString(httpEmployee.Id)}"))
                    if (cleanup.StatusCode is not (HttpStatusCode.NoContent or HttpStatusCode.NotFound))
                        throw new InvalidOperationException("Could not restore the retroactive-rest HTTP fixture state.");
        }

        using (var noSessionDepartments = new HttpClient { BaseAddress = masterClient.BaseAddress })
        using (var unauthenticatedDepartments = await noSessionDepartments.GetAsync("api/departments"))
            Check(unauthenticatedDepartments.StatusCode == HttpStatusCode.Unauthorized, "department catalog rejects requests without an authenticated session");
        string lifecycleDepartmentId;
        using (var createDepartment = await SendJsonAsync(masterClient, HttpMethod.Post, "api/departments", new DepartmentRequest("Setor API — ciclo de vida")))
        {
            var created = await createDepartment.Content.ReadFromJsonAsync<DepartmentDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Check(createDepartment.StatusCode == HttpStatusCode.Created && created is { Active: true, Name: "Setor API — ciclo de vida" },
                "Master can create a department through the authenticated API");
            lifecycleDepartmentId = created?.Id ?? throw new InvalidOperationException("Created department response did not contain an id.");
        }
        string lifecycleEmployeeId;
        using (var createDepartmentEmployee = await SendJsonAsync(masterClient, HttpMethod.Post, "api/employees",
                   new EmployeeRequest("Colaborador do setor preservado", lifecycleDepartmentId, 2520, ContractWeeklyMinutes: 2340, EmploymentStartDate: "2040-01-02", EmploymentEndDate: "2042-12-31")))
        {
            var created = await createDepartmentEmployee.Content.ReadFromJsonAsync<EmployeeDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Check(createDepartmentEmployee.StatusCode == HttpStatusCode.Created && created?.DepartmentId == lifecycleDepartmentId
                && created.ContractWeeklyMinutes == 2340 && created.EmploymentStartDate == "2040-01-02" && created.EmploymentEndDate == "2042-12-31",
                "employee API persists integer contract minutes and inclusive employment dates");
            lifecycleEmployeeId = created?.Id ?? throw new InvalidOperationException("Created employee response did not contain an id.");
        }
        using (var saveHoursException = await SendJsonAsync(masterClient, HttpMethod.Put, $"api/employees/{lifecycleEmployeeId}/hours-exceptions/2041-01-05", new EmployeeHoursExceptionRequest(1800)))
            Check(saveHoursException.StatusCode == HttpStatusCode.OK, "authenticated API can save an individual contract-hours exception for one ISO date");
        using (var readHoursExceptions = await masterClient.GetAsync($"api/employees/{lifecycleEmployeeId}/hours-exceptions"))
        {
            var exceptions = await readHoursExceptions.Content.ReadFromJsonAsync<EmployeeHoursExceptionDto[]>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Check(readHoursExceptions.StatusCode == HttpStatusCode.OK && exceptions is [{ Date: "2041-01-05", WeeklyMinutes: 1800 }],
                "authenticated API lists the persisted individual contract-hours exception");
        }
        var lifecycleSchedule = httpStore.GenerateSchedule(2041, 1, lifecycleDepartmentId, httpMaster);
        Check(httpStore.PublishSchedule(lifecycleSchedule.Id, httpMaster)?.Published == true,
            "department lifecycle fixture has a published schedule linked to its department");
        using (var updateDepartment = await SendJsonAsync(masterClient, HttpMethod.Put, $"api/departments/{lifecycleDepartmentId}",
                   new DepartmentUpdate("Setor API renomeado", true)))
        {
            var updated = await updateDepartment.Content.ReadFromJsonAsync<DepartmentDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Check(updateDepartment.StatusCode == HttpStatusCode.OK && updated is { Active: true, Name: "Setor API renomeado" },
                "Master can rename and update a department through the authenticated API");
        }
        using (var deactivateDepartment = await masterClient.DeleteAsync($"api/departments/{lifecycleDepartmentId}"))
            Check(deactivateDepartment.StatusCode == HttpStatusCode.NoContent, "department deletion deactivates the record through the API");
        using (var departmentsAfterDeactivation = await masterClient.GetAsync("api/departments"))
        {
            var departments = await departmentsAfterDeactivation.Content.ReadFromJsonAsync<DepartmentDto[]>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Check(departmentsAfterDeactivation.StatusCode == HttpStatusCode.OK
                && departments?.SingleOrDefault(item => item.Id == lifecycleDepartmentId) is { Name: "Setor API renomeado", Active: false },
                "deactivated department remains in the catalog with its updated identity");
        }
        using (var retainedEmployee = await masterClient.GetAsync($"api/employees?departmentId={Uri.EscapeDataString(lifecycleDepartmentId)}"))
        {
            var employees = await retainedEmployee.Content.ReadFromJsonAsync<EmployeeDto[]>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Check(retainedEmployee.StatusCode == HttpStatusCode.OK
                && employees?.SingleOrDefault(item => item.Id == lifecycleEmployeeId) is { DepartmentId: var retainedDepartmentId, DepartmentName: "Setor API renomeado" }
                && retainedDepartmentId == lifecycleDepartmentId,
                "department deactivation preserves employee references and resolves the renamed department name");
        }
        using (var retainedSchedule = await masterClient.GetAsync($"api/schedules/{lifecycleSchedule.Id}"))
        {
            var schedule = await retainedSchedule.Content.ReadFromJsonAsync<ScheduleDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Check(retainedSchedule.StatusCode == HttpStatusCode.OK && schedule is { Status: "published", DepartmentName: "Setor API renomeado" },
                "department deactivation preserves the published schedule history and its renamed department label");
        }
        using (var audit = await masterClient.GetAsync("api/audit?limit=500"))
        {
            var events = await audit.Content.ReadFromJsonAsync<AuditEventDto[]>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            var departmentEvents = events?.Where(item => item.EntityId == lifecycleDepartmentId).Select(item => item.EventType).ToHashSet(StringComparer.Ordinal);
            Check(audit.StatusCode == HttpStatusCode.OK
                && departmentEvents is not null
                && departmentEvents.Contains("department.created")
                && departmentEvents.Contains("department.updated")
                && departmentEvents.Contains("department.deactivated"),
                "department create, update and deactivation are retained in administrative audit history");
        }
        using (var categories = await masterClient.GetAsync("api/absence-categories?includeInactive=false"))
        {
            var seeded = await categories.Content.ReadFromJsonAsync<AbsenceCategoryDto[]>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Check(categories.StatusCode == HttpStatusCode.OK && seeded is { Length: >= 28 }
                && seeded.Where(item => item.Id != publicOccurrenceCategory.Id).All(item => item.PrivateAdminNote is null),
                "authenticated category catalog lists seeded categories without default private notes while retaining the explicit private fixture note");
        }
        string customCategoryId;
        using (var createCategory = await SendJsonAsync(masterClient, HttpMethod.Post, "api/absence-categories", httpCategoryRequest))
        {
            Check(createCategory.StatusCode == HttpStatusCode.Created, "Master can create a configurable absence category");
            var created = await createCategory.Content.ReadFromJsonAsync<AbsenceCategoryDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            customCategoryId = created?.Id ?? throw new InvalidOperationException("Created absence category response did not contain an id.");
            Check(created.PrivateAdminNote == httpCategoryRequest.PrivateAdminNote && created.BlocksWork && created.CountsAsOrdinaryDayOff,
                "category CRUD preserves explicitly configured flags and private admin note for authorized administrators");
        }
        var updatedCategoryRequest = httpCategoryRequest with { Description = "Descrição atualizada" };
        using (var updateCategory = await SendJsonAsync(masterClient, HttpMethod.Put, $"api/absence-categories/{customCategoryId}", updatedCategoryRequest))
        {
            var updated = await updateCategory.Content.ReadFromJsonAsync<AbsenceCategoryDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Check(updateCategory.StatusCode == HttpStatusCode.OK && updated?.Description == "Descrição atualizada",
                "Master can update category metadata through the authenticated CRUD route");
        }
        var linkedAvailability = httpStore.AddAvailability(new AvailabilityRequest(httpEmployee.Id, "2040-06-10", "2040-06-10", "special_occurrence", false,
            "Nota pública", customCategoryId, "SEGREDO-ADMIN-ABSENCE-42"), httpMaster);
        Check(linkedAvailability.BlocksWork && linkedAvailability.Kind == "required_off" && linkedAvailability.CategoryId == customCategoryId,
            "custom blocking ordinary-day-off category is applied to availability and existing generation rules");
        using (var deactivateCategory = await masterClient.DeleteAsync($"api/absence-categories/{customCategoryId}"))
            Check(deactivateCategory.StatusCode == HttpStatusCode.NoContent, "category deletion deactivates instead of erasing history");
        using (var newInactiveLink = await SendJsonAsync(masterClient, HttpMethod.Post, "api/availability",
                   new AvailabilityRequest(httpEmployee.Id, "2040-06-12", "2040-06-12", "special_occurrence", false, CategoryId: customCategoryId)))
            Check(newInactiveLink.StatusCode == HttpStatusCode.BadRequest, "inactive category cannot be newly assigned to an availability record");
        using (var updateLinkedAvailability = await SendJsonAsync(masterClient, HttpMethod.Put, $"api/availability/{linkedAvailability.Id}",
                   new AvailabilityRequest(httpEmployee.Id, "2040-06-10", "2040-06-11", "special_occurrence", false, "Nota pública", customCategoryId, "SEGREDO-ADMIN-ABSENCE-42")))
            Check(updateLinkedAvailability.StatusCode == HttpStatusCode.OK, "existing availability can retain its now-inactive category link when edited");
        using (var availabilityAdmin = await masterClient.GetAsync("api/availability"))
        {
            var adminJson = await availabilityAdmin.Content.ReadAsStringAsync();
            Check(availabilityAdmin.StatusCode == HttpStatusCode.OK && adminJson.Contains("SEGREDO-ADMIN-ABSENCE-42", StringComparison.Ordinal),
                "authenticated availability administration can read the private note");
        }
        var httpCurrentConfig = httpStore.GetSchedulingConfig();
        var httpRestDayRule = new RestDayRuleDto((int)DayOfWeek.Saturday, 0, httpDepartment.Id);
        var httpConfigUpdate = new SchedulingConfigUpdate(httpCurrentConfig.WeeklyMinutes, httpCurrentConfig.DaysOffPerWeek, httpCurrentConfig.TargetWorkMinutesPerShift,
            1, httpCurrentConfig.MaxConsecutiveWorkDays, httpCurrentConfig.DailyStaffing, httpCurrentConfig.Shifts,
            httpCurrentConfig.ShiftExceptions, [httpRestDayRule], StrictSundayRotation: true);
        using (var putConfig = await SendJsonAsync(masterClient, HttpMethod.Put, "api/scheduling/config", httpConfigUpdate))
        {
            var returnedConfig = await putConfig.Content.ReadFromJsonAsync<SchedulingConfigDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Check(putConfig.StatusCode == HttpStatusCode.OK && returnedConfig?.RestDayRules?.Single() == httpRestDayRule
                && returnedConfig.StrictSundayRotation && returnedConfig.SundayStaffing == 1
                && (await masterClient.GetFromJsonAsync<SchedulingConfigDto>("api/scheduling/config", new JsonSerializerOptions(JsonSerializerDefaults.Web)))?.RestDayRules?.Single() == httpRestDayRule,
                "authenticated scheduling-config HTTP contract persists strict Sunday rotation and scoped weekly rest-day rules");
        }
        var httpConfigReset = new SchedulingConfigUpdate(httpCurrentConfig.WeeklyMinutes, httpCurrentConfig.DaysOffPerWeek, httpCurrentConfig.TargetWorkMinutesPerShift,
            httpCurrentConfig.SundayStaffing, httpCurrentConfig.MaxConsecutiveWorkDays, httpCurrentConfig.DailyStaffing, httpCurrentConfig.Shifts,
            httpCurrentConfig.ShiftExceptions, []);
        using (var resetConfig = await SendJsonAsync(masterClient, HttpMethod.Put, "api/scheduling/config", httpConfigReset))
            Check(resetConfig.StatusCode == HttpStatusCode.OK, "HTTP fixture restores empty rest-day rules before unrelated schedule integration checks");

        // Recurring weekday demand and date-specific demand must coexist through
        // the HTTP contract and remain active together in generation/validation.
        var recurringDepartment = httpStore.AddDepartment("Demanda recorrente HTTP", httpMaster);
        var recurringEmployees = Enumerable.Range(1, 7)
            .Select(index => httpStore.AddEmployee($"Demanda recorrente {index}", recurringDepartment.Id, 2520, httpMaster)).ToArray();
        var recurringWeekday = (int)new DateOnly(2032, 1, 7).DayOfWeek;
        var recurringDemand = new DailyStaffingDto(null, 4, recurringDepartment.Id, DayOfWeek: recurringWeekday);
        var overlappingDateDemand = new DailyStaffingDto("2032-01-07", 5, recurringDepartment.Id);
        var specificDateDemand = new DailyStaffingDto("2032-01-08", 6, recurringDepartment.Id);
        var closedHolidayDateDemand = new DailyStaffingDto("2032-02-05", 6, recurringDepartment.Id);
        var configBeforeRecurringDemand = httpStore.GetSchedulingConfig();
        var recurringConfigUpdate = new SchedulingConfigUpdate(configBeforeRecurringDemand.WeeklyMinutes,
            configBeforeRecurringDemand.DaysOffPerWeek, configBeforeRecurringDemand.TargetWorkMinutesPerShift,
            configBeforeRecurringDemand.SundayStaffing, configBeforeRecurringDemand.MaxConsecutiveWorkDays,
            [recurringDemand, overlappingDateDemand, specificDateDemand, closedHolidayDateDemand], configBeforeRecurringDemand.Shifts,
            configBeforeRecurringDemand.ShiftExceptions, configBeforeRecurringDemand.RestDayRules,
            configBeforeRecurringDemand.StrictSundayRotation);
        using (var putRecurringConfig = await SendJsonAsync(masterClient, HttpMethod.Put, "api/scheduling/config", recurringConfigUpdate))
            Check(putRecurringConfig.StatusCode == HttpStatusCode.OK, "Master can save recurring weekday and specific-date staffing rules together over HTTP");
        var persistedRecurringRules = await masterClient.GetFromJsonAsync<SchedulingConfigDto>("api/scheduling/config", new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Check(persistedRecurringRules?.DailyStaffing?.Contains(recurringDemand) == true
            && persistedRecurringRules.DailyStaffing.Contains(overlappingDateDemand)
            && persistedRecurringRules.DailyStaffing.Contains(specificDateDemand)
            && persistedRecurringRules.DailyStaffing.Contains(closedHolidayDateDemand),
            "GET scheduling config preserves weekday-based and date-specific staffing rules concurrently");
        var invalidRecurringConfigs = new (string Name, IReadOnlyList<DailyStaffingDto> Rules)[]
        {
            ("weekday outside 0–6", [new DailyStaffingDto(null, 1, recurringDepartment.Id, DayOfWeek: 7)]),
            ("date and weekday together", [new DailyStaffingDto("2032-01-07", 1, recurringDepartment.Id, DayOfWeek: recurringWeekday)]),
            ("neither date nor weekday", [new DailyStaffingDto(null, 1, recurringDepartment.Id)]),
            ("duplicate weekday scope", [recurringDemand, recurringDemand with { RequiredWorkers = 5 }])
        };
        foreach (var invalidConfig in invalidRecurringConfigs)
        {
            using var invalidRecurringResponse = await SendJsonAsync(masterClient, HttpMethod.Put, "api/scheduling/config",
                recurringConfigUpdate with { DailyStaffing = invalidConfig.Rules });
            Check(invalidRecurringResponse.StatusCode == HttpStatusCode.BadRequest,
                $"scheduling API rejects {invalidConfig.Name} rule configuration");
        }
        var scheduleBeforeRecurringHoliday = httpStore.GenerateSchedule(2032, 1, recurringDepartment.Id, httpMaster);
        var WednesdayJanuary7 = scheduleBeforeRecurringHoliday.Entries
            .Where(entry => entry.Date == "2032-01-07" && entry.Status == "work").ToArray();
        var WednesdayJanuary21 = scheduleBeforeRecurringHoliday.Entries
            .Where(entry => entry.Date == "2032-01-21" && entry.Status == "work").ToArray();
        var ThursdayJanuary8 = scheduleBeforeRecurringHoliday.Entries
            .Where(entry => entry.Date == "2032-01-08" && entry.Status == "work").ToArray();
        Check(WednesdayJanuary7.Length >= 5 && WednesdayJanuary21.Length >= 4 && ThursdayJanuary8.Length >= 6,
            "generation cumulates recurring Wednesday demand with its higher date target and enforces a separate Thursday date target");
        Check(httpStore.ValidateSchedule(scheduleBeforeRecurringHoliday.Id)?.IsValid == true,
            "validator accepts generated coverage satisfying recurring and date-specific staffing rules");
        var closedHolidayDepartment = httpStore.AddDepartment("Feriado em demanda recorrente", httpMaster);
        _ = Enumerable.Range(1, 7)
            .Select(index => httpStore.AddEmployee($"Feriado recorrente {index}", closedHolidayDepartment.Id, 2520, httpMaster)).ToArray();
        var closedHolidayRecurringDemand = new DailyStaffingDto(null, 4, closedHolidayDepartment.Id, DayOfWeek: recurringWeekday);
        var closedHolidaySpecificDemand = new DailyStaffingDto("2032-02-05", 6, closedHolidayDepartment.Id);
        using (var closedDateDemandConfig = await SendJsonAsync(masterClient, HttpMethod.Put, "api/scheduling/config",
                   recurringConfigUpdate with { DailyStaffing = [recurringDemand, overlappingDateDemand, specificDateDemand, closedHolidayDateDemand, closedHolidayRecurringDemand, closedHolidaySpecificDemand] }))
            Check(closedDateDemandConfig.StatusCode == HttpStatusCode.OK, "clean department receives recurring and specific targets before closure tests");
        httpStore.AddHoliday(new HolidayRequest("2032-02-04", "Fechamento durante demanda recorrente", "municipal", false, closedHolidayDepartment.Id), httpMaster);
        httpStore.AddHoliday(new HolidayRequest("2032-02-05", "Fechamento durante demanda específica", "municipal", false), httpMaster);
        httpStore.AddHoliday(new HolidayRequest("2032-02-06", "Fechamento global override", "optional", false), httpMaster);
        var scopedHoliday = httpStore.AddHoliday(new HolidayRequest("2032-02-06", "Abertura especial local", "optional", true, closedHolidayDepartment.Id, RequiredWorkers: 4, MaximumWorkers: 7, SpecialStartTime: "06:00", SpecialEndTime: "12:00"), httpMaster);
        var customHoliday = httpStore.AddHoliday(new HolidayRequest("2032-02-08", "Data personalizada", "custom", true), httpMaster);
        Check(customHoliday.Kind == "custom" && httpStore.ListHolidays(2032).Single(item => item.Id == customHoliday.Id).WorkAllowed,
            "custom holiday kind persists as a non-inferred operational category with explicit workAllowed");
        var otherHolidayDepartment = httpStore.AddDepartment("Outro setor herda fechamento", httpMaster);
        _ = Enumerable.Range(1, 7).Select(index => httpStore.AddEmployee($"Outro setor feriado {index}", otherHolidayDepartment.Id, 2520, httpMaster)).ToArray();
        var scheduleWithClosedRecurringHoliday = httpStore.GenerateSchedule(2032, 2, closedHolidayDepartment.Id, httpMaster);
        var closedRecurringHolidayEntries = scheduleWithClosedRecurringHoliday.Entries
            .Where(entry => entry.Date == "2032-02-04").ToArray();
        var closedSpecificHolidayEntries = scheduleWithClosedRecurringHoliday.Entries
            .Where(entry => entry.Date == "2032-02-05").ToArray();
        var closedHolidayValidation = httpStore.ValidateSchedule(scheduleWithClosedRecurringHoliday.Id)!;
        Check(closedRecurringHolidayEntries.All(entry => entry.Status == "off")
            && closedSpecificHolidayEntries.All(entry => entry.Status == "off")
            && !closedHolidayValidation.Issues.Any(issue => (issue.Date == "2032-02-04" || issue.Date == "2032-02-05")
                && issue.Code is "daily_staffing_shortage" or "daily_staffing_excess"),
            "closed holidays suppress both recurring-weekday and specific-date coverage during generation and validation");
        var localSpecialEntries = scheduleWithClosedRecurringHoliday.Entries.Where(entry => entry.Date == "2032-02-06" && entry.Status == "work").ToArray();
        Check(scopedHoliday.DepartmentId == closedHolidayDepartment.Id && scopedHoliday.RequiredWorkers == 4 && localSpecialEntries.Length >= 4 && localSpecialEntries.Length <= 7
            && localSpecialEntries.All(entry => entry.StartTime == "06:00" && entry.EndTime == "12:00")
            && !httpStore.ValidateSchedule(scheduleWithClosedRecurringHoliday.Id)!.Issues.Any(issue => issue.Date == "2032-02-06" && issue.Code.StartsWith("holiday_", StringComparison.Ordinal)),
            "sector/date holiday overrides global closure with special staffing and snapshots special hours");
        var inheritedClosureSchedule = httpStore.GenerateSchedule(2032, 2, otherHolidayDepartment.Id, httpMaster);
        Check(inheritedClosureSchedule.Entries.Where(entry => entry.Date == "2032-02-06").All(entry => entry.Status == "off"),
            "sector override does not change the global closure inherited by another sector");
        Check(httpStore.DeleteHoliday(scopedHoliday.Id, httpMaster) && httpStore.ListHolidays(2032).Single(item => item.Id == scopedHoliday.Id).IsActive == false
            && httpStore.ValidateSchedule(scheduleWithClosedRecurringHoliday.Id)?.IsValid == true,
            "holiday deactivation preserves scoped admin history and the generated schedule's validation snapshot");
        using (var restoreRecurringConfig = await SendJsonAsync(masterClient, HttpMethod.Put, "api/scheduling/config", httpConfigReset))
            Check(restoreRecurringConfig.StatusCode == HttpStatusCode.OK, "HTTP fixture restores staffing configuration after recurring-demand checks");
        using (var proposalResponse = await SendJsonAsync(masterClient, HttpMethod.Post, $"api/schedules/{httpSourceDraft.Id}/proposals", new ScheduleProposalRequest(4)))
        {
            var proposalResponseSchedule = await proposalResponse.Content.ReadFromJsonAsync<ScheduleDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            var unchangedSource = httpStore.GetSchedule(httpSourceDraft.Id)!;
            Check(proposalResponse.StatusCode == HttpStatusCode.Created
                && proposalResponseSchedule is not null
                && proposalResponseSchedule.SourceScheduleId == httpSourceDraft.Id
                && proposalResponseSchedule.Entries.Single(entry => entry.EmployeeId == httpLockedEntry.EmployeeId && entry.Date == httpLockedEntry.Date) is { IsLocked: true } proposalLock
                && proposalLock.Status == httpLockedEntry.Status
                && unchangedSource.SourceScheduleId is null
                && unchangedSource.Entries.Single(entry => entry.Id == httpLockedEntry.Id).IsLocked,
                "authenticated HTTP reproposal preserves source and locked cell while returning a separate linked draft");
            var entryToRemap = proposalResponseSchedule!.Entries.First(entry => entry.Status == "work");
            using var shiftPatch = await SendJsonAsync(masterClient, HttpMethod.Patch, $"api/schedules/{proposalResponseSchedule.Id}/entries/{entryToRemap.Id}", new ScheduleEntryUpdate("work", ShiftId: "closing"));
            using var shiftPatchJson = JsonDocument.Parse(await shiftPatch.Content.ReadAsStringAsync());
            var remappedEntry = shiftPatchJson.RootElement.GetProperty("entry");
            Check(shiftPatch.StatusCode == HttpStatusCode.OK && remappedEntry.GetProperty("shiftId").GetString() == "closing"
                && remappedEntry.GetProperty("startTime").GetString() == "12:00"
                && httpStore.ListWorkGroups(httpDepartment.Id).Single().ShiftId == "opening",
                "authenticated HTTP cell shift override snapshots its own time without changing the group's configured shift");
        }
        var protectedNationalHoliday = httpStore.AddHoliday(new HolidayRequest("2030-10-12", "Feriado municipal preexistente", "municipal", true), httpMaster);
        using (var import = await SendJsonAsync(masterClient, HttpMethod.Post, "api/holidays/national/import", new HolidayCatalogImportRequest(2030)))
        {
            using var importedJson = JsonDocument.Parse(await import.Content.ReadAsStringAsync());
            var importResult = importedJson.RootElement;
            var existingWasPreserved = httpStore.ListHolidays(2030).Single(item => item.Id == protectedNationalHoliday.Id);
            Check(import.StatusCode == HttpStatusCode.OK
                && importResult.GetProperty("year").GetInt32() == 2030
                && importResult.GetProperty("addedCount").GetInt32() == 8
                && importResult.GetProperty("skippedCount").GetInt32() == 1
                && existingWasPreserved.Name == "Feriado municipal preexistente"
                && existingWasPreserved.Kind == "municipal"
                && existingWasPreserved.WorkAllowed,
                "authenticated national-holiday import inserts only missing dates and preserves any existing same-date configuration");
        }
        var importedNationalHolidays = httpStore.ListHolidays(2030);
        Check(importedNationalHolidays.Count == 9
            && importedNationalHolidays.Where(item => item.Id != protectedNationalHoliday.Id).All(item => item.Kind == "national" && !item.WorkAllowed),
            "national catalog import uses non-working as the editable default and stores one record for every statutory date");
        using (var repeatedImport = await SendJsonAsync(masterClient, HttpMethod.Post, "api/holidays/national/import", new HolidayCatalogImportRequest(2030)))
        {
            using var repeatedJson = JsonDocument.Parse(await repeatedImport.Content.ReadAsStringAsync());
            Check(repeatedImport.StatusCode == HttpStatusCode.OK
                && repeatedJson.RootElement.GetProperty("addedCount").GetInt32() == 0
                && repeatedJson.RootElement.GetProperty("skippedCount").GetInt32() == 9
                && httpStore.ListHolidays(2030).Count == 9,
                "national-holiday import is idempotent and does not overwrite user records on repeated requests");
        }
        ScheduleDto? httpRestoredDraft;
        using (var firstRestore = await masterClient.PostAsync($"api/schedules/{httpPublicSchedule.Id}/restore-draft", content: null))
        {
            Check(firstRestore.StatusCode == HttpStatusCode.Created, "Master can restore a published schedule as a draft through the API");
            httpRestoredDraft = await firstRestore.Content.ReadFromJsonAsync<ScheduleDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        using (var repeatedRestore = await masterClient.PostAsync($"api/schedules/{httpPublicSchedule.Id}/restore-draft", content: null))
        {
            var restoreError = await repeatedRestore.Content.ReadAsStringAsync();
            var oneDraftRemains = httpStore.ListSchedules(year: 2028, month: 5).Count(schedule => schedule.DepartmentId == httpDepartment.Id && schedule.Status == "draft") == 1;
            Check(repeatedRestore.StatusCode == HttpStatusCode.Conflict
                && httpRestoredDraft is not null
                && restoreError.Contains(httpRestoredDraft.Id, StringComparison.Ordinal)
                && restoreError.Contains("Abra", StringComparison.OrdinalIgnoreCase)
                && oneDraftRemains,
                "repeated restore returns 409 with the existing draft to open and does not create a duplicate");
        }
        using (var masterAdmins = await masterClient.GetAsync("api/master/admins"))
            Check(masterAdmins.StatusCode == HttpStatusCode.OK, "Master can list administrator accounts");
        using (var masterCompanyUpdate = await SendJsonAsync(masterClient, HttpMethod.Put, "api/master/company", new CompanyUpdateRequest("Updated HTTP Test Company")))
            Check(masterCompanyUpdate.StatusCode == HttpStatusCode.OK, "Master can update company metadata");
        string routeAdminId;
        using (var createAdmin = await SendJsonAsync(masterClient, HttpMethod.Post, "api/master/admins", new AdminCreateRequest("route_admin", "A-strong-admin-password-2026!")))
        {
            Check(createAdmin.StatusCode == HttpStatusCode.Created, "Master can create an administrator through the API");
            using var createdJson = JsonDocument.Parse(await createAdmin.Content.ReadAsStringAsync());
            routeAdminId = createdJson.RootElement.GetProperty("id").GetString()!;
        }
        using var adminHandler = new HttpClientHandler { UseCookies = true, CookieContainer = new CookieContainer() };
        using var adminClient = new HttpClient(adminHandler) { BaseAddress = masterClient.BaseAddress };
        using (var login = await SendJsonAsync(adminClient, HttpMethod.Post, "api/auth/login", new LoginRequest("route_admin", "A-strong-admin-password-2026!")))
            Check(login.StatusCode == HttpStatusCode.OK, "created administrator can authenticate over the loopback API");
        using (var company = await adminClient.GetAsync("api/company"))
            Check(company.StatusCode == HttpStatusCode.OK, "authenticated administrator can read company branding metadata");
        using (var adminCategories = await adminClient.GetAsync("api/absence-categories"))
            Check(adminCategories.StatusCode == HttpStatusCode.OK, "authenticated administrator can use the absence-category catalog");
        using (var adminList = await adminClient.GetAsync("api/master/admins"))
        using (var adminFileInventory = await adminClient.GetAsync("api/master/file-inventory"))
        using (var adminCreate = await SendJsonAsync(adminClient, HttpMethod.Post, "api/master/admins", new AdminCreateRequest("forbidden", "A-strong-admin-password-2026!")))
        using (var adminDeactivate = await SendJsonAsync(adminClient, HttpMethod.Put, $"api/master/admins/{routeAdminId}", new AdminActiveUpdate(false)))
        using (var adminPassword = await SendJsonAsync(adminClient, HttpMethod.Put, $"api/master/admins/{routeAdminId}/password", new AdminPasswordUpdate("Another-strong-password-2026!")))
        using (var companyUpdate = await SendJsonAsync(adminClient, HttpMethod.Put, "api/master/company", new CompanyUpdateRequest("Unauthorized change")))
        using (var logoUpload = new HttpRequestMessage(HttpMethod.Put, "api/master/company/logo") { Content = new ByteArrayContent([1, 2, 3]) })
        using (var logoWrite = await adminClient.SendAsync(logoUpload))
        using (var logoDelete = await adminClient.DeleteAsync("api/master/company/logo"))
        using (var audit = await adminClient.GetAsync("api/audit"))
        using (var backupList = await adminClient.GetAsync("api/master/backups"))
        using (var backupCreate = await adminClient.PostAsync("api/master/backups", new ByteArrayContent([])))
        using (var backupVerify = await SendJsonAsync(adminClient, HttpMethod.Post, "api/master/backups/not-a-real-id/verify", new { }))
        using (var backupChallenge = await adminClient.PostAsync("api/master/backups/not-a-real-id/restore-challenge", new ByteArrayContent([])))
        using (var backupRestore = await SendJsonAsync(adminClient, HttpMethod.Post, "api/master/backups/not-a-real-id/restore", new BackupRestoreRequest("challenge")))
        {
            var masterOnlyStatuses = new[] { adminList.StatusCode, adminFileInventory.StatusCode, adminCreate.StatusCode, adminDeactivate.StatusCode, adminPassword.StatusCode, companyUpdate.StatusCode, logoWrite.StatusCode, logoDelete.StatusCode, audit.StatusCode, backupList.StatusCode, backupCreate.StatusCode, backupVerify.StatusCode, backupChallenge.StatusCode, backupRestore.StatusCode };
            Check(masterOnlyStatuses.All(status => status == HttpStatusCode.Forbidden), $"Administrator is denied every Master-only account, company, logo, audit and backup operation ({string.Join(',', masterOnlyStatuses)})");
        }
        using (var masterAudit = await masterClient.GetAsync("api/audit"))
        using (var masterBackups = await masterClient.GetAsync("api/master/backups"))
        using (var masterBackupCreate = await masterClient.PostAsync("api/master/backups", new ByteArrayContent([])))
        {
            Check(masterAudit.StatusCode == HttpStatusCode.OK && masterBackups.StatusCode == HttpStatusCode.OK && masterBackupCreate.StatusCode == HttpStatusCode.Created,
                "Master can access audit and backup metadata APIs and create a backup");
        }

        var workspaceRoot = new DirectoryInfo(AppContext.BaseDirectory);
        while (workspaceRoot is not null && !File.Exists(Path.Combine(workspaceRoot.FullName, "src", "MultiScala.Api", "wwwroot", "assets", "multiscala-logo.png"))) workspaceRoot = workspaceRoot.Parent;
        if (workspaceRoot is null) throw new InvalidOperationException("Could not locate the repository logo fixture for the API upload test.");
        var logoBytes = await File.ReadAllBytesAsync(Path.Combine(workspaceRoot.FullName, "src", "MultiScala.Api", "wwwroot", "assets", "multiscala-logo.png"));
        using (var unsupportedLogo = new HttpRequestMessage(HttpMethod.Put, "api/master/company/logo") { Content = new ByteArrayContent([1, 2, 3]) })
        {
            unsupportedLogo.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
            using var response = await masterClient.SendAsync(unsupportedLogo);
            Check(response.StatusCode == HttpStatusCode.BadRequest, "Master logo endpoint rejects unsupported media types");
        }
        using (var truncatedPng = new HttpRequestMessage(HttpMethod.Put, "api/master/company/logo") { Content = new ByteArrayContent([137, 80, 78, 71, 13, 10, 26, 10]) })
        {
            truncatedPng.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
            using var response = await masterClient.SendAsync(truncatedPng);
            Check(response.StatusCode == HttpStatusCode.BadRequest, "Master logo endpoint rejects truncated PNG payloads");
        }
        using (var truncatedJpeg = new HttpRequestMessage(HttpMethod.Put, "api/master/company/logo") { Content = new ByteArrayContent([0xff, 0xd8, 0xff, 0xd9]) })
        {
            truncatedJpeg.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
            using var response = await masterClient.SendAsync(truncatedJpeg);
            Check(response.StatusCode == HttpStatusCode.BadRequest, "Master logo endpoint rejects truncated JPEG payloads");
        }
        using (var logoRequest = new HttpRequestMessage(HttpMethod.Put, "api/master/company/logo") { Content = new ByteArrayContent(logoBytes) })
        {
            logoRequest.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
            using var response = await masterClient.SendAsync(logoRequest);
            Check(response.StatusCode == HttpStatusCode.OK, "Master can upload a structurally valid PNG logo");
        }
        using (var logoRead = await adminClient.GetAsync("api/company/logo"))
        {
            var retrieved = await logoRead.Content.ReadAsByteArrayAsync();
            Check(logoRead.StatusCode == HttpStatusCode.OK && logoRead.Content.Headers.ContentType?.MediaType == "image/png" && retrieved.SequenceEqual(logoBytes),
                "authenticated admin can read the uploaded logo without exposing its filesystem path");
        }
        var scheduleId = httpPublicSchedule.Id;
        using (var pdf = await masterClient.GetAsync($"api/schedules/{scheduleId}/pdf?format=matrix"))
            Check(pdf.StatusCode == HttpStatusCode.OK && pdf.Content.Headers.ContentType?.MediaType == "application/pdf", "authenticated PDF export can embed the managed PNG logo");
        using (var companyMetadata = await adminClient.GetAsync("api/company"))
        {
            var companyJson = await companyMetadata.Content.ReadAsStringAsync();
            Check(companyJson.Contains("logoUrl", StringComparison.Ordinal) && !companyJson.Contains(workspaceRoot.FullName, StringComparison.OrdinalIgnoreCase), "company metadata exposes only a logo URL, never a local path");
        }
        using var publicClient = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{publicPort}/") };
        using (var publicStylesheet = await publicClient.GetAsync("public/public-enhancements.css"))
        {
            var css = await publicStylesheet.Content.ReadAsStringAsync();
            Check(publicStylesheet.StatusCode == HttpStatusCode.OK && css.Contains("@media", StringComparison.Ordinal),
                "actual public listener serves the responsive public-page stylesheet");
        }
        using (var publicVersion = await publicClient.GetAsync("api/public/version"))
        {
            var json = await publicVersion.Content.ReadAsStringAsync();
            using var parsed = System.Text.Json.JsonDocument.Parse(json);
            var version = parsed.RootElement.GetProperty("version").GetString();
            Check(publicVersion.StatusCode == HttpStatusCode.OK && parsed.RootElement.EnumerateObject().Count() == 1
                && version is not null && System.Text.RegularExpressions.Regex.IsMatch(version, @"^\d+\.\d+\.\d+$"),
                "actual public listener returns only a semantic version without admin/configuration fields");
        }
        using (var publicData = await publicClient.GetAsync("api/public/schedules/2028/5"))
        {
            var json = await publicData.Content.ReadAsStringAsync();
            var privateKeys = new[] { "\"id\"", "employeeId", "departmentId", "password", "username", "weeklyMinutes", "groupId", "subgroupId", "isLocked", "breakStartTime", "breakEndTime", "breakMinutes", "scheduledMinutes", "publicNote", "privateAdminNote", "categoryId", "SEGREDO-ADMIN-ABSENCE-42", "createdBy", "databasePath" };
            Check(publicData.StatusCode == HttpStatusCode.OK && json.Contains("employeeName", StringComparison.Ordinal) && json.Contains("Atendimento externo", StringComparison.Ordinal)
                && json.Contains("holidayName", StringComparison.Ordinal) && json.Contains("Dia de teste", StringComparison.Ordinal)
                && !json.Contains("SEGREDO-ADMIN-CATEGORIA-99", StringComparison.Ordinal) && !json.Contains("SEGREDO-ADMIN-OCORRENCIA-99", StringComparison.Ordinal)
                && privateKeys.All(key => !json.Contains(key, StringComparison.OrdinalIgnoreCase)),
                "actual public listener returns published minimal schedule JSON and excludes private/admin properties");
        }
        using (var publishedPdf = await masterClient.GetAsync($"api/schedules/{httpPublicSchedule.Id}/pdf?format=matrix"))
        {
            var publishedPdfBytes = await publishedPdf.Content.ReadAsByteArrayAsync();
            var pdfText = System.Text.Encoding.Latin1.GetString(publishedPdfBytes);
            var publicNoteHex = Convert.ToHexString(System.Text.Encoding.ASCII.GetBytes("Atendimento externo"));
            var holidayNameHex = Convert.ToHexString(System.Text.Encoding.GetEncoding(1252).GetBytes("Dia de teste"));
            var privateOccurrenceHex = Convert.ToHexString(System.Text.Encoding.ASCII.GetBytes("SEGREDO-ADMIN-OCORRENCIA-99"));
            var privateCategoryHex = Convert.ToHexString(System.Text.Encoding.ASCII.GetBytes("SEGREDO-ADMIN-CATEGORIA-99"));
            Check(publishedPdf.StatusCode == HttpStatusCode.OK && pdfText.Contains(publicNoteHex, StringComparison.OrdinalIgnoreCase)
                && pdfText.Contains(holidayNameHex, StringComparison.OrdinalIgnoreCase)
                && !pdfText.Contains(privateOccurrenceHex, StringComparison.OrdinalIgnoreCase)
                && !pdfText.Contains(privateCategoryHex, StringComparison.OrdinalIgnoreCase),
                "authorized published-schedule PDF includes only the public occurrence note");
        }
        foreach (var path in new[] { "api/status", "api/admin/database/schema-version", "api/company", "api/company/logo", "api/master/admins", "api/audit", "api/master/backups", $"api/schedules/{scheduleId}/pdf?format=matrix" })
        {
            using var response = await publicClient.GetAsync(path);
            Check(response.StatusCode == HttpStatusCode.NotFound, $"public listener denies private route {path.Split('?')[0]}");
        }
        using (var deleteLogo = await masterClient.DeleteAsync("api/master/company/logo"))
        using (var readDeletedLogo = await adminClient.GetAsync("api/company/logo"))
            Check(deleteLogo.StatusCode == HttpStatusCode.NoContent && readDeletedLogo.StatusCode == HttpStatusCode.NotFound, "Master logo deletion removes the private asset and its database reference");
        using (var masterSwitch = await SendJsonAsync(masterClient, HttpMethod.Post, "api/master/database/select", new DatabasePathRequest(httpSwitchTargetPath)))
        {
            var selection = await masterSwitch.Content.ReadFromJsonAsync<DatabaseSelectionDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            using var afterSwitchMe = await masterClient.GetAsync("api/auth/me");
            Check(masterSwitch.StatusCode == HttpStatusCode.OK && selection is { Selected: true, Configured: true, UserVersion: DatabaseSchemaVersion.Current }
                && Path.GetFullPath(httpStore.DatabasePath) == Path.GetFullPath(httpSwitchTargetPath)
                && masterSwitch.Headers.Contains("Set-Cookie") && afterSwitchMe.StatusCode == HttpStatusCode.Unauthorized,
                "authenticated Master switch returns the stable selection contract, changes the path, and clears the session cookie");
        }
        var httpEmptyDatabasePath = Path.Combine(dataDirectory, "http-setup-empty", "multiscala.db");
        Directory.CreateDirectory(Path.GetDirectoryName(httpEmptyDatabasePath)!);
        SqliteConnection.ClearAllPools();
        using (var selectedSetupDatabase = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = httpSwitchTargetPath }.ToString()))
        {
            selectedSetupDatabase.Open();
            using var clearUsers = selectedSetupDatabase.CreateCommand();
            clearUsers.CommandText = "DELETE FROM sessions; DELETE FROM users;";
            clearUsers.ExecuteNonQuery();
        }
        SqliteConnection.ClearAllPools();
        File.Copy(httpSwitchTargetPath, httpEmptyDatabasePath);
        using (var inspectEmpty = await SendJsonAsync(masterClient, HttpMethod.Post, "api/setup/database/inspect", new DatabasePathRequest(httpEmptyDatabasePath)))
        {
            var preflight = await inspectEmpty.Content.ReadFromJsonAsync<DatabasePreflightDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Check(inspectEmpty.StatusCode == HttpStatusCode.OK && preflight is { Valid: true, Configured: false, Reason: "valid" },
                "setup inspection endpoint validates an existing unconfigured database without requiring authentication");
        }
        using (var selectEmpty = await SendJsonAsync(masterClient, HttpMethod.Post, "api/setup/database/select", new DatabasePathRequest(httpEmptyDatabasePath)))
        {
            var selection = await selectEmpty.Content.ReadFromJsonAsync<DatabaseSelectionDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Check(selectEmpty.StatusCode == HttpStatusCode.OK && selection is { Selected: true, Configured: false }
                && Path.GetFullPath(httpStore.DatabasePath) == Path.GetFullPath(httpEmptyDatabasePath),
                "setup selection endpoint persists only the explicitly selected valid empty database");
        }
        using (var initializeSelected = await SendJsonAsync(masterClient, HttpMethod.Post, "api/setup", new SetupRequest("setup-master", httpMasterPassword, "HTTP Setup Company", null)))
            Check(initializeSelected.StatusCode == HttpStatusCode.OK && httpStore.IsConfigured(),
                "HTTP setup initializes a Master in the explicitly selected existing empty database");
    }
    finally
    {
        if (!apiProcess.HasExited)
        {
            apiProcess.Kill(entireProcessTree: true);
            await apiProcess.WaitForExitAsync();
        }
        Environment.SetEnvironmentVariable("MULTISCALA_DATA_DIR", priorDataDirectory);
    }
    Console.WriteLine("All MultiScala API smoke checks passed.");
}
finally
{
    SqliteConnection.ClearAllPools();
    Environment.SetEnvironmentVariable("MULTISCALA_DATA_DIR", null);
    try { Directory.Delete(dataDirectory, recursive: true); }
    catch (IOException) { Console.WriteLine($"Test data retained at {dataDirectory}"); }
}
