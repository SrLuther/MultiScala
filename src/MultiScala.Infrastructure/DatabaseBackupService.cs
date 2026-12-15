using System.Collections.Concurrent;
using Microsoft.Data.Sqlite;
using MultiScala.Infrastructure;

namespace MultiScala.Infrastructure.Backups;

public sealed record BackupInfo(string Id, DateTimeOffset CreatedAtUtc, long SizeBytes, int DatabaseSchemaVersion);
public sealed record BackupIntegrity(bool IsValid, string Result, int DatabaseSchemaVersion, bool IsSchemaCompatible);
public sealed record RestoreResult(BackupInfo RestoredFrom, BackupInfo PreRestoreBackup);

public sealed class BackupOperationException(string code, string safeMessage, Exception? inner = null)
    : Exception(safeMessage, inner)
{
    public string Code { get; } = code;
}

/// <summary>Creates consistent SQLite snapshots and restores only snapshots managed under its backup root.</summary>
public sealed class DatabaseBackupService
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> DatabaseLocks = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _databasePath;
    private readonly string _backupDirectory;
    private readonly int _maximumSupportedSchemaVersion;
    private readonly SemaphoreSlim _gate;

    public DatabaseBackupService(string databasePath, string backupDirectory, int maximumSupportedSchemaVersion = DatabaseSchemaVersion.Current)
    {
        if (string.IsNullOrWhiteSpace(databasePath)) throw new ArgumentException("A database path is required.", nameof(databasePath));
        if (string.IsNullOrWhiteSpace(backupDirectory)) throw new ArgumentException("A backup directory is required.", nameof(backupDirectory));
        _databasePath = Path.GetFullPath(databasePath);
        _backupDirectory = Path.GetFullPath(backupDirectory);
        if (maximumSupportedSchemaVersion < 1) throw new ArgumentOutOfRangeException(nameof(maximumSupportedSchemaVersion));
        _maximumSupportedSchemaVersion = maximumSupportedSchemaVersion;
        if (string.Equals(_databasePath, _backupDirectory, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The backup directory cannot be the database file.", nameof(backupDirectory));
        _gate = DatabaseLocks.GetOrAdd(_databasePath, _ => new SemaphoreSlim(1, 1));
    }

    public async Task<BackupInfo> CreateAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try { return await Task.Run(() => CreateCore(cancellationToken), cancellationToken).ConfigureAwait(false); }
        catch (BackupOperationException) { throw; }
        catch (Exception ex) { throw MapException("backup_create_failed", "O backup do banco não pôde ser criado.", ex); }
        finally { _gate.Release(); }
    }

    public IReadOnlyList<BackupInfo> List()
    {
        try
        {
            if (!Directory.Exists(_backupDirectory)) return [];
            return Directory.EnumerateFiles(_backupDirectory, "*.sqlite", SearchOption.TopDirectoryOnly)
                .Select(TryReadInfo).Where(info => info is not null).Cast<BackupInfo>()
                .OrderByDescending(info => info.CreatedAtUtc).ToArray();
        }
        catch (Exception ex) { throw MapException("backup_list_failed", "A lista de backups não pôde ser lida.", ex); }
    }

    public async Task<BackupIntegrity> VerifyAsync(string backupId, CancellationToken cancellationToken = default)
    {
        var path = ResolveBackupPath(backupId);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try { return await Task.Run(() => CheckIntegrity(path, cancellationToken), cancellationToken).ConfigureAwait(false); }
        catch (BackupOperationException) { throw; }
        catch (Exception ex) { throw MapException("backup_verify_failed", "A integridade do backup não pôde ser verificada.", ex); }
        finally { _gate.Release(); }
    }

    public async Task<RestoreResult> RestoreAsync(string backupId, CancellationToken cancellationToken = default)
    {
        var sourcePath = ResolveBackupPath(backupId);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        var stagedPath = Path.Combine(Path.GetDirectoryName(_databasePath)!, $".multiscala-restore-{Guid.NewGuid():N}.sqlite");
        var rollbackPath = Path.Combine(Path.GetDirectoryName(_databasePath)!, $".multiscala-rollback-{Guid.NewGuid():N}.sqlite");
        var installed = false;
        var keepRollback = false;
        try
        {
            return await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                EnsureDatabaseExists();
                var check = CheckIntegrity(sourcePath, cancellationToken);
                if (!check.IsValid) throw new BackupOperationException("backup_corrupt", "O backup selecionado está corrompido e não será restaurado.");
                if (!check.IsSchemaCompatible) throw new BackupOperationException("backup_schema_unsupported", "O backup usa uma versão de esquema que esta versão do MultiScala não consegue abrir com segurança.");

                // Keep a separately named, managed pre-restore snapshot before touching the active file.
                var preRestore = CreateCore(cancellationToken);
                CopyBackupToStage(sourcePath, stagedPath, cancellationToken);
                var stageCheck = CheckIntegrity(stagedPath, cancellationToken);
                if (!stageCheck.IsValid) throw new BackupOperationException("restore_stage_invalid", "A cópia preparada para restauração não passou na verificação de integridade.");

                cancellationToken.ThrowIfCancellationRequested();
                SqliteConnection.ClearAllPools();
                PrepareDatabaseForReplacement(cancellationToken);
                SqliteConnection.ClearAllPools();
                DeleteSidecarOrFail(_databasePath + "-wal");
                DeleteSidecarOrFail(_databasePath + "-shm");
                using (var file = new FileStream(stagedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.Read)) file.Flush(true);
                File.Replace(stagedPath, _databasePath, rollbackPath, ignoreMetadataErrors: true);
                installed = true;
                SqliteConnection.ClearAllPools();
                var info = GetBackupInfo(sourcePath);
                return new RestoreResult(info, preRestore);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (BackupOperationException)
        {
            keepRollback = !RollBackIfNeeded(rollbackPath, installed);
            throw;
        }
        catch (Exception ex)
        {
            keepRollback = !RollBackIfNeeded(rollbackPath, installed);
            throw MapException("backup_restore_failed", "A restauração falhou. O backup de segurança anterior à restauração foi preservado.", ex);
        }
        finally
        {
            TryDeleteSidecar(stagedPath);
            if (!keepRollback) TryDeleteSidecar(rollbackPath);
            _gate.Release();
        }
    }

    private BackupInfo CreateCore(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureDatabaseExists();
        Directory.CreateDirectory(_backupDirectory);
        var id = Guid.NewGuid().ToString("N");
        var path = Path.Combine(_backupDirectory, id + ".sqlite");
        try
        {
            using var source = Open(_databasePath, SqliteOpenMode.ReadOnly);
            using var destination = Open(path, SqliteOpenMode.ReadWriteCreate);
            source.BackupDatabase(destination);
            cancellationToken.ThrowIfCancellationRequested();
            var integrity = CheckIntegrity(path, cancellationToken);
            if (!integrity.IsValid) throw new BackupOperationException("backup_invalid", "O backup criado não passou na verificação de integridade.");
            if (!integrity.IsSchemaCompatible) throw new BackupOperationException("backup_schema_unsupported", "O banco usa uma versão de esquema incompatível com esta versão do MultiScala.");
            return GetBackupInfo(path);
        }
        catch
        {
            TryDeleteSidecar(path);
            throw;
        }
    }

    private static void CopyBackupToStage(string backupPath, string stagedPath, CancellationToken cancellationToken)
    {
        using var source = Open(backupPath, SqliteOpenMode.ReadOnly);
        using var destination = Open(stagedPath, SqliteOpenMode.ReadWriteCreate);
        cancellationToken.ThrowIfCancellationRequested();
        source.BackupDatabase(destination);
    }

    private void PrepareDatabaseForReplacement(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var connection = Open(_databasePath, SqliteOpenMode.ReadWrite);
        using (var checkpoint = connection.CreateCommand())
        {
            checkpoint.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
            using var reader = checkpoint.ExecuteReader();
            if (reader.Read() && reader.GetInt32(0) != 0)
                throw new BackupOperationException("database_busy", "O banco está em uso e não pode ser restaurado agora. Tente novamente quando as operações terminarem.");
        }
        using var journalMode = connection.CreateCommand();
        journalMode.CommandText = "PRAGMA journal_mode=DELETE;";
        var mode = Convert.ToString(journalMode.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        if (!string.Equals(mode, "delete", StringComparison.OrdinalIgnoreCase))
            throw new BackupOperationException("database_busy", "O banco está em uso e não pode ser preparado para restauração agora.");
    }

    private BackupIntegrity CheckIntegrity(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!File.Exists(path)) throw new BackupOperationException("backup_not_found", "O arquivo de backup não foi encontrado.");
        using var connection = Open(path, SqliteOpenMode.ReadOnly);
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check;";
        var results = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            results.Add(reader.GetString(0));
        }
        var valid = results.Count == 1 && string.Equals(results[0], "ok", StringComparison.OrdinalIgnoreCase);
        using var versionCommand = connection.CreateCommand();
        versionCommand.CommandText = "PRAGMA user_version;";
        var schemaVersion = Convert.ToInt32(versionCommand.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        var compatible = schemaVersion is >= 1 && schemaVersion <= _maximumSupportedSchemaVersion;
        return new BackupIntegrity(valid, valid ? "ok" : string.Join("; ", results.Take(8)), schemaVersion, compatible);
    }

    private string ResolveBackupPath(string backupId)
    {
        if (!Guid.TryParseExact(backupId, "N", out _)) throw new BackupOperationException("backup_not_found", "O backup indicado não existe.");
        var candidate = Path.GetFullPath(Path.Combine(_backupDirectory, backupId + ".sqlite"));
        var prefix = _backupDirectory.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !File.Exists(candidate))
            throw new BackupOperationException("backup_not_found", "O backup indicado não existe.");
        return candidate;
    }

    private void EnsureDatabaseExists()
    {
        if (!File.Exists(_databasePath)) throw new BackupOperationException("database_not_found", "O banco de dados configurado não está disponível.");
    }

    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            Cache = SqliteCacheMode.Private,
            Pooling = false,
            DefaultTimeout = 15
        }.ToString());
        connection.Open();
        return connection;
    }

    private static BackupInfo? TryReadInfo(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        if (!Guid.TryParseExact(name, "N", out _)) return null;
        return GetBackupInfo(path);
    }

    private static BackupInfo GetBackupInfo(string path)
    {
        var file = new FileInfo(path);
        using var connection = Open(path, SqliteOpenMode.ReadOnly);
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";
        var schemaVersion = Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        return new BackupInfo(Path.GetFileNameWithoutExtension(path), file.LastWriteTimeUtc, file.Length, schemaVersion);
    }

    private bool RollBackIfNeeded(string rollbackPath, bool installed)
    {
        SqliteConnection.ClearAllPools();
        if (!installed) return true;
        if (!File.Exists(rollbackPath)) return false;
        try
        {
            var failedRestore = Path.Combine(Path.GetDirectoryName(_databasePath)!, $".multiscala-failed-{Guid.NewGuid():N}.sqlite");
            File.Replace(rollbackPath, _databasePath, failedRestore, ignoreMetadataErrors: true);
            TryDeleteSidecar(failedRestore);
            SqliteConnection.ClearAllPools();
            return true;
        }
        catch { return false; }
    }

    private static void TryDeleteSidecar(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { /* Keep failure cleanup best-effort; never delete the active database. */ }
    }

    private static void DeleteSidecarOrFail(string path)
    {
        if (!File.Exists(path)) return;
        File.Delete(path);
        if (File.Exists(path)) throw new IOException("SQLite sidecar cleanup did not complete.");
    }

    private static BackupOperationException MapException(string code, string message, Exception ex) =>
        ex is IOException or UnauthorizedAccessException or SqliteException or ArgumentException
            ? new BackupOperationException(code, message, ex)
            : new BackupOperationException(code, message, ex);
}
