using System.IO.Compression;
using System.Net;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using MultiScala.Infrastructure;
using MultiScala.Infrastructure.Backups;
using MultiScala.Infrastructure.Updates;
using MultiScala.Infrastructure.Network;
using MultiScala.Api;

using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
var publicPem = key.ExportSubjectPublicKeyInfoPem();
Require(SemanticVersion.Compare("1.2.0", "1.1.99") > 0 && SemanticVersion.Compare("1.2.0-rc.1", "1.2.0") < 0, "Semantic Version ordering handles release and prerelease precedence");

var packageBytes = CreatePackage();
const string version = "0.3.0";
const string tag = "v0.3.0";
const string repo = "SrLuther/MultiScala";
const string packageName = "MultiScala-win-x64-desktop.zip";
var packageUrl = $"https://github.com/{repo}/releases/download/{tag}/{packageName}";
var manifest = new UpdateManifest(1, version, "stable", DateTimeOffset.UtcNow, 1, 8,
    new UpdatePackage(packageName, packageUrl, packageBytes.Length, Convert.ToHexString(SHA256.HashData(packageBytes))), "Notas de teste");
UpdateManifestVerifier.Validate(manifest);
var manifestBytes = JsonSerializer.SerializeToUtf8Bytes(manifest, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true });
var signature = key.SignData(manifestBytes, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
var verified = UpdateManifestVerifier.Verify(manifestBytes, signature, publicPem);
Require(verified.Version == version, "Detached ECDSA/SHA-256 signature verifies over the manifest bytes");
var altered = manifestBytes.ToArray();
altered[^3] ^= 1;
try { UpdateManifestVerifier.Verify(altered, signature, publicPem); throw new InvalidOperationException("tampered manifest accepted"); }
catch (UpdateVerificationException ex) when (ex.Code == "signature_invalid") { Require(true, "tampered manifest is rejected before parsing or staging"); }

var manifestUrl = $"https://github.com/{repo}/releases/download/{tag}/multiscala-update.json";
var signatureUrl = $"https://github.com/{repo}/releases/download/{tag}/multiscala-update.sig";
var release = JsonSerializer.SerializeToUtf8Bytes(new
{
    draft = false,
    prerelease = false,
    tag_name = tag,
    html_url = $"https://github.com/{repo}/releases/tag/{tag}",
    assets = new[]
    {
        new { name = "multiscala-update.json", browser_download_url = manifestUrl, size = manifestBytes.Length },
        new { name = "multiscala-update.sig", browser_download_url = signatureUrl, size = signature.Length },
        new { name = packageName, browser_download_url = packageUrl, size = packageBytes.Length }
    }
});
var handler = new FixtureHandler(request =>
{
    var url = request.RequestUri!.AbsoluteUri;
    if (url == $"https://api.github.com/repos/{repo}/releases/latest") return Json(release);
    if (url == manifestUrl) return Bytes(manifestBytes);
    if (url == signatureUrl) return Bytes(signature);
    if (url == packageUrl) return Bytes(packageBytes);
    return new HttpResponseMessage(HttpStatusCode.NotFound);
});
using var client = new HttpClient(handler);
var updater = new GitHubUpdateClient(client, publicPem, repo);
var check = await updater.CheckLatestAsync("0.2.0", currentDatabaseSchema: 8);
Require(check.Release is { UpdateAvailable: true, DatabaseCompatible: true, TagName: tag }, "GitHub latest-release check verifies tag, compatibility, signature, and stable channel");
var stagingRoot = Path.Combine(Path.GetTempPath(), "multiscala-update-stage-" + Guid.NewGuid().ToString("N"));
try
{
    var staged = await updater.DownloadAndStageAsync(check.Release!, stagingRoot);
    Require(File.Exists(Path.Combine(staged.ExtractedDirectory, "MultiScala.exe")) && File.Exists(Path.Combine(staged.ExtractedDirectory, "MultiScala.Server.exe")), "package is SHA-256 checked and safely staged with expected desktop/server files");
    Require(File.Exists(Path.Combine(staged.StagingDirectory, "multiscala-update.sig")), "staging preserves detached signed manifest for helper re-verification");
}
finally { try { Directory.Delete(stagingRoot, recursive: true); } catch { } }

await TestUpdaterDiskPreflightDoesNotStageAsync(check.Release!, publicPem, repo, packageUrl);

var noReleaseClient = new HttpClient(new FixtureHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound)));
var noRelease = await new GitHubUpdateClient(noReleaseClient, publicPem, repo).CheckLatestAsync("0.2.0", 8);
Require(noRelease.Release is null && noRelease.Message.Contains("release", StringComparison.OrdinalIgnoreCase), "repository with no releases reports no update without an error or placeholder");

var qr = QrCodeService.CreatePng("http://192.168.1.20:52229/public/");
Require(qr.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }), "LAN QR code is rendered locally as PNG without a remote service");
var firewallRunner = new FixtureFirewallRunner();
var firewall = new WindowsFirewallManager(firewallRunner);
var firewallStatus = await firewall.InspectAsync();
Require(firewallStatus.Profiles.Count == 1 && firewallStatus.Profiles[0].NetworkCategory == "Private", "firewall diagnostics decode the current profile and interface without changing rules");
var fakeInstall = Path.Combine(Path.GetTempPath(), "MultiScala.Server.exe");
await File.WriteAllTextAsync(fakeInstall, "fixture");
try
{
    try { await firewall.ApplyOrUpdateAsync(fakeInstall, 52229, userConfirmed: false); throw new InvalidOperationException("firewall change proceeded without confirmation"); }
    catch (FirewallOperationException ex) when (ex.Code == "confirmation_required") { Require(firewallRunner.MutationCalls == 0, "firewall mutation is blocked until explicit confirmation and tests never invoke Windows mutation"); }
    var applied = await firewall.ApplyOrUpdateAsync(fakeInstall, 52229, userConfirmed: true);
    Require(applied.Succeeded && firewallRunner.LastScript.Contains("-Profile Private", StringComparison.Ordinal) && firewallRunner.LastScript.Contains("-RemoteAddress LocalSubnet", StringComparison.Ordinal), "firewall rule contract is scoped to Private profile and local subnet");
}
finally { try { File.Delete(fakeInstall); } catch { } }

await TestUpdaterFailureRestoresFixtureAsync();
await TestUpdaterPostSwapStartFailureRestoresFixtureAsync();
await TestUpdaterSuccessfulApplyRunsMigrationAsync();
await TestBackupRejectsFutureSchemaAsync();

Console.WriteLine("All update security smoke checks passed.");

static async Task TestBackupRejectsFutureSchemaAsync()
{
    var root = Path.Combine(Path.GetTempPath(), "multiscala-backup-future-schema-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    var database = Path.Combine(root, "future.sqlite");
    try
    {
        await using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database }.ToString()))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"CREATE TABLE marker(value TEXT NOT NULL); PRAGMA user_version={DatabaseSchemaVersion.Current + 1};";
            await command.ExecuteNonQueryAsync();
        }
        var backups = new DatabaseBackupService(database, Path.Combine(root, "backups"));
        try
        {
            await backups.CreateAsync();
            throw new InvalidOperationException("a future-schema fixture unexpectedly passed the current backup service");
        }
        catch (BackupOperationException exception) when (exception.Code == "backup_schema_unsupported")
        {
            Require(true, "current backup service rejects databases from a future schema version");
        }
    }
    finally { try { Directory.Delete(root, recursive: true); } catch { } }
}

static async Task TestUpdaterDiskPreflightDoesNotStageAsync(VerifiedRelease release, string publicPem, string repository, string packageUrl)
{
    var root = Path.Combine(Path.GetTempPath(), "multiscala-update-no-space-" + Guid.NewGuid().ToString("N"));
    var historyPath = root + ".history.jsonl";
    var packageRequests = 0;
    var handler = new FixtureHandler(request =>
    {
        if (request.RequestUri?.AbsoluteUri == packageUrl) packageRequests++;
        return new HttpResponseMessage(HttpStatusCode.NotFound);
    });
    using var client = new HttpClient(handler);
    var history = new UpdateHistoryStore(historyPath);
    var updater = new GitHubUpdateClient(client, publicPem, repository, _ => 0, history);
    try
    {
        try
        {
            await updater.DownloadAndStageAsync(release, root);
            throw new InvalidOperationException("download proceeded with no free disk space");
        }
        catch (UpdateVerificationException exception) when (exception.Code == "disk_space_insufficient")
        {
            Require(true, "insufficient free space is rejected before package download");
        }

        Require(packageRequests == 0 && !Directory.Exists(root), "failed disk preflight performs no package request or staging-directory write");
        var historyText = await File.ReadAllTextAsync(historyPath);
        Require(historyText.Contains("\"status\":\"attempt\"", StringComparison.Ordinal)
                && historyText.Contains("\"status\":\"failure\"", StringComparison.Ordinal)
                && historyText.Contains("disk_space_insufficient", StringComparison.Ordinal)
                && !historyText.Contains(root, StringComparison.OrdinalIgnoreCase)
                && !historyText.Contains(packageUrl, StringComparison.OrdinalIgnoreCase),
            "persistent update history captures safe attempt/failure state without URL or local paths");
    }
    finally
    {
        try { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); } catch { }
        try { File.Delete(historyPath); } catch { }
    }
}

static async Task TestUpdaterFailureRestoresFixtureAsync()
{
    var root = Path.Combine(Path.GetTempPath(), "multiscala-update-rollback-" + Guid.NewGuid().ToString("N"));
    var installation = Path.Combine(root, "install");
    var staging = Path.Combine(root, "staging");
    var backupDirectory = Path.Combine(root, "backups");
    var database = Path.Combine(root, "fixture.sqlite");
    Directory.CreateDirectory(installation);
    Directory.CreateDirectory(staging);
    try
    {
        await File.WriteAllTextAsync(Path.Combine(installation, "MultiScala.exe"), "do-not-execute-fixture");
        await File.WriteAllTextAsync(Path.Combine(installation, "MultiScala.Server.exe"), "do-not-execute-fixture");
        await using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database }.ToString()))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE marker(value TEXT NOT NULL); INSERT INTO marker(value) VALUES ('before-update'); PRAGMA user_version=6;";
            await command.ExecuteNonQueryAsync();
        }

        // The signed ZIP is intact and safely extractable, but deliberately lacks the required app executables.
        // This forces a deterministic post-backup/pre-swap failure without starting any application process.
        var packagePath = Path.Combine(staging, "fixture-update.zip");
        await File.WriteAllBytesAsync(packagePath, CreateInvalidLayoutPackage());
        const string version = "0.3.0";
        const string tag = "v0.3.0";
        const string repository = "SrLuther/MultiScala";
        var packageUrl = $"https://github.com/{repository}/releases/download/{tag}/fixture-update.zip";
        var packageBytes = await File.ReadAllBytesAsync(packagePath);
        var manifest = new UpdateManifest(1, version, "stable", DateTimeOffset.UtcNow, 1, 8,
            new UpdatePackage("fixture-update.zip", packageUrl, packageBytes.Length, Convert.ToHexString(SHA256.HashData(packageBytes))),
            "Ephemeral rollback fixture");
        UpdateManifestVerifier.Validate(manifest);
        var manifestBytes = JsonSerializer.SerializeToUtf8Bytes(manifest,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true });
        using var signingKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var signatureBytes = signingKey.SignData(manifestBytes, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        await File.WriteAllBytesAsync(Path.Combine(staging, "multiscala-update.json"), manifestBytes);
        await File.WriteAllBytesAsync(Path.Combine(staging, "multiscala-update.sig"), signatureBytes);

        var backups = new DatabaseBackupService(database, backupDirectory, maximumSupportedSchemaVersion: 8);
        var installer = new TransactionalUpdateInstaller(backups, signingKey.ExportSubjectPublicKeyInfoPem(), new UpdateHistoryStore(Path.Combine(root, "history.jsonl")));
        try
        {
            // int.MaxValue is a deterministic nonexistent process id; this test never launches the fixture executables.
            await installer.ApplyAfterExitAsync(staging, installation, int.MaxValue);
            throw new InvalidOperationException("invalid package layout unexpectedly updated the fixture installation");
        }
        catch (UpdateVerificationException exception) when (exception.Code == "package_layout_invalid")
        {
            Require(true, "transactional updater rejects signed fixture package layout after taking a DB snapshot");
        }

        Require(backups.List().Count >= 2 && (await backups.VerifyAsync(backups.List()[0].Id)).IsValid,
            "failed update retains verified pre-update and pre-restore SQLite snapshots");
        await using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database }.ToString()))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT value FROM marker;";
            Require(string.Equals((string?)await command.ExecuteScalarAsync(), "before-update", StringComparison.Ordinal),
                "failed update restores the original disposable fixture database");
        }
        Require(await File.ReadAllTextAsync(Path.Combine(installation, "MultiScala.exe")) == "do-not-execute-fixture"
                && await File.ReadAllTextAsync(Path.Combine(installation, "MultiScala.Server.exe")) == "do-not-execute-fixture"
                && !Directory.EnumerateDirectories(root, ".multiscala-new-*", SearchOption.TopDirectoryOnly).Any(),
            "pre-swap failure leaves the fixture installation intact and cleans prepared files");
        var historyText = await File.ReadAllTextAsync(Path.Combine(root, "history.jsonl"));
        Require(historyText.Contains("\"status\":\"attempt\"", StringComparison.Ordinal)
                && historyText.Contains("\"status\":\"rollback\"", StringComparison.Ordinal),
            "failed application update persists attempt and rollback states to the injected local history store");
    }
    finally
    {
        try { Directory.Delete(root, recursive: true); } catch { }
    }
}

static async Task TestUpdaterPostSwapStartFailureRestoresFixtureAsync()
{
    var root = Path.Combine(Path.GetTempPath(), "multiscala-update-post-swap-" + Guid.NewGuid().ToString("N"));
    var installation = Path.Combine(root, "install");
    var staging = Path.Combine(root, "staging");
    var backupDirectory = Path.Combine(root, "backups");
    var database = Path.Combine(root, "fixture.sqlite");
    Directory.CreateDirectory(installation);
    Directory.CreateDirectory(staging);
    try
    {
        await File.WriteAllTextAsync(Path.Combine(installation, "MultiScala.exe"), "original-do-not-execute-fixture");
        await File.WriteAllTextAsync(Path.Combine(installation, "MultiScala.Server.exe"), "original-server-fixture");
        await using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database }.ToString()))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE marker(value TEXT NOT NULL); INSERT INTO marker(value) VALUES ('before-post-swap-failure'); PRAGMA user_version=6;";
            await command.ExecuteNonQueryAsync();
        }

        // Both required names exist and the ZIP/hash/signature are valid. MultiScala.exe is only text, never a valid executable;
        // the installer therefore swaps directories, Process.Start fails, and the production catch path must roll both back.
        var packagePath = Path.Combine(staging, "fixture-update.zip");
        await File.WriteAllBytesAsync(packagePath, CreateInvalidExecutablePackage());
        const string version = "0.3.0";
        const string tag = "v0.3.0";
        const string repository = "SrLuther/MultiScala";
        var packageUrl = $"https://github.com/{repository}/releases/download/{tag}/fixture-update.zip";
        var packageBytes = await File.ReadAllBytesAsync(packagePath);
        var manifest = new UpdateManifest(1, version, "stable", DateTimeOffset.UtcNow, 1, 8,
            new UpdatePackage("fixture-update.zip", packageUrl, packageBytes.Length, Convert.ToHexString(SHA256.HashData(packageBytes))),
            "Ephemeral post-swap rollback fixture");
        UpdateManifestVerifier.Validate(manifest);
        var manifestBytes = JsonSerializer.SerializeToUtf8Bytes(manifest,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true });
        using var signingKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var signatureBytes = signingKey.SignData(manifestBytes, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        await File.WriteAllBytesAsync(Path.Combine(staging, "multiscala-update.json"), manifestBytes);
        await File.WriteAllBytesAsync(Path.Combine(staging, "multiscala-update.sig"), signatureBytes);

        var backups = new DatabaseBackupService(database, backupDirectory, maximumSupportedSchemaVersion: 8);
        var installer = new TransactionalUpdateInstaller(backups, signingKey.ExportSubjectPublicKeyInfoPem(), new UpdateHistoryStore(Path.Combine(root, "history.jsonl")));
        Exception? startFailure = null;
        try
        {
            // The PID does not exist. The only attempted start is the intentionally invalid text fixture in this temp folder.
            await installer.ApplyAfterExitAsync(staging, installation, int.MaxValue);
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            startFailure = exception;
        }
        catch (UpdateVerificationException exception) when (exception.Code is "updated_app_failed_start" or "updated_app_start_timeout")
        {
            startFailure = exception;
        }

        Require(startFailure is not null,
            "valid-layout signed fixture reaches post-swap startup and fails on the intentionally invalid text executable");
        Require(await File.ReadAllTextAsync(Path.Combine(installation, "MultiScala.exe")) == "original-do-not-execute-fixture"
                && await File.ReadAllTextAsync(Path.Combine(installation, "MultiScala.Server.exe")) == "original-server-fixture",
            "post-swap startup failure restores the original installation files");
        var failedInstallations = Directory.EnumerateDirectories(root, "MultiScala.failed-*", SearchOption.TopDirectoryOnly).ToArray();
        Require(failedInstallations.Length == 1
                && await File.ReadAllTextAsync(Path.Combine(failedInstallations[0], "MultiScala.exe")) == "not a PE executable; disposable fixture only",
            "post-swap rollback quarantines the failed text-executable installation");
        await using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database }.ToString()))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT value FROM marker;";
            Require(string.Equals((string?)await command.ExecuteScalarAsync(), "before-post-swap-failure", StringComparison.Ordinal),
                "post-swap startup failure restores the original disposable SQLite marker");
        }
        Require(backups.List().Count >= 2 && backups.List().All(item => item.DatabaseSchemaVersion == 6),
            "post-swap rollback retains pre-update and pre-restore schema-v6 snapshots");
    }
    finally
    {
        try { Directory.Delete(root, recursive: true); } catch { }
    }
}

static async Task TestUpdaterSuccessfulApplyRunsMigrationAsync()
{
    if (!OperatingSystem.IsWindows())
    {
        Console.WriteLine("SKIP: successful update startup fixture requires the Windows command host");
        return;
    }

    var root = Path.Combine(Path.GetTempPath(), "multiscala-update-success-" + Guid.NewGuid().ToString("N"));
    var dataDirectory = Path.Combine(root, "appdata");
    var installation = Path.Combine(root, "install");
    var staging = Path.Combine(root, "staging");
    var backupDirectory = Path.Combine(root, "backups");
    Directory.CreateDirectory(installation);
    Directory.CreateDirectory(staging);
    var oldDataDirectory = Environment.GetEnvironmentVariable("MULTISCALA_DATA_DIR");
    try
    {
        Environment.SetEnvironmentVariable("MULTISCALA_DATA_DIR", dataDirectory);
        await File.WriteAllTextAsync(Path.Combine(installation, "MultiScala.exe"), "old-v0.2.0");
        await File.WriteAllTextAsync(Path.Combine(installation, "MultiScala.Server.exe"), "old-server-v0.2.0");
        await File.WriteAllTextAsync(Path.Combine(installation, "version.txt"), "0.2.0");

        var configuration = new AppConfiguration();
        var store = new AppStore(configuration);
        var master = store.CreateInitialMaster("update-fixture-master", "Fixture-Only-Password-2026!", "Empresa Fixture", null);
        var department = store.AddDepartment("Fixture", master);
        var first = store.AddEmployee("Fixture Ana", department.Id, 2520, master);
        var second = store.AddEmployee("Fixture Beto", department.Id, 2520, master);
        store.AddEmployeeConstraint(new EmployeeConstraintRequest(first.Id, second.Id, "must_work_together"), master);
        var database = configuration.GetDatabasePath();

        // Shape the disposable database as v5 so startup of the new app must run the real migrations to the current schema.
        await using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database }.ToString()))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA foreign_keys=OFF; CREATE TABLE employee_constraints_v5(id TEXT PRIMARY KEY,employee_id TEXT NOT NULL REFERENCES employees(id),related_employee_id TEXT NOT NULL REFERENCES employees(id),kind TEXT NOT NULL CHECK(kind IN ('must_not_work_together','must_work_together')),UNIQUE(employee_id,related_employee_id,kind),CHECK(employee_id <> related_employee_id)); INSERT INTO employee_constraints_v5 SELECT id,employee_id,related_employee_id,kind FROM employee_constraints; DROP TABLE employee_constraints; ALTER TABLE employee_constraints_v5 RENAME TO employee_constraints; PRAGMA user_version=5; UPDATE settings SET value='5' WHERE key='schema_version';";
            await command.ExecuteNonQueryAsync();
        }

        var packagePath = Path.Combine(staging, "fixture-update.zip");
        await File.WriteAllBytesAsync(packagePath, CreateVersionedPackage("new-v0.3.0", "new-server-v0.3.0"));
        var packageBytes = await File.ReadAllBytesAsync(packagePath);
        using var signingKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var manifest = new UpdateManifest(1, "0.3.0", "stable", DateTimeOffset.UtcNow, 1, 9,
            new UpdatePackage("fixture-update.zip", "https://github.com/SrLuther/MultiScala/releases/download/v0.3.0/fixture-update.zip", packageBytes.Length, Convert.ToHexString(SHA256.HashData(packageBytes))),
            "Ephemeral successful update fixture");
        UpdateManifestVerifier.Validate(manifest);
        var manifestBytes = JsonSerializer.SerializeToUtf8Bytes(manifest,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true });
        var signatureBytes = signingKey.SignData(manifestBytes, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        await File.WriteAllBytesAsync(Path.Combine(staging, "multiscala-update.json"), manifestBytes);
        await File.WriteAllBytesAsync(Path.Combine(staging, "multiscala-update.sig"), signatureBytes);

        var backups = new DatabaseBackupService(database, backupDirectory);
        var startupCompleted = false;
        var installer = new TransactionalUpdateInstaller(backups, signingKey.ExportSubjectPublicKeyInfoPem(),
            (executablePath, workingDirectory) =>
            {
                Require(workingDirectory == installation && File.ReadAllText(executablePath) == "new-v0.3.0",
                    "successful update selects the signed new executable from the swapped installation");
                return Process.Start(new ProcessStartInfo("cmd.exe", "/c exit 0") { WorkingDirectory = workingDirectory, UseShellExecute = false, CreateNoWindow = true });
            },
            async (_, _, cancellationToken) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var updatedStore = new AppStore(new AppConfiguration());
                var migratedEmployees = updatedStore.ListEmployees(department.Id);
                var migratedConstraints = updatedStore.ListEmployeeConstraints();
                await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database }.ToString());
                await connection.OpenAsync(cancellationToken);
                await using var command = connection.CreateCommand();
                command.CommandText = "PRAGMA user_version";
                var schemaVersion = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
                Require(schemaVersion == DatabaseSchemaVersion.Current && migratedEmployees.Count == 2 && migratedConstraints.Count == 1,
                    $"simulated updated-app startup migrates v5 to schema v{DatabaseSchemaVersion.Current} while preserving employees and their relationship");
                startupCompleted = true;
            }, new UpdateHistoryStore(Path.Combine(root, "history.jsonl")));

        var result = await installer.ApplyAfterExitAsync(staging, installation, int.MaxValue);
        Require(result.InstalledVersion == "0.3.0" && result.StartedProcessId > 0 && startupCompleted,
            "signed update completes after simulated updated-app startup succeeds");
        var historyText = await File.ReadAllTextAsync(Path.Combine(root, "history.jsonl"));
        Require(historyText.Contains("\"status\":\"success\"", StringComparison.Ordinal)
                && historyText.Contains("\"version\":\"0.3.0\"", StringComparison.Ordinal)
                && historyText.Contains($"\"backupId\":\"{result.DatabaseBackup.Id}\"", StringComparison.Ordinal),
            "successful application update persists its installed version and linked backup ID in local history");
        Require(File.ReadAllText(Path.Combine(installation, "MultiScala.exe")) == "new-v0.3.0"
                && File.ReadAllText(Path.Combine(installation, "MultiScala.Server.exe")) == "new-server-v0.3.0"
                && File.ReadAllText(Path.Combine(result.PreviousApplicationDirectory, "version.txt")) == "0.2.0",
            "successful update installs the new version and retains the previous application tree");

        var snapshots = backups.List();
        Require(snapshots.Count == 1 && snapshots[0].DatabaseSchemaVersion == 5 && (await backups.VerifyAsync(snapshots[0].Id)).IsValid,
            "successful update retains a verified pre-update v5 database snapshot");
        var snapshotPath = Path.Combine(backupDirectory, snapshots[0].Id + ".sqlite");
        await using (var snapshotConnection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = snapshotPath, Mode = SqliteOpenMode.ReadOnly }.ToString()))
        {
            await snapshotConnection.OpenAsync();
            await using var command = snapshotConnection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM employees WHERE name LIKE 'Fixture %'";
            Require(Convert.ToInt32(await command.ExecuteScalarAsync()) == 2, "pre-update snapshot preserves employee data through the migration");
        }
    }
    finally
    {
        Environment.SetEnvironmentVariable("MULTISCALA_DATA_DIR", oldDataDirectory);
        try { Directory.Delete(root, recursive: true); } catch { }
    }
}

static byte[] CreateVersionedPackage(string desktopContents, string serverContents)
{
    using var output = new MemoryStream();
    using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
    {
        foreach (var (name, contents) in new[]
        {
            ("MultiScala.exe", desktopContents),
            ("MultiScala.Server.exe", serverContents),
            ("wwwroot/public/index.html", "updated fixture public assets")
        })
        {
            var entry = archive.CreateEntry(name, CompressionLevel.Fastest);
            using var stream = entry.Open();
            stream.Write(Encoding.UTF8.GetBytes(contents));
        }
    }
    return output.ToArray();
}

static byte[] CreateInvalidExecutablePackage()
{
    using var output = new MemoryStream();
    using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
    {
        foreach (var (name, contents) in new[]
        {
            ("MultiScala.exe", "not a PE executable; disposable fixture only"),
            ("MultiScala.Server.exe", "server fixture only"),
            ("wwwroot/index.html", "fixture static asset")
        })
        {
            var entry = archive.CreateEntry(name, CompressionLevel.Fastest);
            using var stream = entry.Open();
            stream.Write(Encoding.UTF8.GetBytes(contents));
        }
    }
    return output.ToArray();
}

static byte[] CreateInvalidLayoutPackage()
{
    using var output = new MemoryStream();
    using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
    {
        var entry = archive.CreateEntry("payload/readme.txt", CompressionLevel.Fastest);
        using var stream = entry.Open();
        stream.Write(Encoding.UTF8.GetBytes("valid signed fixture, intentionally not an application package"));
    }
    return output.ToArray();
}

static byte[] CreatePackage()
{
    using var output = new MemoryStream();
    using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
    {
        foreach (var name in new[] { "MultiScala.exe", "MultiScala.Server.exe", "wwwroot/public/index.html" })
        {
            var entry = archive.CreateEntry(name, CompressionLevel.Fastest);
            using var stream = entry.Open();
            stream.Write(Encoding.UTF8.GetBytes("fixture"));
        }
    }
    return output.ToArray();
}
static HttpResponseMessage Json(byte[] bytes) { var response = Bytes(bytes); response.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json"); return response; }
static HttpResponseMessage Bytes(byte[] bytes) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException("FAIL: " + message); Console.WriteLine("PASS: " + message); }

sealed class FixtureHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(responseFactory(request));
}

sealed class FixtureFirewallRunner : IWindowsCommandRunner
{
    public int MutationCalls { get; private set; }
    public string LastScript { get; private set; } = "";
    public Task<(int ExitCode, string StandardOutput, string StandardError)> RunPowerShellAsync(string script, bool elevated, CancellationToken cancellationToken = default)
    {
        LastScript = script;
        if (elevated) MutationCalls++;
        const string status = "{\"Rules\":[],\"Profiles\":[{\"Name\":\"Private\",\"InterfaceAlias\":\"Ethernet\",\"NetworkCategory\":\"Private\",\"IPv4Addresses\":\"192.168.1.20\"}]}";
        return Task.FromResult((0, elevated ? "" : status, ""));
    }
}
