namespace MultiScala.Api;

/// <summary>A path owned or directly managed by the local MultiScala installation.</summary>
public sealed record SystemFileInventoryEntryDto(
    string Path,
    string Category,
    bool Exists,
    long? SizeBytes,
    DateTimeOffset? LastModifiedUtc);

/// <summary>A location the inventory could not inspect; listed so the caller can identify incomplete coverage.</summary>
public sealed record SystemFileInventoryErrorDto(string Path, string Category, string Message);

/// <summary>Master-only snapshot of files in the installation and MultiScala-managed storage locations.</summary>
public sealed record SystemFileInventoryDto(
    string DatabasePath,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<SystemFileInventoryEntryDto> Files,
    IReadOnlyList<SystemFileInventoryErrorDto> Errors);

/// <summary>
/// Lists package files and every file discovered in the configured MultiScala data root and the
/// application's local-data namespace. Also reports the configured database, SQLite sidecars and
/// known operational paths when they do not exist. It never returns file contents or follows directory
/// junctions; it parses only the database-path setting needed to identify the active database and
/// records an explicit error when that setting cannot be inspected or interpreted.
/// </summary>
public sealed class SystemFileInventory(AppConfiguration configuration)
{
    private static readonly StringComparison PathComparison = OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;

    public SystemFileInventoryDto GetSnapshot()
    {
        var entries = new Dictionary<string, SystemFileInventoryEntryDto>(PathComparer());
        var errors = new Dictionary<string, SystemFileInventoryErrorDto>(PathComparer());
        var installationRoot = Path.GetFullPath(AppContext.BaseDirectory);
        var dataRoot = Path.GetFullPath(configuration.GetDataDirectory());
        var localMultiScalaRoot = Path.GetFullPath(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MultiScala"));
        var configurationPath = configuration.GetConfigurationPath();
        var databasePath = TryResolveDatabasePath(configurationPath, dataRoot, errors);
        var backupRoot = databasePath is null ? null : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(databasePath)!, "MultiScala Backups"));
        var assetRoot = Path.GetFullPath(Path.Combine(dataRoot, "assets"));
        var logRoot = Path.Combine(localMultiScalaRoot, "logs");
        var updateRoot = Path.Combine(localMultiScalaRoot, "updates");

        // These roots are dedicated to MultiScala. If MULTISCALA_DATA_DIR is custom, its contents
        // are still app-owned; a custom database's unrelated parent directory is deliberately not scanned.
        ScanDirectory(installationRoot, "Pacote e dependências", installationRoot, dataRoot, localMultiScalaRoot,
            databasePath, backupRoot, assetRoot, logRoot, updateRoot, entries, errors);
        if (!PathEquals(dataRoot, installationRoot))
            ScanDirectory(dataRoot, "Dados do MultiScala", installationRoot, dataRoot, localMultiScalaRoot,
                databasePath, backupRoot, assetRoot, logRoot, updateRoot, entries, errors);
        if (backupRoot is not null && !PathEquals(backupRoot, dataRoot) && !PathEquals(backupRoot, installationRoot) && !PathEquals(backupRoot, localMultiScalaRoot))
            ScanDirectory(backupRoot, "Backup", installationRoot, dataRoot, localMultiScalaRoot,
                databasePath, backupRoot, assetRoot, logRoot, updateRoot, entries, errors);
        if (!PathEquals(localMultiScalaRoot, dataRoot) && !PathEquals(localMultiScalaRoot, installationRoot))
            ScanDirectory(localMultiScalaRoot, "Dados locais do MultiScala", installationRoot, dataRoot, localMultiScalaRoot,
                databasePath, backupRoot, assetRoot, logRoot, updateRoot, entries, errors);

        ScanOperationDirectories(Path.GetDirectoryName(installationRoot)!,
            [".multiscala-new-", "MultiScala.previous-", "MultiScala.failed-"],
            "Atualização (temporário)", installationRoot, dataRoot, localMultiScalaRoot, databasePath, backupRoot,
            assetRoot, logRoot, updateRoot, entries, errors);
        if (databasePath is not null)
            ScanOperationFiles(Path.GetDirectoryName(databasePath)!,
                [".multiscala-restore-", ".multiscala-rollback-", ".multiscala-failed-"],
                "Banco de dados (temporário)", entries, errors);

        AddExpectedFile(configurationPath, "Configuração", entries, errors);
        AddExpectedFile(configurationPath + ".tmp", "Configuração temporária", entries, errors);
        if (databasePath is not null)
        {
            AddExpectedFile(databasePath, "Banco de dados", entries, errors);
            AddExpectedFile(databasePath + "-wal", "Banco de dados (WAL)", entries, errors);
            AddExpectedFile(databasePath + "-shm", "Banco de dados (SHM)", entries, errors);
        }
        AddExpectedFile(Path.Combine(logRoot, "desktop-errors.log"), "Log", entries, errors);
        AddExpectedFile(Path.Combine(updateRoot, "update-helper.jsonl"), "Log de atualização", entries, errors);
        AddExpectedFile(Path.Combine(updateRoot, "history.jsonl"), "Atualização", entries, errors);
        AddExpectedFile(Path.Combine(localMultiScalaRoot, "updates", "helper", "MultiScala.UpdateHelper.exe"), "Atualizador auxiliar", entries, errors);
        AddExpectedFile(Path.Combine(localMultiScalaRoot, "network-settings.json"), "Configuração", entries, errors);

        // Required package entries remain visible as missing when a development or damaged install omits one.
        foreach (var relative in new[]
        {
            "MultiScala.exe", "MultiScala.Server.exe", "MultiScala.UpdateHelper.exe", "e_sqlite3.dll",
            Path.Combine("wwwroot", "public", "index.html"), Path.Combine("Assets", "MultiScala.ico")
        })
            AddExpectedFile(Path.Combine(installationRoot, relative), "Pacote e dependências", entries, errors);

        var files = entries.Values.OrderBy(item => item.Category, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(item => item.Path, StringComparer.CurrentCultureIgnoreCase).ToArray();
        var scanErrors = errors.Values.OrderBy(item => item.Path, StringComparer.CurrentCultureIgnoreCase).ToArray();
        return new SystemFileInventoryDto(databasePath ?? "Desconhecido (consulte o erro de configuração)", DateTimeOffset.UtcNow, files, scanErrors);
    }

    private static string? TryResolveDatabasePath(string configurationPath, string dataRoot, Dictionary<string, SystemFileInventoryErrorDto> errors)
    {
        try
        {
            using var stream = new FileStream(configurationPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var document = System.Text.Json.JsonDocument.Parse(stream);
            if (document.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("DatabasePath", out var databaseProperty) ||
                databaseProperty.ValueKind != System.Text.Json.JsonValueKind.String ||
                string.IsNullOrWhiteSpace(databaseProperty.GetString()))
                throw new InvalidDataException("O arquivo de configuração não contém um caminho de banco válido.");
            return Path.GetFullPath(databaseProperty.GetString()!);
        }
        catch (FileNotFoundException) { return Path.GetFullPath(Path.Combine(dataRoot, "multiscala.db")); }
        catch (DirectoryNotFoundException) { return Path.GetFullPath(Path.Combine(dataRoot, "multiscala.db")); }
        catch (Exception exception) when (exception is System.Text.Json.JsonException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            AddError(configurationPath, "Configuração", exception, errors);
            return null;
        }
    }

    private static void ScanDirectory(
        string root,
        string defaultCategory,
        string installationRoot,
        string dataRoot,
        string localMultiScalaRoot,
        string? databasePath,
        string? backupRoot,
        string assetRoot,
        string logRoot,
        string updateRoot,
        Dictionary<string, SystemFileInventoryEntryDto> entries,
        Dictionary<string, SystemFileInventoryErrorDto> errors)
    {
        try
        {
            var attributes = File.GetAttributes(root);
            if ((attributes & FileAttributes.Directory) == 0)
            {
                AddError(root, defaultCategory, new IOException("O caminho esperado para a raiz do inventário não é uma pasta."), errors);
                return;
            }
        }
        catch (FileNotFoundException) { return; }
        catch (DirectoryNotFoundException) { return; }
        catch (Exception exception) when (IsFileSystemException(exception))
        {
            AddError(root, defaultCategory, exception, errors);
            return;
        }
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.TryPop(out var current))
        {
            string[] childFiles;
            try { childFiles = Directory.EnumerateFiles(current).ToArray(); }
            catch (Exception exception) when (IsFileSystemException(exception))
            {
                AddError(current, defaultCategory, exception, errors);
                childFiles = [];
            }

            foreach (var file in childFiles)
                AddExpectedFile(file, Classify(file, defaultCategory, installationRoot, dataRoot, localMultiScalaRoot,
                    databasePath, backupRoot, assetRoot, logRoot, updateRoot), entries, errors);

            string[] childDirectories;
            try { childDirectories = Directory.EnumerateDirectories(current).ToArray(); }
            catch (Exception exception) when (IsFileSystemException(exception))
            {
                AddError(current, defaultCategory, exception, errors);
                continue;
            }

            foreach (var child in childDirectories)
            {
                try
                {
                    if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0)
                    {
                        errors[child] = new SystemFileInventoryErrorDto(child, defaultCategory,
                            "A pasta é um ponto de redirecionamento e não foi percorrida para evitar sair da pasta gerenciada ou criar ciclos.");
                        continue;
                    }
                    pending.Push(child);
                }
                catch (Exception exception) when (IsFileSystemException(exception))
                {
                    AddError(child, defaultCategory, exception, errors);
                }
            }
        }
    }

    private static void ScanOperationDirectories(
        string parent,
        IReadOnlyList<string> prefixes,
        string category,
        string installationRoot,
        string dataRoot,
        string localMultiScalaRoot,
        string? databasePath,
        string? backupRoot,
        string assetRoot,
        string logRoot,
        string updateRoot,
        Dictionary<string, SystemFileInventoryEntryDto> entries,
        Dictionary<string, SystemFileInventoryErrorDto> errors)
    {
        string[] candidates;
        try { candidates = Directory.EnumerateDirectories(parent).Where(path => prefixes.Any(prefix => Path.GetFileName(path).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))).ToArray(); }
        catch (DirectoryNotFoundException) { return; }
        catch (Exception exception) when (IsFileSystemException(exception))
        {
            AddError(parent, category, exception, errors);
            return;
        }
        foreach (var candidate in candidates)
            ScanDirectory(candidate, category, installationRoot, dataRoot, localMultiScalaRoot, databasePath, backupRoot,
                assetRoot, logRoot, updateRoot, entries, errors);
    }

    private static void ScanOperationFiles(
        string parent,
        IReadOnlyList<string> prefixes,
        string category,
        Dictionary<string, SystemFileInventoryEntryDto> entries,
        Dictionary<string, SystemFileInventoryErrorDto> errors)
    {
        string[] candidates;
        try { candidates = Directory.EnumerateFiles(parent).Where(path => prefixes.Any(prefix => Path.GetFileName(path).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))).ToArray(); }
        catch (DirectoryNotFoundException) { return; }
        catch (Exception exception) when (IsFileSystemException(exception))
        {
            AddError(parent, category, exception, errors);
            return;
        }
        foreach (var candidate in candidates) AddExpectedFile(candidate, category, entries, errors);
    }

    private static void AddExpectedFile(
        string path,
        string category,
        Dictionary<string, SystemFileInventoryEntryDto> entries,
        Dictionary<string, SystemFileInventoryErrorDto> errors)
    {
        string fullPath;
        try { fullPath = Path.GetFullPath(path); }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            AddError(path, category, exception, errors);
            return;
        }

        if (entries.ContainsKey(fullPath)) return;
        try { _ = File.GetAttributes(fullPath); }
        catch (FileNotFoundException)
        {
            entries[fullPath] = new SystemFileInventoryEntryDto(fullPath, category, false, null, null);
            return;
        }
        catch (DirectoryNotFoundException)
        {
            entries[fullPath] = new SystemFileInventoryEntryDto(fullPath, category, false, null, null);
            return;
        }
        catch (Exception exception) when (IsFileSystemException(exception))
        {
            AddError(fullPath, category, exception, errors);
            return;
        }

        try
        {
            var info = new FileInfo(fullPath);
            entries[fullPath] = new SystemFileInventoryEntryDto(fullPath, category, true, info.Length, info.LastWriteTimeUtc);
        }
        catch (Exception exception) when (IsFileSystemException(exception))
        {
            AddError(fullPath, category, exception, errors);
        }
    }

    private static void AddError(string path, string category, Exception exception, Dictionary<string, SystemFileInventoryErrorDto> errors)
    {
        var message = exception is UnauthorizedAccessException
            ? "Acesso negado ao inspecionar este caminho."
            : $"Falha ao inspecionar: {exception.Message}";
        errors[path] = new SystemFileInventoryErrorDto(path, category, message);
    }

    private static string Classify(
        string path,
        string defaultCategory,
        string installationRoot,
        string dataRoot,
        string localMultiScalaRoot,
        string? databasePath,
        string? backupRoot,
        string assetRoot,
        string logRoot,
        string updateRoot)
    {
        var fullPath = Path.GetFullPath(path);
        if (databasePath is not null && (PathEquals(fullPath, databasePath) || PathEquals(fullPath, databasePath + "-wal") || PathEquals(fullPath, databasePath + "-shm"))) return "Banco de dados";
        if ((backupRoot is not null && IsWithin(fullPath, backupRoot)) || IsWithin(fullPath, Path.Combine(localMultiScalaRoot, "backups"))) return "Backup";
        if (IsWithin(fullPath, assetRoot)) return "Asset/logomarca";
        if (IsWithin(fullPath, logRoot)) return "Log";
        if (IsWithin(fullPath, updateRoot)) return "Atualização";
        if (PathEquals(fullPath, Path.Combine(localMultiScalaRoot, "network-settings.json"))) return "Configuração";
        if (PathEquals(fullPath, Path.Combine(dataRoot, "app-state.json")) || PathEquals(fullPath, Path.Combine(dataRoot, "app-state.json.tmp"))) return "Configuração";
        if (IsWithin(fullPath, installationRoot)) return "Pacote e dependências";
        if (IsWithin(fullPath, localMultiScalaRoot) || IsWithin(fullPath, dataRoot)) return "Dados do MultiScala";
        return defaultCategory;
    }

    private static bool IsFileSystemException(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or PathTooLongException;

    private static bool IsWithin(string path, string directory)
    {
        var normalizedDirectory = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return path.StartsWith(normalizedDirectory + Path.DirectorySeparatorChar, PathComparison)
            || path.StartsWith(normalizedDirectory + Path.AltDirectorySeparatorChar, PathComparison);
    }

    private static bool PathEquals(string left, string right) => string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), PathComparison);

    private static IEqualityComparer<string> PathComparer() => OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;
}
