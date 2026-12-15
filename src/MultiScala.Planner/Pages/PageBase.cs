namespace MultiScala.Planner.Pages;

internal abstract class PageBase : UserControl
{
    protected PageBase(AppState app)
    {
        App = app;
        Dock = DockStyle.Fill;
        Font = Ui.Normal;
        Padding = new Padding(10);
        BackColor = Color.White;
    }

    protected AppState App { get; }

    /// <summary>Relê o banco e redesenha a aba.</summary>
    public abstract void Reload();

    private Panel? _scrollHost;

    /// <summary>Volta ao topo as páginas roláveis.</summary>
    public void ResetScroll() { if (_scrollHost is { } h) h.AutoScrollPosition = new Point(0, 0); }

    protected static Label Heading(string text) => new() { Text = text, Font = Ui.Title, AutoSize = true, Margin = new Padding(0, 0, 0, 6) };

    protected static Label Explain(string text, int width = 900) => new() { Text = text, AutoSize = true, MaximumSize = new Size(width, 0), ForeColor = Color.FromArgb(70, 70, 70), Margin = new Padding(0, 0, 0, 8) };

    /// <summary>Painel rolável com seções empilhadas.</summary>
    protected Panel ScrollHost(params Control[] sections)
    {
        var host = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        _scrollHost = host;
        // Dock.Top empilha de baixo para cima na ordem inversa dos controles
        for (var i = sections.Length - 1; i >= 0; i--) host.Controls.Add(sections[i]);
        return host;
    }
}
