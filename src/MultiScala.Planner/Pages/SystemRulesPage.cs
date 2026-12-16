using MultiScala.Scheduling;

namespace MultiScala.Planner.Pages;

internal sealed class SystemRulesPage : PageBase
{
    public const string LegalNotice = "O MultiScala garante o cumprimento das regras configuradas; ele não conhece a legislação, CCT/ACT ou normas municipais e não certifica conformidade trabalhista. Cabe à empresa configurar as políticas conforme as normas aplicáveis.";

    public SystemRulesPage(AppState app) : base(app)
    {
        var head = Heading("Regras do sistema");
        head.Dock = DockStyle.Top;
        var help = Explain("Estas regras são fixas: valem sempre, em todas as escalas, e não aceitam exceção. Se uma escala não puder cumpri-las, o programa avisa e não deixa publicar.");
        help.Dock = DockStyle.Top;

        var legal = new Label
        {
            Text = LegalNotice,
            Dock = DockStyle.Bottom,
            AutoSize = false,
            Height = 62,
            Padding = new Padding(10, 8, 10, 8),
            BackColor = Color.FromArgb(255, 247, 220),
            Font = Ui.Bold
        };

        var grid = Ui.Grid();
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Regra", FillWeight = 28 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "O que garante", FillWeight = 72 });
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        foreach (var r in RuleCatalog.All.Where(r => r.Level == RuleLevel.Sistema).OrderBy(r => r.Code))
            grid.Rows.Add(r.Title, r.Description);
        grid.ClearSelection();

        Controls.Add(grid);
        Controls.Add(legal);
        Controls.Add(help);
        Controls.Add(head);
    }

    public override void Reload() { }
}
