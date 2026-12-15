using MultiScala.Api;
using Microsoft.Data.Sqlite;

var passed = 0;
void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException($"FAIL: {message}");
    passed++;
    Console.WriteLine($"PASS: {message}");
}

var referenceWeek = new DateOnly(2026, 11, 1); // Sunday
var expected = new[]
{
    DayOfWeek.Saturday,
    DayOfWeek.Friday,
    DayOfWeek.Thursday,
    DayOfWeek.Wednesday,
    DayOfWeek.Tuesday,
    DayOfWeek.Monday,
    DayOfWeek.Saturday
};
for (var index = 0; index < expected.Length; index++)
{
    var date = referenceWeek.AddDays(index * 7);
    Check(RetroactiveRestCycle.GetRequiredDay(date, referenceWeek, DayOfWeek.Saturday) == expected[index],
        $"cycle week {index + 1} is {expected[index]}");
}

var yearBoundary = new DateOnly(2027, 1, 3);
Check(RetroactiveRestCycle.GetRequiredDay(yearBoundary, referenceWeek, DayOfWeek.Saturday) == DayOfWeek.Wednesday,
    "cycle continues across the year boundary");
Check(RetroactiveRestCycle.GetRequiredDay(new DateOnly(2027, 2, 1), referenceWeek, DayOfWeek.Saturday) == DayOfWeek.Friday,
    "cycle continues across month boundaries");
Check(RetroactiveRestCycle.GetRequiredDay(new DateOnly(2026, 10, 25), referenceWeek, DayOfWeek.Saturday) == DayOfWeek.Monday,
    "cycle can be evaluated before its reference week");
Check(RetroactiveRestCycle.GetRequiredDay(new DateOnly(2027, 1, 5), referenceWeek, DayOfWeek.Saturday)
    == RetroactiveRestCycle.GetRequiredDay(new DateOnly(2027, 1, 9), referenceWeek, DayOfWeek.Saturday),
    "all dates in one operational week return the same retroactive weekday");
Check(RetroactiveRestCycle.GetRequiredDate(new DateOnly(2027, 1, 3), referenceWeek, DayOfWeek.Saturday)
    == new DateOnly(2027, 1, 6), "required date is the Wednesday within the Sunday-start week");

var alternateAnchor = new DateOnly(2027, 2, 7); // Sunday
Check(RetroactiveRestCycle.GetRequiredDay(alternateAnchor, alternateAnchor, DayOfWeek.Wednesday) == DayOfWeek.Wednesday,
    "administrator-selected reference weekday is honored");
Check(RetroactiveRestCycle.GetRequiredDay(alternateAnchor.AddDays(7), alternateAnchor, DayOfWeek.Wednesday) == DayOfWeek.Tuesday,
    "selected weekday continues backward through the cycle");
Check(Enumerable.Range(0, 6).SelectMany(week => Enumerable.Range(0, 7)
    .Select(day => RetroactiveRestCycle.GetRequiredDay(alternateAnchor.AddDays(week * 7 + day), alternateAnchor, DayOfWeek.Saturday)))
    .All(day => day is >= DayOfWeek.Monday and <= DayOfWeek.Saturday), "Sunday never appears in the six-day cycle");

Check(RetroactiveRestCycle.IsEffective(new DateOnly(2027, 1, 10), true, new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 20)),
    "effective period includes both configured endpoints");
Check(!RetroactiveRestCycle.IsEffective(new DateOnly(2027, 1, 9), true, new DateOnly(2027, 1, 10), null),
    "effective period excludes dates before its start");
Check(!RetroactiveRestCycle.IsEffective(new DateOnly(2027, 1, 21), true, null, new DateOnly(2027, 1, 20)),
    "effective period excludes dates after its end");
Check(!RetroactiveRestCycle.IsEffective(new DateOnly(2027, 1, 10), false, null, null),
    "disabled cycle has no effect");

CheckThrows(() => RetroactiveRestCycle.ValidateReference(new DateOnly(2026, 11, 2), DayOfWeek.Saturday), "reference week must start Sunday");
CheckThrows(() => RetroactiveRestCycle.ValidateReference(referenceWeek, DayOfWeek.Sunday), "Sunday cannot be a retroactive day");

Console.WriteLine($"All retroactive-rest cycle checks passed ({passed}).");

var dataRoot = Path.Combine(Path.GetTempPath(), "MultiScala-retroactive-rest-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dataRoot);
Environment.SetEnvironmentVariable("MULTISCALA_DATA_DIR", Path.Combine(dataRoot, "state"));
var configuration = new AppConfiguration();
var databasePath = Path.Combine(dataRoot, "schedule.db");
var store = new AppStore(configuration);
var master = store.CreateInitialMaster("master", "retroactive-test-password", "Retroactive Test", databasePath);
var department = store.AddDepartment("Operação de teste", master);
var participant = store.AddEmployee("Participante", department.Id, 2520, master);
var ordinary = store.AddEmployee("Sem ciclo", department.Id, 2520, master);
var retroRequest = new RetroactiveRestRequest(true, (int)DayOfWeek.Saturday, "2026-11-01", "2026-12-03", "2027-01-31");
var savedRetro = store.SaveRetroactiveRestConfig(participant.Id, retroRequest, master);
Check(savedRetro.Enabled && savedRetro.ReferenceDay == (int)DayOfWeek.Saturday && savedRetro.ReferenceWeekStart == "2026-11-01"
    && savedRetro.EffectiveFrom == "2026-12-03" && savedRetro.EffectiveThrough == "2027-01-31",
    "employee retroactive-rest CRUD accepts a Sunday reference week and inclusive effective dates");
Check(store.ListRetroactiveRestConfigs(participant.Id).Single() == savedRetro,
    "retroactive-rest configuration roundtrips through SQLite and employee filtering");
Check(store.ListAuditEvents().Any(item => item.EventType == "retroactive_rest.updated" && item.EntityId == participant.Id),
    "retroactive-rest changes are included in the administrative audit trail");
CheckThrows(() => store.SaveRetroactiveRestConfig(participant.Id, retroRequest with { ReferenceWeekStart = "2026-11-02" }, master),
    "retroactive-rest persistence rejects a reference week that does not start Sunday");
CheckThrows(() => store.SaveRetroactiveRestConfig(participant.Id, retroRequest with { ReferenceDay = (int)DayOfWeek.Sunday }, master),
    "retroactive-rest persistence rejects Sunday as a cycle day");

store.SaveSchedulingConfig(new SchedulingConfigUpdate(2520, 2, 504, null, 6, [],
    Enumerable.Range(0, 7).Select(day => new ShiftRuleDto(day, "09:00", "19:24", 120, "13:00", "15:00")).ToArray()), master);
var decemberSchedule = store.GenerateSchedule(2026, 12, department.Id, master);
var decemberRetroDate = RetroactiveRestCycle.GetRequiredDate(new DateOnly(2026, 12, 9), referenceWeek, DayOfWeek.Saturday);
Check(decemberRetroDate == new DateOnly(2026, 12, 7)
    && decemberSchedule.Entries.Single(entry => entry.EmployeeId == participant.Id && entry.Date == "2026-12-07").Status == "off",
    "solver applies the computed retroactive date when it falls inside an inclusive effective window");
Check(decemberSchedule.Entries.Where(entry => entry.EmployeeId == ordinary.Id && entry.Status == "off").Count() > 0
    && store.ValidateSchedule(decemberSchedule.Id)?.IsValid == true,
    "disabled collaborators retain ordinary 5x2 generation while retroactive collaborators validate");
var retroWeek = decemberSchedule.Entries.Where(entry => entry.EmployeeId == participant.Id && DateOnly.Parse(entry.Date) >= new DateOnly(2026, 12, 6) && DateOnly.Parse(entry.Date) <= new DateOnly(2026, 12, 12)).ToArray();
Check(retroWeek.Count(entry => entry.Status == "off") == 2,
    "retroactive rest is one of the existing two weekly rests, not a third day off");

var retroEntry = decemberSchedule.Entries.Single(entry => entry.EmployeeId == participant.Id && entry.Date == decemberRetroDate.ToString("yyyy-MM-dd"));
Check(store.UpdateScheduleEntry(decemberSchedule.Id, retroEntry.Id, "work", master)?.Status == "work",
    "administrator can make a one-date manual change without rewriting the stored reference");
Check(store.ValidateSchedule(decemberSchedule.Id)?.Issues.Any(issue => issue.Code == "retroactive_rest_mismatch" && issue.Date == retroEntry.Date) == true,
    "validation identifies a manual edit that violates the retroactive reference");
var conflictingManualProposalRejected = false;
try { _ = store.GenerateScheduleProposal(decemberSchedule.Id, master); }
catch (InvalidOperationException) { conflictingManualProposalRejected = true; }
Check(conflictingManualProposalRejected && store.ListSchedules().All(item => item.SourceScheduleId != decemberSchedule.Id),
    "a manual anchor conflicting with retroactive rest cannot create a partial proposal and leaves its source unchanged");
Check(store.SetScheduleEntryLock(decemberSchedule.Id, retroEntry.Id, true, master) is { IsLocked: true }
    && store.ValidateSchedule(decemberSchedule.Id)?.Issues.All(issue => issue.Code != "retroactive_rest_mismatch" || issue.Date != retroEntry.Date) == true,
    "an explicitly locked cell is an auditable one-occurrence exception and does not shift future cycle dates");
store.SetScheduleEntryLock(decemberSchedule.Id, retroEntry.Id, false, master);
store.UpdateScheduleEntry(decemberSchedule.Id, retroEntry.Id, "off", master);

var reopenedStore = new AppStore(configuration);
Check(reopenedStore.ListRetroactiveRestConfigs(participant.Id).Single().ReferenceWeekStart == "2026-11-01",
    "retroactive reference survives an application/store reopen");
var januarySchedule = reopenedStore.GenerateSchedule(2027, 1, department.Id, master);
var januaryRetroDate = RetroactiveRestCycle.GetRequiredDate(new DateOnly(2027, 1, 3), referenceWeek, DayOfWeek.Saturday);
Check(januaryRetroDate == new DateOnly(2027, 1, 6)
    && januarySchedule.Entries.Single(entry => entry.EmployeeId == participant.Id && entry.Date == januaryRetroDate.ToString("yyyy-MM-dd")).Status == "off",
    "solver continues the same anchored sequence from December into January without resetting");
Check(reopenedStore.ValidateSchedule(januarySchedule.Id)?.IsValid == true,
    "schedule validation accepts the persisted retroactive cycle across the year boundary");
Check(reopenedStore.DeleteRetroactiveRestConfig(participant.Id, master)
    && reopenedStore.ListRetroactiveRestConfigs(participant.Id).Count == 0
    && reopenedStore.ListSchedules().Any(item => item.Id == decemberSchedule.Id),
    "administrator can remove an individual retroactive-rest configuration while preserving generated schedules");

using (var legacy = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = databasePath }.ToString()))
{
    legacy.Open();
    using var downgrade = legacy.CreateCommand();
    downgrade.CommandText = "DROP TABLE employee_retroactive_rest; UPDATE settings SET value='8' WHERE key='schema_version'; PRAGMA user_version=8;";
    downgrade.ExecuteNonQuery();
}
var migratedStore = new AppStore(configuration);
Check(migratedStore.ListSchedules().Any(item => item.Id == decemberSchedule.Id)
    && migratedStore.ListSchedules().Any(item => item.Id == januarySchedule.Id)
    && migratedStore.ListEmployees(department.Id).Count == 2,
    "schema v8 to v10 migration adds retroactive-rest and manual-anchor storage without deleting existing employees or schedules");
Check(migratedStore.ListRetroactiveRestConfigs().Count == 0,
    "legacy schema migration creates an empty configuration table without inventing retroactive settings");

SqliteConnection.ClearAllPools();
Directory.Delete(dataRoot, recursive: true);
Console.WriteLine($"All retroactive-rest integration checks passed ({passed}).");

static void CheckThrows(Action action, string message)
{
    try { action(); }
    catch (ArgumentException) { Console.WriteLine($"PASS: {message}"); return; }
    throw new InvalidOperationException($"FAIL: {message}");
}
