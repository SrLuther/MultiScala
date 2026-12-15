using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace MultiScala.Infrastructure.Updates;

public sealed record UpdateCheckResult(VerifiedRelease? Release, string Message);
public sealed record VerifiedUpdatePackage(VerifiedRelease Release, string StagingDirectory, string PackagePath, string ExtractedDirectory);

/// <summary>Reads only stable releases from the configured public GitHub repository and fails closed when trust cannot be established.</summary>
public sealed class GitHubUpdateClient(HttpClient httpClient, string trustedPublicKeyPem, string repository = "SrLuther/MultiScala", Func<string, long>? availableSpace = null, UpdateHistoryStore? history = null)
{
    private const long MaximumManifestBytes = 128 * 1024;
    private const long MaximumPackageBytes = 2L * 1024 * 1024 * 1024;
    private const long MaximumExpandedBytes = 4L * 1024 * 1024 * 1024;
    private readonly string _repository = ValidateRepository(repository);
    private readonly Func<string, long> _availableSpace = availableSpace ?? GetAvailableSpace;
    private readonly UpdateHistoryStore _history = history ?? new UpdateHistoryStore();
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<UpdateCheckResult> CheckLatestAsync(string currentVersion, int currentDatabaseSchema, CancellationToken cancellationToken = default)
    {
        if (!SemanticVersion.IsValid(currentVersion)) throw new ArgumentException("The installed application version is not valid semantic versioning.", nameof(currentVersion));
        if (currentDatabaseSchema < 1) throw new ArgumentOutOfRangeException(nameof(currentDatabaseSchema));
        using var request = CreateRequest($"https://api.github.com/repos/{_repository}/releases/latest", "application/vnd.github+json");
        using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return new UpdateCheckResult(null, "O repositório ainda não possui uma release estável publicada.");
        if (response.StatusCode == HttpStatusCode.Forbidden && response.Headers.Contains("X-RateLimit-Remaining"))
            throw new UpdateVerificationException("github_rate_limited", "O GitHub limitou temporariamente a consulta de atualizações. Tente novamente mais tarde.");
        response.EnsureSuccessStatusCode();
        using var releaseJson = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false), cancellationToken: cancellationToken).ConfigureAwait(false);
        var releaseRoot = releaseJson.RootElement;
        if (releaseRoot.GetProperty("draft").GetBoolean() || releaseRoot.GetProperty("prerelease").GetBoolean())
            return new UpdateCheckResult(null, "A release mais recente não pertence ao canal estável.");
        var tag = releaseRoot.GetProperty("tag_name").GetString() ?? "";
        var releaseVersion = tag.StartsWith('v') ? tag[1..] : tag;
        if (!SemanticVersion.IsValid(releaseVersion) || releaseVersion.Contains('-', StringComparison.Ordinal))
            throw new UpdateVerificationException("release_version_invalid", "A release do GitHub não contém uma versão semântica estável válida.");
        var assets = releaseRoot.GetProperty("assets").EnumerateArray().Select(asset => new ReleaseAsset(
            asset.GetProperty("name").GetString() ?? "",
            new Uri(asset.GetProperty("browser_download_url").GetString() ?? throw new UpdateVerificationException("release_asset_invalid", "A release contém um pacote sem URL.")),
            asset.GetProperty("size").GetInt64())).ToArray();
        var manifestAsset = RequireAsset(assets, "multiscala-update.json");
        var signatureAsset = RequireAsset(assets, "multiscala-update.sig");
        if (manifestAsset.SizeBytes > MaximumManifestBytes || signatureAsset.SizeBytes > 1024)
            throw new UpdateVerificationException("manifest_size_invalid", "O manifesto ou a assinatura da release excedem o limite permitido.");
        var manifestBytes = await DownloadSmallAsync(manifestAsset.Url, MaximumManifestBytes, cancellationToken).ConfigureAwait(false);
        var signatureBytes = await DownloadSmallAsync(signatureAsset.Url, 1024, cancellationToken).ConfigureAwait(false);
        var manifest = UpdateManifestVerifier.Verify(manifestBytes, signatureBytes, trustedPublicKeyPem);
        if (!string.Equals(manifest.Version, releaseVersion, StringComparison.Ordinal))
            throw new UpdateVerificationException("release_version_mismatch", "A versão assinada não corresponde à tag da release.");
        var packageAsset = RequireAsset(assets, manifest.Package.FileName);
        if (packageAsset.SizeBytes != manifest.Package.SizeBytes || packageAsset.Url != new Uri(manifest.Package.DownloadUrl))
            throw new UpdateVerificationException("package_metadata_mismatch", "O pacote não corresponde ao manifesto assinado da release.");
        var pageUri = new Uri(releaseRoot.GetProperty("html_url").GetString() ?? $"https://github.com/{_repository}/releases/tag/{Uri.EscapeDataString(tag)}");
        var updateAvailable = SemanticVersion.Compare(manifest.Version, currentVersion) > 0;
        var compatible = currentDatabaseSchema >= manifest.MinimumDatabaseSchema && currentDatabaseSchema <= manifest.MaximumDatabaseSchema;
        var verified = new VerifiedRelease(manifest, pageUri, tag, updateAvailable, compatible, manifestBytes, signatureBytes);
        if (!updateAvailable) return new UpdateCheckResult(verified, "Esta instalação já está na versão mais recente ou em uma versão superior.");
        if (!compatible) return new UpdateCheckResult(verified, "Há uma versão nova, mas o esquema do banco não está na faixa compatível declarada.");
        return new UpdateCheckResult(verified, "Nova versão estável verificada; a instalação ainda exige autorização explícita.");
    }

    public async Task<VerifiedUpdatePackage> DownloadAndStageAsync(VerifiedRelease release, string stagingRoot, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(release);
        if (!release.UpdateAvailable || !release.DatabaseCompatible)
            throw new UpdateVerificationException("update_not_installable", "Esta atualização não está disponível ou não é compatível com o banco configurado.");
        var manifest = UpdateManifestVerifier.Verify(release.ManifestBytes, release.SignatureBytes, trustedPublicKeyPem);
        if (manifest != release.Manifest) throw new UpdateVerificationException("manifest_changed", "O manifesto verificado foi alterado desde a consulta.");
        var packageUri = new Uri(manifest.Package.DownloadUrl);
        EnsureSafeDownloadUri(packageUri);
        var root = Path.GetFullPath(stagingRoot);
        var staging = Path.Combine(root, $"update-{manifest.Version}-{Guid.NewGuid():N}");
        var packagePath = Path.Combine(staging, manifest.Package.FileName);
        await _history.RecordAsync("attempt", manifest.Version, cancellationToken: cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureSpaceBeforeDownload(root, manifest.Package.SizeBytes);
            Directory.CreateDirectory(root);
            Directory.CreateDirectory(staging);
            using var response = await httpClient.GetAsync(packageUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength is long contentLength && contentLength != manifest.Package.SizeBytes)
                throw new UpdateVerificationException("package_size_mismatch", "O tamanho do pacote baixado não corresponde ao manifesto assinado.");
            await SaveAndVerifyPackageAsync(response, packagePath, manifest.Package, cancellationToken).ConfigureAwait(false);
            var extracted = Path.Combine(staging, "extracted");
            var expandedSize = ValidateArchive(packagePath, extracted);
            EnsureFreeSpace(extracted, checked(manifest.Package.SizeBytes + expandedSize));
            ExtractSafely(packagePath, extracted);
            if (!File.Exists(Path.Combine(extracted, "MultiScala.exe")) || !File.Exists(Path.Combine(extracted, "MultiScala.Server.exe")))
                throw new UpdateVerificationException("package_layout_invalid", "O pacote não contém os executáveis esperados do MultiScala.");
            await File.WriteAllBytesAsync(Path.Combine(staging, "multiscala-update.json"), release.ManifestBytes, cancellationToken).ConfigureAwait(false);
            await File.WriteAllBytesAsync(Path.Combine(staging, "multiscala-update.sig"), release.SignatureBytes, cancellationToken).ConfigureAwait(false);
            await _history.RecordAsync("staged", manifest.Version, cancellationToken: cancellationToken).ConfigureAwait(false);
            return new VerifiedUpdatePackage(release, staging, packagePath, extracted);
        }
        catch (Exception exception)
        {
            TryDeleteDirectory(staging);
            var code = exception is UpdateVerificationException verification ? verification.Code : "update_failed";
            await _history.RecordAsync("failure", manifest.Version, code, CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private async Task<byte[]> DownloadSmallAsync(Uri uri, long limit, CancellationToken cancellationToken)
    {
        EnsureSafeDownloadUri(uri);
        using var response = await httpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is long length && length > limit)
            throw new UpdateVerificationException("manifest_size_invalid", "Um arquivo de atualização excede o limite permitido.");
        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var output = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (output.Length + read > limit) throw new UpdateVerificationException("manifest_size_invalid", "Um arquivo de atualização excede o limite permitido.");
            output.Write(buffer, 0, read);
        }
        return output.ToArray();
    }

    private static async Task SaveAndVerifyPackageAsync(HttpResponseMessage response, string path, UpdatePackage package, CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, FileOptions.Asynchronous | FileOptions.WriteThrough);
        var buffer = new byte[65536];
        long total = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            total += read;
            if (total > package.SizeBytes || total > 2L * 1024 * 1024 * 1024) throw new UpdateVerificationException("package_too_large", "O pacote excedeu o tamanho assinado.");
            hash.AppendData(buffer, 0, read);
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }
        await output.FlushAsync(cancellationToken).ConfigureAwait(false);
        output.Flush(true);
        var actualHash = Convert.ToHexString(hash.GetHashAndReset());
        if (total != package.SizeBytes || !CryptographicOperations.FixedTimeEquals(Convert.FromHexString(actualHash), Convert.FromHexString(package.Sha256)))
            throw new UpdateVerificationException("package_integrity_failed", "O pacote baixado não passou na validação de tamanho e SHA-256.");
    }

    private static long ValidateArchive(string packagePath, string destination)
    {
        Directory.CreateDirectory(destination);
        var root = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;
        using var archive = ZipFile.OpenRead(packagePath);
        long expanded = 0;
        var entryCount = 0;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
        {
            if (++entryCount > 20_000) throw new UpdateVerificationException("archive_entry_limit", "O pacote contém mais arquivos do que o limite permitido.");
            if (string.IsNullOrWhiteSpace(entry.FullName) || entry.FullName.Contains(':', StringComparison.Ordinal)) throw new UpdateVerificationException("archive_path_invalid", "O pacote contém um caminho de arquivo inválido.");
            var target = Path.GetFullPath(Path.Combine(destination, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new UpdateVerificationException("archive_path_traversal", "O pacote tentou gravar fora da área temporária.");
            if (!names.Add(target)) throw new UpdateVerificationException("archive_duplicate_entry", "O pacote contém entradas duplicadas.");
            var unixMode = (entry.ExternalAttributes >> 16) & 0xF000;
            if (unixMode == 0xA000) throw new UpdateVerificationException("archive_symlink_rejected", "Links simbólicos não são aceitos no pacote.");
            expanded += entry.Length;
            if (expanded > MaximumExpandedBytes) throw new UpdateVerificationException("archive_expanded_too_large", "O conteúdo expandido excede o limite permitido.");
        }
        return expanded;
    }

    internal static void EnsureFreeSpace(string destination, long bytesRequired)
    {
        var reserve = 50L * 1024 * 1024;
        if (GetAvailableSpace(destination) < bytesRequired + reserve)
            throw new UpdateVerificationException("disk_space_insufficient", "Não há espaço livre suficiente para preparar o pacote de atualização com segurança.");
    }

    private void EnsureSpaceBeforeDownload(string destination, long packageBytes)
    {
        var available = _availableSpace(destination);
        var required = checked(packageBytes + 50L * 1024 * 1024);
        if (available < required)
            throw new UpdateVerificationException("disk_space_insufficient", "Não há espaço livre suficiente para baixar o pacote de atualização com segurança.");
    }

    private static long GetAvailableSpace(string destination)
    {
        var root = Path.GetPathRoot(Path.GetFullPath(destination));
        if (string.IsNullOrWhiteSpace(root)) throw new UpdateVerificationException("disk_space_unavailable", "Não foi possível verificar o espaço livre para a atualização.");
        var drive = new DriveInfo(root);
        if (!drive.IsReady) throw new UpdateVerificationException("disk_space_unavailable", "Não foi possível verificar o espaço livre para a atualização.");
        return drive.AvailableFreeSpace;
    }

    private static long ExtractSafely(string packagePath, string destination)
    {
        Directory.CreateDirectory(destination);
        var expandedBytes = ValidateArchive(packagePath, destination);
        EnsureFreeSpace(destination, expandedBytes);
        ZipFile.ExtractToDirectory(packagePath, destination, overwriteFiles: false);
        return expandedBytes;
    }

    private static ReleaseAsset RequireAsset(IEnumerable<ReleaseAsset> assets, string name) =>
        assets.SingleOrDefault(asset => string.Equals(asset.Name, name, StringComparison.OrdinalIgnoreCase))
        ?? throw new UpdateVerificationException("release_asset_missing", $"A release oficial não contém o arquivo {name} necessário para validar a atualização.");

    private static HttpRequestMessage CreateRequest(string url, string accept)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        var version = typeof(GitHubUpdateClient).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        request.Headers.UserAgent.ParseAdd($"MultiScala-UpdateChecker/{version}");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
        return request;
    }

    private static void EnsureSafeDownloadUri(Uri uri)
    {
        var host = uri.IdnHost;
        if (uri.Scheme != Uri.UriSchemeHttps || !(host.Equals("github.com", StringComparison.OrdinalIgnoreCase) || host.Equals("api.github.com", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase)))
            throw new UpdateVerificationException("download_host_rejected", "O download não é originado de um domínio HTTPS oficial do GitHub.");
    }

    private static string ValidateRepository(string value)
    {
        var parts = value.Split('/');
        if (parts.Length != 2 || parts.Any(part => part.Length == 0 || part.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not '-' and not '_')))
            throw new ArgumentException("Repository must be owner/name.", nameof(value));
        return value;
    }

    private static void TryDeleteDirectory(string path)
    {
        try { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); } catch { }
    }

    private sealed record ReleaseAsset(string Name, Uri Url, long SizeBytes);
}
