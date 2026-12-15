using System.Text.Json;

namespace MultiScala.Infrastructure.Updates;

/// <summary>Best-effort, privacy-minimized local update history. Never stores URLs, paths, messages or identities.</summary>
public sealed class UpdateHistoryStore(string? historyPath = null)
{
    public string HistoryPath { get; } = Path.GetFullPath(historyPath ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MultiScala", "updates", "history.jsonl"));

    public async Task RecordAsync(string status, string? version = null, string? errorCode = null, CancellationToken cancellationToken = default, string? backupId = null)
    {
        if (status is not ("attempt" or "staged" or "success" or "failure" or "rollback"))
            throw new ArgumentOutOfRangeException(nameof(status));
        if (version is not null && !SemanticVersion.IsValid(version)) version = null;
        if (errorCode is not null && !IsSafeCode(errorCode)) errorCode = "update_failed";
        if (backupId is not null && !IsSafeBackupId(backupId)) backupId = null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(HistoryPath)!);
            var entry = JsonSerializer.Serialize(new UpdateHistoryEntry(DateTimeOffset.UtcNow, status, version, errorCode, backupId),
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            await using var stream = new FileStream(HistoryPath, FileMode.Append, FileAccess.Write, FileShare.Read, 4096, FileOptions.Asynchronous | FileOptions.WriteThrough);
            await using var writer = new StreamWriter(stream);
            await writer.WriteLineAsync(entry.AsMemory(), cancellationToken).ConfigureAwait(false);
            await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // History is diagnostic only and must not change update safety/outcome.
        }
    }

    private static bool IsSafeCode(string value) => value.Length is > 0 and <= 80 && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-');
    private static bool IsSafeBackupId(string value) => value.Length is > 0 and <= 80 && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');
}

public sealed record UpdateHistoryEntry(DateTimeOffset AtUtc, string Status, string? Version, string? ErrorCode, string? BackupId);
