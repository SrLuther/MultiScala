namespace MultiScala.Planner;

/// <summary>
/// Faixa no topo da janela com as duas marcas: o logo do MultiScala à esquerda e, à direita,
/// a área do logo da empresa (clique para inserir ou trocar; também configurável em "Políticas da empresa").
/// </summary>
internal sealed class BrandHeader : Panel
{
    private static readonly Color Back = Color.FromArgb(12, 22, 44);
    private readonly AppState _app;
    private readonly PictureBox _companyLogo = new()
    {
        Dock = DockStyle.Right,
        Width = 170,
        SizeMode = PictureBoxSizeMode.Zoom,
        BackColor = Back,
        Cursor = Cursors.Hand,
        Margin = new Padding(0)
    };
    private readonly Label _companyName = new() { AutoSize = false, Dock = DockStyle.Fill, ForeColor = Color.White, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 13f, FontStyle.Bold) };
    private readonly ToolTip _tip = new();

    public BrandHeader(AppState app)
    {
        _app = app;
        Dock = DockStyle.Top;
        Height = 64;
        BackColor = Back;
        Padding = new Padding(8, 6, 10, 6);

        var programLogo = new PictureBox { Dock = DockStyle.Left, Width = 84, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Back, Image = Logos.ProgramImage() };
        _tip.SetToolTip(programLogo, "MultiScala");
        var gap = new Panel { Dock = DockStyle.Left, Width = 12, BackColor = Back };
        var rightGap = new Panel { Dock = DockStyle.Right, Width = 4, BackColor = Back };

        _companyLogo.Paint += PaintPlaceholder;
        _companyLogo.Click += (_, _) => Ui.Safe(ChooseLogo);
        _tip.SetToolTip(_companyLogo, "Logo da empresa — clique para inserir ou trocar");

        Controls.Add(_companyName);
        Controls.Add(rightGap);
        Controls.Add(_companyLogo);
        Controls.Add(gap);
        Controls.Add(programLogo);

        app.BrandingChanged += UpdateBrand;
        UpdateBrand();
    }

    private void UpdateBrand()
    {
        var name = _app.Store.CompanyName;
        _companyName.Text = string.IsNullOrWhiteSpace(name) ? "Escala de folgas" : name + "  ·  Escala de folgas";
        var old = _companyLogo.Image;
        _companyLogo.Image = Logos.CompanyImage(_app.Store);
        old?.Dispose();
        _companyLogo.Invalidate();
    }

    /// <summary>Sem logo cadastrado: mostra a área reservada, com borda tracejada e o convite para inserir.</summary>
    private void PaintPlaceholder(object? sender, PaintEventArgs e)
    {
        if (_companyLogo.Image is not null) return;
        var r = _companyLogo.ClientRectangle;
        using var pen = new Pen(Color.FromArgb(120, 135, 160), 1.5f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
        e.Graphics.DrawRectangle(pen, 2, 2, r.Width - 5, r.Height - 5);
        TextRenderer.DrawText(e.Graphics, "Logo da empresa\nclique para inserir", Ui.Small, r, Color.FromArgb(185, 195, 210),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
    }

    private void ChooseLogo()
    {
        using var dlg = new OpenFileDialog { Title = "Escolher o logo da empresa", Filter = "Imagens (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif" };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        try { Logos.SetCompany(_app.Store, dlg.FileName); }
        catch (Exception ex) when (ex is OutOfMemoryException or ArgumentException or IOException or System.Runtime.InteropServices.ExternalException)
        {
            Ui.Warn("Não foi possível ler essa imagem. Use um arquivo PNG ou JPG.");
            return;
        }
        _app.NotifyBrandingChanged();
    }
}
