using MultiScala.Data;
using MultiScala.Scheduling;

namespace MultiScala.Planner;

/// <summary>
/// Ajuste inicial: antes da primeira escala, o administrador informa como foram os últimos dias do mês anterior
/// (trabalho, folga, retroativa, férias...). Só vale enquanto o mês anterior não tiver escala publicada no programa.
/// </summary>
internal sealed class InitialAdjustDialog : Form
{
    private const string Blank = "—";

    private static readonly (string Text, InitialDayKind? Kind, Color Back)[] Options =
    [
        (Blank, null, Color.White),
        ("Trabalho", InitialDayKind.Trabalho, Color.FromArgb(214, 240, 218)),
        ("Folga", InitialDayKind.Folga, Color.FromArgb(232, 170, 170)),
        ("Retroativa", InitialDayKind.FolgaRetroativa, Color.FromArgb(252, 214, 214)),
        ("Férias", InitialDayKind.Ferias, ScheduleStyle.Ausencia),
        ("Licença", InitialDayKind.Licenca, ScheduleStyle.Ausencia),
        ("Afastamento", InitialDayKind.Afastamento, ScheduleStyle.Ausencia),
        ("Ausência especial", InitialDayKind.AusenciaEspecial, ScheduleStyle.Ausencia),
    ];

    private readonly AppState _app;
    private readonly DateOnly _from, _to;
    private readonly List<DateOnly> _days;
    private readonly DataGridView _grid = Ui.Grid(readOnly: false);

    public InitialAdjustDialog(AppState app)
    {
        _app = app;
        (_from, _to) = ScheduleRequestBuilder.InitialRange(app.Year, app.Month);
        _days = Enumerable.Range(0, _to.DayNumber - _from.DayNumber + 1).Select(i => _from.AddDays(i)).ToList();
        var prev = new DateOnly(app.Year, app.Month, 1).AddMonths(-1);
        var horizonStart = ScheduleHorizon.For(app.Year, app.Month).Start;

        Text = $"Ajuste inicial — últimos dias de {AppState.MonthLabelOf(prev.Year, prev.Month)}";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(Math.Min(1560, 300 + 98 * _days.Count), 620);
        MinimumSize = new Size(760, 420);
        MinimizeBox = false;
        ShowInTaskbar = false;
        Font = Ui.Normal;
        Icon = Logos.AppIcon() ?? Icon;

        var help = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = false,
            Height = 118,
            Padding = new Padding(10, 8, 10, 4),
            BackColor = Ui.HelpBack,
            Text =
                $"O programa ainda não tem a escala de {AppState.MonthLabelOf(prev.Year, prev.Month)}. Informe como foram (ou como já estão definidos) estes dias, " +
                $"para a escala de {app.MonthLabel} continuar a partir da realidade e você não precisar mexer nela depois.\n\n" +
                $"• De {horizonStart:dd/MM} a {_to:dd/MM}: aparecem na primeira semana da nova escala e ficam exatamente como você informar.\n" +
                $"• De {_from:dd/MM} a {horizonStart.AddDays(-1):dd/MM}: servem para o programa saber quantos dias seguidos cada pessoa já trabalhou e qual equipe fez o último domingo.\n" +
                "• Deixe \"—\" quando não souber: o programa decide esse dia. Vale só para a primeira escala; depois, a escala publicada de cada mês assume esse papel.",
        };

        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        _grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _grid.MultiSelect = true;
        _grid.EditMode = DataGridViewEditMode.EditOnEnter;
        _grid.ColumnHeadersHeight = 40;
        _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Setor", Width = 110, ReadOnly = true, Frozen = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Colaborador", Width = 150, ReadOnly = true, Frozen = true });
        foreach (var d in _days)
        {
            var col = new DataGridViewComboBoxColumn
            {
                HeaderText = $"{AppState.DayAbbr(d.DayOfWeek)}\n{d:dd/MM}",
                Width = 98,
                Tag = d,
                FlatStyle = FlatStyle.Flat,
                DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing,
            };
            col.Items.AddRange(Options.Select(o => (object)o.Text).ToArray());
            col.HeaderCell.Style.BackColor = d.DayOfWeek == DayOfWeek.Sunday ? ScheduleStyle.DomingoCabecalho : d < horizonStart ? ScheduleStyle.ForaDoMes : Color.Empty;
            _grid.Columns.Add(col);
        }
        _grid.EnableHeadersVisualStyles = false;
        _grid.CellValueChanged += (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex >= 2) PaintCell(_grid.Rows[e.RowIndex].Cells[e.ColumnIndex]); };
        _grid.CurrentCellDirtyStateChanged += (_, _) => { if (_grid.IsCurrentCellDirty) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        _grid.DataError += (_, e) => e.ThrowException = false;
        _grid.KeyDown += GridKeyDown;

        var sectors = app.Store.ListSectors().ToDictionary(s => s.Id, s => s.Name);
        var saved = app.Store.ListInitialDays(_from, _to).ToDictionary(d => (d.EmployeeId, d.Date), d => d.Kind);
        foreach (var e in app.Store.ListEmployees(activeOnly: true).OrderBy(e => sectors.GetValueOrDefault(e.SectorId)).ThenBy(e => e.Name))
        {
            var i = _grid.Rows.Add();
            var row = _grid.Rows[i];
            row.Tag = e.Id;
            row.Cells[0].Value = sectors.GetValueOrDefault(e.SectorId, "");
            row.Cells[1].Value = e.Name;
            for (var c = 0; c < _days.Count; c++)
            {
                var cell = row.Cells[c + 2];
                cell.Value = saved.TryGetValue((e.Id, _days[c]), out var k) ? Options.First(o => o.Kind == k).Text : Blank;
                PaintCell(cell);
            }
        }

        var fillWork = Ui.Btn("Dias vazios = Trabalho", () => FillBlanks("Trabalho"));
        var setSel = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Margin = new Padding(12, 5, 4, 0) };
        setSel.Items.AddRange(Options.Select(o => (object)o.Text).ToArray());
        setSel.SelectedIndex = 1;
        var applySel = Ui.Btn("Aplicar às células selecionadas", () => SetSelected((string)setSel.SelectedItem!));
        var clear = Ui.Btn("Limpar tudo", () => { if (Ui.Confirm("Apagar tudo o que foi informado nesta tela?")) SetAll(Blank); });
        var tools = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6, 6, 6, 2) };
        tools.Controls.AddRange([fillWork, Ui.Lbl("  Marcar como:"), setSel, applySel, clear,
            Ui.Lbl("  Dica: selecione várias células com Shift ou Ctrl; Delete limpa.")]);

        var ok = new Button { Text = "Salvar ajuste inicial", AutoSize = true, Padding = new Padding(8, 2, 8, 2) };
        ok.Click += (_, _) => Save();
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(8) };
        buttons.Controls.AddRange([cancel, ok]);

        var gridHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6, 0, 6, 0) };
        gridHost.Controls.Add(_grid);
        _grid.Dock = DockStyle.Fill;
        Controls.Add(gridHost);
        Controls.Add(tools);
        Controls.Add(help);
        Controls.Add(buttons);
        CancelButton = cancel;
    }

    private static void PaintCell(DataGridViewCell cell)
    {
        var opt = Options.FirstOrDefault(o => o.Text == cell.Value as string);
        cell.Style.BackColor = opt.Text is null ? Color.White : opt.Back;
        cell.Style.SelectionBackColor = ControlPaint.Dark(cell.Style.BackColor, 0.1f);
        cell.Style.SelectionForeColor = Color.Black;
    }

    private IEnumerable<DataGridViewCell> DayCells() =>
        _grid.Rows.Cast<DataGridViewRow>().SelectMany(r => r.Cells.Cast<DataGridViewCell>().Where(c => c.ColumnIndex >= 2));

    private void SetCells(IEnumerable<DataGridViewCell> cells, string value)
    {
        _grid.EndEdit();
        foreach (var c in cells.ToList()) { c.Value = value; PaintCell(c); }
    }

    private void FillBlanks(string value) => SetCells(DayCells().Where(c => (c.Value as string ?? Blank) == Blank), value);
    private void SetAll(string value) => SetCells(DayCells(), value);
    private void SetSelected(string value) => SetCells(_grid.SelectedCells.Cast<DataGridViewCell>().Where(c => c.ColumnIndex >= 2), value);

    private void GridKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Delete or Keys.Back && !_grid.IsCurrentCellInEditMode)
        {
            SetSelected(Blank);
            e.Handled = true;
        }
    }

    private void Save()
    {
        _grid.EndEdit();
        var days = new List<InitialDayRow>();
        foreach (DataGridViewRow r in _grid.Rows)
            for (var c = 0; c < _days.Count; c++)
                if (Options.FirstOrDefault(o => o.Text == r.Cells[c + 2].Value as string).Kind is { } k)
                    days.Add(new InitialDayRow((long)r.Tag!, _days[c], k));

        // Conferência simples: mais de 7 dias de trabalho seguidos informados é quase sempre engano de digitação.
        var longRuns = _grid.Rows.Cast<DataGridViewRow>().Where(r =>
        {
            int run = 0, max = 0;
            for (var c = 0; c < _days.Count; c++) { run = r.Cells[c + 2].Value as string == "Trabalho" ? run + 1 : 0; max = Math.Max(max, run); }
            return max > 7;
        }).Select(r => (string)r.Cells[1].Value!).ToList();
        if (longRuns.Count > 0 && !Ui.Confirm($"Mais de 7 dias seguidos de trabalho informados para: {string.Join(", ", longRuns)}.\n\nEstá correto? (Sim salva assim mesmo.)")) return;

        _app.Store.SaveInitialDays(_from, _to, days);
        _app.NotifyDataChanged();
        DialogResult = DialogResult.OK;
        Close();
    }

    /// <summary>Quantos dias já foram informados no ajuste inicial do mês selecionado.</summary>
    public static int CountInformed(AppState app)
    {
        var (from, to) = ScheduleRequestBuilder.InitialRange(app.Year, app.Month);
        return app.Store.ListInitialDays(from, to).Count;
    }

    /// <summary>Captura da janela para conferência visual (opção técnica --captura-ajuste).</summary>
    internal static void CaptureToPng(AppState app, string path)
    {
        using var dlg = new InitialAdjustDialog(app) { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
        dlg.Show();
        Application.DoEvents();
        using var bmp = new Bitmap(dlg.Width, dlg.Height);
        dlg.DrawToBitmap(bmp, new Rectangle(Point.Empty, dlg.Size));
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        dlg.Close();
    }
}
