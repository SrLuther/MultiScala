using QRCoder;

namespace MultiScala.Infrastructure.Network;

/// <summary>Generates local PNG QR codes offline; it never sends the URL to a remote QR service.</summary>
public static class QrCodeService
{
    public static byte[] CreatePng(string publicUrl, int pixelsPerModule = 8)
    {
        if (pixelsPerModule is < 2 or > 32) throw new ArgumentOutOfRangeException(nameof(pixelsPerModule));
        if (!Uri.TryCreate(publicUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || uri.UserInfo.Length != 0 || string.IsNullOrWhiteSpace(uri.Host))
            throw new ArgumentException("O endereço público deve ser uma URL HTTP/HTTPS absoluta sem credenciais.", nameof(publicUrl));
        if (publicUrl.Length > 1200) throw new ArgumentException("O endereço público excede o limite suportado para QR Code.", nameof(publicUrl));
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(uri.AbsoluteUri, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data);
        return png.GetGraphic(pixelsPerModule, drawQuietZones: true);
    }
}
