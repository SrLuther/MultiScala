using Microsoft.Data.Sqlite;
using MultiScala.Infrastructure;
using MultiScala.Infrastructure.Backups;
using MultiScala.Infrastructure.Pdf;
using MultiScala.Infrastructure.Network;

var root = Path.Combine(Path.GetTempPath(), "multiscala-infrastructure-smoke-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
var db = Path.Combine(root, "data.sqlite");
var backupDir = Path.Combine(root, "backups");
try
{
    using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = db }.ToString()))
    {
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"CREATE TABLE sample(value TEXT NOT NULL); INSERT INTO sample VALUES('before'); PRAGMA user_version={DatabaseSchemaVersion.Current};";
        command.ExecuteNonQuery();
    }

    var service = new DatabaseBackupService(db, backupDir);
    var backup = await service.CreateAsync();
    Require(backup.SizeBytes > 0 && service.List().Count == 1, "SQLite consistent backup is created and listed without path metadata");
    Require((await service.VerifyAsync(backup.Id)).IsValid, "backup integrity check succeeds");

    using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = db }.ToString()))
    {
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE sample SET value='after';";
        command.ExecuteNonQuery();
    }
    var restored = await service.RestoreAsync(backup.Id);
    Require(restored.PreRestoreBackup.Id != backup.Id && service.List().Count == 2, "restore creates a pre-restore snapshot before replacement");
    using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = db }.ToString()))
    {
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM sample;";
        Require(string.Equals((string?)command.ExecuteScalar(), "before", StringComparison.Ordinal), "restore atomically recovers the selected backup");
    }

    try { await service.VerifyAsync("../data"); throw new InvalidOperationException("path traversal was accepted"); }
    catch (BackupOperationException ex) when (ex.Code == "backup_not_found") { Require(true, "backup IDs cannot traverse outside the managed directory"); }

    var futureDb = Path.Combine(root, "future.sqlite");
    using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = futureDb }.ToString()))
    {
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"CREATE TABLE sample(value TEXT NOT NULL); PRAGMA user_version={DatabaseSchemaVersion.Current + 1};";
        command.ExecuteNonQuery();
    }
    var futureBackup = await new DatabaseBackupService(futureDb, backupDir, maximumSupportedSchemaVersion: DatabaseSchemaVersion.Current + 1).CreateAsync();
    Require(!(await service.VerifyAsync(futureBackup.Id)).IsSchemaCompatible, "backup reports a future database schema as incompatible with this app version");
    try { await service.RestoreAsync(futureBackup.Id); throw new InvalidOperationException("future database schema was restored"); }
    catch (BackupOperationException ex) when (ex.Code == "backup_schema_unsupported") { Require(true, "restore rejects a future schema instead of risking an incompatible downgrade"); }

    var longName = new string('N', 120);
    var productLogoPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "MultiScala.Api", "wwwroot", "public", "assets", "multiscala-logo.png"));
    var productLogo = File.ReadAllBytes(productLogoPath);
    var generatedAt = new DateTimeOffset(2026, 2, 2, 15, 4, 0, TimeSpan.Zero);
    var doc = new SchedulePdfDocument("Empresa Teste", 2026, 2, "Açougue", "draft", true,
    [new SchedulePdfEntry(new DateOnly(2026, 2, 1), "João", "work", "08:00", "17:00", HolidayName: "Feriado municipal"), new SchedulePdfEntry(new DateOnly(2026, 2, 1), "Maria", "off"), new SchedulePdfEntry(new DateOnly(2026, 2, 1), longName, "work")], "Aviso público", QrCodeService.CreatePng("http://192.168.1.20:52229/public/"), ProductLogoPng: productLogo, Revision: "7", GeneratedAtUtc: generatedAt);
    var pdfService = new SchedulePdfExportService();
    var matrix = pdfService.Render(doc, SchedulePdfFormat.Matrix);
    var calendar = pdfService.Render(doc, SchedulePdfFormat.Calendar);
    Require(System.Text.Encoding.ASCII.GetString(matrix, 0, 8).StartsWith("%PDF-1.4", StringComparison.Ordinal), "matrix export emits a PDF 1.4 document");
    var matrixText = System.Text.Encoding.ASCII.GetString(matrix);
    var matrixExtracted = ExtractPdfText(matrix);
    Require(matrixText.Contains("/Subtype /Image", StringComparison.Ordinal) && matrixText.Contains("/Width 512 /Height 160", StringComparison.Ordinal), "PDF combines and embeds the official MultiScala and configured company logos in one bounded image");
    Require(matrixText.Contains(Convert.ToHexString(System.Text.Encoding.GetEncoding(1252).GetBytes(longName[..26])), StringComparison.Ordinal), "matrix wraps long employee names without cutting the first line");
    Require(matrixExtracted.Contains("08:00-17:00", StringComparison.Ordinal) && matrixExtracted.Contains("domingo amarelo", StringComparison.Ordinal)
        && matrixExtracted.Contains("Feriado municipal", StringComparison.Ordinal) && matrixExtracted.Contains("feriado laranja", StringComparison.Ordinal), "matrix PDF includes holiday label and distinct holiday/Sunday legend");
    var expectedProductVersion = System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(SchedulePdfExportService).Assembly)?.InformationalVersion ?? "desconhecida";
    Require(matrixExtracted.Contains("MultiScala " + expectedProductVersion, StringComparison.Ordinal) && matrixExtracted.Contains("Gerado em 2026-02-02 15:04 UTC", StringComparison.Ordinal) && matrixExtracted.Contains("Revisão: 7", StringComparison.Ordinal), "PDF metadata includes product version, generation timestamp and supplied revision");
    Require(matrixExtracted.Contains("Observação pública: Aviso público", StringComparison.Ordinal), "matrix includes the authorized public observation");
    Require(TextCommandsFitLandscapePages(matrix), "matrix text commands remain within the A4 landscape page bounds");
    Require(System.Text.Encoding.ASCII.GetString(calendar).Contains("/Count 29", StringComparison.Ordinal), "calendar export contains overview and date detail pages for February");
    var calendarExtracted = ExtractPdfText(calendar);
    Require(calendarExtracted.Contains("08:00-17:00", StringComparison.Ordinal) && calendarExtracted.Contains("OCORRÊNCIA PÚBLICA", StringComparison.Ordinal)
        && calendarExtracted.Contains("Feriado municipal", StringComparison.Ordinal), "calendar includes the public holiday label with shift hours and public occurrence column");
    Require(TextCommandsFitLandscapePages(calendar), "calendar text commands remain within the A4 landscape page bounds");
    try { pdfService.Render(doc, SchedulePdfFormat.Calendar, publicProjection: true); throw new InvalidOperationException("draft public export was accepted"); }
    catch (InvalidOperationException ex) when (ex.Message.Contains("published", StringComparison.Ordinal)) { Require(true, "public PDF projection rejects draft schedules"); }

    Console.WriteLine("All infrastructure smoke checks passed.");
}
finally
{
    try { Directory.Delete(root, recursive: true); } catch { }
}

static void Require(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException("FAIL: " + description);
    Console.WriteLine("PASS: " + description);
}

static string ExtractPdfText(byte[] pdf)
{
    System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
    var pdfSource = System.Text.Encoding.ASCII.GetString(pdf);
    var textParts = System.Text.RegularExpressions.Regex.Matches(pdfSource, "<([0-9A-F]+)> Tj")
        .Select(match => System.Text.Encoding.GetEncoding(1252).GetString(Convert.FromHexString(match.Groups[1].Value)));
    return string.Join(" ", textParts);
}

static bool TextCommandsFitLandscapePages(byte[] pdf)
{
    System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
    var source = System.Text.Encoding.ASCII.GetString(pdf);
    var commands = System.Text.RegularExpressions.Regex.Matches(source, @"BT /F1 (?<size>[0-9.]+) Tf 1 0 0 1 (?<x>[0-9.]+) (?<y>[0-9.]+) Tm <(?<text>[0-9A-F]+)> Tj ET");
    if (commands.Count == 0) return false;
    foreach (System.Text.RegularExpressions.Match command in commands)
    {
        var size = double.Parse(command.Groups["size"].Value, System.Globalization.CultureInfo.InvariantCulture);
        var x = double.Parse(command.Groups["x"].Value, System.Globalization.CultureInfo.InvariantCulture);
        var y = double.Parse(command.Groups["y"].Value, System.Globalization.CultureInfo.InvariantCulture);
        var value = System.Text.Encoding.GetEncoding(1252).GetString(Convert.FromHexString(command.Groups["text"].Value));
        var estimatedWidth = value.Length * size * 0.55d;
        if (x < 0 || y < 0 || y > 595 || x + estimatedWidth > 842) return false;
    }
    return true;
}
