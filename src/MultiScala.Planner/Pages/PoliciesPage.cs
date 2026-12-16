using MultiScala.Data;
using MultiScala.Scheduling;

namespace MultiScala.Planner.Pages;

internal sealed record HolidayView(DateOnly Date, string Name, bool National, IReadOnlyList<SpecialDayRow> Rows);

internal sealed class PoliciesPage : PageBase
{
    private readonly TextBox _company = new() { Width = 360 };
    private readonly CheckBox _closedExtra = new() { AutoSize = true, Text = "Feriado ou dia sem expediente é um descanso a mais, além das duas folgas da semana (se cair na folga retroativa, conta como ela)." };
    private readonly CheckBox _partialTwo = new() { AutoSize = true, Text = "Semana com férias, licença ou afastamento mantém as duas folgas dos dias em que a pessoa trabalha." };
    private readonly CheckBox _balance = new() { AutoSize = true, Text = "Distribuir as folgas de forma equilibrada entre os turnos do setor." };
    private readonly CheckBox _rotation = new() { AutoSize = true, Text = "Fazer rodízio entre as equipes de domingo (uma equipe só volta depois que todas as outras trabalharam)." };
    private readonly CheckBox _limitWork = new() { AutoSize = true, Text = "Nunca passar de" };
    private readonly NumericUpDown _maxWork = new() { Minimum = 2, Maximum = 13, Value = 7, Width = 55 };
    private readonly CheckBox _preferWork = new() { AutoSize = true, Text = "Preferir no máximo" };
    private readonly NumericUpDown _prefWork = new() { Minimum = 1, Maximum = 12, Value = 6, Width = 55 };
    private readonly CheckBox _limitSundays = new() { AutoSize = true, Text = "Limitar domingos seguidos de trabalho a" };
    private readonly NumericUpDown _maxSundays = new() { Minimum = 1, Maximum = 10, Value = 2, Width = 55 };
    private readonly PictureBox _logo = new() { Width = 96, Height = 48, SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White };
    private readonly NumericUpDown _holidayYear = new() { Minimum = 2020, Maximum = 2099, Width = 70 };
    private readonly CrudGrid<HolidayView> _holidays;
    private readonly CrudGrid<SpecialAbsenceTypeRow> _types;

    public PoliciesPage(AppState app) : base(app)
    {
        _holidayYear.Value = app.Year;
        _limitWork.CheckedChanged += (_, _) => _maxWork.Enabled = _limitWork.Checked;
        _preferWork.CheckedChanged += (_, _) => _prefWork.Enabled = _preferWork.Checked;
        _limitSundays.CheckedChanged += (_, _) => _maxSundays.Enabled = _limitSundays.Checked;

        var head = Heading("Políticas da empresa");
        head.Dock = DockStyle.Top;
        var help = Explain("Estas são as políticas da sua empresa. Ficam ligadas com valores padrão; ajuste conforme as normas que se aplicam a vocês. Uma política só deixa de valer numa escala se você autorizar uma exceção pontual com justificativa.");
        help.Dock = DockStyle.Top;
        var legal = new Label { Text = SystemRulesPage.LegalNotice, Dock = DockStyle.Top, AutoSize = false, Height = 58, Padding = new Padding(8, 6, 8, 6), BackColor = Color.FromArgb(255, 247, 220), Margin = new Padding(0, 0, 0, 8) };

        var companyPanel = Ui.Row(Ui.Lbl("Nome da empresa:"), _company, Ui.Btn("Salvar nome", () => { App.Store.SetCompanyName(_company.Text); App.NotifyBrandingChanged(); Ui.Info("Nome da empresa salvo."); }),
            Ui.Lbl("   Logo (sai no PDF):"), _logo, Ui.Btn("Escolher logo...", ChooseLogo), Ui.Btn("Remover logo", RemoveLogo));

        var policyPanel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
        policyPanel.Controls.AddRange([_closedExtra, _partialTwo, _balance, _rotation, Ui.Row(_preferWork, _prefWork, Ui.Lbl("dias seguidos de trabalho (o motor só passa disso quando não houver outra forma de fechar a escala, e avisa)")),
            Ui.Row(_limitWork, _maxWork, Ui.Lbl("dias seguidos de trabalho (limite rígido)")), Ui.Row(_limitSundays, _maxSundays, Ui.Lbl("domingos")),
            Ui.Btn("Salvar políticas", SavePolicies)]);
        foreach (Control c in policyPanel.Controls) c.Margin = new Padding(0, 3, 0, 3);
        // Dica curta ao passar o mouse; a explicação completa, com exemplos, fica na área "Como funciona".
        var tips = new ToolTip { AutoPopDelay = 20000 };
        Control[] policyControls = [_closedExtra, _partialTwo, _balance, _rotation, _preferWork, _limitWork, _limitSundays];
        for (var i = 0; i < policyControls.Length; i++) tips.SetToolTip(policyControls[i], HelpTexts.PolicyTips[i]);

        _holidays = new CrudGrid<HolidayView>(LoadHolidays,
            [("Data", h => h.Date.ToString("dd/MM/yyyy") + " (" + AppState.DayAbbr(h.Date.DayOfWeek) + ")", 0.9f), ("Feriado ou dia especial", h => h.Name + (h.National ? " (nacional)" : ""), 1.6f), ("Como funciona", ModeText, 2.4f)],
            AddManualHoliday, EditHoliday, RemoveHoliday, "dia especial");
        _holidays.AddButton("Concluí a conferência do ano", () => { App.Store.SetSetting(PendingService.HolidaysKey((int)_holidayYear.Value), "1"); Ui.Info("Feriados do ano marcados como conferidos."); });
        _holidayYear.ValueChanged += (_, _) => _holidays.Reload();
        var holidayTop = Ui.Row(Ui.Lbl("Ano:"), _holidayYear, Ui.Lbl("Os feriados nacionais fixos aparecem na lista; cadastre também os estaduais, municipais e dias em que a empresa fecha."));
        holidayTop.Dock = DockStyle.Top;
        var holidayHost = new Panel();
        holidayHost.Controls.Add(_holidays);
        holidayHost.Controls.Add(holidayTop);
        _holidays.Dock = DockStyle.Fill;

        _types = new CrudGrid<SpecialAbsenceTypeRow>(() => App.Store.ListSpecialAbsenceTypes(),
            [("Tipo de ausência especial", t => t.Name, 2f), ("Dias concedidos", t => t.DaysGranted.ToString(), 1f)], () => EditType(null), EditType, RemoveType, "tipo");

        var host = ScrollHost(head, help, legal,
            Ui.Section("Empresa", companyPanel, 84),
            Ui.Section("Políticas", policyPanel, 460, HelpTexts.Policies),
            Ui.Section("Feriados e dias especiais", holidayHost, 360),
            Ui.Section("Tipos de ausência especial (ex.: casamento, luto, doação de sangue)", _types, 220));
        Controls.Add(host);
    }

    private string ModeText(HolidayView h)
    {
        if (h.Rows.Count == 0) return "Expediente normal";
        var sectors = App.Store.ListSectors().ToDictionary(s => s.Id, s => s.Name);
        string Scope(long? id) => id is { } s && sectors.TryGetValue(s, out var n) ? n : "todos os setores";
        if (h.Rows.Any(r => r.Mode == HolidayMode.EquipeReduzida))
            return "Equipe reduzida: " + string.Join("; ", h.Rows.Where(r => r.Mode == HolidayMode.EquipeReduzida).Select(r => $"{Scope(r.SectorId)} {r.ReducedHeadcount} pessoa(s)"));
        var first = h.Rows[0];
        return first.Mode == HolidayMode.SemExpediente ? "Sem expediente (" + Scope(first.SectorId) + ")" : "Expediente normal";
    }

    private IReadOnlyList<HolidayView> LoadHolidays()
    {
        var year = (int)_holidayYear.Value;
        var all = App.Store.ListSpecialDays(year);
        var result = new List<HolidayView>();
        foreach (var (date, name) in NationalHolidays.ForYear(year))
            result.Add(new HolidayView(date, name, true, all.Where(r => r.Date == date && (r.Source == "nacional" || r.Name == name)).ToList()));
        var national = NationalHolidays.ForYear(year).ToHashSet();
        foreach (var g in all.Where(r => r.Source != "nacional" && !national.Contains((r.Date, r.Name))).GroupBy(r => (r.Date, r.Name)))
            result.Add(new HolidayView(g.Key.Date, g.Key.Name, false, g.ToList()));
        return result.OrderBy(h => h.Date).ToList();
    }

    public override void Reload()
    {
        _company.Text = App.Store.CompanyName;
        ShowLogo();
        var p = App.Store.GetPolicies();
        _closedExtra.Checked = p.ClosedDayIsExtraRest;
        _partialTwo.Checked = p.PartialWeekKeepsTwoRests;
        _balance.Checked = p.BalanceRestsAcrossShifts;
        _rotation.Checked = p.EnforceSundayTeamRotation;
        _limitWork.Checked = p.MaxConsecutiveWorkDays is not null;
        _maxWork.Value = Math.Clamp(p.MaxConsecutiveWorkDays ?? 7, 2, 13);
        _maxWork.Enabled = _limitWork.Checked;
        _preferWork.Checked = p.PreferredConsecutiveWorkDays is not null;
        _prefWork.Value = Math.Clamp(p.PreferredConsecutiveWorkDays ?? 6, 1, 12);
        _prefWork.Enabled = _preferWork.Checked;
        _limitSundays.Checked = p.MaxConsecutiveSundays is not null;
        _maxSundays.Value = Math.Clamp(p.MaxConsecutiveSundays ?? 2, 1, 10);
        _maxSundays.Enabled = _limitSundays.Checked;
        _holidays.Reload();
        _types.Reload();
    }

    private void SavePolicies()
    {
        if (_limitWork.Checked && _preferWork.Checked && _prefWork.Value >= _maxWork.Value)
        {
            Ui.Info("O número preferido de dias seguidos precisa ser menor que o limite rígido. Nada foi salvo.");
            return;
        }
        App.Store.SavePolicies(new PolicySettings(_closedExtra.Checked, _partialTwo.Checked, _balance.Checked, _rotation.Checked,
            _limitWork.Checked ? (int)_maxWork.Value : null, _limitSundays.Checked ? (int)_maxSundays.Value : null,
            _preferWork.Checked ? (int)_prefWork.Value : null));
        App.Store.SetSetting("PoliciesReviewed", "1", audit: false);
        Ui.Info("Políticas salvas.");
    }

    private void ShowLogo()
    {
        var old = _logo.Image;
        _logo.Image = Logos.CompanyImage(App.Store);
        old?.Dispose();
    }

    private void ChooseLogo()
    {
        using var dlg = new OpenFileDialog { Title = "Escolher o logo da empresa", Filter = "Imagens (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif" };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        try { Logos.SetCompany(App.Store, dlg.FileName); }
        catch (Exception ex) when (ex is OutOfMemoryException or ArgumentException or IOException or System.Runtime.InteropServices.ExternalException)
        {
            Ui.Warn("Não foi possível ler essa imagem. Use um arquivo PNG ou JPG.");
            return;
        }
        ShowLogo();
        App.NotifyBrandingChanged();
        Ui.Info("Logo da empresa salvo. Ele aparece no cabeçalho do PDF da escala.");
    }

    private void RemoveLogo()
    {
        Logos.RemoveCompany(App.Store);
        ShowLogo();
        App.NotifyBrandingChanged();
    }

    private void AddManualHoliday()
    {
        var v = FieldDialog.Ask(FindForm(), "Novo dia especial", "Cadastre feriados estaduais ou municipais e dias em que a empresa fecha.",
            new DateField("date", "Data", new DateOnly((int)_holidayYear.Value, 1, 1)), new TextField("name", "Nome"));
        if (v is null) return;
        EditHoliday(new HolidayView((DateOnly)v["date"]!, (string)v["name"]!, false, []));
    }

    private void EditHoliday(HolidayView h)
    {
        var sectors = App.Store.ListSectors();
        if (sectors.Count == 0) { Ui.Info("Cadastre ao menos um setor antes de definir o funcionamento no feriado."); return; }
        var result = HolidayDialog.Ask(FindForm(), h, sectors);
        if (result is null) return;
        var source = h.National ? "nacional" : "manual";
        App.Store.InTransaction(() =>
        {
            foreach (var r in h.Rows) App.Store.DeleteSpecialDay(r.Id);
            switch (result.Mode)
            {
                case HolidayMode.ExpedienteNormal:
                    if (!h.National) App.Store.SaveSpecialDay(new SpecialDayRow(0, h.Date, h.Name, HolidayMode.ExpedienteNormal, null, null, source));
                    break;
                case HolidayMode.SemExpediente:
                    App.Store.SaveSpecialDay(new SpecialDayRow(0, h.Date, h.Name, HolidayMode.SemExpediente, result.SectorScope, null, source));
                    break;
                default:
                    foreach (var (sectorId, qty) in result.Quantities)
                        App.Store.SaveSpecialDay(new SpecialDayRow(0, h.Date, h.Name, HolidayMode.EquipeReduzida, sectorId, qty, source));
                    break;
            }
        });
        _holidays.Reload();
    }

    private void RemoveHoliday(HolidayView h)
    {
        foreach (var r in h.Rows) App.Store.DeleteSpecialDay(r.Id);
        _holidays.Reload();
    }

    private void EditType(SpecialAbsenceTypeRow? t)
    {
        var v = FieldDialog.Ask(FindForm(), t is null ? "Novo tipo de ausência especial" : "Editar tipo", new TextField("name", "Nome (ex.: Casamento)", t?.Name), new NumberField("days", "Dias concedidos", t?.DaysGranted ?? 1, 1, 365));
        if (v is null) return;
        App.Store.SaveSpecialAbsenceType(new SpecialAbsenceTypeRow(t?.Id ?? 0, (string)v["name"]!, (int)v["days"]!));
        _types.Reload();
    }

    private void RemoveType(SpecialAbsenceTypeRow t)
    {
        App.Store.DeleteSpecialAbsenceType(t.Id);
        _types.Reload();
    }
}

internal sealed record HolidayChoice(HolidayMode Mode, long? SectorScope, IReadOnlyDictionary<long, int> Quantities);

/// <summary>Define como o setor funciona num feriado: normal, equipe reduzida (quantidade por setor) ou sem expediente.</summary>
internal sealed class HolidayDialog : Form
{
    private readonly RadioButton _normal = new() { Text = "Expediente normal", AutoSize = true };
    private readonly RadioButton _reduced = new() { Text = "Equipe reduzida (quantidade de pessoas por setor)", AutoSize = true };
    private readonly RadioButton _closed = new() { Text = "Sem expediente (ninguém trabalha)", AutoSize = true };
    private readonly ComboBox _scope = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly Dictionary<long, NumericUpDown> _qty = [];
    private readonly Panel _reducedPanel = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0) };
    private readonly Panel _closedPanel = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0) };

    private HolidayDialog(HolidayView h, IReadOnlyList<SectorRow> sectors)
    {
        Text = $"{h.Name} — {h.Date:dd/MM/yyyy}";
        Font = Ui.Normal;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        // A janela se ajusta ao conteúdo (quantidade de setores, fonte e escala do Windows): nada fica cortado.
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        MinimumSize = new Size(440, 0);

        var flow = new FlowLayoutPanel
        {
            Location = new Point(0, 0),
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(12)
        };
        flow.Controls.Add(Ui.Lbl("Como a empresa funciona neste dia?", bold: true));
        flow.Controls.Add(_normal);

        flow.Controls.Add(_reduced);
        var rp = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(24, 0, 0, 0) };
        var existing = h.Rows.Where(r => r.Mode == HolidayMode.EquipeReduzida).ToDictionary(r => r.SectorId ?? 0, r => r.ReducedHeadcount ?? 0);
        foreach (var s in sectors)
        {
            var n = new NumericUpDown { Minimum = 0, Maximum = 999, Width = 60, Value = Math.Clamp(existing.TryGetValue(s.Id, out var q) ? q : s.SundayHeadcount, 0, 999) };
            _qty[s.Id] = n;
            rp.Controls.Add(Ui.Lbl(s.Name + ":"));
            rp.Controls.Add(n);
        }
        _reducedPanel.Controls.Add(rp);
        flow.Controls.Add(_reducedPanel);

        flow.Controls.Add(_closed);
        _scope.Items.Add(new Choice(null, "Todos os setores"));
        foreach (var s in sectors) _scope.Items.Add(new Choice(s.Id, s.Name));
        var closedRow = Ui.Row(Ui.Lbl("Vale para:"), _scope);
        closedRow.Margin = new Padding(24, 0, 0, 0);
        _closedPanel.Controls.Add(closedRow);
        flow.Controls.Add(_closedPanel);

        var ok = new Button { Text = "Salvar", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true };
        var buttons = Ui.Row(ok, cancel);
        buttons.Margin = new Padding(0, 12, 0, 0);
        flow.Controls.Add(buttons);
        Controls.Add(flow);
        AcceptButton = ok;
        CancelButton = cancel;

        var cur = h.Rows.FirstOrDefault();
        _scope.SelectedIndex = 0;
        if (cur?.Mode == HolidayMode.SemExpediente)
        {
            _closed.Checked = true;
            var idx = _scope.Items.Cast<Choice>().ToList().FindIndex(c => Equals(c.Value, cur.SectorId));
            if (idx >= 0) _scope.SelectedIndex = idx;
        }
        else if (cur?.Mode == HolidayMode.EquipeReduzida) _reduced.Checked = true;
        else _normal.Checked = true;
        void Toggle() { _reducedPanel.Enabled = _reduced.Checked; _closedPanel.Enabled = _closed.Checked; }
        _normal.CheckedChanged += (_, _) => Toggle();
        _reduced.CheckedChanged += (_, _) => Toggle();
        _closed.CheckedChanged += (_, _) => Toggle();
        Toggle();
    }

    /// <summary>Conferência visual automatizada (--captura-feriado): desenha a janela num PNG sem mostrá-la.</summary>
    internal static void CaptureToPng(HolidayView h, IReadOnlyList<SectorRow> sectors, string path)
    {
        using var d = new HolidayDialog(h, sectors) { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000), ShowInTaskbar = false };
        d.Show();
        Application.DoEvents();
        using var bmp = new Bitmap(d.Width, d.Height);
        d.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        d.Close();
    }

    public static HolidayChoice? Ask(IWin32Window? owner, HolidayView h, IReadOnlyList<SectorRow> sectors)
    {
        using var d = new HolidayDialog(h, sectors);
        if (d.ShowDialog(owner) != DialogResult.OK) return null;
        if (d._closed.Checked) return new HolidayChoice(HolidayMode.SemExpediente, (d._scope.SelectedItem as Choice)?.Value as long?, new Dictionary<long, int>());
        if (d._reduced.Checked) return new HolidayChoice(HolidayMode.EquipeReduzida, null, d._qty.ToDictionary(k => k.Key, k => (int)k.Value.Value));
        return new HolidayChoice(HolidayMode.ExpedienteNormal, null, new Dictionary<long, int>());
    }
}
