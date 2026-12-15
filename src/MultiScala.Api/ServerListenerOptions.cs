using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace MultiScala.Api;

public sealed record ServerListenerOptions(bool DualListenerEnabled, int? AdminPort, int? PublicPort, string PublicBindAddress = "0.0.0.0")
{
    public static ServerListenerOptions FromEnvironment()
    {
        var adminText = Environment.GetEnvironmentVariable("MULTISCALA_ADMIN_PORT");
        var publicText = Environment.GetEnvironmentVariable("MULTISCALA_PUBLIC_PORT");
        var hasAdmin = !string.IsNullOrWhiteSpace(adminText);
        var hasPublic = !string.IsNullOrWhiteSpace(publicText);
        var publicAddressText = Environment.GetEnvironmentVariable("MULTISCALA_PUBLIC_BIND_ADDRESS");
        if (!hasAdmin && !hasPublic)
        {
            if (string.IsNullOrWhiteSpace(publicAddressText)) return new(false, null, null);
            throw new InvalidOperationException("MULTISCALA_PUBLIC_BIND_ADDRESS só pode ser definido junto com MULTISCALA_ADMIN_PORT e MULTISCALA_PUBLIC_PORT.");
        }
        if (!hasAdmin || !hasPublic || !int.TryParse(adminText, out var adminPort) || !int.TryParse(publicText, out var publicPort))
            throw new InvalidOperationException("Configure MULTISCALA_ADMIN_PORT e MULTISCALA_PUBLIC_PORT juntos com números de porta válidos.");
        if (adminPort is < 1 or > 65535 || publicPort is < 1 or > 65535 || adminPort == publicPort)
            throw new InvalidOperationException("As portas admin e pública devem ser distintas e estar entre 1 e 65535.");
        if (string.IsNullOrWhiteSpace(publicAddressText)) publicAddressText = "0.0.0.0";
        if (!IPAddress.TryParse(publicAddressText, out var publicAddress) || publicAddress.AddressFamily != AddressFamily.InterNetwork)
            throw new InvalidOperationException("MULTISCALA_PUBLIC_BIND_ADDRESS deve ser 0.0.0.0 ou um endereço IPv4 local válido.");
        if (!publicAddress.Equals(IPAddress.Any))
        {
            var isLocalAddress = NetworkInterface.GetAllNetworkInterfaces()
                .SelectMany(network => network.GetIPProperties().UnicastAddresses)
                .Any(unicast => unicast.Address.Equals(publicAddress));
            if (!isLocalAddress) throw new InvalidOperationException("MULTISCALA_PUBLIC_BIND_ADDRESS precisa corresponder a um endereço IPv4 atualmente atribuído a uma interface desta máquina.");
        }
        return new(true, adminPort, publicPort, publicAddress.ToString());
    }
}

public static class ListenerSurfacePolicy
{
    public static bool AllowsDesktopListenerRequest(string method, string path) =>
        path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) || AllowsPublicRequest(method, path);

    public static bool AllowsPublicRequest(string method, string path)
    {
        if (!HttpMethods.IsGet(method) && !HttpMethods.IsHead(method)) return false;
        if (path.Equals("/public", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/public/", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/public/index.html", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/public/public.js", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/public/public.css", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/public/public-enhancements.css", StringComparison.OrdinalIgnoreCase)) return true;
        if (path.Equals("/api/public/version", StringComparison.OrdinalIgnoreCase)) return true;
        if (path.StartsWith("/public/assets/", StringComparison.OrdinalIgnoreCase))
        {
            var decoded = Uri.UnescapeDataString(path);
            if (decoded.Split('/', StringSplitOptions.RemoveEmptyEntries).Any(segment => segment is "." or "..")) return false;
            return true;
        }

        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length == 5 &&
               segments[0].Equals("api", StringComparison.OrdinalIgnoreCase) &&
               segments[1].Equals("public", StringComparison.OrdinalIgnoreCase) &&
               segments[2].Equals("schedules", StringComparison.OrdinalIgnoreCase) &&
               int.TryParse(segments[3], out var year) && year is >= 2000 and <= 2100 &&
               int.TryParse(segments[4], out var month) && month is >= 1 and <= 12;
    }
}
