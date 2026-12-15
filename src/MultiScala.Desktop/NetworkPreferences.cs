using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;

namespace MultiScala.Desktop;

internal sealed record NetworkAddressChoice(string Label, string? Address);

internal sealed record NetworkPreferences(bool AutoStart, int? PublicPort, string? PublicBindAddress)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MultiScala", "network-settings.json");

    public static NetworkPreferences Load()
    {
        if (!File.Exists(SettingsPath)) return new(true, null, null);
        try
        {
            var value = JsonSerializer.Deserialize<NetworkPreferences>(File.ReadAllText(SettingsPath), JsonOptions)
                ?? throw new InvalidDataException("O arquivo de configurações de rede está vazio.");
            Validate(value);
            return value;
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Não foi possível ler as configurações locais de rede em {SettingsPath}.", exception);
        }
    }

    public static void Save(NetworkPreferences preferences)
    {
        Validate(preferences);
        var path = SettingsPath;
        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        var temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(preferences, JsonOptions));
        File.Move(temporaryPath, path, overwrite: true);
    }

    public static IReadOnlyList<NetworkAddressChoice> GetAddressChoices()
    {
        var choices = new List<NetworkAddressChoice> { new("Automático (todas as interfaces IPv4)", null) };
        try
        {
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces()
                         .Where(item => item.OperationalStatus == OperationalStatus.Up &&
                                        item.NetworkInterfaceType is not NetworkInterfaceType.Loopback and not NetworkInterfaceType.Tunnel)
                         .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase))
            {
                foreach (var address in adapter.GetIPProperties().UnicastAddresses
                             .Select(item => item.Address)
                             .Where(IsUsableAddress)
                             .OrderBy(item => item.ToString(), StringComparer.Ordinal))
                {
                    choices.Add(new($"{adapter.Name} ({adapter.Description}) · {address}", address.ToString()));
                }
            }
        }
        catch (NetworkInformationException) { }
        return choices;
    }

    public static bool IsPortAvailable(int port, string? address)
    {
        if (port is < 1 or > 65535) return false;
        var ipAddress = string.IsNullOrWhiteSpace(address) ? IPAddress.Any : ParseLocalAddress(address);
        try
        {
            using var listener = new TcpListener(ipAddress, port);
            listener.Start(1);
            return true;
        }
        catch (SocketException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    public static bool IsLocalAddress(string address)
    {
        if (!IPAddress.TryParse(address, out var candidate) || candidate.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(candidate))
            return false;
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(item => item.OperationalStatus == OperationalStatus.Up)
                .SelectMany(item => item.GetIPProperties().UnicastAddresses)
                .Any(item => item.Address.Equals(candidate));
        }
        catch (NetworkInformationException) { return false; }
    }

    private static void Validate(NetworkPreferences preferences)
    {
        if (preferences.PublicPort is < 1 or > 65535)
            throw new InvalidDataException("A porta pública deve estar entre 1 e 65535.");
        if (preferences.PublicBindAddress is not null &&
            (!IPAddress.TryParse(preferences.PublicBindAddress, out var address) ||
             address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any)))
            throw new InvalidDataException("A interface pública deve corresponder a um endereço IPv4 local, diferente de loopback.");
    }

    private static IPAddress ParseLocalAddress(string address)
    {
        if (!IPAddress.TryParse(address, out var parsed) || parsed.AddressFamily != AddressFamily.InterNetwork || !IsLocalAddress(address))
            throw new InvalidDataException("O endereço escolhido não pertence a uma interface IPv4 local ativa.");
        return parsed;
    }

    private static bool IsUsableAddress(IPAddress address) =>
        address.AddressFamily == AddressFamily.InterNetwork &&
        !IPAddress.IsLoopback(address) &&
        !address.ToString().StartsWith("169.254.", StringComparison.Ordinal);
}
