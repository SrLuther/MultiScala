namespace MultiScala.Planner.Pages;

internal sealed class DashboardPage : PageBase
{
    private readonly FlowLayoutPanel _list = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
    private readonly Label _next = new() { AutoSize = true, Font = Ui.Bold, ForeColor = Color.FromArgb(0, 90, 160), Dock = DockStyle.Top, Padding = new Padding(0, 0, 0, 8) };

    public DashboardPage(AppState app) : base(app)
    {
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = false };
        top.Controls.Add(new MonthPicker(app));
        top.Controls.Add(Ui.Btn("Guia de primeiros passos", () => Wizard.Show(FindForm(), App)));
        var head = Heading("Painel de pendências");
        head.Dock = DockStyle.Top;
        var help = Explain("Aqui aparece tudo o que precisa de atenção antes de gerar a escala do mês escolhido. Resolva de cima para baixo.");
        help.Dock = DockStyle.Top;
        Controls.Add(_list);
        Controls.Add(_next);
        Controls.Add(top);
        Controls.Add(help);
        Controls.Add(head);
        app.MonthChanged += Reload;
        _list.SizeChanged += (_, _) => Relayout();
    }

    private void Relayout()
    {
        foreach (Control c in _list.Controls) c.Width = Math.Max(300, _list.ClientSize.Width - 24);
    }

    public override void Reload()
    {
        var items = PendingService.Compute(App);
        _list.SuspendLayout();
        _list.Controls.Clear();
        var firstRequired = items.FirstOrDefault(i => i.Level == PendingLevel.Obrigatoria);
        _next.Text = firstRequired is null ? "Nada obrigatório pendente." : "Próximo passo: " + firstRequired.Text;
        foreach (var level in new[] { PendingLevel.Obrigatoria, PendingLevel.Aviso, PendingLevel.Informacao })
            foreach (var item in items.Where(i => i.Level == level))
                _list.Controls.Add(MakeRow(item));
        _list.ResumeLayout();
        Relayout();
    }

    private Control MakeRow(PendingItem item)
    {
        var color = item.Level switch { PendingLevel.Obrigatoria => Color.FromArgb(255, 235, 235), PendingLevel.Aviso => Color.FromArgb(255, 247, 220), _ => Color.FromArgb(235, 242, 250) };
        var tag = item.Level switch { PendingLevel.Obrigatoria => "Obrigatório", PendingLevel.Aviso => "Atenção", _ => "Informação" };
        var row = new TableLayoutPanel { ColumnCount = 3, RowCount = 1, Height = 46, BackColor = color, Margin = new Padding(0, 0, 0, 4), Padding = new Padding(8, 4, 8, 4) };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        row.Controls.Add(new Label { Text = tag, Font = Ui.Bold, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        row.Controls.Add(new Label { Text = item.Text, AutoSize = true, Anchor = AnchorStyles.Left }, 1, 0);
        var go = Ui.Btn("Ir para a aba", () => App.GoTo(item.Target));
        go.MinimumSize = new Size(120, 0); // tamanho automático: altura acompanha a fonte (o texto não fica cortado)
        go.Anchor = AnchorStyles.Right;
        row.Controls.Add(go, 2, 0);
        return row;
    }
}

/// <summary>Guia de primeiros passos: conduz pelas abas na ordem certa.</summary>
internal static class Wizard
{
    private static readonly (string Title, string Text, string Target)[] Steps =
    [
        ("1. Políticas da empresa", "Informe o nome da empresa, revise as políticas e marque os feriados do ano (equipe reduzida ou sem expediente).", "politicas"),
        ("2. Setores e colaboradores", "Cadastre os setores (quantas pessoas trabalham no domingo) e as pessoas de cada um, com grupo, equipe de domingo e dia da folga retroativa.", "setores"),
        ("3. Turnos e grupos", "Crie os turnos de cada setor com a cobertura mínima, os grupos de trabalho, as equipes de domingo e a disposição dos grupos no mês.", "turnos-grupos"),
        ("4. Gerar escala", "Escolha o mês, gere o rascunho, confira, valide e publique.", "gerar")
    ];

    public static void Show(IWin32Window? owner, AppState app)
    {
        var step = 0;
        using var dlg = new Form
        {
            Text = "Primeiros passos",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(560, 250),
            Font = Ui.Normal
        };
        var title = new Label { Font = Ui.Title, AutoSize = true, Location = new Point(16, 14) };
        var text = new Label { AutoSize = false, Location = new Point(16, 56), Size = new Size(528, 100) };
        var intro = new Label { AutoSize = false, Location = new Point(16, 160), Size = new Size(528, 36), ForeColor = Color.FromArgb(90, 90, 90), Text = "O MultiScala monta a escala mensal respeitando as regras que você configurar. Siga os passos na ordem." };
        var open = new Button { Text = "Abrir esta aba", Location = new Point(16, 206), Size = new Size(130, 30) };
        var prev = new Button { Text = "Anterior", Location = new Point(300, 206), Size = new Size(80, 30) };
        var next = new Button { Text = "Próximo", Location = new Point(386, 206), Size = new Size(80, 30) };
        var close = new Button { Text = "Fechar", Location = new Point(472, 206), Size = new Size(72, 30), DialogResult = DialogResult.Cancel };
        void Draw()
        {
            title.Text = Steps[step].Title;
            text.Text = Steps[step].Text;
            prev.Enabled = step > 0;
            next.Enabled = step < Steps.Length - 1;
        }
        open.Click += (_, _) => { app.GoTo(Steps[step].Target); dlg.Close(); };
        prev.Click += (_, _) => { step--; Draw(); };
        next.Click += (_, _) => { step++; Draw(); };
        dlg.Controls.AddRange([title, text, intro, open, prev, next, close]);
        dlg.CancelButton = close;
        Draw();
        dlg.ShowDialog(owner);
        app.Store.SetSetting("WizardDone", "1", audit: false);
    }
}
