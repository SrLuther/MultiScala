using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using MultiScala.Infrastructure.Backups;

namespace MultiScala.Infrastructure.Updates;

public sealed record UpdateApplyResult(string InstalledVersion, string PreviousApplicationDirectory, BackupInfo DatabaseBackup, int StartedProcessId);

/// <summary>Runs only from a separate helper after the main process exits. It preserves the previous app tree and DB snapshot.</summary>
public sealed class TransactionalUpdateInstaller(DatabaseBackupService backups, string trustedPublicKeyPem, UpdateHistoryStore? history = null)
{
    private readonly UpdateHistoryStore _history = history ?? new UpdateHistoryStore();
    private readonly Func<string, string, Process?> _startUpdatedApplication = StartUpdatedApplication;
    private readonly Func<Process, TimeSpan, CancellationToken, Task> _waitForUpdatedStartup = WaitForStartupAsync;

    public TransactionalUpdateInstaller(
        DatabaseBackupService backups,
        string trustedPublicKeyPem,
        Func<string, string, Process?> startUpdatedApplication,
        Func<Process, TimeSpan, CancellationToken, Task> waitForUpdatedStartup,
        UpdateHistoryStore? history = null)
        : this(backups, trustedPublicKeyPem, history)
    {
        _startUpdatedApplication = startUpdatedApplication ?? throw new ArgumentNullException(nameof(startUpdatedApplication));
        _waitForUpdatedStartup = waitForUpdatedStartup ?? throw new ArgumentNullException(nameof(waitForUpdatedStartup));
    }

    public async Task<UpdateApplyResult> ApplyAfterExitAsync(string stagingDirectory, string installationDirectory, int processIdToWaitFor, CancellationToken cancellationToken = default)
    {
        var appDirectory = Path.GetFullPath(installationDirectory);
        var stage = Path.GetFullPath(stagingDirectory);
        var manifestPath = Path.Combine(stage, "multiscala-update.json");
        var signaturePath = Path.Combine(stage, "multiscala-update.sig");
        var installedExe = Path.Combine(appDirectory, "MultiScala.exe");
        if (!File.Exists(installedExe) || !File.Exists(Path.Combine(appDirectory, "MultiScala.Server.exe")))
            throw new UpdateVerificationException("installation_layout_invalid", "A pasta de instalação atual não possui os arquivos esperados.");
        var manifestBytes = await File.ReadAllBytesAsync(manifestPath, cancellationToken).ConfigureAwait(false);
        var signatureBytes = await File.ReadAllBytesAsync(signaturePath, cancellationToken).ConfigureAwait(false);
        var manifest = UpdateManifestVerifier.Verify(manifestBytes, signatureBytes, trustedPublicKeyPem);
        var packagePath = Path.Combine(stage, manifest.Package.FileName);
        if (manifest.Package.FileName != Path.GetFileName(packagePath))
            throw new UpdateVerificationException("staged_package_name_invalid", "O pacote temporário não corresponde ao manifesto assinado.");
        await VerifyPackageHashAsync(packagePath, manifest.Package, cancellationToken).ConfigureAwait(false);
        await _history.RecordAsync("attempt", manifest.Version, cancellationToken: cancellationToken).ConfigureAwait(false);
        var prepared = Path.Combine(Path.GetDirectoryName(appDirectory)!, $".multiscala-new-{Guid.NewGuid():N}");
        var previous = Path.Combine(Path.GetDirectoryName(appDirectory)!, $"MultiScala.previous-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}");
        var failed = Path.Combine(Path.GetDirectoryName(appDirectory)!, $"MultiScala.failed-{Guid.NewGuid():N}");
        var movedOld = false;
        var installedNew = false;
        BackupInfo? databaseSnapshot = null;
        Process? launched = null;
        try
        {
            await WaitForProcessExitAsync(processIdToWaitFor, installedExe, cancellationToken).ConfigureAwait(false);
            databaseSnapshot = await backups.CreateAsync(cancellationToken).ConfigureAwait(false);
            var extracted = Path.Combine(prepared, "extract");
            Directory.CreateDirectory(extracted);
            ExtractSafely(packagePath, extracted);
            if (!File.Exists(Path.Combine(extracted, "MultiScala.exe")) || !File.Exists(Path.Combine(extracted, "MultiScala.Server.exe")))
                throw new UpdateVerificationException("package_layout_invalid", "O pacote não contém os executáveis esperados.");
            var newRoot = Path.Combine(prepared, "new");
            CopyDirectory(extracted, newRoot);
            cancellationToken.ThrowIfCancellationRequested();

            Directory.Move(appDirectory, previous);
            movedOld = true;
            Directory.Move(newRoot, appDirectory);
            installedNew = true;
            launched = _startUpdatedApplication(Path.Combine(appDirectory, "MultiScala.exe"), appDirectory)
                ?? throw new InvalidOperationException("O novo aplicativo não iniciou.");
            await _waitForUpdatedStartup(launched, TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);
            await _history.RecordAsync("success", manifest.Version, cancellationToken: CancellationToken.None, backupId: databaseSnapshot.Id).ConfigureAwait(false);
            return new UpdateApplyResult(manifest.Version, previous, databaseSnapshot, launched.Id);
        }
        catch (Exception exception)
        {
            if (launched is { HasExited: false })
            {
                try { launched.Kill(entireProcessTree: true); await launched.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false); } catch { }
            }
            if (installedNew && Directory.Exists(appDirectory))
            {
                try { Directory.Move(appDirectory, failed); } catch { }
            }
            if (movedOld && Directory.Exists(previous) && !Directory.Exists(appDirectory))
            {
                try { Directory.Move(previous, appDirectory); } catch { }
            }
            if (databaseSnapshot is not null)
            {
                try { await backups.RestoreAsync(databaseSnapshot.Id, CancellationToken.None).ConfigureAwait(false); }
                catch (Exception restoreError) { throw new UpdateVerificationException("update_rollback_db_failed", "A atualização falhou; o backup do banco foi preservado, mas a restauração automática não terminou. Não inicie o aplicativo até recuperar o banco.", restoreError); }
            }
            await _history.RecordAsync(movedOld || databaseSnapshot is not null ? "rollback" : "failure", manifest.Version,
                exception is UpdateVerificationException verification ? verification.Code : "update_failed", CancellationToken.None, databaseSnapshot?.Id).ConfigureAwait(false);
            throw;
        }
        finally
        {
            try { if (Directory.Exists(prepared)) Directory.Delete(prepared, recursive: true); } catch { }
            launched?.Dispose();
        }
    }

    private static async Task WaitForProcessExitAsync(int pid, string expectedExe, CancellationToken cancellationToken)
    {
        if (pid <= 0) throw new ArgumentOutOfRangeException(nameof(pid));
        Process process;
        try { process = Process.GetProcessById(pid); }
        catch (ArgumentException) { return; }
        using (process)
        {
            try
            {
                var actualPath = process.MainModule?.FileName;
                if (actualPath is not null && !string.Equals(Path.GetFullPath(actualPath), Path.GetFullPath(expectedExe), StringComparison.OrdinalIgnoreCase))
                    throw new UpdateVerificationException("process_identity_mismatch", "O processo indicado não corresponde ao MultiScala instalado; a atualização foi cancelada.");
            }
            catch (System.ComponentModel.Win32Exception) { throw new UpdateVerificationException("process_identity_unavailable", "Não foi possível verificar a identidade do processo antes da atualização."); }
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(3));
            try { await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            { throw new UpdateVerificationException("process_still_running", "O MultiScala continua aberto. Feche-o e tente aplicar a atualização novamente."); }
        }
    }

    private static async Task WaitForStartupAsync(Process process, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var until = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < until)
        {
            cancellationToken.ThrowIfCancellationRequested();
            process.Refresh();
            if (process.HasExited) throw new UpdateVerificationException("updated_app_failed_start", $"O aplicativo atualizado encerrou com código {process.ExitCode}.");
            if (process.MainWindowHandle != IntPtr.Zero) return;
            await Task.Delay(250, cancellationToken).ConfigureAwait(false);
        }
        if (!process.HasExited && process.MainWindowHandle != IntPtr.Zero) return;
        throw new UpdateVerificationException("updated_app_start_timeout", "O aplicativo atualizado não abriu a janela dentro do prazo esperado.");
    }

    private static Process? StartUpdatedApplication(string executablePath, string workingDirectory) =>
        Process.Start(new ProcessStartInfo(executablePath) { WorkingDirectory = workingDirectory, UseShellExecute = true });

    private static async Task VerifyPackageHashAsync(string path, UpdatePackage package, CancellationToken cancellationToken)
    {
        if (!File.Exists(path)) throw new UpdateVerificationException("staged_package_missing", "O pacote preparado não foi encontrado.");
        var file = new FileInfo(path);
        if (file.Length != package.SizeBytes) throw new UpdateVerificationException("package_size_mismatch", "O tamanho do pacote preparado não corresponde ao manifesto.");
        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        if (!CryptographicOperations.FixedTimeEquals(hash, Convert.FromHexString(package.Sha256)))
            throw new UpdateVerificationException("package_integrity_failed", "O pacote preparado não passou na verificação SHA-256.");
    }

    private static void ExtractSafely(string archivePath, string destination)
    {
        var root = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;
        using var archive = ZipFile.OpenRead(archivePath);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long expanded = 0;
        var entryCount = 0;
        foreach (var entry in archive.Entries)
        {
            if (++entryCount > 20_000) throw new UpdateVerificationException("archive_entry_limit", "O pacote contém mais arquivos do que o limite permitido.");
            if (entry.FullName.Contains(':', StringComparison.Ordinal)) throw new UpdateVerificationException("archive_path_invalid", "O pacote contém um caminho inválido.");
            var path = Path.GetFullPath(Path.Combine(destination, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
            if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !names.Add(path)) throw new UpdateVerificationException("archive_path_invalid", "O pacote contém um caminho fora do staging ou uma entrada duplicada.");
            if (((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000) throw new UpdateVerificationException("archive_symlink_rejected", "O pacote contém links simbólicos não permitidos.");
            expanded += entry.Length;
            if (expanded > 4L * 1024 * 1024 * 1024) throw new UpdateVerificationException("archive_expanded_too_large", "O conteúdo expandido excede o limite permitido.");
        }
        GitHubUpdateClient.EnsureFreeSpace(destination, expanded);
        ZipFile.ExtractToDirectory(archivePath, destination, overwriteFiles: false);
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, directory)));
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: false);
        }
    }
}
