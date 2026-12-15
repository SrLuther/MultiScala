using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace MultiScala.Infrastructure.Network;

public sealed record FirewallRuleDetails(string Name, string Program, string Protocol, string LocalPort, string RemoteAddress, string Profile, bool Enabled, string Action);
public sealed record NetworkProfileDetails(string Name, string InterfaceAlias, string NetworkCategory, string IPv4Addresses);
public sealed record FirewallDiagnostics(IReadOnlyList<FirewallRuleDetails> Rules, IReadOnlyList<NetworkProfileDetails> Profiles);
public sealed record FirewallOperationResult(bool Succeeded, string Message, int? ExitCode = null);

public interface IWindowsCommandRunner
{
    Task<(int ExitCode, string StandardOutput, string StandardError)> RunPowerShellAsync(string script, bool elevated, CancellationToken cancellationToken = default);
}

/// <summary>Windows firewall helper limited to one MultiScala TCP program/port on Private profiles and LocalSubnet only.</summary>
public sealed class WindowsFirewallManager(IWindowsCommandRunner? runner = null)
{
    private const string RulePrefix = "MultiScala.Public.Tcp.";
    private readonly IWindowsCommandRunner _runner = runner ?? new PowerShellCommandRunner();

    public async Task<FirewallDiagnostics> InspectAsync(CancellationToken cancellationToken = default)
    {
        EnsureWindows();
        const string script = @"
$rules = @(Get-NetFirewallRule -PolicyStore ActiveStore -ErrorAction Stop | Where-Object { $_.Name -like 'MultiScala.Public.Tcp.*' } | ForEach-Object {
  $rule = $_
  $app = Get-NetFirewallApplicationFilter -AssociatedNetFirewallRule $rule -ErrorAction SilentlyContinue
  $port = Get-NetFirewallPortFilter -AssociatedNetFirewallRule $rule -ErrorAction SilentlyContinue
  $address = Get-NetFirewallAddressFilter -AssociatedNetFirewallRule $rule -ErrorAction SilentlyContinue
  [pscustomobject]@{ Name=$rule.Name; Program=$app.Program; Protocol=$port.Protocol; LocalPort=($port.LocalPort -join ','); RemoteAddress=($address.RemoteAddress -join ','); Profile=$rule.Profile.ToString(); Enabled=($rule.Enabled -eq 'True'); Action=$rule.Action.ToString() }
})
$profiles = @(Get-NetConnectionProfile -ErrorAction SilentlyContinue | ForEach-Object {
  $alias = $_.InterfaceAlias
  $ips = @(Get-NetIPAddress -InterfaceIndex $_.InterfaceIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue | Where-Object { $_.IPAddress -notlike '169.254.*' } | Select-Object -ExpandProperty IPAddress)
  [pscustomobject]@{ Name=$_.Name; InterfaceAlias=$alias; NetworkCategory=$_.NetworkCategory.ToString(); IPv4Addresses=($ips -join ',') }
})
[pscustomobject]@{ Rules=$rules; Profiles=$profiles } | ConvertTo-Json -Depth 6 -Compress
";
        var result = await _runner.RunPowerShellAsync(script, elevated: false, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0) throw new FirewallOperationException("firewall_diagnostics_failed", "Não foi possível consultar as regras do Firewall do Windows.", result.ExitCode);
        try
        {
            using var json = JsonDocument.Parse(result.StandardOutput);
            var root = json.RootElement;
            var rules = root.GetProperty("Rules").EnumerateArray().Select(item => new FirewallRuleDetails(
                String(item, "Name"), String(item, "Program"), String(item, "Protocol"), String(item, "LocalPort"), String(item, "RemoteAddress"), String(item, "Profile"), Bool(item, "Enabled"), String(item, "Action"))).ToArray();
            var profiles = root.GetProperty("Profiles").EnumerateArray().Select(item => new NetworkProfileDetails(
                String(item, "Name"), String(item, "InterfaceAlias"), String(item, "NetworkCategory"), String(item, "IPv4Addresses"))).ToArray();
            return new FirewallDiagnostics(rules, profiles);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException)
        { throw new FirewallOperationException("firewall_diagnostics_invalid", "A resposta dos diagnósticos de rede não pôde ser interpretada.", null, ex); }
    }

    public async Task<FirewallOperationResult> ApplyOrUpdateAsync(string serverExecutable, int port, bool userConfirmed, CancellationToken cancellationToken = default)
    {
        EnsureWindows();
        if (!userConfirmed) throw new FirewallOperationException("confirmation_required", "Confirme a alteração no aplicativo antes de modificar o Firewall do Windows.");
        Validate(serverExecutable, port);
        var exe = EscapePowerShell(Path.GetFullPath(serverExecutable));
        var name = RulePrefix + Guid.NewGuid().ToString("N");
        var safeName = EscapePowerShell(name);
        var script = $@"
$program = '{exe}'
$name = '{safeName}'
$created = New-NetFirewallRule -Name $name -DisplayName 'MultiScala — Consulta Pública' -DisplayGroup 'MultiScala — Consulta Pública' -Description 'Regra gerenciada pelo MultiScala; limitada ao executável, porta TCP, perfil Privado e sub-rede local.' -Direction Inbound -Action Allow -Enabled True -Profile Private -Protocol TCP -LocalPort {port} -RemoteAddress LocalSubnet -Program $program -EdgeTraversalPolicy Block -ErrorAction Stop
if (-not $created) {{ throw 'Firewall rule creation did not return a rule.' }}
Get-NetFirewallRule -PolicyStore PersistentStore -ErrorAction Stop | Where-Object {{ $_.Name -like 'MultiScala.Public.Tcp.*' -and $_.Name -ne $name }} | Remove-NetFirewallRule -ErrorAction Stop
";
        var result = await _runner.RunPowerShellAsync(script, elevated: true, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0) return new FirewallOperationResult(false, DescribeFailure(result.StandardError), result.ExitCode);
        return new FirewallOperationResult(true, "A regra foi criada/atualizada para a porta TCP e o executável indicados, somente em perfil Privado e sub-rede local.", result.ExitCode);
    }

    public async Task<FirewallOperationResult> RemoveManagedRulesAsync(bool userConfirmed, CancellationToken cancellationToken = default)
    {
        EnsureWindows();
        if (!userConfirmed) throw new FirewallOperationException("confirmation_required", "Confirme a remoção no aplicativo antes de modificar o Firewall do Windows.");
        var script = @"
$rules = @(Get-NetFirewallRule -PolicyStore PersistentStore -ErrorAction Stop | Where-Object { $_.Name -like 'MultiScala.Public.Tcp.*' })
$rules | Remove-NetFirewallRule -ErrorAction Stop
";
        var result = await _runner.RunPowerShellAsync(script, elevated: true, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0) return new FirewallOperationResult(false, DescribeFailure(result.StandardError), result.ExitCode);
        return new FirewallOperationResult(true, "As regras gerenciadas do MultiScala foram removidas.", result.ExitCode);
    }

    private static void Validate(string serverExecutable, int port)
    {
        if (port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
        if (!Path.IsPathFullyQualified(serverExecutable) || !File.Exists(serverExecutable)) throw new FileNotFoundException("O executável do servidor MultiScala não foi encontrado.", serverExecutable);
        if (!string.Equals(Path.GetFileName(serverExecutable), "MultiScala.Server.exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("A regra do Firewall só pode ser associada a MultiScala.Server.exe.", nameof(serverExecutable));
    }

    private static string DescribeFailure(string error) => error.Contains("Access is denied", StringComparison.OrdinalIgnoreCase) || error.Contains("acesso negado", StringComparison.OrdinalIgnoreCase)
        ? "O Windows negou a autorização administrativa para alterar o Firewall. Nenhuma regra foi confirmada como aplicada."
        : "O Windows não conseguiu aplicar a regra restrita do MultiScala; verifique o perfil de rede, a porta e o diagnóstico de Firewall.";
    private static string EscapePowerShell(string value) => value.Replace("'", "''", StringComparison.Ordinal);
    private static string String(JsonElement element, string name) => element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value.ToString() : "";
    private static bool Bool(JsonElement element, string name) => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
    private static void EnsureWindows()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Gerenciamento do Firewall está disponível somente no Windows.");
    }
}

public sealed class FirewallOperationException(string code, string message, int? exitCode = null, Exception? inner = null) : Exception(message, inner)
{
    public string Code { get; } = code;
    public int? ExitCode { get; } = exitCode;
}

public sealed class PowerShellCommandRunner : IWindowsCommandRunner
{
    public async Task<(int ExitCode, string StandardOutput, string StandardError)> RunPowerShellAsync(string script, bool elevated, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("PowerShell firewall actions are Windows-only.");
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        var start = new ProcessStartInfo("powershell.exe")
        {
            ArgumentList = { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "RemoteSigned", "-EncodedCommand", encoded },
            UseShellExecute = elevated,
            CreateNoWindow = !elevated,
            RedirectStandardOutput = !elevated,
            RedirectStandardError = !elevated
        };
        if (elevated) start.Verb = "runas";
        using var process = Process.Start(start) ?? throw new FirewallOperationException("powershell_start_failed", "O utilitário do Windows não pôde iniciar o diagnóstico do Firewall.");
        if (elevated)
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            return (process.ExitCode, "", "");
        }
        var stdout = await process.StandardOutput.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        var stderr = await process.StandardError.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        return (process.ExitCode, stdout, stderr);
    }
}
