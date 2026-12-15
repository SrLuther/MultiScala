using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace MultiScala.Desktop;

internal sealed record DetectedMultiScalaServer(Uri Address, int Port, int? ProcessId, string? ProcessName, string? ExecutablePath, long? StartTimeUtcTicks)
{
    public bool CanStop => ProcessId is > 0 && ProcessName is not null && ExecutablePath is not null && StartTimeUtcTicks is not null;
    public string Description => $"Servidor detectado em {Address}\r\nProcesso: {ProcessName ?? "não identificado"}{(ProcessId is null ? "" : $" (PID {ProcessId})")}\r\nExecutável: {ExecutablePath ?? "caminho indisponível"}";
}

internal sealed class ExistingMultiScalaServerException(DetectedMultiScalaServer server)
    : InvalidOperationException(server.Description)
{
    public DetectedMultiScalaServer Server { get; } = server;
}

internal sealed class ServerHost : IAsyncDisposable
{
    private static string ExpectedServerVersion => typeof(ServerHost).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(ServerHost).Assembly.GetName().Version?.ToString(3)
        ?? throw new InvalidOperationException("A versão do aplicativo não está definida.");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly Process? _process;
    private readonly StringBuilder _recentOutput = new();
    private readonly object _outputLock = new();

    private ServerHost(Uri adminBaseUri, Uri publicBaseUri, Process? process, bool isOwnedProcess, string? publicBindAddress)
    {
        AdminBaseUri = EnsureSlash(adminBaseUri);
        PublicBaseUri = EnsureSlash(publicBaseUri);
        _process = process;
        IsOwnedProcess = isOwnedProcess;
        PublicBindAddress = publicBindAddress;
    }

    public Uri AdminBaseUri { get; }
    public Uri PublicBaseUri { get; }
    public int PublicPort => PublicBaseUri.Port;
    public string? PublicBindAddress { get; }
    public bool IsOwnedProcess { get; }
    public bool IsRunning => _process is null || !_process.HasExited;
    public Uri GetCurrentPublicAddress() => BuildPublicAddress(PublicBaseUri.Port, PublicBindAddress);

    public static async Task<ServerHost> StartAsync(NetworkPreferences? preferences = null, CancellationToken cancellationToken = default)
    {
        preferences ??= NetworkPreferences.Load();
        var existing = await FindExistingMultiScalaAsync(cancellationToken);
        if (existing is not null)
        {
            throw new ExistingMultiScalaServerException(existing);
        }

        var server = ResolveServerCommand();
        var adminPort = GetFreePort();
        var publicAddress = string.IsNullOrWhiteSpace(preferences.PublicBindAddress) ? IPAddress.Any : IPAddress.Parse(preferences.PublicBindAddress);
        var publicPort = preferences.PublicPort ?? GetFreePort(publicAddress);
        if (publicPort == adminPort || !NetworkPreferences.IsPortAvailable(publicPort, preferences.PublicBindAddress))
            throw new InvalidOperationException($"A porta pública {publicPort} não está disponível na interface escolhida. Escolha outra porta ou libere-a antes de iniciar o servidor.");

        var startInfo = new ProcessStartInfo
        {
            FileName = server.FileName,
            WorkingDirectory = Path.GetDirectoryName(server.ApplicationPath)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        if (server.Argument is not null) startInfo.ArgumentList.Add(server.Argument);
        startInfo.Environment["MULTISCALA_ADMIN_PORT"] = adminPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
        startInfo.Environment["MULTISCALA_PUBLIC_PORT"] = publicPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
        startInfo.Environment["MULTISCALA_PUBLIC_BIND_ADDRESS"] = preferences.PublicBindAddress ?? "0.0.0.0";

        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        if (!process.Start()) throw new InvalidOperationException("O processo do servidor local não pôde ser iniciado.");

        var host = new ServerHost(new Uri($"http://127.0.0.1:{adminPort}/"), BuildPublicAddress(publicPort, preferences.PublicBindAddress), process, isOwnedProcess: true, preferences.PublicBindAddress);
        _ = host.DrainOutputAsync(process.StandardOutput);
        _ = host.DrainOutputAsync(process.StandardError);

        try
        {
            using var client = new HttpClient { BaseAddress = host.AdminBaseUri, Timeout = TimeSpan.FromSeconds(2) };
            for (var attempt = 0; attempt < 60; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (process.HasExited)
                    throw new InvalidOperationException("O servidor local encerrou durante a inicialização.\r\n\r\n" + host.GetRecentOutput());

                try
                {
                    using var response = await client.GetAsync("api/status", cancellationToken);
                    if (response.IsSuccessStatusCode)
                    {
                        var status = await response.Content.ReadFromJsonAsync<ApiStatus>(JsonOptions, cancellationToken);
                        if (status is not null && status.Version == ExpectedServerVersion)
                        {
                            var publicUri = string.IsNullOrWhiteSpace(preferences.PublicBindAddress) && !string.IsNullOrWhiteSpace(status.PublicUrl)
                                ? NormalizePublicUrl(status.PublicUrl, publicPort)
                                : host.PublicBaseUri;
                            return new ServerHost(host.AdminBaseUri, publicUri, process, isOwnedProcess: true, preferences.PublicBindAddress);
                        }
                    }
                }
                catch (HttpRequestException) { }
                catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) { }

                await Task.Delay(350, cancellationToken);
            }

            throw new InvalidOperationException("O servidor local não respondeu dentro do tempo esperado.\r\n\r\n" + host.GetRecentOutput());
        }
        catch
        {
            StopProcess(process);
            process.Dispose();
            throw;
        }
    }

    private static async Task<DetectedMultiScalaServer?> FindExistingMultiScalaAsync(CancellationToken cancellationToken)
    {
        var ports = new HashSet<int> { 5000 };
        try
        {
            foreach (var endpoint in IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners())
                if (IPAddress.IsLoopback(endpoint.Address) && endpoint.Port > 0) ports.Add(endpoint.Port);
        }
        catch (NetworkInformationException) { }

        foreach (var port in ports.OrderBy(value => value == 5000 ? 0 : 1))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var address = new Uri($"http://127.0.0.1:{port}/");
            try
            {
                using var client = new HttpClient { BaseAddress = address, Timeout = TimeSpan.FromMilliseconds(250) };
                using var response = await client.GetAsync("api/status", cancellationToken);
                if (!response.IsSuccessStatusCode) continue;
                var status = await response.Content.ReadFromJsonAsync<ApiStatus>(JsonOptions, cancellationToken);
                if (status?.Version == ExpectedServerVersion)
                {
                    TcpListenerOwners.TryGetOwner(port, out var processId);
                    return DescribeServer(address, port, processId);
                }
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) { }
        }
        return null;
    }

    private static DetectedMultiScalaServer DescribeServer(Uri address, int port, int? processId)
    {
        if (processId is null || processId == Environment.ProcessId)
            return new(address, port, processId, null, null, null);
        try
        {
            using var process = Process.GetProcessById(processId.Value);
            var executablePath = process.MainModule?.FileName;
            var startTime = process.StartTime.ToUniversalTime().Ticks;
            return new(address, port, processId, process.ProcessName + ".exe", executablePath, startTime);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return new(address, port, processId, "Processo não disponível", null, null);
        }
    }

    public static async Task StopDetectedServerAsync(DetectedMultiScalaServer server, CancellationToken cancellationToken = default)
    {
        if (!server.CanStop || server.ProcessId is not { } processId || server.StartTimeUtcTicks is not { } startTime)
            throw new InvalidOperationException("Não foi possível identificar com segurança o processo desta instância. Nenhum processo foi encerrado.");

        using (var client = new HttpClient { BaseAddress = server.Address, Timeout = TimeSpan.FromSeconds(2) })
        {
            using var response = await client.GetAsync("api/status", cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException("A instância identificada já não responde. Atualize o diagnóstico e tente novamente.");
            var status = await response.Content.ReadFromJsonAsync<ApiStatus>(JsonOptions, cancellationToken);
            if (status?.Version != ExpectedServerVersion)
                throw new InvalidOperationException("O processo não respondeu como servidor MultiScala; nada foi encerrado.");
        }

        if (!TcpListenerOwners.TryGetOwner(server.Port, out var currentOwner) || currentOwner != processId)
            throw new InvalidOperationException("A porta mudou de processo desde o diagnóstico. Atualize a tela antes de tentar novamente.");

        using var process = Process.GetProcessById(processId);
        if (process.HasExited || process.StartTime.ToUniversalTime().Ticks != startTime ||
            !string.Equals(process.ProcessName + ".exe", server.ProcessName, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(process.MainModule?.FileName, server.ExecutablePath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("A instância mudou desde o diagnóstico. Por segurança, nenhum processo foi encerrado.");

        process.Kill(entireProcessTree: false);
        await process.WaitForExitAsync(cancellationToken);
    }

    private static (string FileName, string? Argument, string ApplicationPath) ResolveServerCommand()
    {
        var configured = Environment.GetEnvironmentVariable("MULTISCALA_SERVER_PATH");
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
            return (Path.GetFullPath(configured), null, Path.GetFullPath(configured));

        var packagedServer = Path.Combine(AppContext.BaseDirectory, "MultiScala.Server.exe");
        if (File.Exists(packagedServer)) return (packagedServer, null, packagedServer);

        foreach (var root in Ancestors(AppContext.BaseDirectory))
        {
            foreach (var configuration in new[] { "Debug", "Release" })
            {
                var binary = Path.Combine(root, "src", "MultiScala.Api", "bin", configuration, "net10.0", "MultiScala.Server.exe");
                if (File.Exists(binary)) return (binary, null, binary);

                var assembly = Path.Combine(root, "src", "MultiScala.Api", "bin", configuration, "net10.0", "MultiScala.Server.dll");
                if (File.Exists(assembly)) return ("dotnet", assembly, assembly);
            }
        }

        throw new FileNotFoundException(
            "Não encontrei o servidor MultiScala. O pacote desktop deve conter MultiScala.Server.exe ao lado de MultiScala.exe. Para desenvolvimento, compile primeiro src/MultiScala.Api.");
    }

    private static IEnumerable<string> Ancestors(string path)
    {
        for (var directory = new DirectoryInfo(Path.GetFullPath(path)); directory is not null; directory = directory.Parent)
            yield return directory.FullName;
    }

    private static int GetFreePort(IPAddress? address = null)
    {
        using var listener = new TcpListener(address ?? IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static Uri BuildPublicAddress(int publicPort, string? bindAddress = null)
    {
        var address = string.IsNullOrWhiteSpace(bindAddress) ? GetLanAddress() : bindAddress;
        return new Uri($"http://{address}:{publicPort}/public");
    }

    private static string GetLanAddress()
    {
        try
        {
            var interfaces = NetworkInterface.GetAllNetworkInterfaces()
                .Where(network => network.OperationalStatus == OperationalStatus.Up && network.NetworkInterfaceType is not NetworkInterfaceType.Loopback and not NetworkInterfaceType.Tunnel)
                .OrderByDescending(network => network.GetIPProperties().GatewayAddresses.Any(gateway => !gateway.Address.Equals(IPAddress.Any)));
            foreach (var network in interfaces)
            {
                foreach (var unicast in network.GetIPProperties().UnicastAddresses)
                {
                    var address = unicast.Address;
                    if (address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address)) continue;
                    if (address.ToString().StartsWith("169.254.", StringComparison.Ordinal)) continue;
                    return address.ToString();
                }
            }
        }
        catch (NetworkInformationException) { }
        return "127.0.0.1";
    }

    private static Uri NormalizePublicUrl(string publicUrl, int fallbackPort)
    {
        if (!Uri.TryCreate(publicUrl, UriKind.Absolute, out var uri)) return BuildPublicAddress(fallbackPort);
        var builder = new UriBuilder(uri) { Path = "/public", Query = "", Fragment = "" };
        return builder.Uri;
    }

    private async Task DrainOutputAsync(StreamReader reader)
    {
        try
        {
            while (await reader.ReadLineAsync() is { } line)
            {
                lock (_outputLock)
                {
                    _recentOutput.AppendLine(line);
                    if (_recentOutput.Length > 5000) _recentOutput.Remove(0, _recentOutput.Length - 5000);
                }
            }
        }
        catch (ObjectDisposedException) { }
        catch (IOException) { }
    }

    private string GetRecentOutput()
    {
        lock (_outputLock) return _recentOutput.ToString();
    }

    private static Uri EnsureSlash(Uri uri) => uri.AbsoluteUri.EndsWith('/') ? uri : new Uri(uri.AbsoluteUri + "/");

    private static void StopProcess(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(3000);
            }
        }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
    }

    public ValueTask DisposeAsync()
    {
        if (_process is not null)
        {
            StopProcess(_process);
            _process.Dispose();
        }
        return ValueTask.CompletedTask;
    }

    private static class TcpListenerOwners
    {
        private const int AddressFamilyIpv4 = 2;
        private const int TcpTableOwnerPidListener = 3;
        private const uint ErrorInsufficientBuffer = 122;

        [StructLayout(LayoutKind.Sequential)]
        private struct TcpRowOwnerPid
        {
            public uint State;
            public uint LocalAddress;
            public uint LocalPort;
            public uint RemoteAddress;
            public uint RemotePort;
            public uint OwningProcessId;
        }

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint GetExtendedTcpTable(IntPtr tcpTable, ref int bufferSize, [MarshalAs(UnmanagedType.Bool)] bool sort, int addressFamily, int tableClass, uint reserved);

        public static bool TryGetOwner(int port, out int processId)
        {
            processId = 0;
            var bufferSize = 0;
            var result = GetExtendedTcpTable(IntPtr.Zero, ref bufferSize, true, AddressFamilyIpv4, TcpTableOwnerPidListener, 0);
            if (result != ErrorInsufficientBuffer || bufferSize <= sizeof(int)) return false;

            var buffer = Marshal.AllocHGlobal(bufferSize);
            try
            {
                result = GetExtendedTcpTable(buffer, ref bufferSize, true, AddressFamilyIpv4, TcpTableOwnerPidListener, 0);
                if (result != 0) return false;
                var count = Marshal.ReadInt32(buffer);
                var rowSize = Marshal.SizeOf<TcpRowOwnerPid>();
                for (var index = 0; index < count; index++)
                {
                    var row = Marshal.PtrToStructure<TcpRowOwnerPid>(IntPtr.Add(buffer, sizeof(int) + index * rowSize));
                    if (row.State != 2) continue;
                    var localPort = (ushort)IPAddress.NetworkToHostOrder((short)(row.LocalPort & 0xFFFF));
                    if (localPort != port) continue;
                    processId = checked((int)row.OwningProcessId);
                    return processId > 0;
                }
                return false;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
    }
}
