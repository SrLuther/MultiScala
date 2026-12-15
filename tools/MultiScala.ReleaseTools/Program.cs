using System.Security.Cryptography;
using System.Text.Json;
using MultiScala.Infrastructure.Updates;

if (args.Length != 8 || args[0] != "create-manifest")
{
    Console.Error.WriteLine("Usage: create-manifest <package.zip> <version> <release-tag> <repo> <output-dir> <min-db-schema> <max-db-schema>");
    return 2;
}

var packagePath = Path.GetFullPath(args[1]);
var version = args[2];
var tag = args[3];
var repo = args[4];
var outputDirectory = Path.GetFullPath(args[5]);
if (!int.TryParse(args[6], out var minSchema) || minSchema < 1) throw new ArgumentException("Minimum database schema is invalid.");
if (!int.TryParse(args[7], out var maxSchema) || maxSchema < minSchema) throw new ArgumentException("Maximum database schema is invalid.");
if (!SemanticVersion.IsValid(version) || version.Contains('-', StringComparison.Ordinal) || tag != "v" + version) throw new ArgumentException("Release version and tag must be stable semantic versioning and match exactly.");
if (!File.Exists(packagePath)) throw new FileNotFoundException("The release package does not exist.", packagePath);

var privatePem = Environment.GetEnvironmentVariable("MULTISCALA_RELEASE_SIGNING_PRIVATE_KEY");
if (string.IsNullOrWhiteSpace(privatePem)) throw new InvalidOperationException("The protected MULTISCALA_RELEASE_SIGNING_PRIVATE_KEY secret is not configured.");
var publicPem = UpdateTrustAnchor.PublicKeyPem;
var file = new FileInfo(packagePath);
await using var packageStream = File.OpenRead(packagePath);
var packageHash = Convert.ToHexString(await SHA256.HashDataAsync(packageStream));
var manifest = new UpdateManifest(
    ManifestVersion: 1,
    Version: version,
    Channel: "stable",
    PublishedAtUtc: DateTimeOffset.UtcNow,
    MinimumDatabaseSchema: minSchema,
    MaximumDatabaseSchema: maxSchema,
    Package: new UpdatePackage(file.Name, $"https://github.com/{repo}/releases/download/{tag}/{Uri.EscapeDataString(file.Name)}", file.Length, packageHash),
    Changelog: await File.ReadAllTextAsync(Path.Combine(Environment.CurrentDirectory, "CHANGELOG.md")));
UpdateManifestVerifier.Validate(manifest);
var bytes = JsonSerializer.SerializeToUtf8Bytes(manifest, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true });
byte[] signature;
using (var signingKey = ECDsa.Create())
{
    signingKey.ImportFromPem(privatePem);
    using var trustedKey = ECDsa.Create();
    trustedKey.ImportFromPem(publicPem);
    var privatePublic = signingKey.ExportSubjectPublicKeyInfo();
    var trustedPublic = trustedKey.ExportSubjectPublicKeyInfo();
    if (!CryptographicOperations.FixedTimeEquals(privatePublic, trustedPublic)) throw new InvalidOperationException("The configured signing key does not match the embedded trusted public key.");
    signature = signingKey.SignData(bytes, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
    if (!trustedKey.VerifyData(bytes, signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)) throw new CryptographicException("Detached manifest signature verification failed.");
}
Directory.CreateDirectory(outputDirectory);
await File.WriteAllBytesAsync(Path.Combine(outputDirectory, "multiscala-update.json"), bytes);
await File.WriteAllBytesAsync(Path.Combine(outputDirectory, "multiscala-update.sig"), signature);
Console.WriteLine($"Signed stable update manifest for {version}; package {file.Length} bytes, SHA-256 {packageHash}.");
return 0;
