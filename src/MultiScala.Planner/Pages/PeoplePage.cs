using MultiScala.Data;
using MultiScala.Scheduling;

namespace MultiScala.Planner.Pages;

internal sealed class PeoplePage : PageBase
{
    private readonly CrudGrid<SectorRow> _sectors;
    private readonly CrudGrid<EmployeeRow> _employees;
    private readonly CrudGrid<AbsenceRow> _absences;
    private readonly CrudGrid<PairRuleRow> _pairs;
    private readonly GroupBox _initialBox;
    private readonly Panel _initialBody = new() { Dock = DockStyle.Fill };
    private readonly FlowLayoutPanel _sectorStateHost = new() { Dock = DockStyle.Top, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true };
    private readonly DataGridView _stateGrid = Ui.Grid(readOnly: false);
    private readonly Button _toggle;
    private bool _expanded;
    private readonly Dictionary<long, (ComboBox Team, List<long> Workers, Label WorkersLabel)> _sectorStateControls = [];

    public PeoplePage(AppState app) : base(app)
    {
        var head = Heading("Setores e colaboradores");
        head.Dock = DockStyle.Top;
        var help = Explain("Cadastre primeiro os setores; depois as pessoas. Cada pessoa precisa de um grupo (veja a aba Turnos e grupos) e, se houver rodízio de domingo, de uma equipe dominical.");
        help.Dock = DockStyle.Top;

        _sectors = new CrudGrid<SectorRow>(() => App.Store.ListSectors(),
            [("Setor", s => s.Name, 2f), ("Pessoas por domingo", s => s.SundayHeadcount.ToString(), 1f), ("Férias ao mesmo tempo (máx.)", s => s.MaxSimultaneousVacations?.ToString() ?? "sem limite", 1.3f)],
            () => EditSector(null), EditSector, RemoveSector, "setor");

        _employees = new CrudGrid<EmployeeRow>(() => App.Store.ListEmployees(),
            [("Nome", e => e.Name, 1.5f), ("Cargo", e => e.Role ?? "", 1f), ("Setor", e => SectorName(e.SectorId), 1f), ("Grupo", e => GroupName(e.GroupId), 0.9f),
             ("Equipe dominical", e => TeamName(e.SundayTeamId), 1f), ("Folga retroativa", AppState.RetroText, 2f), ("Ativo", e => e.Active ? "Sim" : "Não", 0.5f)],
            () => EditEmployee(null), EditEmployee, RemoveEmployee, "colaborador");

        _absences = new CrudGrid<AbsenceRow>(() => App.Store.ListAbsences(),
            [("Colaborador", a => EmployeeName(a.EmployeeId), 1.5f), ("Tipo", AppState.AbsenceLabel, 1.2f), ("Início", a => a.Start.ToString("dd/MM/yyyy"), 1f), ("Fim", a => a.End.ToString("dd/MM/yyyy"), 1f)],
            () => EditAbsence(null), EditAbsence, RemoveAbsence, "ausência");

        _pairs = new CrudGrid<PairRuleRow>(() => App.Store.ListPairRules(),
            [("Pessoa 1", p => EmployeeName(p.EmployeeA), 1.2f), ("Pessoa 2", p => EmployeeName(p.EmployeeB), 1.2f), ("Regra", p => PairText(p.Kind), 2f)],
            () => EditPair(null), EditPair, RemovePair, "regra");

        _toggle = Ui.Btn("Mostrar", ToggleInitial);
        var initialTop = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        initialTop.Controls.Add(Ui.Lbl("Informe como estava a equipe antes do primeiro mês gerado aqui. Depois que uma escala for publicada, o programa passa a usar a própria escala."));
        _initialBody.Controls.Add(_stateGrid);
        _initialBody.Controls.Add(_sectorStateHost);
        var saveState = Ui.Btn("Salvar situação inicial", SaveInitialState);
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true };
        bottom.Controls.Add(saveState);
        _initialBody.Controls.Add(bottom);
        _stateGrid.Dock = DockStyle.Fill;
        _initialBody.BringToFront();
        _stateGrid.BringToFront();
        foreach (var (title, readOnly, w) in new[] { ("Colaborador", true, 2f), ("Dias seguidos trabalhados", false, 1f), ("Domingos seguidos trabalhados", false, 1f),
                     ("Domingos trabalhados recentes", false, 1f), ("Sábados de folga recentes", false, 1f), ("Domingos extras devidos", false, 1f) })
            _stateGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = title, ReadOnly = readOnly, FillWeight = w * 100 });
        _stateGrid.ColumnHeadersHeight = 44;
        _stateGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

        var initialHost = new Panel();
        initialHost.Controls.Add(_initialBody);
        initialHost.Controls.Add(initialTop);
        _initialBox = new GroupBox { Text = "Situação antes do primeiro mês (opcional)", Dock = DockStyle.Top, Height = 62, Font = Ui.Bold, Margin = new Padding(0, 0, 0, 10) };
        var toggleRow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        toggleRow.Controls.Add(_toggle);
        _initialBox.Controls.Add(initialHost);
        _initialBox.Controls.Add(toggleRow);
        initialHost.Dock = DockStyle.Fill;
        initialHost.Font = Ui.Normal;
        initialHost.Visible = false;
        _initialBody.Tag = initialHost;

        var host = ScrollHost(head, help,
            Ui.Section("Setores", _sectors, 190),
            Ui.Section("Colaboradores", _employees, 340),
            Ui.Section("Ausências (férias, licenças, afastamentos e ausências especiais)", _absences, 250),
            Ui.Section("Regras entre pessoas", _pairs, 220),
            _initialBox);
        Controls.Add(host);
    }

    // ---- nomes ----
    private string SectorName(long id) => App.Store.GetSector(id)?.Name ?? "?";
    private string GroupName(long? id) => id is { } g ? App.Store.ListGroups().FirstOrDefault(x => x.Id == g)?.Name ?? "?" : "(sem grupo)";
    private string TeamName(long? id) => id is { } t ? App.Store.ListTeams().FirstOrDefault(x => x.Id == t)?.Name ?? "?" : "—";
    private string EmployeeName(long id) => App.Store.GetEmployee(id)?.Name ?? "?";

    private static string PairText(PairRuleKind k) => k switch
    {
        PairRuleKind.NaoFolgamMesmoDia => "Nunca folgam no mesmo dia",
        PairRuleKind.NaoTrabalhamMesmoTurno => "Nunca trabalham no mesmo turno",
        _ => "Trabalham e folgam juntas, no mesmo turno"
    };

    public override void Reload()
    {
        _sectors.Reload();
        _employees.Reload();
        _absences.Reload();
        _pairs.Reload();
        if (_expanded) LoadInitialState();
    }

    // ---- setores ----
    private void EditSector(SectorRow? s)
    {
        var v = FieldDialog.Ask(FindForm(), s is null ? "Novo setor" : "Editar setor", new TextField("name", "Nome do setor (ex.: Açougue)", s?.Name),
            new NumberField("sunday", "Pessoas trabalhando por domingo", s?.SundayHeadcount ?? 1, 0, 200),
            new OptNumberField("vac", "Férias ao mesmo tempo (máx.)", s?.MaxSimultaneousVacations, 0, 200, 1));
        if (v is null) return;
        App.Store.SaveSector(new SectorRow(s?.Id ?? 0, (string)v["name"]!, (int)v["sunday"]!, (int?)v["vac"], s?.Alternation ?? AlternationMode.Fixa, s?.RotationOrder ?? []));
        Reload();
    }

    private void RemoveSector(SectorRow s)
    {
        if (!Ui.Confirm($"Remover o setor {s.Name} apaga também seus turnos, grupos, equipes e colaboradores. Continuar?")) return;
        App.Store.DeleteSector(s.Id);
        Reload();
    }

    // ---- colaboradores ----
    private void EditEmployee(EmployeeRow? e)
    {
        var sectors = App.Store.ListSectors();
        if (sectors.Count == 0) { Ui.Info("Cadastre ao menos um setor antes de cadastrar colaboradores."); return; }
        var groups = App.Store.ListGroups();
        var teams = App.Store.ListTeams();
        var initialSector = e?.SectorId ?? sectors[0].Id;
        IReadOnlyList<Choice> GroupChoices(object? sector) => [new Choice(null, "(sem grupo)"), .. groups.Where(g => g.SectorId.Equals(sector)).Select(g => new Choice(g.Id, g.Name))];
        IReadOnlyList<Choice> TeamChoices(object? sector) => [new Choice(null, "(sem equipe)"), .. teams.Where(t => t.SectorId.Equals(sector)).Select(t => new Choice(t.Id, t.Name))];
        var weekStart = e?.RetroWeekStart ?? StartOfWeek(DateOnly.FromDateTime(DateTime.Today));
        var days = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday }
            .Select(d => new Choice(d, char.ToUpper(AppState.DayName(d)[0]) + AppState.DayName(d)[1..])).ToList();
        var v = FieldDialog.Ask(FindForm(), e is null ? "Novo colaborador" : "Editar colaborador",
            "Folga retroativa: informe uma semana conhecida e em qual dia dela a folga retroativa caiu. O programa calcula as outras semanas (ciclo de seis semanas).",
            new TextField("name", "Nome", e?.Name), new TextField("role", "Cargo (informativo)", e?.Role, Required: false),
            new ChoiceField("sector", "Setor", sectors.Select(s => new Choice(s.Id, s.Name)).ToList(), initialSector),
            new ChoiceField("group", "Grupo", GroupChoices(initialSector), e?.GroupId, "sector", GroupChoices),
            new ChoiceField("team", "Equipe dominical", TeamChoices(initialSector), e?.SundayTeamId, "sector", TeamChoices),
            new DateField("week", "Semana de referência (qualquer dia dela)", weekStart),
            new ChoiceField("day", "Dia da retroativa nessa semana", days, e?.RetroDay ?? DayOfWeek.Tuesday),
            new CheckField("active", "Ativo", e?.Active ?? true));
        if (v is null) return;
        App.Store.SaveEmployee(new EmployeeRow(e?.Id ?? 0, (long)v["sector"]!, (string)v["name"]!, string.IsNullOrWhiteSpace((string?)v["role"]) ? null : (string)v["role"]!,
            (long?)v["group"], (long?)v["team"], StartOfWeek((DateOnly)v["week"]!), (DayOfWeek)v["day"]!, (bool)v["active"]!));
        App.NotifyDataChanged();
        Reload();
    }

    private static DateOnly StartOfWeek(DateOnly d) => d.AddDays(-(int)d.DayOfWeek);

    private void RemoveEmployee(EmployeeRow e)
    {
        if (!Ui.Confirm($"Remover {e.Name}? As escalas já geradas deixam de ter as linhas dessa pessoa. Para só tirar da próxima escala, prefira marcar como inativo.")) return;
        App.Store.DeleteEmployee(e.Id);
        App.NotifyDataChanged();
        Reload();
    }

    // ---- ausências ----
    private void EditAbsence(AbsenceRow? a)
    {
        var employees = App.Store.ListEmployees();
        if (employees.Count == 0) { Ui.Info("Cadastre colaboradores antes de registrar ausências."); return; }
        var special = App.Store.ListSpecialAbsenceTypes();
        var kinds = new List<Choice> { new("F", "Férias"), new("L", "Licença"), new("A", "Afastamento") };
        kinds.AddRange(special.Select(t => new Choice("S" + t.Id, $"{t.Name} ({t.DaysGranted} dia(s) concedidos)")));
        object selectedKind = a?.Kind switch { AbsenceKind.Ferias => "F", AbsenceKind.Licenca => "L", AbsenceKind.Afastamento => "A", AbsenceKind.AusenciaEspecial => special.Where(t => t.Name == a.Label).Select(t => "S" + t.Id).FirstOrDefault() ?? "F", _ => "F" };
        var v = FieldDialog.Ask(FindForm(), a is null ? "Nova ausência" : "Editar ausência",
            "Para ausência especial o fim é calculado pelos dias concedidos do tipo.",
            new ChoiceField("emp", "Colaborador", employees.Select(e => new Choice(e.Id, $"{e.Name} ({SectorName(e.SectorId)})")).ToList(), a?.EmployeeId ?? employees[0].Id),
            new ChoiceField("kind", "Tipo", kinds, selectedKind),
            new DateField("start", "Início", a?.Start ?? DateOnly.FromDateTime(DateTime.Today)),
            new DateField("end", "Fim", a?.End ?? DateOnly.FromDateTime(DateTime.Today)));
        if (v is null) return;
        var start = (DateOnly)v["start"]!;
        var end = (DateOnly)v["end"]!;
        var code = (string)v["kind"]!;
        AbsenceKind kind;
        string? label = null;
        if (code.StartsWith('S'))
        {
            var t = special.First(x => "S" + x.Id == code);
            kind = AbsenceKind.AusenciaEspecial;
            label = t.Name;
            end = start.AddDays(t.DaysGranted - 1);
        }
        else kind = code switch { "L" => AbsenceKind.Licenca, "A" => AbsenceKind.Afastamento, _ => AbsenceKind.Ferias };
        if (end < start) { Ui.Warn("O fim da ausência não pode ser antes do início."); return; }
        App.Store.SaveAbsence(new AbsenceRow(a?.Id ?? 0, (long)v["emp"]!, start, end, kind, label));
        App.NotifyDataChanged();
        Reload();
    }

    private void RemoveAbsence(AbsenceRow a)
    {
        App.Store.DeleteAbsence(a.Id);
        App.NotifyDataChanged();
        Reload();
    }

    // ---- regras entre pessoas ----
    private void EditPair(PairRuleRow? p)
    {
        var employees = App.Store.ListEmployees(activeOnly: true);
        if (employees.Count < 2) { Ui.Info("Cadastre ao menos dois colaboradores ativos."); return; }
        var choices = employees.Select(e => new Choice(e.Id, $"{e.Name} ({SectorName(e.SectorId)})")).ToList();
        var v = FieldDialog.Ask(FindForm(), p is null ? "Nova regra entre pessoas" : "Editar regra", "As duas pessoas precisam ser do mesmo setor.",
            new ChoiceField("a", "Pessoa 1", choices, p?.EmployeeA ?? employees[0].Id),
            new ChoiceField("b", "Pessoa 2", choices, p?.EmployeeB ?? employees[1].Id),
            new ChoiceField("kind", "Regra", Enum.GetValues<PairRuleKind>().Select(k => new Choice(k, PairText(k))).ToList(), p?.Kind ?? PairRuleKind.NaoFolgamMesmoDia));
        if (v is null) return;
        long a = (long)v["a"]!, b = (long)v["b"]!;
        if (a == b) { Ui.Warn("Escolha duas pessoas diferentes."); return; }
        if (App.Store.GetEmployee(a)?.SectorId != App.Store.GetEmployee(b)?.SectorId) { Ui.Warn("As duas pessoas precisam ser do mesmo setor."); return; }
        App.Store.SavePairRule(new PairRuleRow(p?.Id ?? 0, (PairRuleKind)v["kind"]!, a, b));
        Reload();
    }

    private void RemovePair(PairRuleRow p)
    {
        App.Store.DeletePairRule(p.Id);
        Reload();
    }

    // ---- situação inicial ----
    private void ToggleInitial()
    {
        _expanded = !_expanded;
        _toggle.Text = _expanded ? "Recolher" : "Mostrar";
        _initialBox.Height = _expanded ? 470 : 62;
        ((Control)_initialBody.Tag!).Visible = _expanded;
        if (_expanded) LoadInitialState();
    }

    private void LoadInitialState()
    {
        var employees = App.Store.ListEmployees(activeOnly: true);
        var states = App.Store.ListEmployeeStates().ToDictionary(s => s.EmployeeId);
        _stateGrid.Rows.Clear();
        foreach (var e in employees)
        {
            states.TryGetValue(e.Id, out var s);
            var i = _stateGrid.Rows.Add($"{e.Name} ({SectorName(e.SectorId)})", s?.ConsecutiveWorkDays ?? 0, s?.ConsecutiveSundays ?? 0, s?.RecentSundays ?? 0, s?.RecentSaturdaysOff ?? 0, s?.ExtraSundaysOwed ?? 0);
            _stateGrid.Rows[i].Tag = e.Id;
        }

        _sectorStateHost.Controls.Clear();
        _sectorStateControls.Clear();
        foreach (var sector in App.Store.ListSectors())
        {
            var state = App.Store.GetSectorState(sector.Id);
            var teams = App.Store.ListTeams(sector.Id);
            var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
            combo.Items.Add(new Choice(null, "(não sei / nenhuma)"));
            foreach (var t in teams) combo.Items.Add(new Choice(t.Id, t.Name));
            var idx = combo.Items.Cast<Choice>().ToList().FindIndex(c => Equals(c.Value, state?.LastSundayTeamId));
            combo.SelectedIndex = Math.Max(0, idx);
            var workers = state?.LastReducedHolidayWorkers.ToList() ?? [];
            var label = Ui.Lbl(WorkersText(workers));
            var pick = Ui.Btn("Escolher pessoas", () =>
            {
                var chosen = PickEmployees(employees.Where(e => e.SectorId == sector.Id).ToList(), workers);
                if (chosen is null) return;
                workers.Clear();
                workers.AddRange(chosen);
                label.Text = WorkersText(workers);
            });
            _sectorStateControls[sector.Id] = (combo, workers, label);
            _sectorStateHost.Controls.Add(Ui.Row(Ui.Lbl($"{sector.Name} — equipe que trabalhou no último domingo:", bold: true), combo, Ui.Lbl("  Trabalharam no último feriado de equipe reduzida:"), label, pick));
        }
    }

    private string WorkersText(List<long> ids) => ids.Count == 0 ? "ninguém informado" : string.Join(", ", ids.Select(EmployeeName));

    private List<long>? PickEmployees(List<EmployeeRow> employees, List<long> current)
    {
        using var dlg = new Form { Text = "Quem trabalhou no último feriado de equipe reduzida", StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(340, 340), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, Font = Ui.Normal };
        var list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true };
        foreach (var e in employees) list.Items.Add(new Choice(e.Id, e.Name), current.Contains(e.Id));
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Dock = DockStyle.Bottom, Height = 32 };
        dlg.Controls.Add(list);
        dlg.Controls.Add(ok);
        dlg.AcceptButton = ok;
        return dlg.ShowDialog(FindForm()) == DialogResult.OK ? list.CheckedItems.Cast<Choice>().Select(c => (long)c.Value!).ToList() : null;
    }

    private void SaveInitialState()
    {
        _stateGrid.EndEdit();
        static int Num(object? v) => int.TryParse(Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture), out var n) ? Math.Clamp(n, 0, 366) : 0;
        App.Store.InTransaction(() =>
        {
            foreach (DataGridViewRow r in _stateGrid.Rows)
                App.Store.SaveEmployeeState(new EmployeeStateRow((long)r.Tag!, Num(r.Cells[1].Value), Num(r.Cells[2].Value), Num(r.Cells[3].Value), Num(r.Cells[4].Value), Num(r.Cells[5].Value)));
            foreach (var (sectorId, c) in _sectorStateControls)
                App.Store.SaveSectorState(new SectorStateRow(sectorId, (c.Team.SelectedItem as Choice)?.Value as long?, c.Workers));
        });
        Ui.Info("Situação inicial salva.");
    }
}
