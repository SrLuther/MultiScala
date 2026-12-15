using System.Reflection;
using System.Security.Cryptography;

namespace MultiScala.Infrastructure.Updates;

/// <summary>Publisher trust anchor embedded into the infrastructure assembly at build time.</summary>
public static class UpdateTrustAnchor
{
    public static string PublicKeyPem
    {
        get
        {
            using var stream = typeof(UpdateTrustAnchor).Assembly.GetManifestResourceStream("MultiScala.Infrastructure.Assets.update-trust-public.pem")
                ?? throw new UpdateVerificationException("trust_key_not_provisioned", "A chave pública confiável não foi incluída nesta compilação.");
            using var reader = new StreamReader(stream);
            var pem = reader.ReadToEnd();
            try
            {
                using var key = ECDsa.Create();
                key.ImportFromPem(pem);
                return pem;
            }
            catch (Exception ex) { throw new UpdateVerificationException("trust_key_not_provisioned", "A chave pública confiável não foi configurada para esta versão.", ex); }
        }
    }
}
