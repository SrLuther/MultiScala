using System.Globalization;

namespace MultiScala.Planner;

internal static class Ui
{
    public static readonly Font Normal = new("Segoe UI", 9.5f);
    public static readonly Font Bold = new("Segoe UI", 9.5f, FontStyle.Bold);
    public static readonly Font Title = new("Segoe UI", 13f, FontStyle.Bold);
    public static readonly Font Small = new("Segoe UI", 8.5f);

    public static Button Btn(string text, Action onClick, int width = 0)
    {
        var b = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 2, 8, 2), Margin = new Padding(0, 0, 6, 0), Font = Normal, UseVisualStyleBackColor = true };
        if (width > 0) { b.AutoSize = false; b.Width = width; b.Height = 30; }
        b.Click += (_, _) => Safe(onClick);
        return b;
    }

    /// <summary>Executa uma ação de interface; qualquer exceção vira mensagem amigável (e registro), nunca derruba o programa.</summary>
    public static void Safe(Action a)
    {
        try { a(); }
        catch (Exception ex)
        {
            var file = Program.LogException(ex);
            MessageBox.Show("Não foi possível concluir esta ação.\n\n" + FriendlyMessage(ex) + "\n\nDetalhes técnicos foram gravados em:\n" + file,
                "MultiScala", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    public static string FriendlyMessage(Exception ex) => ex switch
    {
        NotImplementedException => "Esta parte do motor de escalas ainda não está disponível nesta versão.",
        InvalidOperationException or ArgumentException => ex.Message,
        Microsoft.Data.Sqlite.SqliteException s when s.SqliteErrorCode == 19 => "Esta informação já existe ou está em uso por outro cadastro.",
        _ => "Ocorreu um problema inesperado."
    };

    public static Label Lbl(string text, bool bold = false, bool wrap = false, int maxWidth = 0)
    {
        var l = new Label { Text = text, AutoSize = true, Font = bold ? Bold : Normal, Margin = new Padding(0, 4, 6, 4) };
        if (wrap && maxWidth > 0) l.MaximumSize = new Size(maxWidth, 0);
        return l;
    }

    public static DataGridView Grid(bool readOnly = true)
    {
        var g = new DataGridView
        {
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = readOnly,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            Font = Normal,
            EnableHeadersVisualStyles = false,
            Dock = DockStyle.Fill
        };
        g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(235, 238, 242);
        g.ColumnHeadersDefaultCellStyle.Font = Bold;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = g.ColumnHeadersDefaultCellStyle.BackColor;
        g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.Black;
        g.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(200, 220, 245);
        g.DefaultCellStyle.SelectionForeColor = Color.Black;
        return g;
    }

    public static FlowLayoutPanel Row(params Control[] controls)
    {
        var p = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0) };
        p.Controls.AddRange(controls);
        return p;
    }

    public static GroupBox Section(string title, Control content, int height)
    {
        var g = new GroupBox { Text = title, Dock = DockStyle.Top, Height = height, Font = Bold, Padding = new Padding(8, 6, 8, 8), Margin = new Padding(0, 0, 0, 10) };
        content.Font = Normal;
        content.Dock = DockStyle.Fill;
        g.Controls.Add(content);
        return g;
    }

    /// <summary>
    /// Seção com a área "Como funciona" à direita: explica, em linguagem simples, o que cada item da seção faz.
    /// </summary>
    public static GroupBox Section(string title, Control content, int height, params (string Item, string Text)[] help)
    {
        var g = Section(title, content, height);
        if (help.Length == 0) return g;
        g.Controls.Add(HelpBox(help));
        content.BringToFront(); // o conteúdo ocupa o espaço que sobra à esquerda da explicação
        return g;
    }

    public static readonly Color HelpBack = Color.FromArgb(238, 244, 252);

    /// <summary>Área de explicação: título "Como funciona" e um parágrafo por item (nome em negrito).</summary>
    public static Control HelpBox(IReadOnlyList<(string Item, string Text)> help, int width = 420)
    {
        var outer = new Panel { Dock = DockStyle.Right, Width = width, Padding = new Padding(10, 0, 0, 0) };
        var box = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = HelpBack,
            Padding = new Padding(10, 8, 6, 8),
            Font = Normal
        };
        var inner = width - 46;
        box.Controls.Add(new Label { Text = "Como funciona", Font = Bold, AutoSize = true, ForeColor = Color.FromArgb(30, 60, 110), Margin = new Padding(0, 0, 0, 6) });
        foreach (var (item, text) in help)
        {
            if (!string.IsNullOrEmpty(item))
                box.Controls.Add(new Label { Text = item, Font = Bold, AutoSize = true, MaximumSize = new Size(inner, 0), Margin = new Padding(0, 2, 0, 1) });
            box.Controls.Add(new Label { Text = text, AutoSize = true, MaximumSize = new Size(inner, 0), ForeColor = Color.FromArgb(55, 55, 55), Margin = new Padding(0, 0, 0, 8) });
        }
        outer.Controls.Add(box);
        return outer;
    }

    public static void Info(string text) => MessageBox.Show(text, "MultiScala", MessageBoxButtons.OK, MessageBoxIcon.Information);
    public static void Warn(string text) => MessageBox.Show(text, "MultiScala", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    public static bool Confirm(string text) => MessageBox.Show(text, "MultiScala", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    public static string Abbrev(string name, IEnumerable<string> allNames)
    {
        var clean = new string(name.Where(char.IsLetterOrDigit).ToArray());
        if (clean.Length == 0) return "?";
        var others = allNames.Where(n => n != name).Select(n => new string(n.Where(char.IsLetterOrDigit).ToArray())).ToList();
        for (var len = 1; len <= clean.Length; len++)
        {
            var a = clean[..len];
            if (!others.Any(o => o.StartsWith(a, StringComparison.CurrentCultureIgnoreCase))) return a.ToUpper(CultureInfo.CurrentCulture);
        }
        return clean.ToUpper(CultureInfo.CurrentCulture);
    }
}

internal sealed record Choice(object? Value, string Text) { public override string ToString() => Text; }

internal abstract record Field(string Key, string Label);
internal sealed record TextField(string Key, string Label, string? Value = null, bool Required = true, bool Multiline = false) : Field(Key, Label);
internal sealed record NumberField(string Key, string Label, int Value, int Min = 0, int Max = 999) : Field(Key, Label);
internal sealed record OptNumberField(string Key, string Label, int? Value, int Min, int Max, int Default) : Field(Key, Label);
internal sealed record CheckField(string Key, string Label, bool Value) : Field(Key, Label);
internal sealed record ChoiceField(string Key, string Label, IReadOnlyList<Choice> Items, object? Selected, string? DependsOn = null, Func<object?, IReadOnlyList<Choice>>? Resolver = null) : Field(Key, Label);
internal sealed record DateField(string Key, string Label, DateOnly Value) : Field(Key, Label);

/// <summary>Janela simples de formulário gerada a partir de uma lista de campos.</summary>
internal sealed class FieldDialog : Form
{
    private readonly List<(Field Field, Control Control, CheckBox? Toggle)> _controls = [];

    private FieldDialog(string title, string? hint, Field[] fields)
    {
        Text = title;
        Font = Ui.Normal;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        var table = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var row = 0;
        if (hint is not null)
        {
            var h = Ui.Lbl(hint, wrap: true, maxWidth: 440);
            table.Controls.Add(h, 0, row);
            table.SetColumnSpan(h, 2);
            row++;
        }
        foreach (var f in fields)
        {
            CheckBox? toggle = null;
            Control c;
            switch (f)
            {
                case TextField t:
                    c = new TextBox { Text = t.Value ?? "", Width = 320, Multiline = t.Multiline, Height = t.Multiline ? 90 : 26, AcceptsReturn = t.Multiline };
                    break;
                case NumberField n:
                    c = new NumericUpDown { Minimum = n.Min, Maximum = n.Max, Value = Math.Clamp(n.Value, n.Min, n.Max), Width = 90 };
                    break;
                case OptNumberField o:
                    var nud = new NumericUpDown { Minimum = o.Min, Maximum = o.Max, Value = Math.Clamp(o.Value ?? o.Default, o.Min, o.Max), Width = 90, Enabled = o.Value is not null };
                    toggle = new CheckBox { Text = "Limitar", AutoSize = true, Checked = o.Value is not null };
                    toggle.CheckedChanged += (_, _) => nud.Enabled = toggle.Checked;
                    c = nud;
                    break;
                case CheckField k:
                    c = new CheckBox { Text = "", Checked = k.Value, AutoSize = true };
                    break;
                case ChoiceField ch:
                    var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 320 };
                    foreach (var item in ch.Items) combo.Items.Add(item);
                    var idx = ch.Items.ToList().FindIndex(i => Equals(i.Value, ch.Selected));
                    combo.SelectedIndex = idx >= 0 ? idx : (combo.Items.Count > 0 ? 0 : -1);
                    c = combo;
                    break;
                case DateField d:
                    c = new DateTimePicker { Format = DateTimePickerFormat.Short, Value = d.Value.ToDateTime(TimeOnly.MinValue), Width = 120 };
                    break;
                default:
                    throw new NotSupportedException();
            }
            table.Controls.Add(Ui.Lbl(f.Label), 0, row);
            if (toggle is not null) table.Controls.Add(Ui.Row(toggle, c), 1, row);
            else table.Controls.Add(c, 1, row);
            _controls.Add((f, c, toggle));
            row++;
        }
        foreach (var (f, c, _) in _controls)
        {
            if (f is not ChoiceField { DependsOn: { } dep, Resolver: { } resolve }) continue;
            var target = (ComboBox)c;
            if (_controls.FirstOrDefault(x => x.Field.Key == dep).Control is not ComboBox source) continue;
            source.SelectedIndexChanged += (_, _) =>
            {
                var previous = (target.SelectedItem as Choice)?.Value;
                target.Items.Clear();
                foreach (var item in resolve((source.SelectedItem as Choice)?.Value)) target.Items.Add(item);
                var idx = target.Items.Cast<Choice>().ToList().FindIndex(i => Equals(i.Value, previous));
                target.SelectedIndex = idx >= 0 ? idx : (target.Items.Count > 0 ? 0 : -1);
            };
        }
        var ok = new Button { Text = "Salvar", DialogResult = DialogResult.OK, AutoSize = true, Padding = new Padding(10, 2, 10, 2) };
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true, Padding = new Padding(10, 2, 10, 2) };
        var buttons = Ui.Row(ok, cancel);
        buttons.Anchor = AnchorStyles.Right;
        buttons.Margin = new Padding(0, 10, 0, 0);
        table.Controls.Add(buttons, 0, row);
        table.SetColumnSpan(buttons, 2);
        Controls.Add(table);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    private Dictionary<string, object?>? Collect()
    {
        var result = new Dictionary<string, object?>();
        foreach (var (f, c, toggle) in _controls)
        {
            switch (f)
            {
                case TextField t:
                    var text = ((TextBox)c).Text.Trim();
                    if (t.Required && text.Length == 0) { Ui.Warn($"Preencha o campo \"{t.Label}\"."); c.Focus(); return null; }
                    result[f.Key] = text;
                    break;
                case NumberField: result[f.Key] = (int)((NumericUpDown)c).Value; break;
                case OptNumberField: result[f.Key] = toggle!.Checked ? (int?)(int)((NumericUpDown)c).Value : null; break;
                case CheckField: result[f.Key] = ((CheckBox)c).Checked; break;
                case ChoiceField: result[f.Key] = (((ComboBox)c).SelectedItem as Choice)?.Value; break;
                case DateField: result[f.Key] = DateOnly.FromDateTime(((DateTimePicker)c).Value); break;
            }
        }
        return result;
    }

    public static Dictionary<string, object?>? Ask(IWin32Window? owner, string title, string? hint, params Field[] fields)
    {
        using var dlg = new FieldDialog(title, hint, fields);
        while (dlg.ShowDialog(owner) == DialogResult.OK)
        {
            var values = dlg.Collect();
            if (values is not null) return values;
        }
        return null;
    }

    public static Dictionary<string, object?>? Ask(IWin32Window? owner, string title, params Field[] fields) => Ask(owner, title, null, fields);
}

/// <summary>Lista com botões Adicionar/Editar/Remover.</summary>
internal sealed class CrudGrid<T> : Panel where T : class
{
    private readonly DataGridView _grid = Ui.Grid();
    private readonly Func<IReadOnlyList<T>> _load;
    private IReadOnlyList<T> _items = [];
    private readonly FlowLayoutPanel _buttons = new() { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(0, 4, 0, 0) };

    public CrudGrid(Func<IReadOnlyList<T>> load, (string Header, Func<T, string> Text, float Weight)[] columns, Action? add, Action<T>? edit, Action<T>? remove, string noun = "")
    {
        _load = load;
        foreach (var (header, _, weight) in columns)
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = header, FillWeight = weight * 100, SortMode = DataGridViewColumnSortMode.NotSortable });
        _grid.CellValueNeeded += (_, e) => { if (e.RowIndex >= 0 && e.RowIndex < _items.Count) e.Value = columns[e.ColumnIndex].Text(_items[e.RowIndex]); };
        _grid.VirtualMode = true;
        _grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        Controls.Add(_grid);
        Controls.Add(_buttons);
        if (add is not null) AddButton($"Adicionar {noun}".Trim(), add);
        if (edit is not null) AddButton("Editar", () => WithSelected(edit));
        if (remove is not null) AddButton("Remover", () => WithSelected(x => { if (Ui.Confirm("Remover o item selecionado?")) { remove(x); } }));
        _grid.CellDoubleClick += (_, e) => { if (edit is not null && e.RowIndex >= 0) WithSelected(edit); };
    }

    public void AddButton(string text, Action onClick) => _buttons.Controls.Add(Ui.Btn(text, onClick));
    public T? Selected => _grid.CurrentRow is { Index: >= 0 } r && r.Index < _items.Count ? _items[r.Index] : null;
    private void WithSelected(Action<T> a) { if (Selected is { } s) a(s); else Ui.Info("Selecione um item da lista."); }

    public void Reload()
    {
        _items = _load();
        _grid.RowCount = 0;
        _grid.RowCount = _items.Count;
        _grid.Invalidate();
    }
}

/// <summary>Seletor de mês/ano ligado ao estado compartilhado.</summary>
internal sealed class MonthPicker : FlowLayoutPanel
{
    private readonly AppState _state;
    private readonly ComboBox _month = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
    private readonly NumericUpDown _year = new() { Minimum = 2020, Maximum = 2099, Width = 70 };
    private bool _updating;

    public MonthPicker(AppState state)
    {
        _state = state;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        WrapContents = false;
        for (var m = 1; m <= 12; m++) _month.Items.Add(char.ToUpper(AppState.MonthName(m)[0], CultureInfo.CurrentCulture) + AppState.MonthName(m)[1..]);
        Controls.Add(Ui.Lbl("Mês:"));
        Controls.Add(_month);
        Controls.Add(_year);
        Sync();
        _month.SelectedIndexChanged += (_, _) => Push();
        _year.ValueChanged += (_, _) => Push();
        state.MonthChanged += Sync;
    }

    private void Sync()
    {
        _updating = true;
        _month.SelectedIndex = _state.Month - 1;
        _year.Value = _state.Year;
        _updating = false;
    }

    private void Push()
    {
        if (_updating) return;
        _state.SetMonth((int)_year.Value, _month.SelectedIndex + 1);
    }
}
