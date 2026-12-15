using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace MultiScala.Infrastructure.Updates;

public sealed record UpdatePackage(string FileName, string DownloadUrl, long SizeBytes, string Sha256);
public sealed record UpdateManifest(int ManifestVersion, string Version, string Channel, DateTimeOffset PublishedAtUtc, int MinimumDatabaseSchema, int MaximumDatabaseSchema, UpdatePackage Package, string Changelog);
public sealed record VerifiedRelease(UpdateManifest Manifest, Uri ReleasePage, string TagName, bool UpdateAvailable, bool DatabaseCompatible, byte[] ManifestBytes, byte[] SignatureBytes);

public sealed class UpdateVerificationException(string code, string safeMessage, Exception? inner = null) : Exception(safeMessage, inner)
{
    public string Code { get; } = code;
}

public static partial class SemanticVersion
{
    [GeneratedRegex(@"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-([0-9A-Za-z.-]+))?(?:\+[0-9A-Za-z.-]+)?$")]
    private static partial Regex Pattern();

    public static int Compare(string left, string right)
    {
        var a = Parse(left);
        var b = Parse(right);
        var major = a.Major.CompareTo(b.Major);
        if (major != 0) return major;
        var minor = a.Minor.CompareTo(b.Minor);
        if (minor != 0) return minor;
        var patch = a.Patch.CompareTo(b.Patch);
        if (patch != 0) return patch;
        if (a.PreRelease is null) return b.PreRelease is null ? 0 : 1;
        if (b.PreRelease is null) return -1;
        var leftParts = a.PreRelease.Split('.');
        var rightParts = b.PreRelease.Split('.');
        for (var i = 0; i < Math.Min(leftParts.Length, rightParts.Length); i++)
        {
            var lNumeric = int.TryParse(leftParts[i], out var lNumber);
            var rNumeric = int.TryParse(rightParts[i], out var rNumber);
            var compare = lNumeric && rNumeric ? lNumber.CompareTo(rNumber)
                : lNumeric ? -1
                : rNumeric ? 1
                : string.CompareOrdinal(leftParts[i], rightParts[i]);
            if (compare != 0) return compare;
        }
        return leftParts.Length.CompareTo(rightParts.Length);
    }

    public static bool IsValid(string version) => TryParse(version, out _);

    private static (int Major, int Minor, int Patch, string? PreRelease) Parse(string version) =>
        TryParse(version, out var parsed) ? parsed : throw new FormatException("A semantic version is invalid.");

    private static bool TryParse(string version, out (int Major, int Minor, int Patch, string? PreRelease) parsed)
    {
        parsed = default;
        var match = Pattern().Match(version ?? string.Empty);
        if (!match.Success || !int.TryParse(match.Groups[1].Value, out var major) || !int.TryParse(match.Groups[2].Value, out var minor) || !int.TryParse(match.Groups[3].Value, out var patch)) return false;
        parsed = (major, minor, patch, match.Groups[4].Success ? match.Groups[4].Value : null);
        return true;
    }
}

/// <summary>Verifies raw detached signatures over the exact JSON manifest bytes. Never accepts a hash as publisher authentication.</summary>
public static class UpdateManifestVerifier
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static UpdateManifest Verify(ReadOnlySpan<byte> manifestBytes, ReadOnlySpan<byte> signatureBytes, string trustedPublicKeyPem)
    {
        if (string.IsNullOrWhiteSpace(trustedPublicKeyPem)) throw new UpdateVerificationException("trust_key_missing", "A chave pública confiável de atualização não está configurada.");
        if (manifestBytes.Length is 0 or > 128 * 1024) throw new UpdateVerificationException("manifest_size_invalid", "O manifesto de atualização tem tamanho inválido.");
        if (signatureBytes.Length is 0 or > 1024) throw new UpdateVerificationException("signature_invalid", "A assinatura do manifesto está ausente ou inválida.");
        try
        {
            using var key = ECDsa.Create();
            key.ImportFromPem(trustedPublicKeyPem);
            if (!key.VerifyData(manifestBytes, signatureBytes, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence))
                throw new UpdateVerificationException("signature_invalid", "A assinatura do manifesto não corresponde à chave confiável.");
            var manifest = JsonSerializer.Deserialize<UpdateManifest>(manifestBytes, JsonOptions)
                ?? throw new UpdateVerificationException("manifest_invalid", "O manifesto de atualização está vazio.");
            Validate(manifest);
            return manifest;
        }
        catch (UpdateVerificationException) { throw; }
        catch (Exception ex) { throw new UpdateVerificationException("manifest_invalid", "O manifesto ou a chave pública de atualização são inválidos.", ex); }
    }

    public static void Validate(UpdateManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        var version = manifest.Version ?? "";
        if (manifest.ManifestVersion != 1 || !SemanticVersion.IsValid(version) || version.Contains('-', StringComparison.Ordinal))
            throw new UpdateVerificationException("manifest_version_invalid", "A atualização não é uma versão estável suportada.");
        if (!string.Equals(manifest.Channel, "stable", StringComparison.OrdinalIgnoreCase))
            throw new UpdateVerificationException("channel_invalid", "O canal de atualização não é estável.");
        if (manifest.MinimumDatabaseSchema < 1 || manifest.MaximumDatabaseSchema < manifest.MinimumDatabaseSchema)
            throw new UpdateVerificationException("schema_range_invalid", "A faixa de compatibilidade do banco no manifesto é inválida.");
        if (manifest.Package is null)
            throw new UpdateVerificationException("package_missing", "O manifesto não contém o pacote de atualização.");
        var package = manifest.Package;
        if (string.IsNullOrWhiteSpace(package.FileName) || Path.GetFileName(package.FileName) != package.FileName || !package.FileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            throw new UpdateVerificationException("package_name_invalid", "O nome do pacote de atualização é inválido.");
        if (!Uri.TryCreate(package.DownloadUrl, UriKind.Absolute, out var download) || download.Scheme != Uri.UriSchemeHttps)
            throw new UpdateVerificationException("package_url_invalid", "O pacote de atualização não usa HTTPS.");
        if (package.SizeBytes is <= 0 or > 2L * 1024 * 1024 * 1024)
            throw new UpdateVerificationException("package_size_invalid", "O tamanho do pacote está fora do limite permitido.");
        if (string.IsNullOrWhiteSpace(package.Sha256) || package.Sha256.Length != 64 || !package.Sha256.All(Uri.IsHexDigit))
            throw new UpdateVerificationException("package_hash_invalid", "O hash SHA-256 do pacote no manifesto é inválido.");
        if ((manifest.Changelog?.Length ?? 0) > 100_000) throw new UpdateVerificationException("changelog_too_large", "O changelog do manifesto excede o limite permitido.");
    }
}
