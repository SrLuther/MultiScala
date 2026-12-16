using MultiScala.Planner.Pages;

namespace MultiScala.Planner;

internal sealed class MainForm : Form
{
    private readonly AppState _app;
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill, Font = Ui.Normal };
    private readonly List<PageBase> _pages = [];

    private readonly int _startTab;

    public MainForm(AppState app, int startTab = -1)
    {
        _app = app;
        _startTab = startTab;
        Text = "MultiScala";
        Icon = Logos.AppIcon() ?? Icon;
        Font = Ui.Normal;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1000, 640);
        Size = new Size(1360, 820);

        AddTab("Painel de pendências", new DashboardPage(app));
        AddTab("Regras do sistema", new SystemRulesPage(app));
        AddTab("Políticas da empresa", new PoliciesPage(app));
        AddTab("Setores e colaboradores", new PeoplePage(app));
        AddTab("Turnos e grupos", new ShiftsGroupsPage(app));
        AddTab("Gerar escala", new GeneratePage(app));

        var bar = new StatusStrip { Dock = DockStyle.Bottom, SizingGrip = true };
        bar.Items.Add(new ToolStripStatusLabel($"MultiScala {AppState.Version}") { BorderSides = ToolStripStatusLabelBorderSides.Right });
        bar.Items.Add(new ToolStripStatusLabel("Banco de dados: " + app.Store.DatabasePath) { Spring = true, TextAlign = ContentAlignment.MiddleLeft });
        bar.Items.Add(new ToolStripStatusLabel("Desenvolvido por Luciano Santos Costa") { BorderSides = ToolStripStatusLabelBorderSides.Left });

        Controls.Add(_tabs);
        Controls.Add(new BrandHeader(app));
        Controls.Add(bar);

        _tabs.SelectedIndexChanged += (_, _) => Ui.Safe(() => { var p = _pages[_tabs.SelectedIndex]; p.Reload(); BeginInvoke(p.ResetScroll); });
        app.NavigateRequested += NavigateTo;
        Shown += (_, _) => Ui.Safe(OnShown);
    }

    private void AddTab(string title, PageBase page)
    {
        var tab = new TabPage(title) { Padding = new Padding(0), BackColor = Color.White };
        tab.Controls.Add(page);
        _tabs.TabPages.Add(tab);
        _pages.Add(page);
    }

    private void OnShown()
    {
        _pages[0].Reload();
        if (_startTab is >= 1 and <= 5) _tabs.SelectedIndex = _startTab;
        if (_app.Store.ListSectors().Count == 0 && _app.Store.GetSetting("WizardDone") != "1")
            Wizard.Show(this, _app);
    }

    private void NavigateTo(string target)
    {
        var index = target switch
        {
            "painel" => 0,
            "regras-sistema" => 1,
            "politicas" => 2,
            "setores" or "colaboradores" => 3,
            "turnos-grupos" => 4,
            "gerar" => 5,
            _ => 0
        };
        if (_tabs.SelectedIndex == index) _pages[index].Reload();
        else _tabs.SelectedIndex = index;
    }
}
