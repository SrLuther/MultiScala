using MultiScala.Infrastructure.Backups;
using MultiScala.Infrastructure.Updates;

var history = new UpdateHistoryStore();
var applyStarted = false;
try
{
    var options = Parse(args);
    var backupService = new DatabaseBackupService(options.DatabasePath, options.BackupDirectory);
    var installer = new TransactionalUpdateInstaller(backupService, UpdateTrustAnchor.PublicKeyPem, history);
    applyStarted = true;
    await installer.ApplyAfterExitAsync(options.StagingDirectory, options.InstallationDirectory, options.ProcessId);
    return 0;
}
catch (Exception ex)
{
    if (!applyStarted)
        await history.RecordAsync("failure", errorCode: ex is UpdateVerificationException verification ? verification.Code : "update_failed");
    return ex is UpdateVerificationException { Code: "process_still_running" } ? 10 : 1;
}

static Options Parse(string[] args)
{
    string Read(string name)
    {
        var index = Array.IndexOf(args, name);
        if (index < 0 || index + 1 >= args.Length) throw new ArgumentException($"Missing argument {name}.");
        return args[index + 1];
    }
    if (!int.TryParse(Read("--wait-pid"), out var pid)) throw new ArgumentException("The process id is invalid.");
    return new Options(Read("--staging"), Read("--install"), pid, Read("--database"), Read("--backups"));
}

internal sealed record Options(string StagingDirectory, string InstallationDirectory, int ProcessId, string DatabasePath, string BackupDirectory);
