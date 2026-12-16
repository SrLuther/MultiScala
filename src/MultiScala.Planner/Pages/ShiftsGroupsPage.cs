using MultiScala.Data;
using MultiScala.Scheduling;

namespace MultiScala.Planner.Pages;

internal sealed class ShiftsGroupsPage : PageBase
{
    private readonly ComboBox _sector = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
    private readonly CrudGrid<ShiftRow> _shifts;
    private readonly CrudGrid<GroupRow> _groups;
    private readonly CrudGrid<TeamRow> _teams;
    private readonly RadioButton _fixed = new() { Text = "Fixa: cada grupo fica sempre no mesmo turno", AutoSize = true };
    private readonly RadioButton _rotating = new() { Text = "Rotativa: os grupos trocam de turno a cada mês, na ordem abaixo", AutoSize = true };
    private readonly ListBox _order = new() { Height = 90, Width = 260 };
    private readonly DataGridView _arrangement = Ui.Grid(readOnly: false);
    private readonly Label _arrangementTitle = new() { AutoSize = true, Font = Ui.Bold };
    private bool _loading;

    public ShiftsGroupsPage(AppState app) : base(app)
    {
        var head = Heading("Turnos e grupos");
        head.Dock = DockStyle.Top;
        var help = Explain("Para cada setor: defina os turnos e quantas pessoas, no mínimo, precisam trabalhar em cada um; crie os grupos de trabalho; e diga em qual turno cada grupo fica no mês. De segunda a sábado a pessoa trabalha no turno do seu grupo; o domingo tem turno único.");
        help.Dock = DockStyle.Top;
        var topBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 8) };
        topBar.Controls.AddRange([Ui.Lbl("Setor:", bold: true), _sector, new MonthPicker(app)]);

        _shifts = new CrudGrid<ShiftRow>(() => CurrentSector is { } s ? App.Store.ListShifts(s.Id) : [],
            [("Turno", t => t.Name, 2f), ("Cobertura mínima (pessoas)", t => t.MinCoverage.ToString(), 1.2f)], () => EditShift(null), EditShift, RemoveShift, "turno");
        _shifts.AddButton("Subir", () => MoveShift(_shifts.Selected, -1));
        _shifts.AddButton("Descer", () => MoveShift(_shifts.Selected, 1));

        _groups = new CrudGrid<GroupRow>(() => CurrentSector is { } s ? App.Store.ListGroups(s.Id) : [],
            [("Grupo operacional", g => g.Name, 2f)], () => EditGroup(null), EditGroup, RemoveGroup, "grupo");

        _teams = new CrudGrid<TeamRow>(() => CurrentSector is { } s ? App.Store.ListTeams(s.Id) : [],
            [("Ordem", t => t.SortOrder.ToString(), 0.5f), ("Equipe dominical", t => t.Name, 2f)], () => EditTeam(null), EditTeam, RemoveTeam, "equipe");
        _teams.AddButton("Subir", () => MoveTeam(_teams.Selected, -1));
        _teams.AddButton("Descer", () => MoveTeam(_teams.Selected, 1));

        var alt = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false };
        var orderButtons = Ui.Row(Ui.Btn("Subir turno", () => MoveOrder(-1)), Ui.Btn("Descer turno", () => MoveOrder(1)));
        alt.Controls.AddRange([_fixed, _rotating, Ui.Lbl("Ordem do rodízio entre os turnos:"), _order, orderButtons, Ui.Btn("Salvar alternância", SaveAlternation)]);

        _arrangement.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Grupo", ReadOnly = true, FillWeight = 40 });
        _arrangement.Columns.Add(new DataGridViewComboBoxColumn { HeaderText = "Turno neste mês", DisplayMember = "Text", ValueMember = "Value", FillWeight = 60, FlatStyle = FlatStyle.Flat });
        _arrangement.DataError += (_, e) => e.ThrowException = false;
        var arrangeButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, 4, 0, 0) };
        arrangeButtons.Controls.AddRange([Ui.Btn("Sugerir disposição", SuggestAsync), Ui.Btn("Salvar disposição do mês", SaveArrangement)]);
        var arrangeHost = new Panel();
        arrangeHost.Controls.Add(_arrangement);
        arrangeHost.Controls.Add(arrangeButtons);
        arrangeHost.Controls.Add(_arrangementTitle);
        _arrangementTitle.Dock = DockStyle.Top;

        Controls.Add(ScrollHost(head, help, topBar,
            Ui.Section("Turnos do setor", _shifts, 300, HelpTexts.Shifts),
            Ui.Section("Grupos operacionais", _groups, 300, HelpTexts.Groups),
            Ui.Section("Alternância dos grupos entre os turnos", alt, 330, HelpTexts.Alternation),
            Ui.Section("Disposição dos grupos no mês", arrangeHost, 380, HelpTexts.Arrangement),
            Ui.Section("Equipes dominicais (a ordem define o rodízio)", _teams, 380, HelpTexts.SundayTeams)));

        _sector.SelectedIndexChanged += (_, _) => { if (!_loading) ReloadSector(); };
        app.MonthChanged += () => { if (Visible) LoadArrangement(); };
    }

    private SectorRow? CurrentSector => (_sector.SelectedItem as Choice)?.Value as SectorRow;

    public override void Reload()
    {
        _loading = true;
        var keep = CurrentSector?.Id;
        _sector.Items.Clear();
        foreach (var s in App.Store.ListSectors()) _sector.Items.Add(new Choice(s, s.Name));
        var idx = _sector.Items.Cast<Choice>().ToList().FindIndex(c => ((SectorRow)c.Value!).Id == keep);
        if (_sector.Items.Count > 0) _sector.SelectedIndex = Math.Max(0, idx);
        _loading = false;
        ReloadSector();
    }

    private void ReloadSector()
    {
        _shifts.Reload();
        _groups.Reload();
        _teams.Reload();
        var s = CurrentSector;
        _fixed.Checked = s is null || s.Alternation == AlternationMode.Fixa;
        _rotating.Checked = s is not null && s.Alternation == AlternationMode.Rotativa;
        _order.Items.Clear();
        if (s is not null)
        {
            var shifts = App.Store.ListShifts(s.Id);
            var ordered = s.RotationOrder.Select(id => shifts.FirstOrDefault(x => x.Id == id)).Where(x => x is not null).Cast<ShiftRow>().ToList();
            ordered.AddRange(shifts.Where(x => ordered.All(o => o.Id != x.Id)));
            foreach (var sh in ordered) _order.Items.Add(new Choice(sh.Id, sh.Name));
        }
        LoadArrangement();
    }

    // ---- turnos ----
    private void EditShift(ShiftRow? t)
    {
        if (CurrentSector is not { } s) { Ui.Info("Cadastre um setor primeiro."); return; }
        var v = FieldDialog.Ask(FindForm(), t is null ? "Novo turno" : "Editar turno", new TextField("name", "Nome do turno (ex.: Manhã)", t?.Name), new NumberField("min", "Cobertura mínima (pessoas trabalhando)", t?.MinCoverage ?? 1, 0, 999));
        if (v is null) return;
        App.Store.SaveShift(new ShiftRow(t?.Id ?? 0, s.Id, (string)v["name"]!, (int)v["min"]!, t?.SortOrder ?? 0));
        ReloadSector();
    }

    private void RemoveShift(ShiftRow t)
    {
        App.Store.DeleteShift(t.Id);
        ReloadSector();
    }

    private void MoveShift(ShiftRow? t, int delta)
    {
        if (t is null || CurrentSector is not { } s) return;
        var list = App.Store.ListShifts(s.Id).ToList();
        var i = list.FindIndex(x => x.Id == t.Id);
        var j = i + delta;
        if (j < 0 || j >= list.Count) return;
        App.Store.InTransaction(() =>
        {
            App.Store.SaveShift(list[i] with { SortOrder = list[j].SortOrder });
            App.Store.SaveShift(list[j] with { SortOrder = list[i].SortOrder });
        });
        ReloadSector();
    }

    // ---- grupos ----
    private void EditGroup(GroupRow? g)
    {
        if (CurrentSector is not { } s) { Ui.Info("Cadastre um setor primeiro."); return; }
        var v = FieldDialog.Ask(FindForm(), g is null ? "Novo grupo" : "Editar grupo", new TextField("name", "Nome do grupo (ex.: Grupo A)", g?.Name));
        if (v is null) return;
        App.Store.SaveGroup(new GroupRow(g?.Id ?? 0, s.Id, (string)v["name"]!, g?.SortOrder ?? 0));
        App.NotifyDataChanged();
        ReloadSector();
    }

    private void RemoveGroup(GroupRow g)
    {
        App.Store.DeleteGroup(g.Id);
        App.NotifyDataChanged();
        ReloadSector();
    }

    // ---- equipes ----
    private void EditTeam(TeamRow? t)
    {
        if (CurrentSector is not { } s) { Ui.Info("Cadastre um setor primeiro."); return; }
        var v = FieldDialog.Ask(FindForm(), t is null ? "Nova equipe dominical" : "Editar equipe", new TextField("name", "Nome da equipe (ex.: Equipe 1)", t?.Name));
        if (v is null) return;
        App.Store.SaveTeam(new TeamRow(t?.Id ?? 0, s.Id, (string)v["name"]!, t?.SortOrder ?? 0));
        App.NotifyDataChanged();
        ReloadSector();
    }

    private void RemoveTeam(TeamRow t)
    {
        App.Store.DeleteTeam(t.Id);
        App.NotifyDataChanged();
        ReloadSector();
    }

    private void MoveTeam(TeamRow? t, int delta)
    {
        if (t is null || CurrentSector is not { } s) return;
        var list = App.Store.ListTeams(s.Id).ToList();
        var i = list.FindIndex(x => x.Id == t.Id);
        var j = i + delta;
        if (j < 0 || j >= list.Count) return;
        App.Store.InTransaction(() =>
        {
            App.Store.SaveTeam(list[i] with { SortOrder = list[j].SortOrder });
            App.Store.SaveTeam(list[j] with { SortOrder = list[i].SortOrder });
        });
        ReloadSector();
    }

    // ---- alternância ----
    private void MoveOrder(int delta)
    {
        var i = _order.SelectedIndex;
        var j = i + delta;
        if (i < 0 || j < 0 || j >= _order.Items.Count) return;
        (_order.Items[i], _order.Items[j]) = (_order.Items[j], _order.Items[i]);
        _order.SelectedIndex = j;
    }

    private void SaveAlternation()
    {
        if (CurrentSector is not { } s) return;
        var mode = _rotating.Checked ? AlternationMode.Rotativa : AlternationMode.Fixa;
        App.Store.SaveSector(s with { Alternation = mode, RotationOrder = _order.Items.Cast<Choice>().Select(c => (long)c.Value!).ToList() });
        Ui.Info("Alternância salva.");
        Reload();
    }

    // ---- disposição mensal ----
    private void LoadArrangement()
    {
        _arrangementTitle.Text = $"Em qual turno cada grupo fica em {App.MonthLabel}?";
        _arrangement.Rows.Clear();
        if (CurrentSector is not { } s) return;
        var shifts = App.Store.ListShifts(s.Id).Select(x => new Choice(x.Id, x.Name)).ToList();
        var column = (DataGridViewComboBoxColumn)_arrangement.Columns[1];
        column.DataSource = shifts;
        var current = App.Store.GetArrangement(App.Year, App.Month);
        foreach (var g in App.Store.ListGroups(s.Id))
        {
            var i = _arrangement.Rows.Add(g.Name);
            _arrangement.Rows[i].Tag = g.Id;
            if (current.TryGetValue(g.Id, out var shiftId) && shifts.Any(x => Equals(x.Value, shiftId))) _arrangement.Rows[i].Cells[1].Value = shiftId;
        }
    }

    private void SaveArrangement()
    {
        if (CurrentSector is not { } s) return;
        _arrangement.EndEdit();
        var map = new Dictionary<long, long>();
        foreach (DataGridViewRow r in _arrangement.Rows)
        {
            if (r.Cells[1].Value is not long shift) { Ui.Warn($"Escolha o turno do grupo {r.Cells[0].Value}."); return; }
            map[(long)r.Tag!] = shift;
        }
        App.Store.SaveArrangement(App.Year, App.Month, s.Id, map);
        Ui.Info($"Disposição de {App.MonthLabel} salva.");
    }

    private async void SuggestAsync()
    {
        if (CurrentSector is not { } s) return;
        try
        {
            if (App.Store.ListGroups(s.Id).Count == 0 || App.Store.ListShifts(s.Id).Count == 0) { Ui.Info("Cadastre os turnos e os grupos do setor antes de pedir uma sugestão."); return; }
            var request = App.Builder.BuildRotationRequest(s.Id, App.Year, App.Month);
            var outcome = await Background.RunAsync(_ => App.Engine.SuggestGroupShifts(request));
            if (!outcome.Ok) { if (outcome.Error is not null) Ui.Warn(outcome.Error); return; }
            var suggestion = outcome.Value!;
            var shiftNames = App.Store.ListShifts(s.Id).ToDictionary(x => x.Id.ToString(), x => x.Name);
            var groupNames = App.Store.ListGroups(s.Id).ToDictionary(x => x.Id.ToString(), x => x.Name);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Sugestão para {App.MonthLabel} no setor {s.Name}:");
            foreach (var g in suggestion.Groups) sb.AppendLine($"  {groupNames.GetValueOrDefault(g.Id, g.Name)}  →  {shiftNames.GetValueOrDefault(g.ShiftId, "?")}");
            sb.AppendLine();
            sb.AppendLine(suggestion.Viable ? "Com esta disposição a cobertura mínima de todos os turnos é possível." : "ATENÇÃO: com esta disposição a cobertura mínima NÃO fica garantida.");
            if (suggestion.Warnings.Count > 0) { sb.AppendLine().AppendLine("Avisos:"); foreach (var w in suggestion.Warnings) sb.AppendLine("  - " + w.Message + (w.Suggestion is null ? "" : " " + w.Suggestion)); }
            if (suggestion.Alternatives.Count > 0) { sb.AppendLine().AppendLine("Alternativas:"); foreach (var a in suggestion.Alternatives) sb.AppendLine("  - " + a); }
            sb.AppendLine().AppendLine("A sugestão só será colocada no quadro; nada é salvo até você clicar em \"Salvar disposição do mês\".");
            if (!Dialogs.Text(FindForm(), "Sugestão de disposição", sb.ToString(), "Colocar no quadro", "Não usar")) return;
            foreach (DataGridViewRow r in _arrangement.Rows)
            {
                var gid = ((long)r.Tag!).ToString();
                var match = suggestion.Groups.FirstOrDefault(g => g.Id == gid);
                if (match is not null && long.TryParse(match.ShiftId, out var shiftId)) r.Cells[1].Value = shiftId;
            }
        }
        catch (Exception ex) { Program.ReportProblem(ex); }
    }
}
