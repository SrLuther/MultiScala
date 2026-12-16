using System.Drawing.Imaging;
using MultiScala.Data;

namespace MultiScala.Planner;

/// <summary>Imagem já convertida para JPEG (formato que o PDF embute diretamente), com o tamanho em pixels.</summary>
internal sealed record JpegImage(byte[] Bytes, int Width, int Height);

/// <summary>Logo do programa (embutido no executável) e logo da empresa (guardado no banco, em JPEG reduzido).</summary>
internal static class Logos
{
    private const string CompanyLogoKey = "CompanyLogo";
    private static JpegImage? _program;

    public static JpegImage? Program()
    {
        if (_program is not null) return _program;
        using var stream = typeof(Logos).Assembly.GetManifestResourceStream("multiscala-logo.png");
        if (stream is null) return null;
        using var img = Image.FromStream(stream);
        return _program = ToJpeg(img, 360);
    }

    public static JpegImage? Company(MultiScalaStore store)
    {
        var b64 = store.GetSetting(CompanyLogoKey);
        if (string.IsNullOrWhiteSpace(b64)) return null;
        try
        {
            var bytes = Convert.FromBase64String(b64);
            using var ms = new MemoryStream(bytes);
            using var img = Image.FromStream(ms);
            return new JpegImage(bytes, img.Width, img.Height);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException) { return null; }
    }

    /// <summary>Lê a imagem escolhida (PNG, JPG, BMP, GIF), reduz e guarda no banco. Fundo transparente vira branco.</summary>
    public static void SetCompany(MultiScalaStore store, string path)
    {
        using var img = Image.FromFile(path);
        var jpeg = ToJpeg(img, 480);
        store.SetSetting(CompanyLogoKey, Convert.ToBase64String(jpeg.Bytes), audit: false);
        store.SetSetting("CompanyLogoChangedAt", DateTime.Now.ToString("O"), audit: true);
    }

    public static void RemoveCompany(MultiScalaStore store)
    {
        store.SetSetting(CompanyLogoKey, "", audit: false);
        store.SetSetting("CompanyLogoChangedAt", DateTime.Now.ToString("O") + " (removido)", audit: true);
    }

    public static Image? ToBitmap(JpegImage? jpeg) => jpeg is null ? null : Image.FromStream(new MemoryStream(jpeg.Bytes));

    private static JpegImage ToJpeg(Image source, int maxSide)
    {
        var scale = Math.Min(1.0, (double)maxSide / Math.Max(source.Width, source.Height));
        var w = Math.Max(1, (int)Math.Round(source.Width * scale));
        var h = Math.Max(1, (int)Math.Round(source.Height * scale));
        using var bmp = new Bitmap(w, h);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.White);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(source, 0, 0, w, h);
        }
        var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
        using var parameters = new EncoderParameters(1);
        parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L);
        using var ms = new MemoryStream();
        bmp.Save(ms, codec, parameters);
        return new JpegImage(ms.ToArray(), w, h);
    }
}
