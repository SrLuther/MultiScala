using System.Globalization;
using System.Text;
using MultiScala.Data;
using MultiScala.Scheduling;
using MultiScala.Validation;

namespace MultiScala.Planner.Pages;

internal sealed record DiagItem(DiagnosticSeverity Severity, string RuleCode, RuleLevel Level, string Message, string? EmployeeId, DateOnly? Date, string? SectorId,
    string? Suggestion, string? ConfigTarget, bool Authorized);

internal sealed class GeneratePage : PageBase
{
    private const int DefaultTimeLimit = 10; // por setor (meta proposta; pendência 12.3)

    private readonly Button _initial, _generate, _retry, _simulate, _validate, _publish, _pdf, _reopen, _cancel;
    private readonly ProgressBar _progress = new() { Style = ProgressBarStyle.Marquee, Width = 120, Visible = false, MarqueeAnimationSpeed = 30, Margin = new Padding(8, 8, 0, 0) };
    private readonly Label _status = new() { AutoSize = true, Font = Ui.Bold, Margin = new Padding(0, 6, 0, 6) };
    private readonly Label _banner = new() { Dock = DockStyle.Top, AutoSize = false, Height = 52, Padding = new Padding(10, 6, 10, 6), Visible = false };
    private readonly DataGridView _grid = Ui.Grid();
    private readonly DataGridView _diagGrid = Ui.Grid();
    private readonly Button _goConfig, _authorize;
    private readonly System.Windows.Forms.Timer _flash = new() { Interval = 8000 };
    private readonly ContextMenuStrip _menu = new();
    private readonly ComboBox _sectorPick = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180, Margin = new Padding(0, 4, 12, 0) };
    private bool _fillingSectors;

    private List<ScheduledCell> _cells = [];
    private Dictionary<(string, DateOnly), ScheduledCell> _map = [];
    private ScheduleRow? _header;
    private List<DiagItem> _diags = [];
    private readonly HashSet<(string, DateOnly)> _highlight = [];
    private List<AbsenceRow> _absences = [];
    private Dictionary<string, string> _names = [];
    private CancellationTokenSource? _cts;
    private bool _busy;
    private int _lastTimeLimit = DefaultTimeLimit;
    private (string Emp, DateOnly Date)? _menuTarget;

    private bool Published => _header?.Status == ScheduleStatus.Publicada;

    public GeneratePage(AppState app) : base(app)
    {
        _initial = Ui.Btn("Ajuste inicial", () => OpenInitialAdjust());
        _generate = Ui.Btn("Gerar rascunho", () => GenerateAsync(DefaultTimeLimit));
        _retry = Ui.Btn("Tentar por mais tempo", () => GenerateAsync(Math.Min(300, Math.Max(60, _lastTimeLimit * 4))));
        _simulate = Ui.Btn("Simular ajuste", SimulateAsync);
        _validate = Ui.Btn("Validar", () => _ = ValidateAsync(false));
        _publish = Ui.Btn("Publicar", PublishAsync);
        _pdf = Ui.Btn("Exportar PDF", ExportPdf);
        _reopen = Ui.Btn("Reabrir para edição", Reopen);
        _cancel = Ui.Btn("Cancelar cálculo", () => _cts?.Cancel());
        _retry.Visible = false;
        _cancel.Visible = false;

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
        var sectorLabel = Ui.Lbl("Setor:");
        sectorLabel.Margin = new Padding(8, 8, 2, 0);
        _sectorPick.SelectedIndexChanged += (_, _) => { if (!_fillingSectors) RenderGrid(); };
        bar.Controls.AddRange([new MonthPicker(app), sectorLabel, _sectorPick, _initial, _generate, _retry, _simulate, _validate, _publish, _pdf, _reopen, _cancel, _progress]);
        bar.Controls.Cast<Control>().Skip(3).ToList().ForEach(c => c.Margin = new Padding(0, 0, 6, 4));

        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        _grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _grid.AllowUserToResizeColumns = false;
        _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        _grid.ColumnHeadersHeight = 40;
        _grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
        _grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        _grid.CellMouseClick += GridClick;
        _grid.CellPainting += GridPaint;
        _grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

        _menu.Items.Add("Trabalhar", null, (_, _) => Edit(DayKind.Trabalho));
        _menu.Items.Add("Folgar", null, (_, _) => Edit(DayKind.Folga));
        _menu.Items.Add("Desfazer fixação", null, (_, _) => Unpin());

        var legend = BuildLegend();

        _diagGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tipo", FillWeight = 8 });
        _diagGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Regra", FillWeight = 17 });
        _diagGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "O que aconteceu", FillWeight = 38 });
        _diagGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Quem / quando", FillWeight = 16 });
        _diagGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Como resolver", FillWeight = 21 });
        _diagGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        _diagGrid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) GoToConfig(); };
        _goConfig = Ui.Btn("Ir para configuração", GoToConfig);
        _authorize = Ui.Btn("Autorizar exceção pontual", AuthorizeAsync);
        var diagBar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, 4, 0, 0) };
        diagBar.Controls.AddRange([_goConfig, _authorize, Ui.Lbl("Selecione um item da lista para agir sobre ele.")]);
        var diagPanel = new Panel { Dock = DockStyle.Fill };
        diagPanel.Controls.Add(_diagGrid);
        diagPanel.Controls.Add(diagBar);
        diagPanel.Controls.Add(new Label { Text = "Avisos e problemas", Font = Ui.Bold, Dock = DockStyle.Top, AutoSize = true });

        var gridPanel = new Panel { Dock = DockStyle.Fill };
        gridPanel.Controls.Add(_grid);
        gridPanel.Controls.Add(legend);

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
        split.Panel1.Controls.Add(gridPanel);
        split.Panel2.Controls.Add(diagPanel);
        split.HandleCreated += (_, _) => { try { split.SplitterDistance = Math.Max(120, (int)(split.Height * 0.62)); } catch (InvalidOperationException) { /* janela pequena */ } };

        Controls.Add(split);
        Controls.Add(_banner);
        _status.Dock = DockStyle.Top;
        Controls.Add(_status);
        Controls.Add(bar);

        _flash.Tick += (_, _) => { _flash.Stop(); _highlight.Clear(); RenderGrid(); };
        app.MonthChanged += () => { if (Visible) Reload(); };
        app.DataChanged += () => { if (Visible) Reload(); };
    }

    private Control BuildLegend()
    {
        var p = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, 4, 0, 0) };
        Control Item(string text, Color back, Color? border = null)
        {
            var l = new Label { Text = text, AutoSize = true, BackColor = back, Padding = new Padding(4, 1, 4, 1), Margin = new Padding(0, 0, 8, 2), Font = Ui.Small, BorderStyle = border is null ? BorderStyle.None : BorderStyle.FixedSingle };
            if (border is { } b) l.ForeColor = Color.Black;
            return l;
        }
        Control Dot(string text, Color color)
        {
            var l = new Label { Text = "       " + text, AutoSize = true, Padding = new Padding(4, 1, 4, 1), Margin = new Padding(0, 0, 8, 2), Font = Ui.Small };
            l.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var b = new SolidBrush(color);
                var d = l.Height - 8;
                e.Graphics.FillEllipse(b, 6, (l.Height - d) / 2, d, d);
            };
            return l;
        }
        p.Controls.AddRange([Dot("Trabalho", ScheduleStyle.Trabalho), Dot("Folga", ScheduleStyle.Folga), Dot("Folga retroativa", ScheduleStyle.Retroativa),
            Item("Domingo", ScheduleStyle.Domingo), Item("X Fechado", ScheduleStyle.Fechado), Item("FF Folga do feriado (descanso a mais)", ScheduleStyle.FolgaFeriado),
            Item("FER Férias · LIC Licença · AFA Afastamento · AUS Ausência especial", ScheduleStyle.Ausencia), Item("Dia de outro mês", ScheduleStyle.ForaDoMes),
            Item("Contorno azul: fixada por você", Color.White, Color.RoyalBlue), Item("Contorno laranja: exceção autorizada", Color.White, Color.DarkOrange),
            Item("Contorno roxo: domingo extra de cobertura", Color.White, Color.Purple), Item("Amarelo: mudou agora", Color.Yellow)]);
        return p;
    }

    // ------------------------------------------------------------------ carga e desenho

    public override void Reload()
    {
        var data = App.Store.GetSchedule(App.Year, App.Month);
        _header = data?.Header;
        _cells = data?.Cells.ToList() ?? [];
        _map = _cells.ToDictionary(c => (c.EmployeeId, c.Date));
        _absences = App.Store.ListAbsences().Concat(App.Builder.InitialAbsences(App.Year, App.Month)).ToList();
        _names = App.Store.ListEmployees().ToDictionary(e => e.Id.ToString(CultureInfo.InvariantCulture), e => e.Name);
        FillSectors();
        _diags = [];
        _banner.Visible = false;
        _retry.Visible = false;
        RenderDiags();
        RenderGrid();
        UpdateState();
    }

    private void UpdateState()
    {
        var label = App.MonthLabel;
        _status.Text = _header switch
        {
            null => $"Ainda não há escala de {label}. Use \"Gerar rascunho\".",
            { Status: ScheduleStatus.Publicada } h => $"Escala de {label} PUBLICADA em {h.PublishedAt:dd/MM/yyyy HH:mm} (somente leitura).",
            _ => $"Rascunho de {label} — ainda não publicado. Clique numa célula para pedir uma alteração."
        };
        var has = _cells.Count > 0;
        _generate.Enabled = !_busy && !Published;
        // Ajuste inicial: só faz sentido enquanto o mês anterior não tem escala publicada no programa.
        _initial.Visible = App.Builder.PreviousPublished(App.Year, App.Month) is null;
        _initial.Enabled = !_busy && !Published;
        _retry.Enabled = !_busy;
        _simulate.Enabled = !_busy && has && !Published;
        _validate.Enabled = !_busy && has;
        _publish.Enabled = !_busy && has && !Published;
        _pdf.Enabled = !_busy && has;
        _reopen.Visible = Published;
        _reopen.Enabled = !_busy;
        _cancel.Visible = _busy;
        _progress.Visible = _busy;
        _grid.Enabled = !_busy;
    }

    private void SetBusy(bool busy, string? text = null)
    {
        _busy = busy;
        if (text is not null) _status.Text = text;
        UpdateState();
        if (busy && text is not null) _status.Text = text;
    }

    private void FillSectors()
    {
        var keep = (_sectorPick.SelectedItem as Choice)?.Value as long?;
        _fillingSectors = true;
        _sectorPick.Items.Clear();
        foreach (var sector in App.Store.ListSectors()) _sectorPick.Items.Add(new Choice(sector.Id, sector.Name));
        var idx = _sectorPick.Items.Cast<Choice>().ToList().FindIndex(c => Equals(c.Value, keep));
        if (_sectorPick.Items.Count > 0) _sectorPick.SelectedIndex = Math.Max(0, idx);
        _fillingSectors = false;
    }

    private const int FirstDayColumn = 2; // 0 = colaborador, 1 = turno

    /// <summary>Calendário de um setor por vez (escolhido em "Setor"): bolinhas, linhas alternadas e domingos em destaque.</summary>
    private void RenderGrid()
    {
        var horizon = ScheduleHorizon.For(App.Year, App.Month);
        _grid.SuspendLayout();
        _grid.Rows.Clear();
        _grid.Columns.Clear();
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Colaborador", Width = 130, Frozen = true, SortMode = DataGridViewColumnSortMode.NotSortable });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Turno", Width = 80, Frozen = true, SortMode = DataGridViewColumnSortMode.NotSortable });
        foreach (var d in horizon.Days())
        {
            var col = new DataGridViewTextBoxColumn
            {
                HeaderText = $"{AppState.DayAbbr(d.DayOfWeek)}\n{d:dd}",
                Width = 40,
                Tag = d,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                ReadOnly = true
            };
            col.HeaderCell.Style.BackColor = !horizon.InMonth(d) ? ScheduleStyle.ForaDoMes : d.DayOfWeek == DayOfWeek.Sunday ? ScheduleStyle.DomingoCabecalho : ScheduleStyle.Cabecalho;
            _grid.Columns.Add(col);
        }

        if ((_sectorPick.SelectedItem as Choice)?.Value is not long sectorId) { _grid.ResumeLayout(); return; }
        var shifts = App.Store.ListShifts().Where(s => s.SectorId == sectorId).ToList();
        var present = _cells.Select(c => c.EmployeeId).ToHashSet();
        var people = App.Store.ListEmployees().Where(e => e.SectorId == sectorId && (e.Active || present.Contains(e.Id.ToString(CultureInfo.InvariantCulture))))
            .OrderBy(e => e.Name).ToList();
        var line = 0;
        foreach (var e in people)
        {
            var key = e.Id.ToString(CultureInfo.InvariantCulture);
            var shift = ScheduleStyle.ShiftOf(key, _cells.Where(c => horizon.InMonth(c.Date)), shifts);
            var idx = _grid.Rows.Add(e.Name, shift?.Name ?? "");
            var row = _grid.Rows[idx];
            row.Tag = key;
            var rowBack = ScheduleStyle.RowBack(line++);
            row.DefaultCellStyle.BackColor = rowBack;
            row.Cells[0].Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
            row.Cells[1].Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
            row.Cells[1].Style.ForeColor = Color.DimGray;
            var emp = _absences.Where(a => a.EmployeeId == e.Id).ToList();
            var c = FirstDayColumn;
            foreach (var d in horizon.Days())
            {
                var cell = row.Cells[c++];
                var back = d.DayOfWeek == DayOfWeek.Sunday ? ScheduleStyle.Domingo : rowBack;
                if (_map.TryGetValue((key, d), out var sc))
                {
                    cell.Value = ScheduleStyle.Letter(sc, emp);
                    back = ScheduleStyle.SpecialBack(sc.Kind) ?? back;
                    cell.Style.ForeColor = sc.Kind == DayKind.Fechado ? Color.White : Color.Black;
                    cell.Style.Font = Ui.Small;
                    cell.ToolTipText = $"{e.Name} — {d:dddd, dd/MM/yyyy}".Replace("  ", " ") + "\n" + ScheduleStyle.Describe(sc, shifts, emp) + (sc.Note is null ? "" : "\n" + sc.Note);
                }
                if (!horizon.InMonth(d)) back = Blend(back, ScheduleStyle.ForaDoMes);
                if (_highlight.Contains((key, d))) back = Color.Yellow;
                cell.Style.BackColor = back;
                cell.Style.SelectionBackColor = Blend(back, Color.SteelBlue);
            }
        }
        _grid.ResumeLayout();
    }

    private static Color Blend(Color a, Color b) => Color.FromArgb((a.R + b.R) / 2, (a.G + b.G) / 2, (a.B + b.B) / 2);

    /// <summary>Desenha a bolinha do dia (trabalho/folga/retroativa) e o contorno de fixação, exceção ou domingo extra.</summary>
    private void GridPaint(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < FirstDayColumn || e.Graphics is null) return;
        var row = _grid.Rows[e.RowIndex];
        if (row.Tag is not string key || _grid.Columns[e.ColumnIndex].Tag is not DateOnly date) return;
        if (!_map.TryGetValue((key, date), out var cell)) return;
        var dot = ScheduleStyle.DotColor(ScheduleStyle.MarkOf(cell.Kind));
        var outline = cell.Flags.HasFlag(CellFlags.ExcecaoAutorizada) ? Color.DarkOrange
            : cell.Flags.HasFlag(CellFlags.DomingoExtraCobertura) ? Color.Purple
            : cell.Flags.HasFlag(CellFlags.Fixada) ? Color.RoyalBlue : (Color?)null;
        if (dot is null && outline is null) return;
        e.Paint(e.ClipBounds, DataGridViewPaintParts.All);
        var r = e.CellBounds;
        var g = e.Graphics;
        var oldMode = g.SmoothingMode;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        if (dot is { } color)
        {
            var size = Math.Min(14, Math.Min(r.Width, r.Height) - 8);
            var faded = ScheduleHorizon.For(App.Year, App.Month).InMonth(date) ? color : Color.FromArgb(110, color);
            using var brush = new SolidBrush(faded);
            g.FillEllipse(brush, r.X + (r.Width - size) / 2f, r.Y + (r.Height - size) / 2f, size, size);
        }
        g.SmoothingMode = oldMode;
        if (outline is { } o)
        {
            using var pen = new Pen(o, 2.5f);
            g.DrawRectangle(pen, r.X + 1, r.Y + 1, r.Width - 3, r.Height - 3);
        }
        e.Handled = true;
    }

    // ------------------------------------------------------------------ edição de células

    private void GridClick(object? sender, DataGridViewCellMouseEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < FirstDayColumn || _busy) return;
        var row = _grid.Rows[e.RowIndex];
        if (row.Tag is not string key || _grid.Columns[e.ColumnIndex].Tag is not DateOnly date) return;
        if (Published) { Ui.Info("A escala publicada é somente leitura. Use \"Reabrir para edição\" se precisar alterar."); return; }
        if (!_map.TryGetValue((key, date), out var cell)) { Ui.Info("Gere o rascunho antes de alterar células."); return; }
        if (cell.Kind is DayKind.Ausencia or DayKind.Fechado) { Ui.Info("Dias de ausência ou fechados não podem ser alterados."); return; }
        _menuTarget = (key, date);
        _menu.Items[2].Enabled = cell.Flags.HasFlag(CellFlags.Fixada);
        _menu.Show(Cursor.Position);
    }

    private async void Edit(DayKind kind)
    {
        try
        {
            if (_menuTarget is not { } t) return;
            var request = App.Builder.Build(App.Year, App.Month, new SolveOptions(DefaultTimeLimit));
            var current = _cells.ToList();
            var edits = new List<CellAssignment> { new(t.Emp, t.Date, kind) };
            _cts = new CancellationTokenSource();
            SetBusy(true, "Reorganizando a escala com a sua alteração...");
            var outcome = await Background.RunAsync(ct => App.Engine.Reoptimize(request, current, edits, ct), _cts.Token);
            SetBusy(false);
            UpdateState();
            if (outcome.Cancelled) return;
            if (!outcome.Ok) { Ui.Warn(outcome.Error!); return; }
            var result = outcome.Value!;
            if (result.Status != ResultStatus.Solucionado)
            {
                ShowProblem(result, "A alteração não foi aplicada: a escala continua como estava.");
                return;
            }
            var changes = Diff(_cells, result.Cells);
            var text = DescribeChanges(changes, $"Alterar {_names.GetValueOrDefault(t.Emp, "?")} em {t.Date:dd/MM/yyyy} para \"{(kind == DayKind.Trabalho ? "trabalhar" : "folgar")}\".");
            if (!Dialogs.Text(FindForm(), "Confirmar alteração", text, "Aplicar alteração", "Cancelar")) return;
            var newCells = result.Cells.Select(c => c.EmployeeId == t.Emp && c.Date == t.Date ? c with { Flags = c.Flags | CellFlags.Fixada } : c).ToList();
            App.Store.SaveDraft(App.Year, App.Month, newCells, "Alteração do administrador", $"{_names.GetValueOrDefault(t.Emp)} em {t.Date:dd/MM/yyyy}: {kind}; {changes.Count} célula(s) mudaram");
            Apply(newCells, changes.Select(c => (c.Emp, c.Date)));
            ShowDiags(result.Diagnostics);
        }
        catch (Exception ex) { SetBusy(false); Program.ReportProblem(ex); }
    }

    private void Unpin()
    {
        if (_menuTarget is not { } t || !_map.TryGetValue((t.Emp, t.Date), out var cell)) return;
        var newCells = _cells.Select(c => c == cell ? c with { Flags = c.Flags & ~CellFlags.Fixada } : c).ToList();
        App.Store.SaveDraft(App.Year, App.Month, newCells, "Fixação desfeita", $"{_names.GetValueOrDefault(t.Emp)} em {t.Date:dd/MM/yyyy}");
        Apply(newCells, []);
    }

    private void Apply(List<ScheduledCell> cells, IEnumerable<(string, DateOnly)> changed)
    {
        _cells = cells;
        _map = cells.ToDictionary(c => (c.EmployeeId, c.Date));
        _header = App.Store.GetScheduleHeader(App.Year, App.Month);
        _highlight.Clear();
        foreach (var k in changed) _highlight.Add(k);
        RenderGrid();
        UpdateState();
        _flash.Stop();
        if (_highlight.Count > 0) _flash.Start();
        App.NotifyDataChanged();
    }

    private sealed record Change(string Emp, DateOnly Date, DayKind? Before, DayKind After);

    private static List<Change> Diff(IReadOnlyList<ScheduledCell> before, IReadOnlyList<ScheduledCell> after)
    {
        var old = before.ToDictionary(c => (c.EmployeeId, c.Date));
        var list = new List<Change>();
        foreach (var c in after)
        {
            if (old.TryGetValue((c.EmployeeId, c.Date), out var o))
            {
                if (o.Kind != c.Kind || o.ShiftId != c.ShiftId) list.Add(new Change(c.EmployeeId, c.Date, o.Kind, c.Kind));
            }
            else list.Add(new Change(c.EmployeeId, c.Date, null, c.Kind));
        }
        return list;
    }

    private static string KindName(DayKind? k) => k switch
    {
        DayKind.Trabalho => "trabalho",
        DayKind.Folga => "folga",
        DayKind.FolgaRetroativa => "folga retroativa",
        DayKind.Fechado => "fechado",
        DayKind.Ausencia => "ausência",
        DayKind.FolgaFeriado => "folga do feriado",
        _ => "(vazio)"
    };

    private string DescribeChanges(List<Change> changes, string title)
    {
        var sb = new StringBuilder();
        sb.AppendLine(title).AppendLine();
        var weeks = changes.GroupBy(c => c.Date.AddDays(-(int)c.Date.DayOfWeek)).OrderBy(g => g.Key).ToList();
        sb.AppendLine(changes.Count == 0 ? "Nenhuma outra célula precisa mudar." : $"{changes.Count} célula(s) mudam, em {weeks.Count} semana(s):");
        foreach (var w in weeks)
        {
            sb.AppendLine().AppendLine($"Semana de {w.Key:dd/MM} a {w.Key.AddDays(6):dd/MM}:");
            foreach (var c in w.OrderBy(x => x.Date).ThenBy(x => _names.GetValueOrDefault(x.Emp)))
                sb.AppendLine($"  {_names.GetValueOrDefault(c.Emp, "?")} — {AppState.DayAbbr(c.Date.DayOfWeek)} {c.Date:dd/MM}: {KindName(c.Before)} → {KindName(c.After)}");
        }
        return sb.ToString();
    }

    // ------------------------------------------------------------------ gerar

    private async void GenerateAsync(int timeLimit)
    {
        try
        {
            if (_busy) return;
            if (Published) { Ui.Info("Esta escala já está publicada. Use \"Reabrir para edição\" antes de gerar de novo."); return; }
            var blockers = PendingService.Compute(App).Where(p => p.Level == PendingLevel.Obrigatoria && !p.Text.StartsWith("Confirme a última semana", StringComparison.Ordinal)).ToList();
            if (blockers.Count > 0)
            {
                Ui.Warn("Antes de gerar, resolva as pendências obrigatórias:\n\n- " + string.Join("\n- ", blockers.Take(8).Select(b => b.Text)) + "\n\nA aba Painel mostra a lista completa.");
                App.GoTo("painel");
                return;
            }
            if (_cells.Count > 0 && timeLimit == DefaultTimeLimit && !Ui.Confirm($"Já existe um rascunho de {App.MonthLabel}. Gerar de novo substitui o rascunho (as células que você fixou são mantidas). Continuar?")) return;
            if (!ConfirmLastWeek()) return;
            if (!OfferInitialAdjust()) return;

            _lastTimeLimit = timeLimit;
            var request = App.Builder.Build(App.Year, App.Month, new SolveOptions(timeLimit));
            _cts = new CancellationTokenSource();
            _banner.Visible = false;
            _retry.Visible = false;
            SetBusy(true, "Conferindo a configuração...");
            var pre = await Background.RunAsync(_ => App.Engine.PreCheck(request), _cts.Token);
            if (pre.Cancelled) { SetBusy(false); return; }
            if (!pre.Ok) { SetBusy(false); Ui.Warn(pre.Error!); return; }
            if (pre.Value!.Any(d => d.Severity == DiagnosticSeverity.Erro))
            {
                SetBusy(false);
                Banner("Configuração impossível: com os dados e regras atuais não existe escala possível. Nada foi gerado nem salvo. Veja abaixo o que precisa mudar.", Color.FromArgb(255, 220, 220));
                ShowDiags(pre.Value!);
                return;
            }

            SetBusy(true, $"Gerando o rascunho de {App.MonthLabel} (até {timeLimit} segundos)...");
            var gen = await Background.RunAsync(ct => App.Engine.Generate(request, ct), _cts.Token);
            SetBusy(false);
            if (gen.Cancelled) { Ui.Info("Cálculo cancelado. Nada foi alterado."); return; }
            if (!gen.Ok) { Banner("Falha interna: nenhum rascunho foi salvo.", Color.FromArgb(255, 200, 200)); Ui.Warn(gen.Error!); return; }
            var result = gen.Value!;
            switch (result.Status)
            {
                case ResultStatus.Solucionado:
                    App.Store.SaveDraft(App.Year, App.Month, result.Cells, "Rascunho gerado", $"{result.Cells.Count} células; {result.Statistics.ElapsedMilliseconds} ms");
                    Apply(result.Cells.ToList(), []);
                    var info = pre.Value!.Concat(result.Diagnostics).ToList();
                    ShowDiags(info);
                    await ValidateAsync(true);
                    break;
                default:
                    ShowProblem(result, null);
                    break;
            }
        }
        catch (Exception ex) { SetBusy(false); Program.ReportProblem(ex); }
    }

    private void ShowProblem(ScheduleResult result, string? extra)
    {
        switch (result.Status)
        {
            case ResultStatus.Inviavel:
            case ResultStatus.ConfiguracaoInvalida:
                Banner("Configuração impossível: não existe escala que cumpra as regras com os dados atuais. " + (extra ?? "Nada foi salvo.") + " Veja abaixo o que precisa mudar.", Color.FromArgb(255, 220, 220));
                break;
            case ResultStatus.TempoEsgotado:
                Banner("Tempo esgotado: o programa não achou uma escala no tempo dado, mas isso NÃO prova que seja impossível. " + (extra ?? "Nada foi salvo.") + " Você pode tentar por mais tempo.", Color.FromArgb(255, 238, 200));
                _retry.Visible = true;
                break;
            case ResultStatus.FalhaInterna:
                Banner("Falha interna do programa: nenhum rascunho foi salvo. " + (extra ?? ""), Color.FromArgb(255, 200, 200));
                break;
            default:
                Banner(extra ?? "A operação não foi concluída.", Color.FromArgb(255, 238, 200));
                break;
        }
        ShowDiags(result.Diagnostics);
    }

    private void Banner(string text, Color color)
    {
        _banner.Text = text;
        _banner.BackColor = color;
        _banner.Visible = true;
    }

    private bool OpenInitialAdjust()
    {
        using var dlg = new InitialAdjustDialog(App);
        return dlg.ShowDialog(FindForm()) == DialogResult.OK;
    }

    /// <summary>
    /// Antes da primeira escala (mês anterior sem escala publicada e nada informado no ajuste inicial), oferece o ajuste inicial.
    /// Retorna false se o usuário cancelar.
    /// </summary>
    private bool OfferInitialAdjust()
    {
        if (App.Builder.PreviousPublished(App.Year, App.Month) is not null) return true;
        if (InitialAdjustDialog.CountInformed(App) > 0) return true;
        if (App.Store.GetSetting(PendingService.InitialSkippedKey(App.Year, App.Month)) == "1") return true;
        var prev = new DateOnly(App.Year, App.Month, 1).AddMonths(-1);
        var answer = MessageBox.Show(FindForm(),
            $"O programa ainda não sabe como terminou {AppState.MonthLabelOf(prev.Year, prev.Month)}.\n\n" +
            $"Quer informar agora os últimos dias de {AppState.MonthLabelOf(prev.Year, prev.Month)} (quem trabalhou, folgou, estava de férias...)? " +
            $"Assim a escala de {App.MonthLabel} já começa coerente com a realidade.\n\n" +
            "Sim: abrir o ajuste inicial.\nNão: gerar sem ajuste (o programa decide esses dias; não pergunta de novo).\nCancelar: não gerar agora.",
            "Ajuste inicial", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        switch (answer)
        {
            case DialogResult.Yes: return OpenInitialAdjust();
            case DialogResult.No:
                App.Store.SetSetting(PendingService.InitialSkippedKey(App.Year, App.Month), "1");
                return true;
            default: return false;
        }
    }

    /// <summary>Pede a confirmação da última semana do mês anterior (o realizado substitui o planejado). Retorna false se o usuário cancelar.</summary>
    private bool ConfirmLastWeek()
    {
        var prev = new DateOnly(App.Year, App.Month, 1).AddMonths(-1);
        var data = App.Store.GetSchedule(prev.Year, prev.Month);
        if (data is null) return true;
        if (App.Store.GetSetting(PendingService.ConfirmKey(App.Year, App.Month)) == "1") return true;

        var day1 = new DateOnly(App.Year, App.Month, 1);
        var horizon = ScheduleHorizon.For(App.Year, App.Month);
        var from = horizon.Start < day1 ? horizon.Start : day1.AddDays(-7);
        var days = Enumerable.Range(0, day1.DayNumber - from.DayNumber).Select(i => from.AddDays(i)).ToList();
        var cells = data.Cells.Where(c => c.Date >= from && c.Date < day1).ToDictionary(c => (c.EmployeeId, c.Date));
        var overrides = new Dictionary<(string, DateOnly), DayKind>(data.Realized.Where(r => r.Key.Date >= from && r.Key.Date < day1));
        var employees = App.Store.ListEmployees().Where(e => cells.Keys.Any(k => k.Item1 == e.Id.ToString(CultureInfo.InvariantCulture))).OrderBy(e => e.Name).ToList();

        using var dlg = new Form { Text = "Confirmar a última semana", StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(820, 440), MinimizeBox = false, ShowInTaskbar = false, Font = Ui.Normal };
        var top = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = false,
            Height = 62,
            Padding = new Padding(8),
            Text = $"Antes de gerar {App.MonthLabel}, confirme como foi a última semana de {AppState.MonthLabelOf(prev.Year, prev.Month)}. Clique num dia para marcar que o realizado foi diferente do planejado (trabalhou no lugar de folgar, ou o contrário). O realizado substitui o planejado na continuidade da nova escala."
        };
        var grid = Ui.Grid();
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Colaborador", Width = 190, Frozen = true });
        foreach (var d in days) grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = $"{AppState.DayAbbr(d.DayOfWeek)}\n{d:dd/MM}", Width = 84, Tag = d });
        grid.ColumnHeadersHeight = 40;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        string Show(string emp, DateOnly d)
        {
            if (!cells.TryGetValue((emp, d), out var c)) return "";
            return overrides.TryGetValue((emp, d), out var k) ? $"{KindName(c.Kind)} → {KindName(k)}*" : KindName(c.Kind);
        }
        foreach (var e in employees)
        {
            var key = e.Id.ToString(CultureInfo.InvariantCulture);
            var i = grid.Rows.Add(e.Name);
            grid.Rows[i].Tag = key;
            for (var c = 0; c < days.Count; c++) grid.Rows[i].Cells[c + 1].Value = Show(key, days[c]);
        }
        grid.CellClick += (_, ev) =>
        {
            if (ev.RowIndex < 0 || ev.ColumnIndex < 1) return;
            var key = (string)grid.Rows[ev.RowIndex].Tag!;
            var d = days[ev.ColumnIndex - 1];
            if (!cells.TryGetValue((key, d), out var c) || c.Kind is DayKind.Ausencia or DayKind.Fechado) return;
            if (overrides.ContainsKey((key, d))) overrides.Remove((key, d));
            else overrides[(key, d)] = c.Kind == DayKind.Trabalho ? DayKind.Folga : DayKind.Trabalho;
            var cell = grid.Rows[ev.RowIndex].Cells[ev.ColumnIndex];
            cell.Value = Show(key, d);
            cell.Style.BackColor = overrides.ContainsKey((key, d)) ? Color.Yellow : Color.White;
        };
        foreach (DataGridViewRow r in grid.Rows)
            for (var c = 0; c < days.Count; c++)
                if (overrides.ContainsKey(((string)r.Tag!, days[c]))) r.Cells[c + 1].Style.BackColor = Color.Yellow;
        var ok = new Button { Text = "Confirmar última semana", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 44, Padding = new Padding(8) };
        buttons.Controls.AddRange([cancel, ok]);
        dlg.Controls.Add(grid);
        dlg.Controls.Add(buttons);
        dlg.Controls.Add(top);
        dlg.AcceptButton = ok;
        dlg.CancelButton = cancel;
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return false;

        App.Store.InTransaction(() =>
        {
            foreach (var key in cells.Keys)
            {
                overrides.TryGetValue(key, out var k);
                var had = data.Realized.TryGetValue(key, out var old);
                var want = overrides.ContainsKey(key) ? (DayKind?)k : null;
                if (had && want == old) continue;
                if (!had && want is null) continue;
                App.Store.SetRealized(prev.Year, prev.Month, long.Parse(key.Item1, CultureInfo.InvariantCulture), key.Item2, want);
            }
            App.Store.SetSetting(PendingService.ConfirmKey(App.Year, App.Month), "1");
        });
        return true;
    }

    // ------------------------------------------------------------------ simular

    private async void SimulateAsync()
    {
        try
        {
            var sectors = App.Store.ListSectors();
            var horizon = ScheduleHorizon.For(App.Year, App.Month);
            var v = FieldDialog.Ask(FindForm(), "Simular ajuste",
                "Pergunte: \"e se um dia tivesse exatamente X pessoas trabalhando?\". Você verá o que mudaria antes de decidir; nada é aplicado sem a sua confirmação.",
                new ChoiceField("sector", "Setor", sectors.Select(s => new Choice(s.Id, s.Name)).ToList(), sectors.FirstOrDefault()?.Id),
                new DateField("date", "Data", new DateOnly(App.Year, App.Month, 1)),
                new NumberField("qty", "Quantidade exata de pessoas trabalhando", 1, 0, 999));
            if (v is null) return;
            var date = (DateOnly)v["date"]!;
            if (date < horizon.Start || date > horizon.End) { Ui.Warn("A data precisa estar dentro das semanas exibidas na escala."); return; }
            var sectorId = ((long)v["sector"]!).ToString(CultureInfo.InvariantCulture);
            var need = new StaffingOverride(sectorId, date, (int)v["qty"]!);
            var request = App.Builder.Build(App.Year, App.Month, new SolveOptions(DefaultTimeLimit));
            var current = _cells.ToList();
            _cts = new CancellationTokenSource();
            SetBusy(true, "Simulando o ajuste (nada será alterado)...");
            var outcome = await Background.RunAsync(ct => App.Engine.Simulate(request, current, need, ct), _cts.Token);
            SetBusy(false);
            if (outcome.Cancelled) return;
            if (!outcome.Ok) { Ui.Warn(outcome.Error!); return; }
            var result = outcome.Value!;
            if (result.Status != ResultStatus.Solucionado)
            {
                ShowProblem(result, "O ajuste simulado não é possível; a escala continua como estava.");
                return;
            }
            var changes = Diff(_cells, result.Cells);
            var sb = new StringBuilder(DescribeChanges(changes, $"Simulação: {need.ExactHeadcount} pessoa(s) trabalhando no setor {sectors.First(s => s.Id.ToString(CultureInfo.InvariantCulture) == sectorId).Name} em {date:dd/MM/yyyy}."));
            if (result.Diagnostics.Count > 0)
            {
                sb.AppendLine().AppendLine("Explicação:");
                foreach (var d in result.Diagnostics) sb.AppendLine("  - " + d.Message + (d.Suggestion is null ? "" : " " + d.Suggestion));
            }
            sb.AppendLine().AppendLine("Atenção: o ajuste vale só para este rascunho. Se você gerar o rascunho de novo, ele não será lembrado.");
            if (!Dialogs.Text(FindForm(), "Resultado da simulação", sb.ToString(), "Aplicar no rascunho", "Descartar")) return;
            App.Store.SaveDraft(App.Year, App.Month, result.Cells, "Simulação aplicada", $"setor #{sectorId}, {date:dd/MM/yyyy}, {need.ExactHeadcount} pessoa(s); {changes.Count} célula(s) mudaram");
            Apply(result.Cells.ToList(), changes.Select(c => (c.Emp, c.Date)));
            ShowDiags(result.Diagnostics);
        }
        catch (Exception ex) { SetBusy(false); Program.ReportProblem(ex); }
    }

    // ------------------------------------------------------------------ validar e publicar

    private async Task<ValidationReport?> ValidateAsync(bool quiet)
    {
        try
        {
            if (_cells.Count == 0) { if (!quiet) Ui.Info("Não há escala para validar."); return null; }
            var request = App.Builder.Build(App.Year, App.Month);
            var cells = _cells.ToList();
            SetBusy(true, "Conferindo a escala com o validador independente...");
            var outcome = await Background.RunAsync(_ => ScheduleValidator.Validate(request, cells));
            SetBusy(false);
            if (!outcome.Ok)
            {
                if (outcome.Error is not null) { if (quiet) Banner("Não foi possível conferir a escala agora: " + outcome.Error, Color.FromArgb(255, 238, 200)); else Ui.Warn(outcome.Error); }
                return null;
            }
            var report = outcome.Value!;
            _diags = report.Violations.Select(x => new DiagItem(DiagnosticSeverity.Erro, x.RuleCode, x.Level, x.Message, x.EmployeeId, x.Date, x.SectorId, null,
                RuleCatalog.Find(x.RuleCode)?.ConfigTarget ?? "gerar", x.Authorized)).ToList();
            RenderDiags();
            if (report.IsValid) Banner("Conferência independente: APROVADA. A escala cumpre todas as regras configuradas" + (report.Violations.Count > 0 ? " (há exceções autorizadas)." : "."), Color.FromArgb(215, 240, 215));
            else Banner($"Conferência independente: REPROVADA ({report.Violations.Count(v => !v.Authorized)} problema(s)). A escala não pode ser publicada até resolver.", Color.FromArgb(255, 220, 220));
            return report;
        }
        catch (Exception ex) { SetBusy(false); Program.ReportProblem(ex); return null; }
    }

    private async void PublishAsync()
    {
        try
        {
            if (Published || _cells.Count == 0) return;
            var report = await ValidateAsync(false);
            if (report is null) return;
            if (!report.IsValid) { Ui.Warn("A escala não foi aprovada pela conferência independente e por isso não pode ser publicada. Resolva os problemas listados ou autorize exceções pontuais (apenas para políticas da empresa)."); return; }
            if (!Ui.Confirm($"Publicar a escala de {App.MonthLabel}? Depois de publicada ela fica somente leitura.")) return;
            App.Store.Publish(App.Year, App.Month);
            Reload();
            App.NotifyDataChanged();
            Ui.Info("Escala publicada.");
        }
        catch (Exception ex) { Program.ReportProblem(ex); }
    }

    private void Reopen()
    {
        if (!Published) return;
        if (!Ui.Confirm($"Reabrir a escala de {App.MonthLabel} para edição? Ela volta a ser rascunho (a ação fica registrada).")) return;
        App.Store.ReopenAsDraft(App.Year, App.Month);
        Reload();
    }

    private void ExportPdf()
    {
        if (_cells.Count == 0) return;
        using var dlg = new SaveFileDialog { Filter = "PDF (*.pdf)|*.pdf", FileName = $"Escala-{App.Year}-{App.Month:D2}.pdf", Title = "Exportar escala em PDF" };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        var bytes = SchedulePdf.Build(App.Store.CompanyName, App.Year, App.Month, Published, App.Store.ListSectors(), App.Store.ListEmployees(), _cells, App.Store.ListShifts(), _absences,
            Logos.Program(), Logos.Company(App.Store));
        File.WriteAllBytes(dlg.FileName, bytes);
        Ui.Info("PDF salvo em:\n" + dlg.FileName);
    }

    // ------------------------------------------------------------------ diagnósticos

    private void ShowDiags(IEnumerable<Diagnostic> diagnostics)
    {
        _diags = diagnostics.Select(d => new DiagItem(d.Severity, d.RuleCode, d.Level, d.Message, d.EmployeeId, d.Date, d.SectorId, d.Suggestion,
            d.ConfigTarget ?? RuleCatalog.Find(d.RuleCode)?.ConfigTarget ?? "gerar", false)).ToList();
        RenderDiags();
    }

    private void RenderDiags()
    {
        _diagGrid.Rows.Clear();
        var sectors = App.Store.ListSectors().ToDictionary(s => s.Id.ToString(CultureInfo.InvariantCulture), s => s.Name);
        foreach (var d in _diags.OrderByDescending(x => x.Severity))
        {
            var who = new List<string>();
            if (d.EmployeeId is not null) who.Add(_names.GetValueOrDefault(d.EmployeeId, "?"));
            if (d.SectorId is not null) who.Add("setor " + sectors.GetValueOrDefault(d.SectorId, "?"));
            if (d.Date is { } date) who.Add(date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
            var info = RuleCatalog.Find(d.RuleCode);
            var level = d.Level switch { RuleLevel.Sistema => "regra do sistema", RuleLevel.Politica => "política da empresa", _ => "preferência" };
            var i = _diagGrid.Rows.Add(d.Severity switch { DiagnosticSeverity.Erro => "Erro", DiagnosticSeverity.Aviso => "Aviso", _ => "Informação" },
                (info?.Title ?? "Configuração") + $" ({level})", d.Message + (d.Authorized ? " [exceção autorizada]" : ""), string.Join(", ", who), d.Suggestion ?? "");
            _diagGrid.Rows[i].Tag = d;
            _diagGrid.Rows[i].DefaultCellStyle.BackColor = d.Severity switch { DiagnosticSeverity.Erro when !d.Authorized => Color.FromArgb(255, 235, 235), DiagnosticSeverity.Aviso => Color.FromArgb(255, 247, 225), _ => Color.White };
        }
    }

    private DiagItem? SelectedDiag => _diagGrid.CurrentRow?.Tag as DiagItem;

    private void GoToConfig()
    {
        if (SelectedDiag is not { } d) { Ui.Info("Selecione um item da lista."); return; }
        App.GoTo(d.ConfigTarget ?? "gerar");
    }

    private void AuthorizeAsync()
    {
        if (SelectedDiag is not { } d) { Ui.Info("Selecione um item da lista."); return; }
        if (d.Level != RuleLevel.Politica || !RuleCatalog.IsAuthorizable(d.RuleCode))
        {
            Ui.Warn("Este item não admite exceção: regras do sistema são fixas. Ajuste a configuração (botão \"Ir para configuração\").");
            return;
        }
        if (d.Authorized) { Ui.Info("Este item já tem exceção autorizada."); return; }
        var title = RuleCatalog.Find(d.RuleCode)?.Title ?? d.RuleCode;
        var scope = string.Join(", ", new[] { d.EmployeeId is null ? null : _names.GetValueOrDefault(d.EmployeeId), d.Date?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) }.Where(x => x is not null));
        var v = FieldDialog.Ask(FindForm(), "Autorizar exceção pontual",
            $"Regra: {title}\n{(scope.Length > 0 ? "Vale somente para: " + scope + "\n" : "")}A exceção vale apenas para {App.MonthLabel} e este caso, e fica registrada com a sua justificativa.",
            new TextField("why", "Justificativa (obrigatória)", null, Required: true, Multiline: true));
        if (v is null) return;
        long? emp = d.EmployeeId is null ? null : long.Parse(d.EmployeeId, CultureInfo.InvariantCulture);
        long? sector = d.SectorId is null ? null : long.Parse(d.SectorId, CultureInfo.InvariantCulture);
        App.Store.AddException(App.Year, App.Month, d.RuleCode, emp, d.Date, sector, (string)v["why"]!);
        Ui.Info("Exceção registrada. Gere o rascunho de novo (ou use \"Validar\") para que ela seja considerada.");
    }
}
