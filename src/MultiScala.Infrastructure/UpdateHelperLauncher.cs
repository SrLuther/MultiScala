using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace MultiScala.Infrastructure.Updates;

/// <summary>Launch only from a UI action that has already received explicit user authorization.</summary>
public static class UpdateHelperLauncher
{
    public static Process StartAuthorized(
        bool userAuthorized,
        string helperExecutable,
        string stagingDirectory,
        string installationDirectory,
        int applicationProcessId,
        string databasePath,
        string backupDirectory)
    {
        if (!userAuthorized) throw new InvalidOperationException("A user must explicitly authorize installation before the helper can be started.");
        if (!File.Exists(helperExecutable)) throw new FileNotFoundException("The update helper executable is missing.", helperExecutable);
        var helperDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MultiScala", "updates", "helper");
        Directory.CreateDirectory(helperDirectory);
        var isolatedHelper = Path.Combine(helperDirectory, "MultiScala.UpdateHelper.exe");
        File.Copy(helperExecutable, isolatedHelper, overwrite: true);
        var start = new ProcessStartInfo(isolatedHelper)
        {
            WorkingDirectory = helperDirectory,
            UseShellExecute = NeedsElevation(installationDirectory),
            CreateNoWindow = true
        };
        if (start.UseShellExecute) start.Verb = "runas";
        var arguments = new List<string>();
        Add("--staging", stagingDirectory);
        Add("--install", installationDirectory);
        Add("--wait-pid", applicationProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture), normalizePath: false);
        Add("--database", databasePath);
        Add("--backups", backupDirectory);
        start.Arguments = string.Join(' ', arguments.Select(QuoteArgument));
        try { return Process.Start(start) ?? throw new InvalidOperationException("The update helper process could not be started."); }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { throw new UpdateVerificationException("uac_cancelled", "A autorização do Windows foi cancelada; nenhum arquivo do aplicativo foi substituído.", ex); }

        void Add(string name, string value, bool normalizePath = true)
        {
            if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException($"The {name} argument is required.");
            arguments.Add(name);
            arguments.Add(normalizePath ? Path.GetFullPath(value) : value);
        }
    }

    private static bool NeedsElevation(string installationDirectory)
    {
        var path = Path.GetFullPath(installationDirectory);
        if (!Directory.Exists(path)) return true;
        var probe = Path.Combine(path, $".multiscala-write-check-{Guid.NewGuid():N}");
        try { using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { } return false; }
        catch (UnauthorizedAccessException) { return true; }
        catch (IOException) { return true; }
        finally { try { if (File.Exists(probe)) File.Delete(probe); } catch { } }
    }

    private static string QuoteArgument(string value)
    {
        if (value.Length > 0 && value.All(character => !char.IsWhiteSpace(character) && character != '"')) return value;
        var result = new StringBuilder("\"");
        var slashes = 0;
        foreach (var character in value)
        {
            if (character == '\\') { slashes++; continue; }
            if (character == '"') result.Append('\\', slashes * 2 + 1).Append('"');
            else { result.Append('\\', slashes).Append(character); }
            slashes = 0;
        }
        result.Append('\\', slashes * 2).Append('"');
        return result.ToString();
    }
}
