using System.Drawing.Imaging;
using MultiScala.Data;

namespace MultiScala.Planner;

/// <summary>Imagem já convertida para JPEG (formato que o PDF embute diretamente), com o tamanho em pixels.</summary>
internal sealed record JpegImage(byte[] Bytes, int Width, int Height);

/// <summary>
/// Logo do programa (PNG transparente embutido no executável) e logo da empresa (guardado no banco em PNG reduzido,
/// preservando a transparência). Na tela as imagens são mostradas com transparência; no PDF, que é branco,
/// são achatadas sobre fundo branco em JPEG.
/// </summary>
internal static class Logos
{
    private const string CompanyLogoKey = "CompanyLogo";
    private static Image? _program;

    /// <summary>Logo do programa com transparência, para a tela.</summary>
    public static Image? ProgramImage()
    {
        if (_program is not null) return _program;
        using var stream = typeof(Logos).Assembly.GetManifestResourceStream("multiscala-logo.png");
        if (stream is null) return null;
        using var img = Image.FromStream(stream);
        return _program = Resize(img, 360);
    }

    private static Icon? _icon;

    /// <summary>Ícone do MultiScala para a barra de título das janelas.</summary>
    public static Icon? AppIcon()
    {
        if (_icon is not null) return _icon;
        using var stream = typeof(Logos).Assembly.GetManifestResourceStream("multiscala-planner.ico");
        return stream is null ? null : _icon = new Icon(stream);
    }

    /// <summary>Logo do programa para o PDF.</summary>
    public static JpegImage? Program() => ProgramImage() is { } img ? FlattenToJpeg(img) : null;

    /// <summary>Logo da empresa com transparência, para a tela (nulo se não houver).</summary>
    public static Image? CompanyImage(MultiScalaStore store)
    {
        var b64 = store.GetSetting(CompanyLogoKey);
        if (string.IsNullOrWhiteSpace(b64)) return null;
        try
        {
            using var ms = new MemoryStream(Convert.FromBase64String(b64));
            using var img = Image.FromStream(ms);
            return new Bitmap(img);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException) { return null; }
    }

    /// <summary>Logo da empresa para o PDF (nulo se não houver).</summary>
    public static JpegImage? Company(MultiScalaStore store)
    {
        using var img = CompanyImage(store);
        return img is null ? null : FlattenToJpeg(img);
    }

    /// <summary>Lê a imagem escolhida (PNG, JPG, BMP, GIF), reduz e guarda no banco em PNG (mantém a transparência).</summary>
    public static void SetCompany(MultiScalaStore store, string path)
    {
        using var img = Image.FromFile(path);
        using var small = Resize(img, 480);
        using var ms = new MemoryStream();
        small.Save(ms, ImageFormat.Png);
        store.SetSetting(CompanyLogoKey, Convert.ToBase64String(ms.ToArray()), audit: false);
        store.SetSetting("CompanyLogoChangedAt", DateTime.Now.ToString("O"), audit: true);
    }

    public static void RemoveCompany(MultiScalaStore store)
    {
        store.SetSetting(CompanyLogoKey, "", audit: false);
        store.SetSetting("CompanyLogoChangedAt", DateTime.Now.ToString("O") + " (removido)", audit: true);
    }

    /// <summary>Reduz mantendo a proporção e o canal de transparência.</summary>
    private static Bitmap Resize(Image source, int maxSide)
    {
        var scale = Math.Min(1.0, (double)maxSide / Math.Max(source.Width, source.Height));
        var w = Math.Max(1, (int)Math.Round(source.Width * scale));
        var h = Math.Max(1, (int)Math.Round(source.Height * scale));
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        g.DrawImage(source, 0, 0, w, h);
        return bmp;
    }

    /// <summary>Achata sobre branco (a página do PDF é branca) e codifica em JPEG.</summary>
    private static JpegImage FlattenToJpeg(Image source)
    {
        using var bmp = new Bitmap(source.Width, source.Height, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.White);
            g.DrawImage(source, 0, 0, source.Width, source.Height);
        }
        var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
        using var parameters = new EncoderParameters(1);
        parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 92L);
        using var ms = new MemoryStream();
        bmp.Save(ms, codec, parameters);
        return new JpegImage(ms.ToArray(), bmp.Width, bmp.Height);
    }
}
