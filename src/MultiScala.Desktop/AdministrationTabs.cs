using System.Globalization;
using System.Diagnostics;
using System.Text.Json;
using MultiScala.Infrastructure.Pdf;
using MultiScala.Infrastructure.Network;
using MultiScala.Infrastructure.Updates;

namespace MultiScala.Desktop;

internal sealed partial class MainForm
{
    private DataGridView _restDayRulesGrid = new();
    private DataGridView _retroactiveRestGrid = new();
    private DataGridView _absenceCategoriesGrid = new();
    private DataGridView _fileInventoryGrid = new();
    private TextBox _fileInventoryDatabasePath = new();
    private TextBox _fileInventoryStatus = new();
    private DataGridView _updateHistoryGrid = new();
    private DataGridView _updateHistoryBackupsGrid = new();
    private Label _updateHistoryStatus = new();
    private Label _updateTrustStatus = new();
    private IReadOnlyList<AbsenceCategoryDto> _absenceCategories = [];
    private static readonly string[] WeekdayLabels = ["Domingo", "Segunda-feira", "Terça-feira", "Quarta-feira", "Quinta-feira", "Sexta-feira", "Sábado"];
    private static readonly string[] RetroactiveWeekdayLabels = WeekdayLabels.Skip(1).ToArray();
    private static readonly string[] AvailabilityKinds = ["vacation", "leave", "blocked", "preferred_off", "required_off", "special_occurrence"];
    private static readonly string[] AvailabilityLabels = ["Férias", "Licença/afastamento", "Indisponibilidade", "Preferência de folga", "Folga obrigatéria", "Ocorrência especial"];
    private static readonly string[] HolidayKinds = ["national", "state", "municipal", "optional", "custom"];
    private static readonly string[] HolidayLabels = ["Nacional", "Estadual", "Municipal", "Ponto facultativo", "Personalizado"];

    private void BuildSchedulingRulesTab(TabPage page)
    {
        var lowerTabs = new TabControl { Dock = DockStyle.Fill };
        var retroactiveRestPage = new TabPage("Folga retroativa") { BackColor = Canvas };
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 100, WrapContents = true, AutoScroll = true, BackColor = Canvas, Padding = new Padding(4) };
        _weeklyHours = Numeric(0, 168, 42, 0.25m, 2);
        _shiftTargetMinutes = Numeric(0, 1440, 504, 15, 0);
        _sundayStaffingEnabled = new CheckBox { Text = "Limitar equipe de domingo", AutoSize = true, Margin = new Padding(8, 13, 0, 0) };
        _sundayStaffing = Numeric(0, 500, 0, 1, 0);
        _strictSundayRotation = new CheckBox { Text = "Rodízio estrito de domingos", AutoSize = true, Margin = new Padding(8, 13, 0, 0) };
        _sundayStaffingEnabled.CheckedChanged += (_, _) =>
        {
            _sundayStaffing.Enabled = _sundayStaffingEnabled.Checked;
            _strictSundayRotation.Enabled = _sundayStaffingEnabled.Checked;
            if (!_sundayStaffingEnabled.Checked) _strictSundayRotation.Checked = false;
        };
        _maxConsecutiveEnabled = new CheckBox { Text = "Limitar dias consecutivos", AutoSize = true, Margin = new Padding(8, 13, 0, 0) };
        _maxConsecutiveDays = Numeric(1, 31, 6, 1, 0);
        _maxConsecutiveEnabled.CheckedChanged += (_, _) => _maxConsecutiveDays.Enabled = _maxConsecutiveEnabled.Checked;
        var save = PrimaryButton("Salvar regras");
        var openRetroactive = SecondaryButton("Configurar folga retroativa\u2026");
        openRetroactive.AccessibleName = "Abrir configuração da folga retroativa por colaborador";
        openRetroactive.AccessibleDescription = "Escolha a primeira folga de segunda a sábado e a semana-âncora iniciada no domingo.";
        _scheduleToolTip.SetToolTip(openRetroactive, "Configure por colaborador o dia inicial, a semana-âncora e a vigência do ciclo regressivo de folgas.");
        save.Click += async (_, _) => await RunGuardedAsync(SaveSchedulingConfigAsync);
        openRetroactive.Click += (_, _) =>
        {
            lowerTabs.SelectedTab = retroactiveRestPage;
            _footer.Text = "Folga retroativa: marque Ativa, escolha a primeira folga (segunda–sábado), informe o domingo da semana-âncora e salve.";
        };
        toolbar.Controls.Add(FieldLabel("Jornada semanal (horas)")); toolbar.Controls.Add(_weeklyHours);
        toolbar.Controls.Add(FieldLabel("Meta por turno (minutos)")); toolbar.Controls.Add(_shiftTargetMinutes);
        toolbar.Controls.Add(new Label { Text = "Regime semanal: 5\u00d72 (duas folgas)", AutoSize = true, Margin = new Padding(10, 13, 0, 0), ForeColor = Navy });
        toolbar.Controls.Add(_sundayStaffingEnabled); toolbar.Controls.Add(_sundayStaffing); toolbar.Controls.Add(_strictSundayRotation);
        toolbar.Controls.Add(_maxConsecutiveEnabled); toolbar.Controls.Add(_maxConsecutiveDays); toolbar.Controls.Add(openRetroactive);
        toolbar.Controls.Add(save);

        var split = new SplitContainer { Dock = DockStyle.Fill, Size = new Size(900, 580), Orientation = Orientation.Horizontal, SplitterDistance = 280, BackColor = Canvas, Padding = new Padding(0, 8, 0, 0) };
        _shiftsGrid = EditableGrid();
        var weekdayColumn = new DataGridViewButtonColumn { Name = "days", HeaderText = "Dias da semana (selecione)", Text = "Selecionar dias...", UseColumnTextForButtonValue = false, Width = 210, FlatStyle = FlatStyle.Flat };
        _shiftsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "shiftId", HeaderText = "ID do turno", Width = 140 });
        _shiftsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "shiftName", HeaderText = "Turno", Width = 160 });
        _shiftsGrid.Columns.Add(weekdayColumn);
        _shiftsGrid.Columns.Add(new DataGridViewTimeColumn { Name = "start", HeaderText = "Início (HH:mm)", Width = 145 });
        _shiftsGrid.Columns.Add(new DataGridViewTimeColumn { Name = "breakStart", HeaderText = "Pausa inicia (HH:mm)", Width = 160 });
        _shiftsGrid.Columns.Add(new DataGridViewTimeColumn { Name = "breakEnd", HeaderText = "Pausa termina (HH:mm)", Width = 160 });
        _shiftsGrid.Columns.Add(new DataGridViewTimeColumn { Name = "end", HeaderText = "Fim (HH:mm)", Width = 145 });
        _shiftsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "break", HeaderText = "Intervalo (min)", Width = 145 });
        _shiftsGrid.CellEndEdit += (_, _) =>
        {
            UpdateStaffingShiftChoices();
            UpdateExceptionShiftChoices();
        };
        split.Panel1.Controls.Add(SectionPanel("Horários por turno e dia — selecione vários dias para repetir o mesmo ID, nome e horário; configurações antigas equivalentes aparecem agrupadas.", _shiftsGrid, new[] { "Adicionar horário", "Remover horário" }));
        var shiftsPanel = split.Panel1.Controls[0];
        var shiftsTools = shiftsPanel.Controls.OfType<FlowLayoutPanel>().FirstOrDefault();
        if (shiftsTools?.Controls.Count > 1)
        {
            shiftsTools.Controls[0].Click += (_, _) => _shiftsGrid.Rows.Add("default", "Padrão", "", "08:00", "12:00", "13:00", "17:00", "60");
            shiftsTools.Controls[1].Click += (_, _) => { if (_shiftsGrid.CurrentRow is { IsNewRow: false } current) _shiftsGrid.Rows.Remove(current); };
        }

        var staffingPage = new TabPage("Demanda por data") { BackColor = Canvas };
        var exceptionsPage = new TabPage("Horários especiais por data") { BackColor = Canvas };
        var restDaysPage = new TabPage("Folgas por dia") { BackColor = Canvas };
        _staffingGrid = EditableGrid();
        _staffingGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "date", HeaderText = "Data (AAAA-MM-DD)", Width = 200 });
        _staffingGrid.Columns.Add(new DataGridViewComboBoxColumn { Name = "day", HeaderText = "Ou dia da semana", DataSource = WeekdayLabels, Width = 180, FlatStyle = FlatStyle.Flat });
        _staffingGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "workers", HeaderText = "Mínimo / exato", Width = 150 });
        _staffingGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "maximum", HeaderText = "Máximo (opcional)", Width = 150 });
        var departments = new List<DepartmentChoice> { new(null, "Todos os setores") };
        departments.AddRange(_departments.Where(value => value.Active).Select(value => new DepartmentChoice(value.Id, value.Name)));
        _staffingGrid.Columns.Add(new DataGridViewComboBoxColumn { Name = "department", HeaderText = "Setor", DataSource = departments, DisplayMember = nameof(DepartmentChoice.Name), ValueMember = nameof(DepartmentChoice.Id), Width = 220, FlatStyle = FlatStyle.Flat });
        _staffingGrid.Columns.Add(new DataGridViewComboBoxColumn { Name = "group", HeaderText = "Grupo (opcional)", DataSource = new List<GroupChoice> { new(null, "Todos os grupos") }, DisplayMember = nameof(GroupChoice.Name), ValueMember = nameof(GroupChoice.Id), Width = 200, FlatStyle = FlatStyle.Flat });
        _staffingGrid.Columns.Add(new DataGridViewComboBoxColumn { Name = "subgroup", HeaderText = "Subgrupo (opcional)", DataSource = new List<SubgroupChoice> { new(null, "Todos os subgrupos") }, DisplayMember = nameof(SubgroupChoice.Name), ValueMember = nameof(SubgroupChoice.Id), Width = 220, FlatStyle = FlatStyle.Flat });
        _staffingGrid.Columns.Add(new DataGridViewComboBoxColumn { Name = "shift", HeaderText = "Turno (opcional)", DataSource = new List<DepartmentChoice> { new(null, "Todos os turnos") }, DisplayMember = nameof(DepartmentChoice.Name), ValueMember = nameof(DepartmentChoice.Id), Width = 190, FlatStyle = FlatStyle.Flat });
        _staffingGrid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_staffingGrid.IsCurrentCellDirty) _staffingGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _staffingGrid.CellValueChanged += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && _staffingGrid.Columns[e.ColumnIndex].Name is "date" or "day")
            {
                var row = _staffingGrid.Rows[e.RowIndex];
                row.ErrorText = string.Empty;
                row.Cells["day"].ToolTipText = string.Empty;
                row.Tag = null;
                if (_staffingGrid.Columns[e.ColumnIndex].Name == "date" && !string.IsNullOrWhiteSpace(row.Cells["date"].Value?.ToString())) row.Cells["day"].Value = null;
                if (_staffingGrid.Columns[e.ColumnIndex].Name == "day" && row.Cells["day"].Value is not null) row.Cells["date"].Value = string.Empty;
            }
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && _staffingGrid.Columns[e.ColumnIndex].Name is "department" or "group")
                RefreshStaffingScopeCellChoices(e.RowIndex);
        };
        _staffingGrid.CellBeginEdit += (_, e) =>
        {
            if (e.RowIndex >= 0) RefreshStaffingScopeCellChoices(e.RowIndex);
        };
        staffingPage.Controls.Add(SectionPanel("Informe uma data específica ou um dia da semana recorrente (nunca ambos), além do mínimo e máximo. Para quantidade exata, use o mesmo valor nos dois. Sem setor, grupo, subgrupo ou turno, a meta vale para o total correspondente.", _staffingGrid, new[] { "Adicionar data", "Remover data" }));
        _exceptionsGrid = EditableGrid();
        _exceptionsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "date", HeaderText = "Data (AAAA-MM-DD)", Width = 180 });
        _exceptionsGrid.Columns.Add(new DataGridViewComboBoxColumn { Name = "shift", HeaderText = "Turno", DataSource = new List<DepartmentChoice> { new("default", "Padrão") }, DisplayMember = nameof(DepartmentChoice.Name), ValueMember = nameof(DepartmentChoice.Id), Width = 190, FlatStyle = FlatStyle.Flat });
        _exceptionsGrid.Columns.Add(new DataGridViewTimeColumn { Name = "start", HeaderText = "Início (HH:mm)", Width = 145 });
        _exceptionsGrid.Columns.Add(new DataGridViewTimeColumn { Name = "breakStart", HeaderText = "Pausa inicia (HH:mm)", Width = 160 });
        _exceptionsGrid.Columns.Add(new DataGridViewTimeColumn { Name = "breakEnd", HeaderText = "Pausa termina (HH:mm)", Width = 160 });
        _exceptionsGrid.Columns.Add(new DataGridViewTimeColumn { Name = "end", HeaderText = "Fim (HH:mm)", Width = 145 });
        _exceptionsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "break", HeaderText = "Intervalo (min)", Width = 145 });
        exceptionsPage.Controls.Add(SectionPanel("Exceções por data e turno não alteram o horário habitual", _exceptionsGrid, new[] { "Adicionar data", "Remover data" }));
        _restDayRulesGrid = EditableGrid();
        _restDayRulesGrid.Columns.Add(new DataGridViewComboBoxColumn { Name = "day", HeaderText = "Dia da semana", DataSource = WeekdayLabels, Width = 180, FlatStyle = FlatStyle.Flat });
        _restDayRulesGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "maximumOff", HeaderText = "Máximo de folgas (0 proíbe)", Width = 220 });
        _restDayRulesGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "minimumOff", HeaderText = "Mínimo de folgas (opcional)", Width = 210 });
        var restDayDepartments = new List<DepartmentChoice> { new(null, "Todos os setores") };
        restDayDepartments.AddRange(_departments.Select(item => new DepartmentChoice(item.Id, item.Active ? item.Name : $"{item.Name} (inativo)")));
        _restDayRulesGrid.Columns.Add(new DataGridViewComboBoxColumn { Name = "department", HeaderText = "Setor (opcional)", DataSource = restDayDepartments, DisplayMember = nameof(DepartmentChoice.Name), ValueMember = nameof(DepartmentChoice.Id), Width = 220, FlatStyle = FlatStyle.Flat });
        _restDayRulesGrid.Columns.Add(new DataGridViewComboBoxColumn { Name = "group", HeaderText = "Grupo (opcional)", DataSource = new List<GroupChoice> { new(null, "Todos os grupos") }, DisplayMember = nameof(GroupChoice.Name), ValueMember = nameof(GroupChoice.Id), Width = 200, FlatStyle = FlatStyle.Flat });
        _restDayRulesGrid.Columns.Add(new DataGridViewComboBoxColumn { Name = "subgroup", HeaderText = "Subgrupo (opcional)", DataSource = new List<SubgroupChoice> { new(null, "Todos os subgrupos") }, DisplayMember = nameof(SubgroupChoice.Name), ValueMember = nameof(SubgroupChoice.Id), Width = 220, FlatStyle = FlatStyle.Flat });
        _restDayRulesGrid.Columns.Add(new DataGridViewComboBoxColumn { Name = "shift", HeaderText = "Turno (opcional)", DataSource = new List<DepartmentChoice> { new(null, "Todos os turnos") }, DisplayMember = nameof(DepartmentChoice.Name), ValueMember = nameof(DepartmentChoice.Id), Width = 200, FlatStyle = FlatStyle.Flat });
        restDaysPage.Controls.Add(SectionPanel("Configure um limite por dia da semana: máximo 0 proíbe folga; mínimo em branco não exige quantidade mínima. O limite se aplica ao escopo combinado (setor, grupo, subgrupo e turno); regras continuam opcionais.", _restDayRulesGrid, new[] { "Adicionar regra", "Remover regra" }));
        BuildRetroactiveRestPage(retroactiveRestPage);
        lowerTabs.TabPages.Add(staffingPage); lowerTabs.TabPages.Add(exceptionsPage); lowerTabs.TabPages.Add(restDaysPage); lowerTabs.TabPages.Add(retroactiveRestPage);
        split.Panel2.Controls.Add(lowerTabs);
        var staffingPanel = staffingPage.Controls[0];
        var staffingTools = staffingPanel.Controls.OfType<FlowLayoutPanel>().FirstOrDefault();
        if (staffingTools?.Controls.Count > 1)
        {
            staffingTools.Controls[0].Click += (_, _) => _staffingGrid.Rows.Add(DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), null!, "1", string.Empty, null!, null!, null!, null!);
            staffingTools.Controls[1].Click += (_, _) => { if (_staffingGrid.CurrentRow is { IsNewRow: false } current) _staffingGrid.Rows.Remove(current); };
        }
        var exceptionPanel = exceptionsPage.Controls[0];
        var exceptionTools = exceptionPanel.Controls.OfType<FlowLayoutPanel>().FirstOrDefault();
        if (exceptionTools?.Controls.Count > 1)
        {
            exceptionTools.Controls[0].Click += (_, _) => _exceptionsGrid.Rows.Add(DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "default", "08:00", "12:00", "13:00", "17:00", "60");
            exceptionTools.Controls[1].Click += (_, _) => { if (_exceptionsGrid.CurrentRow is { IsNewRow: false } current) _exceptionsGrid.Rows.Remove(current); };
        }
        var restDayPanel = restDaysPage.Controls[0];
        var restDayTools = restDayPanel.Controls.OfType<FlowLayoutPanel>().FirstOrDefault();
        if (restDayTools?.Controls.Count > 1)
        {
            restDayTools.Controls[0].Click += (_, _) => _restDayRulesGrid.Rows.Add(WeekdayLabels[0], "1", string.Empty, null!, null!, null!, null!);
            restDayTools.Controls[1].Click += (_, _) => { if (_restDayRulesGrid.CurrentRow is { IsNewRow: false } current) _restDayRulesGrid.Rows.Remove(current); };
        }
        _restDayRulesGrid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_restDayRulesGrid.IsCurrentCellDirty) _restDayRulesGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _restDayRulesGrid.CellValueChanged += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && _restDayRulesGrid.Columns[e.ColumnIndex].Name is "department" or "group")
                RefreshRestDayScopeCellChoices(e.RowIndex, _restDayRulesGrid.Columns[e.ColumnIndex].Name);
        };
        _restDayRulesGrid.CellBeginEdit += (_, e) =>
        {
            if (e.RowIndex >= 0) RefreshRestDayScopeCellChoices(e.RowIndex);
        };
        _shiftsGrid.CellContentClick += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || _shiftsGrid.Columns[e.ColumnIndex].Name != "days") return;
            var current = _shiftsGrid.Rows[e.RowIndex].Cells["days"].Value?.ToString();
            using var picker = new Form { Text = "Dias da semana", StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, ClientSize = new Size(280, 300) };
            var days = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true };
            foreach (var label in WeekdayLabels) days.Items.Add(label, current?.Split(", ", StringSplitOptions.RemoveEmptyEntries).Contains(label) == true);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var accept = new Button { Text = "Aplicar", DialogResult = DialogResult.OK, AutoSize = true };
            var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true };
            buttons.Controls.Add(accept); buttons.Controls.Add(cancel);
            picker.Controls.Add(days); picker.Controls.Add(buttons); picker.AcceptButton = accept; picker.CancelButton = cancel;
            if (picker.ShowDialog(FindForm()) == DialogResult.OK)
                _shiftsGrid.Rows[e.RowIndex].Cells["days"].Value = string.Join(", ", days.CheckedItems.Cast<string>());
        };
        page.Controls.Add(split);
        page.Controls.Add(toolbar);
    }

    private void BuildRetroactiveRestPage(TabPage page)
    {
        var tools = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = Canvas, Padding = new Padding(3, 4, 0, 6) };
        var save = PrimaryButton("Salvar configurações");
        var remove = SecondaryButton("Remover configuração");
        var copy = SecondaryButton("Replicar linha aos selecionados");
        save.Click += async (_, _) => await RunGuardedAsync(SaveRetroactiveRestConfigsAsync);
        remove.Click += async (_, _) => await RunGuardedAsync(DeleteSelectedRetroactiveRestConfigAsync);
        copy.Click += (_, _) => CopyRetroactiveRestSelection();
        tools.Controls.AddRange([save, remove, copy]);
        _retroactiveRestGrid = EditableGrid();
        _retroactiveRestGrid.MultiSelect = true;
        _retroactiveRestGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _retroactiveRestGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "employee", HeaderText = "Colaborador", ReadOnly = true, Width = 220 });
        _retroactiveRestGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "enabled", HeaderText = "Ativa", Width = 70 });
        _retroactiveRestGrid.Columns.Add(new DataGridViewComboBoxColumn { Name = "referenceDay", HeaderText = "1ª folga do ciclo (seg–sáb)", DataSource = RetroactiveWeekdayLabels, Width = 205, FlatStyle = FlatStyle.Flat });
        _retroactiveRestGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "referenceWeek", HeaderText = "Semana-âncora: domingo (AAAA-MM-DD)", Width = 285 });
        _retroactiveRestGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "effectiveFrom", HeaderText = "Vigência desde (opcional)", Width = 190 });
        _retroactiveRestGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "effectiveThrough", HeaderText = "Vigência até (opcional)", Width = 190 });
        var explanation = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 92,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.FromArgb(79, 95, 114),
            Text = "Como iniciar: marque Ativa, escolha a 1ª folga entre segunda e sábado e informe o domingo que inicia a semana-âncora. Exemplo: domingo 2027-01-03 + sábado = primeira folga em 2027-01-09; na semana seguinte o ciclo recua para sexta (2027-01-15). Continue a sequência sem reiniciar entre meses. O domingo tem rodízio próprio e não entra neste ciclo. Esta folga conta como uma das duas do 5\u00d72; a vigência é inclusiva e uma célula bloqueada é uma exceção pontual."
        };
        page.Controls.Add(_retroactiveRestGrid);
        page.Controls.Add(tools);
        page.Controls.Add(explanation);
    }

    private void CopyRetroactiveRestSelection()
    {
        var source = _retroactiveRestGrid.CurrentRow;
        if (source is null || source.IsNewRow)
        {
            _footer.Text = "Selecione a linha que servirá de referência para a configuração coletiva.";
            return;
        }
        var columns = new[] { "enabled", "referenceDay", "referenceWeek", "effectiveFrom", "effectiveThrough" };
        foreach (DataGridViewRow target in _retroactiveRestGrid.SelectedRows)
        {
            if (target.IsNewRow || target == source) continue;
            foreach (var column in columns) target.Cells[column].Value = source.Cells[column].Value;
        }
        _footer.Text = $"Configuração de referência replicada para {_retroactiveRestGrid.SelectedRows.Count - 1} colaborador(es) selecionado(s); salve para persistir.";
    }

    private async Task ReloadRetroactiveRestConfigsAsync()
    {
        if (_retroactiveRestGrid.Columns.Count == 0) return;
        var api = RequiredApi();
        var employees = await api.GetEmployeesAsync();
        var configs = await api.GetRetroactiveRestConfigsAsync();
        var byEmployee = configs.ToDictionary(item => item.EmployeeId, StringComparer.Ordinal);
        _retroactiveRestGrid.Rows.Clear();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var defaultReferenceWeek = today.AddDays(-(int)today.DayOfWeek).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        foreach (var employee in employees.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            byEmployee.TryGetValue(employee.Id, out var existing);
            var referenceDay = existing is { ReferenceDay: >= 1 and <= 6 } ? RetroactiveWeekdayLabels[existing.ReferenceDay - 1] : RetroactiveWeekdayLabels[5];
            var index = _retroactiveRestGrid.Rows.Add(employee.Name, existing?.Enabled ?? false, referenceDay,
                existing?.ReferenceWeekStart ?? defaultReferenceWeek, existing?.EffectiveFrom ?? string.Empty, existing?.EffectiveThrough ?? string.Empty);
            _retroactiveRestGrid.Rows[index].Tag = (employee, existing);
        }
    }

    private async Task SaveRetroactiveRestConfigsAsync()
    {
        var api = RequiredApi();
        _retroactiveRestGrid.EndEdit();
        var savedCount = 0;
        foreach (DataGridViewRow row in _retroactiveRestGrid.Rows)
        {
            if (row.IsNewRow || row.Tag is not ValueTuple<EmployeeDto, RetroactiveRestDto?> data) continue;
            var (employee, existing) = data;
            var enabled = row.Cells["enabled"].Value is true;
            var referenceDay = Array.IndexOf(RetroactiveWeekdayLabels, row.Cells["referenceDay"].Value?.ToString()) + 1;
            var referenceWeek = row.Cells["referenceWeek"].Value?.ToString()?.Trim() ?? string.Empty;
            var from = row.Cells["effectiveFrom"].Value?.ToString()?.Trim();
            var through = row.Cells["effectiveThrough"].Value?.ToString()?.Trim();
            from = string.IsNullOrWhiteSpace(from) ? null : from;
            through = string.IsNullOrWhiteSpace(through) ? null : through;
            if (referenceDay is < 1 or > 6 || !DateOnly.TryParseExact(referenceWeek, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var weekStart) || weekStart.DayOfWeek != DayOfWeek.Sunday)
                throw new InvalidOperationException($"{employee.Name}: informe um dia entre segunda e sábado e uma semana de referência iniciada no domingo.");
            foreach (var (date, label) in new[] { (from, "início"), (through, "fim") })
                if (date is not null && !DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    throw new InvalidOperationException($"{employee.Name}: a data de {label} da vigência deve usar AAAA-MM-DD.");
            if (from is not null && through is not null && string.CompareOrdinal(from, through) > 0)
                throw new InvalidOperationException($"{employee.Name}: o início da vigência não pode ser posterior ao fim.");

            var request = new RetroactiveRestRequest(enabled, referenceDay, referenceWeek, from, through);
            if (existing is null && !enabled) continue;
            if (existing is not null && existing.Enabled == enabled && existing.ReferenceDay == referenceDay
                && existing.ReferenceWeekStart == referenceWeek && existing.EffectiveFrom == from && existing.EffectiveThrough == through) continue;
            await api.SaveRetroactiveRestConfigAsync(employee.Id, request);
            savedCount++;
        }
        await ReloadRetroactiveRestConfigsAsync();
        _footer.Text = $"Folgas retroativas salvas: {savedCount} configuração(ões) alterada(s).";
        await ReloadSchedulesAsync(_currentSchedule?.Id);
    }

    private async Task DeleteSelectedRetroactiveRestConfigAsync()
    {
        if (_retroactiveRestGrid.CurrentRow?.Tag is not ValueTuple<EmployeeDto, RetroactiveRestDto?> data || data.Item2 is null)
        {
            _footer.Text = "Selecione um colaborador com configuração salva para removê-la.";
            return;
        }
        if (MessageBox.Show(this, $"Remover a referência retroativa de {data.Item1.Name}? A escala atual não será alterada.", "Remover configuração", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        await RequiredApi().DeleteRetroactiveRestConfigAsync(data.Item1.Id);
        await ReloadRetroactiveRestConfigsAsync();
        _footer.Text = "Configuração de folga retroativa removida. Escalas existentes foram preservadas.";
    }

    private void BuildGroupsTab(TabPage page)
    {
        var subTabs = new TabControl { Dock = DockStyle.Fill };
        var assignmentsPage = new TabPage("Atribuições") { BackColor = Canvas };
        var operationalPage = new TabPage("Grupos operacionais") { BackColor = Canvas };
        var sundayPage = new TabPage("Grupos dominicais") { BackColor = Canvas };

        // === Tab: Atribuições — employee-centric assignment grid ===
        _employeeGroupAssignmentsGrid = CreateGrid();
        _employeeGroupAssignmentsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "employee", HeaderText = "Colaborador", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true });
        _employeeGroupAssignmentsGrid.Columns.Add(new DataGridViewComboBoxColumn { Name = "operationalGroup", HeaderText = "Grupo operacional", Width = 220, FlatStyle = FlatStyle.Flat, DisplayMember = "Name", ValueMember = "Id" });
        _employeeGroupAssignmentsGrid.Columns.Add(new DataGridViewComboBoxColumn { Name = "sundayGroup", HeaderText = "Grupo dominical", Width = 220, FlatStyle = FlatStyle.Flat, DisplayMember = "Name", ValueMember = "Id" });
        _employeeGroupAssignmentsGrid.DataError += (_, e) => e.Cancel = true;
        _employeeGroupAssignmentsGrid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_employeeGroupAssignmentsGrid.IsCurrentCellDirty) _employeeGroupAssignmentsGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _employeeGroupAssignmentsGrid.CellValueChanged += async (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (_employeeGroupAssignmentsGrid.Rows[e.RowIndex].Tag is not EmployeeDto emp) return;
            var colName = _employeeGroupAssignmentsGrid.Columns[e.ColumnIndex].Name;
            if (colName == "operationalGroup")
            {
                var groupId = _employeeGroupAssignmentsGrid.Rows[e.RowIndex].Cells["operationalGroup"].Value as string;
                await RunGuardedAsync(async () => await RequiredApi().UpdateEmployeeGroupAsync(emp.Id, emp, groupId));
            }
            else if (colName == "sundayGroup")
            {
                var sundayGroupId = _employeeGroupAssignmentsGrid.Rows[e.RowIndex].Cells["sundayGroup"].Value as string;
                await RunGuardedAsync(async () => await RequiredApi().UpdateEmployeeSundayGroupAsync(emp.Id, emp, sundayGroupId));
            }
        };
        var assignToolbar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = Canvas, Padding = new Padding(4, 4, 0, 6) };
        var newOpGroup = PrimaryButton("+ Grupo operacional");
        var newSundayGroup = SecondaryButton("+ Grupo dominical");
        var configureAlternation = SecondaryButton("Configurar alternância\u2026");
        newOpGroup.Click += async (_, _) => await RunGuardedAsync(async () => { await AddGroupAsync(); await ReloadEmployeeGroupAssignmentsAsync(); });
        newSundayGroup.Click += async (_, _) => await RunGuardedAsync(AddSundayGroupAsync);
        configureAlternation.Click += (_, _) => { subTabs.SelectedTab = operationalPage; _footer.Text = "Selecione o grupo e clique em Editar para configurar a inversão mensal."; };
        assignToolbar.Controls.AddRange([newOpGroup, newSundayGroup, configureAlternation]);
        assignmentsPage.Controls.Add(_employeeGroupAssignmentsGrid);
        assignmentsPage.Controls.Add(assignToolbar);
        assignmentsPage.Controls.Add(new Label { Text = "Selecione o grupo de cada colaborador nos dropdowns. As alterações são salvas automaticamente.", Dock = DockStyle.Top, Height = 28, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.FromArgb(81, 91, 105), Padding = new Padding(4, 0, 0, 0) });

        // === Tab: Grupos operacionais (existing) ===
        var tools = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = Canvas, Padding = new Padding(3, 4, 0, 6) };
        var add = PrimaryButton("Novo grupo"); var edit = SecondaryButton("Editar"); var remove = SecondaryButton("Excluir"); var subgroups = SecondaryButton("Subgrupos\u2026");
        add.Click += async (_, _) => await RunGuardedAsync(AddGroupAsync);
        edit.Click += async (_, _) => await RunGuardedAsync(EditGroupAsync);
        remove.Click += async (_, _) => await RunGuardedAsync(DeleteGroupAsync);
        subgroups.Click += async (_, _) => await RunGuardedAsync(ManageSubgroupsAsync);
        tools.Controls.AddRange([add, edit, remove, subgroups]);
        _groupsGrid = CreateGrid();
        _groupsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "Grupo", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _groupsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "department", HeaderText = "Setor", Width = 220 });
        _groupsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "subgroups", HeaderText = "Subgrupos", Width = 240 });
        _groupsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "min", HeaderText = "Mínimo", Width = 100 });
        _groupsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "max", HeaderText = "Máximo", Width = 100 });
        _groupsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "shift", HeaderText = "Turno base", Width = 150 });
        _groupsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "alternateShift", HeaderText = "Turno alternado", Width = 160 });
        _groupsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "weekly", HeaderText = "Jornada semanal", Width = 170 });
        _groupsGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "invert", HeaderText = "Inversão mensal", Width = 130 });
        operationalPage.Controls.Add(_groupsGrid); operationalPage.Controls.Add(tools);

        // === Tab: Grupos dominicais ===
        var sundayTools = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = Canvas, Padding = new Padding(3, 4, 0, 6) };
        var addSunday = PrimaryButton("Novo grupo dominical"); var editSunday = SecondaryButton("Editar"); var removeSunday = SecondaryButton("Excluir");
        addSunday.Click += async (_, _) => await RunGuardedAsync(AddSundayGroupAsync);
        editSunday.Click += async (_, _) => await RunGuardedAsync(EditSundayGroupAsync);
        removeSunday.Click += async (_, _) => await RunGuardedAsync(DeleteSundayGroupAsync);
        sundayTools.Controls.AddRange([addSunday, editSunday, removeSunday]);
        _sundayGroupsGrid = CreateGrid();
        _sundayGroupsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "Grupo dominical", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _sundayGroupsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "department", HeaderText = "Setor", Width = 220 });
        _sundayGroupsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "workers", HeaderText = "Colaboradores por domingo", Width = 200 });
        sundayPage.Controls.Add(_sundayGroupsGrid); sundayPage.Controls.Add(sundayTools);
        sundayPage.Controls.Add(new Label { Text = "Grupos dominicais são independentes dos grupos operacionais. Configure quantos colaboradores de cada grupo trabalham por domingo.", Dock = DockStyle.Bottom, Height = 36, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.FromArgb(81, 91, 105) });

        subTabs.TabPages.Add(assignmentsPage);
        subTabs.TabPages.Add(operationalPage);
        subTabs.TabPages.Add(sundayPage);
        subTabs.SelectedIndexChanged += async (_, _) =>
        {
            if (subTabs.SelectedTab == assignmentsPage) await RunGuardedAsync(ReloadEmployeeGroupAssignmentsAsync);
            else if (subTabs.SelectedTab == operationalPage) await RunGuardedAsync(ReloadGroupsAsync);
            else if (subTabs.SelectedTab == sundayPage) await RunGuardedAsync(ReloadSundayGroupsAsync);
        };
        page.Controls.Add(subTabs);
    }

    private void BuildAvailabilityTab(TabPage page)
    {
        var subTabs = new TabControl { Dock = DockStyle.Fill };
        var periodsPage = new TabPage("Férias e ocorrências") { BackColor = Canvas, Padding = new Padding(6) };
        var categoriesPage = new TabPage("Categorias de ausência") { BackColor = Canvas, Padding = new Padding(6) };
        var tools = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = Canvas, Padding = new Padding(3, 4, 0, 6) };
        var add = PrimaryButton("Cadastrar período"); var edit = SecondaryButton("Editar"); var remove = SecondaryButton("Excluir");
        add.Click += async (_, _) => await RunGuardedAsync(AddAvailabilityAsync);
        edit.Click += async (_, _) => await RunGuardedAsync(EditAvailabilityAsync);
        remove.Click += async (_, _) => await RunGuardedAsync(DeleteAvailabilityAsync);
        tools.Controls.AddRange([add, edit, remove]);
        _availabilityGrid = CreateGrid();
        _availabilityGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "employee", HeaderText = "Colaborador", Width = 190 });
        _availabilityGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "period", HeaderText = "Período", Width = 210 });
        _availabilityGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "kind", HeaderText = "Tipo", Width = 180 });
        _availabilityGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "blocks", HeaderText = "Impede trabalho", Width = 130 });
        _availabilityGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "note", HeaderText = "Observação pública", Width = 220 });
        _availabilityGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "privateNote", HeaderText = "Observação privada", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        periodsPage.Controls.Add(_availabilityGrid); periodsPage.Controls.Add(tools);
        periodsPage.Controls.Add(new Label { Text = "Não cadastre diagnósticos ou outros dados médicos sensíveis. A observação desta aba é pública.", Dock = DockStyle.Bottom, Height = 36, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.FromArgb(95, 110, 128) });

        var categoryTools = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = Canvas, Padding = new Padding(3, 4, 0, 6) };
        var addCategory = PrimaryButton("Nova categoria"); var editCategory = SecondaryButton("Editar");
        var deactivateCategory = SecondaryButton("Desativar"); var refreshCategories = SecondaryButton("Atualizar");
        addCategory.Click += async (_, _) => await RunGuardedAsync(AddAbsenceCategoryAsync);
        editCategory.Click += async (_, _) => await RunGuardedAsync(EditAbsenceCategoryAsync);
        deactivateCategory.Click += async (_, _) => await RunGuardedAsync(DeactivateAbsenceCategoryAsync);
        refreshCategories.Click += async (_, _) => await RunGuardedAsync(ReloadAbsenceCategoriesAsync);
        categoryTools.Controls.AddRange([addCategory, editCategory, deactivateCategory, refreshCategories]);
        _absenceCategoriesGrid = CreateGrid();
        _absenceCategoriesGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "Categoria", Width = 180 });
        _absenceCategoriesGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "abbreviation", HeaderText = "Sigla", Width = 80 });
        _absenceCategoriesGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "description", HeaderText = "Descrição", Width = 220 });
        _absenceCategoriesGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "color", HeaderText = "Cor", Width = 90 });
        _absenceCategoriesGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "active", HeaderText = "Ativa", Width = 70 });
        _absenceCategoriesGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "blocks", HeaderText = "Impede trabalho", Width = 115 });
        _absenceCategoriesGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "ordinary", HeaderText = "Conta como folga", Width = 120 });
        _absenceCategoriesGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "scheduled", HeaderText = "Entra na jornada", Width = 115 });
        _absenceCategoriesGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "rotation", HeaderText = "Afeta rodízio", Width = 100 });
        _absenceCategoriesGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "public", HeaderText = "Visível ao público", Width = 115 });
        _absenceCategoriesGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "publicNote", HeaderText = "Nota pública", Width = 200 });
        _absenceCategoriesGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "privateNote", HeaderText = "Nota administrativa privada", Width = 220 });
        categoriesPage.Controls.Add(_absenceCategoriesGrid); categoriesPage.Controls.Add(categoryTools);
        categoriesPage.Controls.Add(new Label { Text = "A observação privada não é pública. Atualmente, impedir trabalho e contar como folga ordinária são aplicados ao registro; jornada prevista, rodízio e visibilidade pública são metadados e ainda não alteram cálculos nem a página pública.", Dock = DockStyle.Bottom, Height = 48, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.FromArgb(95, 110, 128) });
        subTabs.TabPages.Add(periodsPage); subTabs.TabPages.Add(categoriesPage);
        page.Controls.Add(subTabs);
    }

    private void BuildHolidaysTab(TabPage page)
    {
        var tools = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = Canvas, Padding = new Padding(3, 4, 0, 6) };
        var add = PrimaryButton("Cadastrar regra de data"); var edit = SecondaryButton("Editar"); var toggle = SecondaryButton("Ativar / desativar");
        var refresh = SecondaryButton("Atualizar lista");
        var importYearLabel = new Label { Text = "Ano", AutoSize = true, Margin = new Padding(10, 11, 0, 0), ForeColor = Navy };
        var importYear = new NumericUpDown { Minimum = 2000, Maximum = 2100, Value = Math.Clamp(DateTime.Today.Year, 2000, 2100), Width = 78, Margin = new Padding(4, 6, 0, 0) };
        var importNational = SecondaryButton("Importar feriados nacionais");
        importNational.AccessibleName = "Importar feriados nacionais do ano selecionado";
        importNational.AccessibleDescription = "Inclui datas ausentes do catálogo nacional local, sem substituir regras existentes. A importação não determina obrigações legais nem se a operação deve funcionar.";
        add.Click += async (_, _) => await RunGuardedAsync(AddHolidayAsync);
        edit.Click += async (_, _) => await RunGuardedAsync(EditHolidayAsync);
        toggle.Click += async (_, _) => await RunGuardedAsync(ToggleHolidayActiveAsync);
        refresh.Click += async (_, _) => await RunGuardedAsync(ReloadHolidaysAsync);
        importNational.Click += async (_, _) => await RunGuardedAsync(() => ImportNationalHolidaysAsync(decimal.ToInt32(importYear.Value)));
        tools.Controls.AddRange([add, edit, toggle, refresh, importYearLabel, importYear, importNational]);
        _holidaysGrid = CreateGrid();
        _holidaysGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "date", HeaderText = "Data", Width = 110 });
        _holidaysGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "Nome", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _holidaysGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "kind", HeaderText = "Classificação", Width = 150 });
        _holidaysGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "scope", HeaderText = "Escopo", Width = 180 });
        _holidaysGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "state", HeaderText = "Estado", Width = 90 });
        _holidaysGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "work", HeaderText = "Política", Width = 130 });
        _holidaysGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "staff", HeaderText = "Equipe mín./máx.", Width = 130 });
        _holidaysGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "hours", HeaderText = "Horário especial", Width = 160 });
        _holidaysGrid.AccessibleDescription = "Regras de feriado e operação por data, globais ou por setor. Uma regra ativa de setor prevalece sobre a global na mesma data.";
        page.Controls.Add(_holidaysGrid); page.Controls.Add(tools);
    }

    private void BuildAuditTab(TabPage page)
    {
        var tools = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, AutoScroll = true, BackColor = Canvas, Padding = new Padding(3, 4, 0, 0) };
        var refresh = SecondaryButton("Atualizar auditoria");
        refresh.Click += async (_, _) => await RunGuardedAsync(ReloadAuditAsync);
        var selectDatabase = SecondaryButton("Selecionar outro banco\u2026");
        selectDatabase.AccessibleDescription = "Validar e trocar o arquivo SQLite em uso. A troca encerra a sessão atual, mantém ambos os arquivos intactos e exige nova entrada.";
        selectDatabase.Click += async (_, _) => await RunGuardedAsync(SelectMasterDatabaseAsync);
        tools.Controls.Add(refresh);
        tools.Controls.Add(selectDatabase);
        _auditGrid = CreateGrid();
        _auditGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "created", HeaderText = "Data/hora", Width = 180 });
        _auditGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "user", HeaderText = "Usuário", Width = 150 });
        _auditGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "event", HeaderText = "Operação", Width = 190 });
        _auditGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "entity", HeaderText = "Registro", Width = 220 });
        _auditGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "details", HeaderText = "Detalhes", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        page.Controls.Add(_auditGrid); page.Controls.Add(tools);
    }

    private async Task ReloadSchedulingConfigAsync()
    {
        var config = await RequiredApi().GetSchedulingConfigAsync();
        _weeklyHours.Value = Math.Clamp(config.WeeklyMinutes / 60m, _weeklyHours.Minimum, _weeklyHours.Maximum);
        _shiftTargetMinutes.Value = Math.Clamp(config.TargetWorkMinutesPerShift, _shiftTargetMinutes.Minimum, _shiftTargetMinutes.Maximum);
        _sundayStaffingEnabled.Checked = config.SundayStaffing.HasValue;
        _sundayStaffing.Enabled = _sundayStaffingEnabled.Checked;
        _strictSundayRotation.Checked = config.StrictSundayRotation;
        _strictSundayRotation.Enabled = _sundayStaffingEnabled.Checked;
        _sundayStaffing.Value = Math.Clamp(config.SundayStaffing ?? 0, _sundayStaffing.Minimum, _sundayStaffing.Maximum);
        _maxConsecutiveEnabled.Checked = config.MaxConsecutiveWorkDays.HasValue;
        _maxConsecutiveDays.Enabled = _maxConsecutiveEnabled.Checked;
        _maxConsecutiveDays.Value = Math.Clamp(config.MaxConsecutiveWorkDays ?? 6, _maxConsecutiveDays.Minimum, _maxConsecutiveDays.Maximum);
        _shiftsGrid.Rows.Clear();
        _shiftNames = config.Shifts
            .GroupBy(item => string.IsNullOrWhiteSpace(item.ShiftId) ? "default" : item.ShiftId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Select(item => item.Name).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)) ?? group.Key, StringComparer.OrdinalIgnoreCase);
        var groupedShiftRules = config.Shifts.Where(shift => shift.DayOfWeek is >= 0 and <= 6)
            .GroupBy(shift => (shift.ShiftId, shift.Name, shift.StartTime, shift.BreakStartTime, shift.BreakEndTime, shift.EndTime, shift.BreakMinutes))
            .OrderBy(group => group.Min(shift => shift.DayOfWeek));
        foreach (var group in groupedShiftRules)
            _shiftsGrid.Rows.Add(group.Key.ShiftId, group.Key.Name ?? group.Key.ShiftId,
                string.Join(", ", group.Select(shift => WeekdayLabels[shift.DayOfWeek]).Distinct()), group.Key.StartTime,
                group.Key.BreakStartTime ?? string.Empty, group.Key.BreakEndTime ?? string.Empty, group.Key.EndTime, group.Key.BreakMinutes);
        UpdateStaffingShiftChoices();
        UpdateExceptionShiftChoices(config.ShiftExceptions);
        _staffingGrid.Rows.Clear();
        foreach (var demand in config.DailyStaffing)
        {
            var validWeekday = demand.DayOfWeek is >= 0 and <= 6;
            var index = _staffingGrid.Rows.Add(demand.Date ?? string.Empty, validWeekday ? WeekdayLabels[demand.DayOfWeek!.Value] : null!, demand.RequiredWorkers, demand.MaximumWorkers?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                demand.DepartmentId!, demand.GroupId!, demand.SubgroupId!, demand.ShiftId!);
            if (demand.DayOfWeek.HasValue && !validWeekday)
            {
                var message = $"Dia da semana inválido ({demand.DayOfWeek.Value}); corrija para um valor entre 0 e 6. Os demais valores da regra foram preservados.";
                _staffingGrid.Rows[index].Tag = demand;
                _staffingGrid.Rows[index].ErrorText = message;
                _staffingGrid.Rows[index].Cells["day"].ToolTipText = message;
            }
        }
        _exceptionsGrid.Rows.Clear();
        foreach (var exception in config.ShiftExceptions ?? [])
            _exceptionsGrid.Rows.Add(exception.Date, exception.ShiftId, exception.StartTime, exception.BreakStartTime ?? string.Empty, exception.BreakEndTime ?? string.Empty, exception.EndTime, exception.BreakMinutes);
        UpdateRestDayDepartmentChoices(config.RestDayRules);
        UpdateRestDayShiftChoices(config.RestDayRules);
        _restDayRulesGrid.Rows.Clear();
        foreach (var rule in config.RestDayRules ?? [])
            if (rule.DayOfWeek is >= 0 and <= 6)
                _restDayRulesGrid.Rows.Add(WeekdayLabels[rule.DayOfWeek], rule.MaximumOff, rule.MinimumOff?.ToString(CultureInfo.InvariantCulture) ?? string.Empty, rule.DepartmentId!, rule.GroupId!, rule.SubgroupId!, rule.ShiftId!);
        foreach (DataGridViewRow row in _restDayRulesGrid.Rows)
            if (!row.IsNewRow) RefreshRestDayScopeCellChoices(row.Index);
        await ReloadRetroactiveRestConfigsAsync();
    }

    private List<DepartmentChoice> GetShiftChoices()
    {
        var choices = _shiftsGrid.Rows.Cast<DataGridViewRow>().Where(row => !row.IsNewRow)
            .Select(row => new DepartmentChoice(row.Cells["shiftId"].Value?.ToString()?.Trim(), row.Cells["shiftName"].Value?.ToString()?.Trim() ?? string.Empty))
            .Where(choice => !string.IsNullOrWhiteSpace(choice.Id))
            .GroupBy(choice => choice.Id!, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First()).ToList();
        if (!choices.Any(choice => string.Equals(choice.Id, "default", StringComparison.OrdinalIgnoreCase)))
            choices.Insert(0, new DepartmentChoice("default", "Padrão"));
        return choices;
    }

    private void UpdateStaffingShiftChoices()
    {
        if (_staffingGrid.Columns["shift"] is not DataGridViewComboBoxColumn column) return;
        var selected = _staffingGrid.Rows.Cast<DataGridViewRow>().Where(row => !row.IsNewRow)
            .Select(row => row.Cells["shift"].Value).ToArray();
        var choices = new List<DepartmentChoice> { new(null, "Todos os turnos") };
        choices.AddRange(GetShiftChoices());
        foreach (var unknownId in selected.Select(value => value?.ToString()).Where(value => !string.IsNullOrWhiteSpace(value) && !choices.Any(choice => choice.Id == value)))
            choices.Add(new DepartmentChoice(unknownId, $"Turno removido ({unknownId})"));
        column.DataSource = choices;
        column.DisplayMember = nameof(DepartmentChoice.Name);
        column.ValueMember = nameof(DepartmentChoice.Id);
        for (var index = 0; index < selected.Length && index < _staffingGrid.Rows.Count; index++)
            _staffingGrid.Rows[index].Cells["shift"].Value = selected[index];
    }

    private void UpdateExceptionShiftChoices(IReadOnlyList<ShiftExceptionDto>? existingExceptions = null)
    {
        if (_exceptionsGrid.Columns["shift"] is not DataGridViewComboBoxColumn column) return;
        var selected = _exceptionsGrid.Rows.Cast<DataGridViewRow>().Where(row => !row.IsNewRow)
            .Select(row => row.Cells["shift"].Value).ToArray();
        var choices = GetShiftChoices();
        foreach (var exception in existingExceptions ?? [])
        {
            if (choices.All(choice => choice.Id != exception.ShiftId))
                choices.Add(new DepartmentChoice(exception.ShiftId, exception.Name ?? $"Turno não configurado ({exception.ShiftId})"));
        }
        foreach (var unknownId in selected.Select(value => value?.ToString()).Where(value => !string.IsNullOrWhiteSpace(value) && choices.All(choice => choice.Id != value)))
            choices.Add(new DepartmentChoice(unknownId, $"Turno removido ({unknownId})"));
        column.DataSource = choices;
        column.DisplayMember = nameof(DepartmentChoice.Name);
        column.ValueMember = nameof(DepartmentChoice.Id);
        for (var index = 0; index < selected.Length && index < _exceptionsGrid.Rows.Count; index++)
            _exceptionsGrid.Rows[index].Cells["shift"].Value = selected[index];
    }

    private void UpdateStaffingGroupChoices()
    {
        if (_staffingGrid.Columns["group"] is not DataGridViewComboBoxColumn groupColumn ||
            _staffingGrid.Columns["subgroup"] is not DataGridViewComboBoxColumn subgroupColumn) return;
        var selectedGroups = _staffingGrid.Rows.Cast<DataGridViewRow>().Where(row => !row.IsNewRow)
            .Select(row => row.Cells["group"].Value).ToArray();
        var selectedSubgroups = _staffingGrid.Rows.Cast<DataGridViewRow>().Where(row => !row.IsNewRow)
            .Select(row => row.Cells["subgroup"].Value).ToArray();
        var groups = new List<GroupChoice> { new(null, "Todos os grupos") };
        groups.AddRange(_workGroups.Select(group => new GroupChoice(group.Id, group.Name)));
        foreach (var unknownId in selectedGroups.Select(value => value?.ToString()).Where(value => !string.IsNullOrWhiteSpace(value) && groups.All(choice => choice.Id != value)))
            groups.Add(new GroupChoice(unknownId, $"Grupo removido ({unknownId})"));
        groupColumn.DataSource = groups;
        groupColumn.DisplayMember = nameof(GroupChoice.Name);
        groupColumn.ValueMember = nameof(GroupChoice.Id);

        var subgroups = new List<SubgroupChoice> { new(null, "Todos os subgrupos") };
        subgroups.AddRange(_workSubgroups.Select(item =>
        {
            var parentName = _workGroups.FirstOrDefault(group => group.Id == item.GroupId)?.Name ?? "Grupo";
            return new SubgroupChoice(item.Id, $"{item.Name} \u2014 {parentName}", item.GroupId);
        }));
        foreach (var unknownId in selectedSubgroups.Select(value => value?.ToString()).Where(value => !string.IsNullOrWhiteSpace(value) && subgroups.All(choice => choice.Id != value)))
            subgroups.Add(new SubgroupChoice(unknownId, $"Subgrupo removido ({unknownId})"));
        subgroupColumn.DataSource = subgroups;
        subgroupColumn.DisplayMember = nameof(SubgroupChoice.Name);
        subgroupColumn.ValueMember = nameof(SubgroupChoice.Id);
        for (var index = 0; index < selectedGroups.Length && index < _staffingGrid.Rows.Count; index++)
        {
            _staffingGrid.Rows[index].Cells["group"].Value = selectedGroups[index];
            _staffingGrid.Rows[index].Cells["subgroup"].Value = selectedSubgroups[index];
            RefreshStaffingScopeCellChoices(index);
        }
    }

    private void RefreshStaffingScopeCellChoices(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= _staffingGrid.Rows.Count || _staffingGrid.Rows[rowIndex].IsNewRow) return;
        var row = _staffingGrid.Rows[rowIndex];
        var departmentId = row.Cells["department"].Value?.ToString();
        var selectedGroupId = row.Cells["group"].Value?.ToString();
        var groupCell = row.Cells["group"] as DataGridViewComboBoxCell;
        var groupChoices = new List<GroupChoice> { new(null, "Todos os grupos") };
        groupChoices.AddRange(_workGroups
            .Where(group => string.IsNullOrWhiteSpace(departmentId) || group.DepartmentId == departmentId)
            .Select(group => new GroupChoice(group.Id, group.Name)));
        if (!string.IsNullOrWhiteSpace(selectedGroupId) && groupChoices.All(choice => choice.Id != selectedGroupId))
        {
            var selectedGroup = _workGroups.FirstOrDefault(group => group.Id == selectedGroupId);
            var suffix = selectedGroup is null ? "grupo removido" : "grupo pertence a outro setor";
            groupChoices.Add(new GroupChoice(selectedGroupId, $"{selectedGroup?.Name ?? selectedGroupId} ({suffix})"));
        }
        if (groupCell is not null)
        {
            groupCell.DataSource = groupChoices;
            groupCell.DisplayMember = nameof(GroupChoice.Name);
            groupCell.ValueMember = nameof(GroupChoice.Id);
        }

        var subgroupCell = row.Cells["subgroup"] as DataGridViewComboBoxCell;
        var subgroupChoices = new List<SubgroupChoice> { new(null, "Todos os subgrupos") };
        if (!string.IsNullOrWhiteSpace(selectedGroupId))
        {
            var parentName = _workGroups.FirstOrDefault(group => group.Id == selectedGroupId)?.Name ?? "Grupo";
            subgroupChoices.AddRange(_workSubgroups.Where(item => item.GroupId == selectedGroupId)
                .Select(item => new SubgroupChoice(item.Id, $"{item.Name} \u2014 {parentName}", item.GroupId)));
        }
        var selectedSubgroupId = row.Cells["subgroup"].Value?.ToString();
        if (!string.IsNullOrWhiteSpace(selectedSubgroupId) && subgroupChoices.All(choice => choice.Id != selectedSubgroupId))
        {
            var selectedSubgroup = _workSubgroups.FirstOrDefault(item => item.Id == selectedSubgroupId);
            var suffix = selectedSubgroup is null ? "subgrupo removido" : "subgrupo pertence a outro grupo";
            subgroupChoices.Add(new SubgroupChoice(selectedSubgroupId, $"{selectedSubgroup?.Name ?? selectedSubgroupId} ({suffix})", selectedSubgroup?.GroupId));
        }
        if (subgroupCell is not null)
        {
            subgroupCell.DataSource = subgroupChoices;
            subgroupCell.DisplayMember = nameof(SubgroupChoice.Name);
            subgroupCell.ValueMember = nameof(SubgroupChoice.Id);
        }
    }

    private void UpdateStaffingDepartmentChoices()
    {
        if (_staffingGrid.Columns["department"] is not DataGridViewComboBoxColumn column) return;
        var selectedValues = _staffingGrid.Rows.Cast<DataGridViewRow>().Where(row => !row.IsNewRow)
            .Select(row => row.Cells["department"].Value).ToArray();
        var departments = new List<DepartmentChoice> { new(null, "Todos os setores") };
        departments.AddRange(_departments.Select(item => new DepartmentChoice(item.Id, item.Name)));
        column.DataSource = departments;
        column.DisplayMember = nameof(DepartmentChoice.Name);
        column.ValueMember = nameof(DepartmentChoice.Id);
        for (var index = 0; index < selectedValues.Length && index < _staffingGrid.Rows.Count; index++)
            _staffingGrid.Rows[index].Cells["department"].Value = selectedValues[index];
    }

    private void UpdateRestDayDepartmentChoices(IReadOnlyList<RestDayRuleDto>? existingRules = null)
    {
        if (_restDayRulesGrid.Columns["department"] is not DataGridViewComboBoxColumn column) return;
        var selected = _restDayRulesGrid.Rows.Cast<DataGridViewRow>().Where(row => !row.IsNewRow)
            .Select(row => row.Cells["department"].Value?.ToString()).ToArray();
        var choices = new List<DepartmentChoice> { new(null, "Todos os setores") };
        choices.AddRange(_departments.Select(item => new DepartmentChoice(item.Id, item.Active ? item.Name : $"{item.Name} (inativo)")));
        foreach (var id in (existingRules ?? []).Select(rule => rule.DepartmentId).Concat(selected)
            .Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal))
            if (choices.All(choice => choice.Id != id)) choices.Add(new DepartmentChoice(id, $"Setor não encontrado ({id})"));
        column.DataSource = choices;
        column.DisplayMember = nameof(DepartmentChoice.Name);
        column.ValueMember = nameof(DepartmentChoice.Id);
        for (var index = 0; index < selected.Length && index < _restDayRulesGrid.Rows.Count; index++)
            _restDayRulesGrid.Rows[index].Cells["department"].Value = selected[index];
    }

    private void UpdateRestDayShiftChoices(IReadOnlyList<RestDayRuleDto>? existingRules = null)
    {
        if (_restDayRulesGrid.Columns["shift"] is not DataGridViewComboBoxColumn column) return;
        var selected = _restDayRulesGrid.Rows.Cast<DataGridViewRow>().Where(row => !row.IsNewRow)
            .Select(row => row.Cells["shift"].Value?.ToString()).ToArray();
        var choices = new List<DepartmentChoice> { new(null, "Todos os turnos") };
        choices.AddRange(GetShiftChoices());
        foreach (var id in (existingRules ?? []).Select(rule => rule.ShiftId).Concat(selected)
            .Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.OrdinalIgnoreCase))
            if (choices.All(choice => !string.Equals(choice.Id, id, StringComparison.OrdinalIgnoreCase)))
                choices.Add(new DepartmentChoice(id, $"Turno não encontrado ({id})"));
        column.DataSource = choices;
        column.DisplayMember = nameof(DepartmentChoice.Name);
        column.ValueMember = nameof(DepartmentChoice.Id);
        for (var index = 0; index < selected.Length && index < _restDayRulesGrid.Rows.Count; index++)
            _restDayRulesGrid.Rows[index].Cells["shift"].Value = selected[index];
    }

    private void RefreshRestDayScopeCellChoices(int rowIndex, string? changedColumn = null)
    {
        if (rowIndex < 0 || rowIndex >= _restDayRulesGrid.Rows.Count || _restDayRulesGrid.Rows[rowIndex].IsNewRow) return;
        var row = _restDayRulesGrid.Rows[rowIndex];
        var departmentId = row.Cells["department"].Value?.ToString();
        var groupId = row.Cells["group"].Value?.ToString();
        var subgroupId = row.Cells["subgroup"].Value?.ToString();

        if (changedColumn == "department" && !string.IsNullOrWhiteSpace(groupId))
        {
            var group = _workGroups.FirstOrDefault(item => item.Id == groupId);
            if (group is null || (!string.IsNullOrWhiteSpace(departmentId) && group.DepartmentId != departmentId))
            {
                groupId = null;
                subgroupId = null;
                row.Cells["group"].Value = null;
                row.Cells["subgroup"].Value = null;
            }
        }
        if (changedColumn == "group" && !string.IsNullOrWhiteSpace(subgroupId))
        {
            var subgroup = _workSubgroups.FirstOrDefault(item => item.Id == subgroupId);
            if (subgroup is null || subgroup.GroupId != groupId)
            {
                subgroupId = null;
                row.Cells["subgroup"].Value = null;
            }
        }

        var groupChoices = new List<GroupChoice> { new(null, "Todos os grupos") };
        groupChoices.AddRange(_workGroups
            .Where(group => string.IsNullOrWhiteSpace(departmentId) || group.DepartmentId == departmentId)
            .Select(group => new GroupChoice(group.Id, group.Name)));
        if (!string.IsNullOrWhiteSpace(groupId) && groupChoices.All(choice => choice.Id != groupId))
        {
            var selectedGroup = _workGroups.FirstOrDefault(item => item.Id == groupId);
            var reason = selectedGroup is null ? "grupo removido" : "grupo de outro setor";
            groupChoices.Add(new GroupChoice(groupId, $"{selectedGroup?.Name ?? groupId} ({reason})"));
        }
        if (row.Cells["group"] is DataGridViewComboBoxCell groupCell)
        {
            groupCell.DataSource = groupChoices;
            groupCell.DisplayMember = nameof(GroupChoice.Name);
            groupCell.ValueMember = nameof(GroupChoice.Id);
            groupCell.Value = groupId;
        }

        var subgroupChoices = new List<SubgroupChoice> { new(null, "Todos os subgrupos") };
        if (!string.IsNullOrWhiteSpace(groupId))
        {
            var parentName = _workGroups.FirstOrDefault(item => item.Id == groupId)?.Name ?? "Grupo";
            subgroupChoices.AddRange(_workSubgroups.Where(item => item.GroupId == groupId)
                .Select(item => new SubgroupChoice(item.Id, $"{item.Name} \u2014 {parentName}", item.GroupId)));
        }
        if (!string.IsNullOrWhiteSpace(subgroupId) && subgroupChoices.All(choice => choice.Id != subgroupId))
        {
            var selectedSubgroup = _workSubgroups.FirstOrDefault(item => item.Id == subgroupId);
            var reason = selectedSubgroup is null ? "subgrupo removido" : "subgrupo de outro grupo";
            subgroupChoices.Add(new SubgroupChoice(subgroupId, $"{selectedSubgroup?.Name ?? subgroupId} ({reason})", selectedSubgroup?.GroupId));
        }
        if (row.Cells["subgroup"] is DataGridViewComboBoxCell subgroupCell)
        {
            subgroupCell.DataSource = subgroupChoices;
            subgroupCell.DisplayMember = nameof(SubgroupChoice.Name);
            subgroupCell.ValueMember = nameof(SubgroupChoice.Id);
            subgroupCell.Value = subgroupId;
        }
    }

    private async Task SaveSchedulingConfigAsync()
    {
        var shifts = new List<ShiftRuleDto>();
        foreach (DataGridViewRow row in _shiftsGrid.Rows)
        {
            if (row.IsNewRow) continue;
            var shiftId = row.Cells["shiftId"].Value?.ToString()?.Trim() ?? string.Empty;
            var shiftName = row.Cells["shiftName"].Value?.ToString()?.Trim() ?? string.Empty;
            var selectedDays = (row.Cells["days"].Value?.ToString() ?? string.Empty).Split(", ", StringSplitOptions.RemoveEmptyEntries)
                .Select(label => Array.IndexOf(WeekdayLabels, label)).Where(day => day >= 0).Distinct().ToArray();
            var start = row.Cells["start"].Value?.ToString()?.Trim() ?? string.Empty;
            var breakStart = row.Cells["breakStart"].Value?.ToString()?.Trim();
            var breakEnd = row.Cells["breakEnd"].Value?.ToString()?.Trim();
            var end = row.Cells["end"].Value?.ToString()?.Trim() ?? string.Empty;
            if (selectedDays.Length == 0 && string.IsNullOrWhiteSpace(start) && string.IsNullOrWhiteSpace(end) && string.IsNullOrWhiteSpace(shiftId)) continue;
            if (selectedDays.Length == 0 || string.IsNullOrWhiteSpace(shiftId) || string.IsNullOrWhiteSpace(shiftName) || string.IsNullOrWhiteSpace(start) || string.IsNullOrWhiteSpace(end))
                throw new InvalidOperationException("Complete o ID, nome, dia, início e fim de cada turno.");
            if (!int.TryParse(row.Cells["break"].Value?.ToString(), out var breakMinutes)) breakMinutes = 0;
            foreach (var day in selectedDays)
                shifts.Add(new ShiftRuleDto(day, start, end, breakMinutes, string.IsNullOrWhiteSpace(breakStart) ? null : breakStart, string.IsNullOrWhiteSpace(breakEnd) ? null : breakEnd, shiftId, shiftName));
        }
        var staffing = new List<DailyStaffingDto>();
        foreach (DataGridViewRow row in _staffingGrid.Rows)
        {
            if (row.IsNewRow) continue;
            var date = row.Cells["date"].Value?.ToString()?.Trim() ?? string.Empty;
            var weekdayLabel = row.Cells["day"].Value?.ToString();
            var weekday = Array.IndexOf(WeekdayLabels, weekdayLabel);
            var required = row.Cells["workers"].Value?.ToString()?.Trim() ?? string.Empty;
            if (date.Length == 0 && weekday < 0 && required.Length == 0) continue;
            var hasDate = date.Length > 0;
            var hasWeekday = weekday >= 0;
            if (hasDate == hasWeekday || hasDate && !DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) || !int.TryParse(required, out var count) || count < 0)
                throw new InvalidOperationException("Informe exatamente uma data AAAA-MM-DD ou um dia da semana e uma quantidade inteira não negativa.");
            var maximumText = row.Cells["maximum"].Value?.ToString()?.Trim() ?? string.Empty;
            int? maximum = null;
            if (maximumText.Length > 0)
            {
                if (!int.TryParse(maximumText, NumberStyles.None, CultureInfo.InvariantCulture, out var maxCount) || maxCount < count)
                    throw new InvalidOperationException("O máximo de colaboradores deve ser um inteiro igual ou superior ao mínimo/exato.");
                maximum = maxCount;
            }
            staffing.Add(new DailyStaffingDto(hasDate ? date : null, count, row.Cells["department"].Value?.ToString(), row.Cells["group"].Value?.ToString(),
                row.Cells["subgroup"].Value?.ToString(), row.Cells["shift"].Value?.ToString(), maximum, hasWeekday ? weekday : null));
        }
        var exceptions = new List<ShiftExceptionDto>();
        foreach (DataGridViewRow row in _exceptionsGrid.Rows)
        {
            if (row.IsNewRow) continue;
            var date = row.Cells[0].Value?.ToString()?.Trim() ?? string.Empty;
            if (date.Length == 0) continue;
            if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                throw new InvalidOperationException("Cada exceção de horário precisa de uma data AAAA-MM-DD válida.");
            var shiftId = row.Cells["shift"].Value?.ToString()?.Trim() ?? string.Empty;
            var start = row.Cells["start"].Value?.ToString()?.Trim() ?? string.Empty;
            var breakStart = row.Cells["breakStart"].Value?.ToString()?.Trim();
            var breakEnd = row.Cells["breakEnd"].Value?.ToString()?.Trim();
            var end = row.Cells["end"].Value?.ToString()?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(shiftId) || string.IsNullOrWhiteSpace(start) || string.IsNullOrWhiteSpace(end) || !int.TryParse(row.Cells["break"].Value?.ToString(), out var breakMinutes))
                throw new InvalidOperationException("Cada exceção deve conter início, fim e duração do intervalo em minutos.");
            var shiftName = GetShiftChoices().FirstOrDefault(choice => string.Equals(choice.Id, shiftId, StringComparison.OrdinalIgnoreCase))?.Name ?? shiftId;
            exceptions.Add(new ShiftExceptionDto(date, start, end, breakMinutes, string.IsNullOrWhiteSpace(breakStart) ? null : breakStart, string.IsNullOrWhiteSpace(breakEnd) ? null : breakEnd, shiftId, shiftName));
        }
        var restDayRules = new List<RestDayRuleDto>();
        foreach (DataGridViewRow row in _restDayRulesGrid.Rows)
        {
            if (row.IsNewRow) continue;
            var day = Array.IndexOf(WeekdayLabels, row.Cells["day"].Value?.ToString());
            var maximumText = row.Cells["maximumOff"].Value?.ToString()?.Trim() ?? string.Empty;
            var minimumText = row.Cells["minimumOff"].Value?.ToString()?.Trim() ?? string.Empty;
            var departmentId = row.Cells["department"].Value?.ToString();
            var groupId = row.Cells["group"].Value?.ToString();
            var subgroupId = row.Cells["subgroup"].Value?.ToString();
            var shiftId = row.Cells["shift"].Value?.ToString();
            if (day < 0 && maximumText.Length == 0 && minimumText.Length == 0 && string.IsNullOrWhiteSpace(departmentId) && string.IsNullOrWhiteSpace(groupId) && string.IsNullOrWhiteSpace(subgroupId) && string.IsNullOrWhiteSpace(shiftId)) continue;
            if (day < 0 || !int.TryParse(maximumText, NumberStyles.None, CultureInfo.InvariantCulture, out var maximumOff) || maximumOff is < 0 or > 10000)
                throw new InvalidOperationException("Cada regra de folga precisa de ao menos um dia selecionado e de um máximo inteiro entre 0 e 10.000.");
            int? minimumOff = null;
            if (minimumText.Length > 0)
            {
                if (!int.TryParse(minimumText, NumberStyles.None, CultureInfo.InvariantCulture, out var parsedMinimum) || parsedMinimum < 0 || parsedMinimum > maximumOff)
                    throw new InvalidOperationException("O mínimo de folgas deve ser um inteiro entre 0 e o máximo configurado.");
                minimumOff = parsedMinimum;
            }
            restDayRules.Add(new RestDayRuleDto(day, maximumOff, string.IsNullOrWhiteSpace(departmentId) ? null : departmentId,
                string.IsNullOrWhiteSpace(groupId) ? null : groupId, string.IsNullOrWhiteSpace(subgroupId) ? null : subgroupId, minimumOff,
                string.IsNullOrWhiteSpace(shiftId) ? null : shiftId));
        }
        var request = new SchedulingConfigUpdate(
            decimal.ToInt32(decimal.Round(_weeklyHours.Value * 60m, 0, MidpointRounding.AwayFromZero)), 2,
            decimal.ToInt32(_shiftTargetMinutes.Value), _sundayStaffingEnabled.Checked ? decimal.ToInt32(_sundayStaffing.Value) : null,
            _maxConsecutiveEnabled.Checked ? decimal.ToInt32(_maxConsecutiveDays.Value) : null, staffing, shifts, exceptions, restDayRules,
            StrictSundayRotation: _strictSundayRotation.Checked);
        var saved = await RequiredApi().SaveSchedulingConfigAsync(request);
        await ReloadSchedulingConfigAsync();
        _footer.Text = $"Regras salvas: {saved.WeeklyMinutes / 60m:0.##} h semanais, regime 5\u00d72.";
        await ReloadSchedulesAsync(_currentSchedule?.Id);
    }

    private async Task ExportSchedulePdfAsync(SchedulePdfFormat format)
    {
        if (_currentSchedule is null)
        {
            _footer.Text = "Abra uma escala antes de exportar o PDF.";
            return;
        }
        var schedule = _currentSchedule;
        var api = RequiredApi();
        // Use the authenticated server export so the PDF includes the same
        // frozen public occurrence and holiday markers as the schedule data.
        // Draft and closed historical schedules retain the preview watermark.
        var bytes = await api.DownloadSchedulePdfAsync(schedule.Id, format, preview: schedule.Status != "published");
        using var dialog = new SaveFileDialog
        {
            Title = "Salvar escala em PDF",
            Filter = "Documento PDF (*.pdf)|*.pdf",
            AddExtension = true,
            DefaultExt = "pdf",
            FileName = $"MultiScala_{schedule.Year:D4}-{schedule.Month:D2}_{(format == SchedulePdfFormat.Matrix ? "Matriz" : "Calendario")}.pdf",
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        await File.WriteAllBytesAsync(dialog.FileName, bytes);
        _footer.Text = schedule.Status == "draft"
            ? "PDF de pré-visualização salvo. Ele foi marcado como rascunho."
            : "PDF da escala salva em " + dialog.FileName;
    }

    private async Task ReloadGroupsAsync()
    {
        if (_groupsGrid.Columns.Count == 0) return;
        var groups = await RequiredApi().GetGroupsAsync();
        _workGroups = groups;
        var subgroupsByGroup = new Dictionary<string, IReadOnlyList<SubgroupDto>>(StringComparer.Ordinal);
        foreach (var group in groups)
            subgroupsByGroup[group.Id] = await RequiredApi().GetSubgroupsAsync(group.Id);
        _workSubgroups = subgroupsByGroup.Values.SelectMany(items => items).ToArray();
        UpdateStaffingGroupChoices();
        _groupsGrid.Rows.Clear();
        foreach (var group in groups)
        {
            var departmentName = _departments.FirstOrDefault(item => item.Id == group.DepartmentId)?.Name ?? "Setor";
            var subgroupNames = string.Join(", ", subgroupsByGroup[group.Id].Select(item => item.Name));
            var shiftChoices = GetShiftChoices();
            var shiftName = shiftChoices.FirstOrDefault(item => item.Id == group.ShiftId)?.Name ?? (group.ShiftId ?? "default");
            var alternateName = shiftChoices.FirstOrDefault(item => item.Id == group.AlternateShiftId)?.Name ?? (group.AlternateShiftId ?? "—");
            var index = _groupsGrid.Rows.Add(group.Name, departmentName, string.IsNullOrWhiteSpace(subgroupNames) ? "Sem subgrupos" : subgroupNames,
                group.MinStaff?.ToString() ?? "—", group.MaxStaff?.ToString() ?? "—", shiftName, alternateName,
                group.ContractWeeklyMinutes is { } minutes ? FormatWeeklyMinutes(minutes) : "Herdada do setor", group.MonthlyInvert);
            _groupsGrid.Rows[index].Tag = group;
        }
    }

    private async Task ReloadEmployeeGroupAssignmentsAsync()
    {
        if (_employeeGroupAssignmentsGrid.Columns.Count == 0) return;
        var deptId = (_employeeDepartment.SelectedItem as DepartmentChoice)?.Id;
        var employees = await RequiredApi().GetEmployeesAsync(deptId);
        var groups = string.IsNullOrEmpty(deptId) ? _workGroups : _workGroups.Where(g => g.DepartmentId == deptId).ToList();
        IReadOnlyList<SundayGroupDto> sundayGroups = await RequiredApi().GetSundayGroupsAsync(string.IsNullOrEmpty(deptId) ? null : deptId);
        _sundayGroups = sundayGroups;

        var opGroupCol = (DataGridViewComboBoxColumn)_employeeGroupAssignmentsGrid.Columns["operationalGroup"]!;
        var sundayGroupCol = (DataGridViewComboBoxColumn)_employeeGroupAssignmentsGrid.Columns["sundayGroup"]!;

        opGroupCol.DataSource = new List<GroupChoice> { new(null, "— Sem grupo —") }
            .Concat(groups.Select(g => new GroupChoice(g.Id, g.Name))).ToList();
        sundayGroupCol.DataSource = new List<SundayGroupDto> { new("", "— Sem grupo —", "", null) }
            .Concat(sundayGroups).ToList();

        _employeeGroupAssignmentsGrid.Rows.Clear();
        foreach (var emp in employees)
        {
            var index = _employeeGroupAssignmentsGrid.Rows.Add(emp.Name, emp.GroupId ?? "", emp.SundayGroupId ?? "");
            _employeeGroupAssignmentsGrid.Rows[index].Tag = emp;
        }
    }

    private async Task ReloadSundayGroupsAsync()
    {
        if (_sundayGroupsGrid.Columns.Count == 0) return;
        var deptId = (_employeeDepartment.SelectedItem as DepartmentChoice)?.Id;
        if (string.IsNullOrEmpty(deptId)) return;
        var groups = await RequiredApi().GetSundayGroupsAsync(deptId);
        _sundayGroups = groups;
        _sundayGroupsGrid.Rows.Clear();
        foreach (var g in groups)
        {
            var departmentName = _departments.FirstOrDefault(d => d.Id == g.DepartmentId)?.Name ?? "Setor";
            var index = _sundayGroupsGrid.Rows.Add(g.Name, departmentName, g.SundayWorkers?.ToString() ?? "—");
            _sundayGroupsGrid.Rows[index].Tag = g;
        }
    }

    private async Task AddSundayGroupAsync()
    {
        var deptId = (_employeeDepartment.SelectedItem as DepartmentChoice)?.Id;
        if (string.IsNullOrEmpty(deptId)) return;
        using var dlg = new Form { Text = "Novo grupo dominical", Width = 380, Height = 200, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog };
        var nameLabel = new Label { Text = "Nome:", Left = 12, Top = 18, AutoSize = true };
        var nameBox = new TextBox { Left = 90, Top = 15, Width = 260 };
        var workersLabel = new Label { Text = "Trabalhadores por domingo:", Left = 12, Top = 54, AutoSize = true };
        var workersBox = new NumericUpDown { Left = 200, Top = 51, Width = 60, Minimum = 0, Maximum = 999 };
        var ok = new Button { Text = "Salvar", DialogResult = DialogResult.OK, Left = 155, Top = 100, Width = 90 };
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Left = 255, Top = 100, Width = 90 };
        dlg.Controls.AddRange([nameLabel, nameBox, workersLabel, workersBox, ok, cancel]);
        dlg.AcceptButton = ok; dlg.CancelButton = cancel;
        if (dlg.ShowDialog() != DialogResult.OK || string.IsNullOrWhiteSpace(nameBox.Text)) return;
        int? workers = workersBox.Value > 0 ? (int)workersBox.Value : null;
        await RequiredApi().AddSundayGroupAsync(deptId, nameBox.Text.Trim(), workers);
        await ReloadSundayGroupsAsync();
        await ReloadEmployeeGroupAssignmentsAsync();
    }

    private async Task EditSundayGroupAsync()
    {
        if (_sundayGroupsGrid.CurrentRow?.Tag is not SundayGroupDto current) return;
        var deptId = (_employeeDepartment.SelectedItem as DepartmentChoice)?.Id;
        if (string.IsNullOrEmpty(deptId)) return;
        using var dlg = new Form { Text = "Editar grupo dominical", Width = 380, Height = 200, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog };
        var nameLabel = new Label { Text = "Nome:", Left = 12, Top = 18, AutoSize = true };
        var nameBox = new TextBox { Left = 90, Top = 15, Width = 260, Text = current.Name };
        var workersLabel = new Label { Text = "Trabalhadores por domingo:", Left = 12, Top = 54, AutoSize = true };
        var workersBox = new NumericUpDown { Left = 200, Top = 51, Width = 60, Minimum = 0, Maximum = 999, Value = current.SundayWorkers ?? 0 };
        var ok = new Button { Text = "Salvar", DialogResult = DialogResult.OK, Left = 155, Top = 100, Width = 90 };
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Left = 255, Top = 100, Width = 90 };
        dlg.Controls.AddRange([nameLabel, nameBox, workersLabel, workersBox, ok, cancel]);
        dlg.AcceptButton = ok; dlg.CancelButton = cancel;
        if (dlg.ShowDialog() != DialogResult.OK || string.IsNullOrWhiteSpace(nameBox.Text)) return;
        int? workers = workersBox.Value > 0 ? (int)workersBox.Value : null;
        await RequiredApi().UpdateSundayGroupAsync(deptId, current.Id, nameBox.Text.Trim(), workers);
        await ReloadSundayGroupsAsync();
        await ReloadEmployeeGroupAssignmentsAsync();
    }

    private async Task DeleteSundayGroupAsync()
    {
        if (_sundayGroupsGrid.CurrentRow?.Tag is not SundayGroupDto current) return;
        var deptId = (_employeeDepartment.SelectedItem as DepartmentChoice)?.Id;
        if (string.IsNullOrEmpty(deptId)) return;
        var confirm = MessageBox.Show($"Excluir o grupo dominical \"{current.Name}\"? Os colaboradores do grupo perderão a atribuição dominical.", "Excluir grupo dominical", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;
        await RequiredApi().DeleteSundayGroupAsync(deptId, current.Id);
        await ReloadSundayGroupsAsync();
        await ReloadEmployeeGroupAssignmentsAsync();
    }

        private async Task AddGroupAsync()
    {
        if (!TryEditGroup(null, out var request)) return;
        await RequiredApi().AddGroupAsync(request);
        await ReloadGroupsAsync();
    }

    private async Task EditGroupAsync()
    {
        if (_groupsGrid.CurrentRow?.Tag is not WorkGroupDto group || !TryEditGroup(group, out var request)) return;
        await RequiredApi().UpdateGroupAsync(group.Id, request);
        await ReloadGroupsAsync();
    }

    private bool TryEditGroup(WorkGroupDto? existing, out WorkGroupRequest request)
    {
        var departments = _departments.Where(item => item.Active || item.Id == existing?.DepartmentId).Select(item => new DepartmentChoice(item.Id, item.Name)).ToList();
        var name = new TextBox { Text = existing?.Name ?? string.Empty, MaxLength = 100 };
        var department = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DataSource = departments, DisplayMember = nameof(DepartmentChoice.Name) };
        department.SelectedItem = departments.FirstOrDefault(item => item.Id == existing?.DepartmentId) ?? departments.FirstOrDefault();
        var min = Numeric(0, 500, existing?.MinStaff ?? 0, 1, 0);
        var max = Numeric(0, 500, existing?.MaxStaff ?? 0, 1, 0);
        var inheritContract = new CheckBox { Text = "Herdar da jornada do setor", Checked = existing?.ContractWeeklyMinutes is null, AutoSize = true };
        var contractHours = Numeric(0.25m, 168, Math.Clamp((existing?.ContractWeeklyMinutes ?? 2520) / 60m, 0.25m, 168m), 0.25m, 2);
        contractHours.Enabled = !inheritContract.Checked;
        inheritContract.CheckedChanged += (_, _) => contractHours.Enabled = !inheritContract.Checked;
        var invert = new CheckBox { Text = "Inverter grupos mensalmente", Checked = existing?.MonthlyInvert ?? false, AutoSize = true };
        var sync = new CheckBox { Text = "Manter sempre juntos na escala (mesmos dias de folga)", Checked = existing?.SyncSchedules ?? false, AutoSize = true };
        var shiftChoices = GetShiftChoices();
        if (!string.IsNullOrWhiteSpace(existing?.ShiftId) && !shiftChoices.Any(item => item.Id == existing.ShiftId))
            shiftChoices.Add(new DepartmentChoice(existing.ShiftId, $"Turno não configurado ({existing.ShiftId})"));
        if (!string.IsNullOrWhiteSpace(existing?.AlternateShiftId) && !shiftChoices.Any(item => item.Id == existing.AlternateShiftId))
            shiftChoices.Add(new DepartmentChoice(existing.AlternateShiftId, $"Turno não configurado ({existing.AlternateShiftId})"));
        shiftChoices.Insert(0, new DepartmentChoice(null, "Padrão (sem turno específico)"));
        var shift = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DataSource = shiftChoices.ToList(), DisplayMember = nameof(DepartmentChoice.Name) };
        var alternate = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DataSource = shiftChoices.ToList(), DisplayMember = nameof(DepartmentChoice.Name) };
        shift.SelectedItem = shiftChoices.FirstOrDefault(item => item.Id == existing?.ShiftId) ?? shiftChoices[0];
        alternate.SelectedItem = shiftChoices.FirstOrDefault(item => item.Id == existing?.AlternateShiftId) ?? shiftChoices[0];
        var fields = new (string, Control)[] { ("Nome do grupo", name), ("Setor", department), ("Mínimo de pessoas", min), ("Máximo de pessoas", max), ("Jornada semanal (horas)", contractHours), ("Herança de jornada", inheritContract), ("Turno principal (mês ímpar)", shift), ("Turno alternativo (mês par)", alternate), ("Alternar turnos a cada mês", invert), ("Escala sincronizada", sync) };
        var accepted = ShowFieldsDialog(existing is null ? "Novo grupo" : "Editar grupo", fields);
        var selectedDepartment = department.SelectedItem as DepartmentChoice;
        var selectedShift = shift.SelectedItem as DepartmentChoice;
        var selectedAlternate = alternate.SelectedItem as DepartmentChoice;
        int? contractMinutes = inheritContract.Checked ? null : decimal.ToInt32(decimal.Round(contractHours.Value * 60m, 0, MidpointRounding.AwayFromZero));
        request = new WorkGroupRequest(name.Text.Trim(), selectedDepartment?.Id ?? string.Empty, OptionalNumber(min), OptionalNumber(max), invert.Checked,
            selectedShift?.Id, invert.Checked ? selectedAlternate?.Id : null, contractMinutes, sync.Checked);
        var hasOneShiftOnly = string.IsNullOrWhiteSpace(request.ShiftId) != string.IsNullOrWhiteSpace(request.AlternateShiftId);
        var newNoOpInversion = existing is null && invert.Checked && string.IsNullOrWhiteSpace(request.ShiftId) && string.IsNullOrWhiteSpace(request.AlternateShiftId);
        var sameShiftPair = !string.IsNullOrWhiteSpace(request.ShiftId) && string.Equals(request.ShiftId, request.AlternateShiftId, StringComparison.OrdinalIgnoreCase);
        if (accepted && invert.Checked && (hasOneShiftOnly || newNoOpInversion || sameShiftPair))
        {
            ShowError("Para inverter os turnos, selecione dois turnos diferentes configurados: o principal nos meses ímpares e o alternativo nos meses pares.");
            return false;
        }
        return accepted && request.Name.Length > 0 && request.DepartmentId.Length > 0;
    }

    private async Task DeleteGroupAsync()
    {
        if (_groupsGrid.CurrentRow?.Tag is not WorkGroupDto group) return;
        if (MessageBox.Show(this, $"Excluir o grupo `u201c{group.Name}`u201d e seus subgrupos?", "Confirmar exclusão", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        await RequiredApi().DeleteGroupAsync(group.Id);
        await ReloadGroupsAsync();
    }

    private async Task ManageSubgroupsAsync()
    {
        if (_groupsGrid.CurrentRow?.Tag is not WorkGroupDto group) { _footer.Text = "Selecione um grupo para administrar os subgrupos."; return; }
        var dialog = new Form { Text = $"Subgrupos \u2014 {group.Name}", StartPosition = FormStartPosition.CenterParent, Size = new Size(680, 460), BackColor = Canvas, Font = Font };
        var grid = CreateGrid();
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Subgrupo", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Mínimo", Width = 120 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Máximo", Width = 120 });
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, Padding = new Padding(4) };
        var add = PrimaryButton("Novo subgrupo"); var edit = SecondaryButton("Editar"); var remove = SecondaryButton("Excluir");
        buttons.Controls.AddRange([add, edit, remove]);
        dialog.Controls.Add(grid); dialog.Controls.Add(buttons);
        async Task Refresh()
        {
            grid.Rows.Clear();
            foreach (var item in await RequiredApi().GetSubgroupsAsync(group.Id))
            {
                var i = grid.Rows.Add(item.Name, item.MinStaff?.ToString() ?? "—", item.MaxStaff?.ToString() ?? "—");
                grid.Rows[i].Tag = item;
            }
        }
        async Task SaveSubgroup(SubgroupDto? existing)
        {
            var name = new TextBox { Text = existing?.Name ?? string.Empty, MaxLength = 100 };
            var min = Numeric(0, 500, existing?.MinStaff ?? 0, 1, 0);
            var max = Numeric(0, 500, existing?.MaxStaff ?? 0, 1, 0);
            var syncSunday = new CheckBox { Text = "Sincronizar domingos (todos folgam ou trabalham juntos)", Checked = existing?.SyncSunday ?? false, AutoSize = true };
            if (!ShowFieldsDialog(existing is null ? "Novo subgrupo" : "Editar subgrupo", [("Nome", name), ("Mínimo de pessoas", min), ("Máximo de pessoas", max), ("Domingos sincronizados", syncSunday)])) return;
            var request = new SubgroupRequest(name.Text.Trim(), OptionalNumber(min), OptionalNumber(max), syncSunday.Checked);
            if (existing is null) await RequiredApi().AddSubgroupAsync(group.Id, request);
            else await RequiredApi().UpdateSubgroupAsync(existing.Id, request);
            await Refresh();
        }
        async Task RunDialogAction(Func<Task> action)
        {
            try { await action(); }
            catch (ApiException exception) { ShowError(exception.Message); }
            catch (HttpRequestException exception) { ShowError("Falha de comunicação com o servidor local: " + exception.Message); }
        }
        add.Click += async (_, _) => await RunDialogAction(() => SaveSubgroup(null));
        edit.Click += async (_, _) => await RunDialogAction(() => grid.CurrentRow?.Tag is SubgroupDto selected ? SaveSubgroup(selected) : Task.CompletedTask);
        remove.Click += async (_, _) => await RunDialogAction(async () =>
        {
            if (grid.CurrentRow?.Tag is not SubgroupDto selected) return;
            await RequiredApi().DeleteSubgroupAsync(selected.Id);
            await Refresh();
        });
        await Refresh();
        dialog.ShowDialog(this);
    }

    private async Task ReloadAvailabilityAsync()
    {
        if (_availabilityGrid.Columns.Count > 0)
        {
            var employees = _employees.ToDictionary(item => item.Id, item => item.Name);
            _availabilityGrid.Rows.Clear();
            foreach (var item in await RequiredApi().GetAvailabilityAsync())
            {
                var type = item.CategoryName ?? AvailabilityLabel(item.Kind);
                var i = _availabilityGrid.Rows.Add(employees.GetValueOrDefault(item.EmployeeId, "Colaborador"), $"{item.StartDate} \u2013 {item.EndDate}", type, item.BlocksWork, item.PublicNote ?? string.Empty, item.PrivateAdminNote ?? string.Empty);
                _availabilityGrid.Rows[i].Tag = item;
            }
        }
        await ReloadAbsenceCategoriesAsync();
    }

    private async Task ReloadAbsenceCategoriesAsync()
    {
        if (_absenceCategoriesGrid.Columns.Count == 0) return;
        _absenceCategories = await RequiredApi().GetAbsenceCategoriesAsync();
        _absenceCategoriesGrid.Rows.Clear();
        foreach (var item in _absenceCategories.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var index = _absenceCategoriesGrid.Rows.Add(item.Name, item.Abbreviation, item.Description, item.Color, item.IsActive, item.BlocksWork,
                item.CountsAsOrdinaryDayOff, item.IncludedInScheduledHours, item.AffectsRotation, item.PubliclyVisible, item.PublicNote ?? string.Empty, item.PrivateAdminNote ?? string.Empty);
            _absenceCategoriesGrid.Rows[index].Tag = item;
        }
    }

    private async Task ManageEmployeeConstraintsAsync()
    {
        var employees = _employees.Where(item => item.Active)
            .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .Select(item => new EmployeeChoice(item.Id, item.Name))
            .ToList();
        if (employees.Count < 2)
        {
            MessageBox.Show(this, "Cadastre pelo menos dois colaboradores ativos para configurar uma relação.", "Restrições entre colaboradores", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new Form
        {
            Text = "Restrições entre colaboradores",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.Sizable,
            MinimizeBox = false,
            MaximizeBox = true,
            ShowInTaskbar = false,
            MinimumSize = new Size(700, 420),
            ClientSize = new Size(820, 510),
            BackColor = Canvas,
            Font = Font
        };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = Canvas, Padding = new Padding(10) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        var heading = new Label
        {
            Text = "Relações aplicadas pelo gerador 5\u00d72",
            Dock = DockStyle.Fill,
            Height = 36,
            Padding = new Padding(12, 8, 0, 0),
            Font = new Font("Segoe UI", 11, FontStyle.Bold),
            ForeColor = Navy
        };
        heading.AccessibleName = heading.Text;
        var note = new Label
        {
            Text = "\u201cTrabalhar juntos\u201d mantém o mesmo padrão de trabalho/folga. \u201cNão folgar no mesmo dia\u201d impede que ambos tenham a mesma data como folga. Relações antigas de \u201cnão trabalhar juntos\u201d aparecem com aviso: são incompatéveis com 5\u00d72 e podem ser removidas aqui.",
            Dock = DockStyle.Fill,
            Height = 58,
            Padding = new Padding(12, 0, 12, 4),
            ForeColor = Color.FromArgb(75, 90, 108)
        };
        note.AccessibleName = "Explicação das regras de relacionamento";
        note.AccessibleDescription = note.Text;
        var grid = CreateGrid();
        grid.AccessibleName = "Relações configuradas entre colaboradores";
        grid.AccessibleDescription = "Cada linha exibe os dois colaboradores e a regra entre eles.";
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "employee", HeaderText = "Colaborador", Width = 250 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "related", HeaderText = "Colaborador relacionado", Width = 250 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "kind", HeaderText = "Regra", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        var add = PrimaryButton("Adicionar relação");
        var remove = SecondaryButton("Remover relação selecionada");
        var close = SecondaryButton("Fechar");
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, AutoScroll = true, BackColor = Canvas, Padding = new Padding(6, 4, 6, 0) };
        actions.Controls.Add(close);
        actions.Controls.Add(remove);
        actions.Controls.Add(add);
        layout.Controls.Add(heading, 0, 0);
        layout.Controls.Add(note, 0, 1);
        layout.Controls.Add(grid, 0, 2);
        layout.Controls.Add(actions, 0, 3);
        dialog.Controls.Add(layout);
        close.Click += (_, _) => dialog.Close();

        string EmployeeName(string employeeId) => _employees.FirstOrDefault(item => item.Id == employeeId)?.Name ?? "Colaborador inativo/removido";
        string ConstraintLabel(string kind) => kind switch
        {
            "must_work_together" => "Trabalhar juntos (mesmo padrão)",
            "cannot_share_day_off" => "Não folgar no mesmo dia",
            "must_not_work_together" => "Não trabalhar juntos \u2014 incompatível com 5\u00d72",
            _ => kind
        };

        async Task Refresh()
        {
            grid.Rows.Clear();
            foreach (var item in await RequiredApi().GetEmployeeConstraintsAsync())
            {
                var index = grid.Rows.Add(EmployeeName(item.EmployeeId), EmployeeName(item.RelatedEmployeeId), ConstraintLabel(item.Kind));
                grid.Rows[index].Tag = item;
                if (item.Kind == "must_not_work_together")
                {
                    grid.Rows[index].DefaultCellStyle.ForeColor = Color.FromArgb(151, 73, 20);
                    grid.Rows[index].ErrorText = "Esta relação não pode ser satisfeita sob 5\u00d72. Remova-a para permitir novas gerações.";
                }
            }
        }

        add.Click += async (_, _) =>
        {
            var first = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DisplayMember = nameof(EmployeeChoice.Name), Width = 330 };
            var second = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DisplayMember = nameof(EmployeeChoice.Name), Width = 330 };
            first.Items.AddRange(employees.Cast<object>().ToArray());
            second.Items.AddRange(employees.Cast<object>().ToArray());
            if (first.Items.Count > 0) first.SelectedIndex = 0;
            if (second.Items.Count > 1) second.SelectedIndex = 1;
            var kinds = new[]
            {
                new EmployeeConstraintChoice("Trabalhar juntos (mesmo padrão de dias)", "must_work_together"),
                new EmployeeConstraintChoice("Não folgar no mesmo dia", "cannot_share_day_off")
            };
            var kind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DataSource = kinds, DisplayMember = nameof(EmployeeConstraintChoice.Name), Width = 370 };
            if (!ShowFieldsDialog("Adicionar restrição entre colaboradores", [("Primeiro colaborador", first), ("Segundo colaborador", second), ("Regra", kind)])) return;
            if (first.SelectedItem is not EmployeeChoice employeeA || second.SelectedItem is not EmployeeChoice employeeB) return;
            if (employeeA.Id == employeeB.Id)
            {
                ShowError("Selecione duas pessoas diferentes.");
                return;
            }
            var detailsA = _employees.FirstOrDefault(item => item.Id == employeeA.Id);
            var detailsB = _employees.FirstOrDefault(item => item.Id == employeeB.Id);
            if (detailsA is null || detailsB is null || detailsA.DepartmentId != detailsB.DepartmentId)
            {
                ShowError("As duas pessoas precisam pertencer ao mesmo setor para que a regra seja aplicada à mesma escala.");
                return;
            }
            if (kind.SelectedItem is not EmployeeConstraintChoice selectedKind) return;
            try
            {
                await RequiredApi().AddEmployeeConstraintAsync(new EmployeeConstraintRequest(employeeA.Id, employeeB.Id, selectedKind.Kind));
                await Refresh();
                _footer.Text = $"Relação configurada: {employeeA.Name} \u2014 {employeeB.Name}.";
            }
            catch (ApiException exception) { ShowError(exception.Message); }
            catch (HttpRequestException exception) { ShowError("Falha de comunicação com o servidor local: " + exception.Message); }
        };
        remove.Click += async (_, _) =>
        {
            if (grid.CurrentRow?.Tag is not EmployeeConstraintDto selected) return;
            if (MessageBox.Show(dialog, $"Remover a regra `u201c{ConstraintLabel(selected.Kind)}`u201d entre {EmployeeName(selected.EmployeeId)} e {EmployeeName(selected.RelatedEmployeeId)}?", "Confirmar remoção", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try
            {
                await RequiredApi().DeleteEmployeeConstraintAsync(selected.Id);
                await Refresh();
            }
            catch (ApiException exception) { ShowError(exception.Message); }
            catch (HttpRequestException exception) { ShowError("Falha de comunicação com o servidor local: " + exception.Message); }
        };

        try { await Refresh(); }
        catch (ApiException exception) { ShowError(exception.Message); return; }
        catch (HttpRequestException exception) { ShowError("Falha de comunicação com o servidor local: " + exception.Message); return; }
        dialog.ShowDialog(this);
    }

    private sealed record EmployeeConstraintChoice(string Name, string Kind)
    {
        public override string ToString() => Name;
    }

    private async Task AddAvailabilityAsync() { if (TryEditAvailability(null, out var request)) { await RequiredApi().AddAvailabilityAsync(request); await ReloadAvailabilityAsync(); await ReloadSchedulesAsync(_currentSchedule?.Id); } }
    private async Task EditAvailabilityAsync() { if (_availabilityGrid.CurrentRow?.Tag is AvailabilityDto current && TryEditAvailability(current, out var request)) { await RequiredApi().UpdateAvailabilityAsync(current.Id, request); await ReloadAvailabilityAsync(); await ReloadSchedulesAsync(_currentSchedule?.Id); } }

    private async Task AddAbsenceCategoryAsync()
    {
        if (!TryEditAbsenceCategory(null, out var request)) return;
        await RequiredApi().AddAbsenceCategoryAsync(request);
        await ReloadAbsenceCategoriesAsync();
    }

    private async Task EditAbsenceCategoryAsync()
    {
        if (_absenceCategoriesGrid.CurrentRow?.Tag is not AbsenceCategoryDto current || !TryEditAbsenceCategory(current, out var request)) return;
        await RequiredApi().UpdateAbsenceCategoryAsync(current.Id, request);
        await ReloadAvailabilityAsync();
    }

    private async Task DeactivateAbsenceCategoryAsync()
    {
        if (_absenceCategoriesGrid.CurrentRow?.Tag is not AbsenceCategoryDto current) return;
        if (!current.IsActive) { MessageBox.Show(this, "Esta categoria já está inativa.", "Categorias de ausência", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        if (MessageBox.Show(this, $"Desativar `u201c{current.Name}`u201d? Registros e escalas históricas seráo preservados.", "Desativar categoria", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        var request = new AbsenceCategoryRequest(current.Name, current.Abbreviation, current.Description, current.Color, false, current.BlocksWork,
            current.CountsAsOrdinaryDayOff, current.IncludedInScheduledHours, current.AffectsRotation, current.PubliclyVisible, current.PublicNote, current.PrivateAdminNote);
        await RequiredApi().UpdateAbsenceCategoryAsync(current.Id, request);
        await ReloadAbsenceCategoriesAsync();
    }

    private bool TryEditAbsenceCategory(AbsenceCategoryDto? existing, out AbsenceCategoryRequest request)
    {
        var name = new TextBox { Text = existing?.Name ?? string.Empty, MaxLength = 100 };
        var abbreviation = new TextBox { Text = existing?.Abbreviation ?? string.Empty, MaxLength = 12 };
        var description = new TextBox { Text = existing?.Description ?? string.Empty, MaxLength = 500, Multiline = true, ScrollBars = ScrollBars.Vertical };
        var color = new TextBox { Text = existing?.Color ?? "#DCE7F2", MaxLength = 9 };
        var active = new CheckBox { Text = "Categoria ativa para novos registros", Checked = existing?.IsActive ?? true, AutoSize = true };
        var blocks = new CheckBox { Text = "Impede trabalho durante o período", Checked = existing?.BlocksWork ?? false, AutoSize = true };
        var ordinaryDayOff = new CheckBox { Text = "Contabiliza como folga ordinária", Checked = existing?.CountsAsOrdinaryDayOff ?? false, AutoSize = true };
        var includedInHours = new CheckBox { Text = "Inclui na jornada prevista", Checked = existing?.IncludedInScheduledHours ?? false, AutoSize = true };
        var affectsRotation = new CheckBox { Text = "Afeta a participação em rodízios", Checked = existing?.AffectsRotation ?? false, AutoSize = true };
        var publicVisible = new CheckBox { Text = "Pode aparecer na consulta pública", Checked = existing?.PubliclyVisible ?? false, AutoSize = true };
        var publicNote = new TextBox { Text = existing?.PublicNote ?? string.Empty, MaxLength = 240, Multiline = true, ScrollBars = ScrollBars.Vertical };
        var privateNote = new TextBox { Text = existing?.PrivateAdminNote ?? string.Empty, MaxLength = 500, Multiline = true, ScrollBars = ScrollBars.Vertical };
        ordinaryDayOff.CheckedChanged += (_, _) => { if (ordinaryDayOff.Checked) blocks.Checked = true; };
        blocks.CheckedChanged += (_, _) => { if (!blocks.Checked) ordinaryDayOff.Checked = false; };
        var ok = ShowAbsenceCategoryDialog(existing is null ? "Nova categoria de ausência" : "Editar categoria de ausência",
            [("Nome", name), ("Sigla", abbreviation), ("Descrição", description), ("Cor (HEX)", color), ("Situação", active)],
            [("Impede trabalho", blocks), ("Conta como folga ordinária", ordinaryDayOff), ("Inclui na jornada prevista", includedInHours), ("Afeta rodízios", affectsRotation)],
            [("Permitir exibição pública", publicVisible), ("Observação pública", publicNote), ("Observação administrativa privada", privateNote)]);
        request = new AbsenceCategoryRequest(name.Text.Trim(), abbreviation.Text.Trim(), description.Text.Trim(), color.Text.Trim(), active.Checked,
            blocks.Checked, ordinaryDayOff.Checked, includedInHours.Checked, affectsRotation.Checked, publicVisible.Checked,
            string.IsNullOrWhiteSpace(publicNote.Text) ? null : publicNote.Text.Trim(), string.IsNullOrWhiteSpace(privateNote.Text) ? null : privateNote.Text.Trim());
        return ok && request.Name.Length > 0 && request.Abbreviation.Length > 0;
    }

    private bool ShowAbsenceCategoryDialog(string title,
        (string Label, Control Control)[] identityFields,
        (string Label, Control Control)[] effectFields,
        (string Label, Control Control)[] privacyFields)
    {
        using var dialog = new Form
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.Sizable,
            MinimizeBox = false,
            MaximizeBox = true,
            ShowInTaskbar = false,
            MinimumSize = new Size(700, 500),
            ClientSize = new Size(780, 590),
            BackColor = Color.White,
            Font = Font
        };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(16), BackColor = Color.White };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        var heading = TitleLabel(title); heading.Font = new Font("Segoe UI", 14, FontStyle.Bold); layout.Controls.Add(heading, 0, 0);
        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(CreateAbsenceCategoryFieldsPage("Identificação", identityFields));
        tabs.TabPages.Add(CreateAbsenceCategoryFieldsPage("Efeitos", effectFields));
        tabs.TabPages.Add(CreateAbsenceCategoryFieldsPage("Privacidade", privacyFields));
        layout.Controls.Add(tabs, 0, 1);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var save = PrimaryButton("Salvar categoria"); save.DialogResult = DialogResult.OK;
        var cancel = SecondaryButton("Cancelar"); cancel.DialogResult = DialogResult.Cancel;
        actions.Controls.Add(save); actions.Controls.Add(cancel); layout.Controls.Add(actions, 0, 2);
        dialog.AcceptButton = save; dialog.CancelButton = cancel; dialog.Controls.Add(layout);
        return dialog.ShowDialog(this) == DialogResult.OK;
    }

    private static TabPage CreateAbsenceCategoryFieldsPage(string title, (string Label, Control Control)[] fields)
    {
        var page = new TabPage(title) { BackColor = Color.White, Padding = new Padding(10) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoScroll = true, ColumnCount = 2, RowCount = fields.Length + 1, Padding = new Padding(8) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220)); layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        for (var i = 0; i < fields.Length; i++)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            AddEditorField(layout, i + 1, fields[i].Label, fields[i].Control);
        }
        page.Controls.Add(layout);
        return page;
    }

    private bool TryEditAvailability(AvailabilityDto? existing, out AvailabilityRequest request)
    {
        var activeEmployees = _employees.Where(item => item.Active || item.Id == existing?.EmployeeId).Select(item => new EmployeeChoice(item.Id, item.Name)).ToList();
        var employee = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DataSource = activeEmployees, DisplayMember = nameof(EmployeeChoice.Name) };
        employee.SelectedItem = activeEmployees.FirstOrDefault(item => item.Id == existing?.EmployeeId) ?? activeEmployees.FirstOrDefault();
        var start = DatePicker(existing?.StartDate); var end = DatePicker(existing?.EndDate);
        var kinds = AvailabilityKinds.Select((value, index) => new AvailabilityKindChoice($"{AvailabilityLabels[index]} (tipo legado)", value, null, null)).ToList();
        kinds.AddRange(_absenceCategories.Where(item => item.IsActive || item.Id == existing?.CategoryId)
            .Select(item => new AvailabilityKindChoice($"{item.Name} ({item.Abbreviation})", "special_occurrence", item.Id, item)));
        var kind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DataSource = kinds, DisplayMember = nameof(AvailabilityKindChoice.Name) };
        kind.SelectedItem = kinds.FirstOrDefault(choice => choice.CategoryId is not null && choice.CategoryId == existing?.CategoryId)
            ?? kinds.FirstOrDefault(choice => choice.CategoryId is null && choice.Kind == existing?.Kind)
            ?? kinds[0];
        var blocks = new CheckBox { Text = "Impede trabalho durante o período", Checked = existing?.BlocksWork ?? ((kind.SelectedItem as AvailabilityKindChoice)?.Category?.BlocksWork ?? kind.SelectedIndex != 3), AutoSize = true };
        void ApplyKindRules()
        {
            var selected = kind.SelectedItem as AvailabilityKindChoice;
            var preferred = selected?.Kind == "preferred_off";
            var required = selected?.Kind == "required_off";
            if (selected?.Category is { } category)
            {
                if (existing is null) blocks.Checked = category.BlocksWork;
                blocks.Enabled = false;
            }
            else
            {
                if (existing is null || preferred || required) blocks.Checked = !preferred;
                blocks.Enabled = !preferred && !required;
            }
        }
        kind.SelectedIndexChanged += (_, _) => ApplyKindRules();
        ApplyKindRules();
        var note = new TextBox { Text = existing?.PublicNote ?? string.Empty, MaxLength = 240 };
        var privateNote = new TextBox { Text = existing?.PrivateAdminNote ?? string.Empty, MaxLength = 500 };
        if (existing is null && string.IsNullOrWhiteSpace(note.Text)) note.Text = (kind.SelectedItem as AvailabilityKindChoice)?.Category?.PublicNote ?? string.Empty;
        kind.SelectedIndexChanged += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(note.Text)) note.Text = (kind.SelectedItem as AvailabilityKindChoice)?.Category?.PublicNote ?? string.Empty;
        };
        var ok = ShowFieldsDialog("Férias e ocorrências", [("Colaborador", employee), ("Início", start), ("Fim", end), ("Tipo/categoria", kind), ("Regra", blocks), ("Observação pública", note), ("Observação administrativa privada", privateNote)]);
        var selected = employee.SelectedItem as EmployeeChoice;
        var selectedKind = kind.SelectedItem as AvailabilityKindChoice ?? kinds[0];
        request = new AvailabilityRequest(selected?.Id ?? string.Empty, start.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), end.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), selectedKind.Kind, blocks.Checked,
            string.IsNullOrWhiteSpace(note.Text) ? null : note.Text.Trim(), selectedKind.CategoryId,
            string.IsNullOrWhiteSpace(privateNote.Text) ? null : privateNote.Text.Trim());
        return ok && selected is not null;
    }

    private async Task DeleteAvailabilityAsync()
    {
        if (_availabilityGrid.CurrentRow?.Tag is not AvailabilityDto item) return;
        if (MessageBox.Show(this, "Excluir este período de férias/ocorrência?", "Confirmar exclusão", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        await RequiredApi().DeleteAvailabilityAsync(item.Id); await ReloadAvailabilityAsync(); await ReloadSchedulesAsync(_currentSchedule?.Id);
    }

    private async Task ReloadHolidaysAsync()
    {
        if (_holidaysGrid.Columns.Count == 0) return;
        _holidaysGrid.Rows.Clear();
        foreach (var item in await RequiredApi().GetHolidaysAsync())
        {
            var scope = item.DepartmentId is null ? "Global (todos os setores)" : item.DepartmentName ?? "Setor não disponível";
            var staffing = item.RequiredWorkers is null && item.MaximumWorkers is null ? "Padrão" : $"{item.RequiredWorkers?.ToString(CultureInfo.InvariantCulture) ?? "—"} / {item.MaximumWorkers?.ToString(CultureInfo.InvariantCulture) ?? "—"}";
            var hours = item.SpecialStartTime is null ? "Padrão do setor" : $"{item.SpecialStartTime}\u2013{item.SpecialEndTime} é pausa {item.SpecialBreakMinutes ?? 0} min";
            var i = _holidaysGrid.Rows.Add(item.Date, item.Name, HolidayLabel(item.Kind), scope, item.IsActive ? "Ativa" : "Inativa",
                item.WorkAllowed ? "Aberto" : "Fechado", staffing, hours);
            _holidaysGrid.Rows[i].Tag = item;
            if (!item.IsActive) _holidaysGrid.Rows[i].DefaultCellStyle.ForeColor = Color.FromArgb(115, 125, 140);
        }
    }

    private async Task AddHolidayAsync() { if (TryEditHoliday(null, out var request)) { await RequiredApi().AddHolidayAsync(request); await ReloadHolidaysAsync(); await ReloadSchedulesAsync(_currentSchedule?.Id); } }
    private async Task EditHolidayAsync() { if (_holidaysGrid.CurrentRow?.Tag is HolidayDto current && TryEditHoliday(current, out var request)) { await RequiredApi().UpdateHolidayAsync(current.Id, request); await ReloadHolidaysAsync(); await ReloadSchedulesAsync(_currentSchedule?.Id); } }

    private async Task ToggleHolidayActiveAsync()
    {
        if (_holidaysGrid.CurrentRow?.Tag is not HolidayDto current)
        {
            _footer.Text = "Selecione uma regra de data para ativar ou desativar.";
            return;
        }
        var nextState = !current.IsActive;
        var action = nextState ? "reativar" : "desativar";
        var message = nextState
            ? $"Reativar a regra '{current.Name}' em {current.Date}? Ela voltará a influenciar novas propostas e validações."
            : $"Desativar a regra '{current.Name}' em {current.Date}? O registro e as escalas já geradas seráo preservados; novas propostas deixarão de aplicá-la.";
        if (MessageBox.Show(this, message, $"Confirmar {action}", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        await RequiredApi().SetHolidayActiveAsync(current, nextState);
        await ReloadHolidaysAsync();
        await ReloadSchedulesAsync(_currentSchedule?.Id);
        _footer.Text = $"Regra de data {current.Name}: {(nextState ? "ativa" : "inativa")}. Histórico e escalas existentes preservados.";
    }

    private async Task ImportNationalHolidaysAsync(int year)
    {
        var confirmation = MessageBox.Show(this,
            $"Adicionar ao banco local as datas do catálogo nacional MultiScala para {year}?\n\nSomente datas sem regra global ativa seráo inseridas. Os novos itens começam como trabalho fechado; revise a configuração de cada data conforme a operação. Nada será substituído e a importação não depende da internet. O catálogo não é uma avaliação de obrigação legal.",
            "Importar datas do catálogo", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirmation != DialogResult.Yes) return;

        var result = await RequiredApi().ImportNationalHolidaysAsync(year);
        await ReloadHolidaysAsync();
        await ReloadSchedulesAsync(_currentSchedule?.Id);
        MessageBox.Show(this,
            $"Importação de {result.Year} concluída.\nAdicionados: {result.AddedCount}\nIgnorados porque já havia uma regra global ativa na data: {result.SkippedCount}\n\nAs regras adicionadas estão configuradas como operação fechada e podem ser revisadas. Isso não representa interpretação jurídica.",
            "Resultado da importação", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private bool TryEditHoliday(HolidayDto? existing, out HolidayRequest request)
    {
        request = new HolidayRequest(DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "", "national", false);
        HolidayRequest? acceptedRequest = null;
        var date = DatePicker(existing?.Date);
        var name = new TextBox { Text = existing?.Name ?? string.Empty, MaxLength = 160, Dock = DockStyle.Fill };
        var kind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DataSource = HolidayLabels, Dock = DockStyle.Fill };
        var kindIndex = Array.IndexOf(HolidayKinds, existing?.Kind); kind.SelectedIndex = kindIndex < 0 ? 0 : kindIndex;
        var departments = new List<DepartmentChoice> { new(null, "Global (todos os setores)") };
        departments.AddRange(_departments.Where(department => department.Active || department.Id == existing?.DepartmentId)
            .Select(department => new DepartmentChoice(department.Id, department.Active ? department.Name : $"{department.Name} (inativo)")));
        var scope = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DataSource = departments, Dock = DockStyle.Fill };
        scope.SelectedItem = departments.FirstOrDefault(item => item.Id == existing?.DepartmentId) ?? departments[0];
        var active = new CheckBox { Text = "Regra ativa", Checked = existing?.IsActive ?? true, AutoSize = true };
        var workAllowed = new CheckBox { Text = "Trabalho permitido (data aberta)", Checked = existing?.WorkAllowed ?? false, AutoSize = true };
        var required = OptionalIntegerText(existing?.RequiredWorkers);
        var maximum = OptionalIntegerText(existing?.MaximumWorkers);
        var start = new TextBox { Text = existing?.SpecialStartTime ?? string.Empty, PlaceholderText = "HH:mm", Width = 110 };
        var end = new TextBox { Text = existing?.SpecialEndTime ?? string.Empty, PlaceholderText = "HH:mm", Width = 110 };
        var pause = OptionalIntegerText(existing?.SpecialBreakMinutes);
        var scopeHelp = new Label { Text = "A regra de setor só substitui a global ativa para o mesmo dia e setor; os demais setores continuam herdando a global.", AutoSize = true, MaximumSize = new Size(460, 0), ForeColor = Color.FromArgb(75, 91, 112) };
        var typeHelp = new Label { Text = "A classificação é administrativa. \u201cPonto facultativo\u201d e \u201cPersonalizado\u201d não determinam, por si, obrigação legal nem se o trabalho é permitido.", AutoSize = true, MaximumSize = new Size(460, 0), ForeColor = Color.FromArgb(75, 91, 112) };
        var policyHelp = new Label { Text = "Fechado bloqueia escalas de trabalho nessa data. Aberto permite operação; sem limites especiais, usa as regras normais do setor. Para fechar uma regra que tinha ajustes, deixe os campos de dimensionamento e horário vazios.", AutoSize = true, MaximumSize = new Size(460, 0), ForeColor = Color.FromArgb(75, 91, 112) };
        var specialHelp = new Label { Text = "Mínimo/máximo e horário são opcionais. O horário especial é uniforme para todos os colaboradores do setor nessa data. Informe início e fim juntos; o fim deve ser posterior ao início.", AutoSize = true, MaximumSize = new Size(460, 0), ForeColor = Color.FromArgb(75, 91, 112) };
        using var dialog = new Form { Text = existing is null ? "Cadastrar regra de feriado" : "Editar regra de feriado", StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, ClientSize = new Size(680, 760), BackColor = Color.White, Font = Font };
        var layout = new TableLayoutPanel { Dock = DockStyle.Top, Width = 640, Height = 810, Padding = new Padding(20), ColumnCount = 2, RowCount = 16, BackColor = Color.White };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 178)); layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        var title = TitleLabel("Regra de data e operação"); title.Font = new Font("Segoe UI", 14, FontStyle.Bold); layout.Controls.Add(title, 0, 0); layout.SetColumnSpan(title, 2);
        void AddHolidayField(int row, string label, Control editor, int height = 46)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            layout.Controls.Add(FieldLabel(label), 0, row);
            editor.Dock = editor is TextBox or ComboBox or DateTimePicker ? DockStyle.Fill : editor.Dock;
            layout.Controls.Add(editor, 1, row);
        }
        void AddHolidayHelp(int row, Control help, int height = 44)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            layout.Controls.Add(help, 1, row);
        }
        AddHolidayField(1, "Data", date);
        AddHolidayField(2, "Nome", name);
        AddHolidayField(3, "Classificação", kind);
        AddHolidayHelp(4, typeHelp, 58);
        AddHolidayField(5, "Escopo", scope);
        AddHolidayHelp(6, scopeHelp, 52);
        AddHolidayField(7, "Estado", active);
        AddHolidayField(8, "Operação", workAllowed);
        AddHolidayHelp(9, policyHelp, 48);
        AddHolidayField(10, "Mínimo de colaboradores", required);
        AddHolidayField(11, "Máximo de colaboradores", maximum);
        AddHolidayField(12, "Início especial / fim", new FlowLayoutPanel { AutoSize = true, WrapContents = false, Controls = { start, end } });
        AddHolidayField(13, "Pausa especial (min)", pause);
        AddHolidayHelp(14, specialHelp, 60);
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var save = PrimaryButton("Salvar regra"); var cancel = SecondaryButton("Cancelar"); cancel.DialogResult = DialogResult.Cancel;
        save.Click += (_, _) =>
        {
            if (!TryBuildHolidayRequest(date, name, kind, scope, active, workAllowed, required, maximum, start, end, pause, out var candidate, out var error))
            {
                MessageBox.Show(dialog, error, "Revise a regra de data", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            acceptedRequest = candidate;
            dialog.DialogResult = DialogResult.OK;
        };
        actions.Controls.Add(save); actions.Controls.Add(cancel); layout.Controls.Add(actions, 0, 15); layout.SetColumnSpan(actions, 2);
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true }; scroll.Controls.Add(layout);
        dialog.AcceptButton = save; dialog.CancelButton = cancel; dialog.Controls.Add(scroll);
        if (dialog.ShowDialog(this) != DialogResult.OK || acceptedRequest is null) return false;
        request = acceptedRequest;
        return true;
    }

    private static TextBox OptionalIntegerText(int? value) => new()
    {
        Text = value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
        PlaceholderText = "Opcional",
        Width = 140
    };

    private static bool TryBuildHolidayRequest(DateTimePicker date, TextBox name, ComboBox kind, ComboBox scope, CheckBox active,
        CheckBox workAllowed, TextBox requiredText, TextBox maximumText, TextBox startText, TextBox endText, TextBox breakText,
        out HolidayRequest request, out string error)
    {
        request = new HolidayRequest(date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), string.Empty, "national", false);
        error = string.Empty;
        var normalizedName = name.Text.Trim();
        if (normalizedName.Length is < 1 or > 160) { error = "Informe um nome com 1 a 160 caracteres."; return false; }
        var selectedKind = kind.SelectedIndex;
        if (selectedKind < 0 || selectedKind >= HolidayKinds.Length) { error = "Selecione uma classificação."; return false; }
        if (scope.SelectedItem is not DepartmentChoice selectedScope) { error = "Selecione o escopo global ou um setor."; return false; }
        if (!TryOptionalHolidayInteger(requiredText, 0, 10000, "Mínimo de colaboradores", out var required, out error)
            || !TryOptionalHolidayInteger(maximumText, 0, 10000, "Máximo de colaboradores", out var maximum, out error)
            || !TryOptionalHolidayInteger(breakText, 0, 1440, "Pausa especial", out var breakMinutes, out error)) return false;
        if (maximum.HasValue && !required.HasValue) { error = "Informe o mínimo quando definir o máximo de colaboradores."; return false; }
        if (required.HasValue && maximum.HasValue && maximum.Value < required.Value) { error = "O máximo de colaboradores não pode ser menor que o mínimo."; return false; }

        var startValue = string.IsNullOrWhiteSpace(startText.Text) ? null : startText.Text.Trim();
        var endValue = string.IsNullOrWhiteSpace(endText.Text) ? null : endText.Text.Trim();
        TimeOnly startTime = default;
        TimeOnly endTime = default;
        if ((startValue is null) != (endValue is null)) { error = "Informe início e fim do horário especial juntos, no formato HH:mm."; return false; }
        if (startValue is not null && (!TimeOnly.TryParseExact(startValue, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out startTime)
            || !TimeOnly.TryParseExact(endValue, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out endTime)
            || startTime >= endTime))
        { error = "Horário especial inválido. Use HH:mm e informe um fim posterior ao início."; return false; }
        if (breakMinutes.HasValue && startValue is null) { error = "A pausa especial só pode ser informada junto com início e fim."; return false; }
        if (breakMinutes.HasValue && startValue is not null && breakMinutes.Value > (int)(endTime - startTime).TotalMinutes)
        { error = "A pausa não pode exceder a duração do horário especial."; return false; }
        if (!workAllowed.Checked && (required.HasValue || maximum.HasValue || startValue is not null || breakMinutes.HasValue))
        { error = "Uma data fechada não pode definir dimensionamento nem horário de trabalho. Marque a operação como aberta para configurar esses ajustes."; return false; }

        request = new HolidayRequest(date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), normalizedName, HolidayKinds[selectedKind],
            workAllowed.Checked, selectedScope.Id, active.Checked, required, maximum, startValue, endValue, breakMinutes);
        return true;
    }

    private static bool TryOptionalHolidayInteger(TextBox input, int minimum, int maximum, string fieldName, out int? value, out string error)
    {
        error = string.Empty;
        value = null;
        if (string.IsNullOrWhiteSpace(input.Text)) return true;
        if (!int.TryParse(input.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) || parsed < minimum || parsed > maximum)
        {
            error = $"{fieldName}: informe um número inteiro entre {minimum} e {maximum}, ou deixe em branco.";
            return false;
        }
        value = parsed;
        return true;
    }

    private async Task ReloadAuditAsync()
    {
        if (_auditGrid.Columns.Count == 0 || _user?.Role != "Master") return;
        _auditGrid.Rows.Clear();
        foreach (var item in await RequiredApi().GetAuditAsync())
        {
            var i = _auditGrid.Rows.Add(item.CreatedAt, item.Username ?? "Sistema", item.EventType, item.EntityId ?? "—", item.Details);
            _auditGrid.Rows[i].Tag = item;
        }
    }

    private void BuildMasterTab(TabPage page)
    {
        var subTabs = new TabControl { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9f) };
        var companyPage = new TabPage("Empresa") { BackColor = Canvas, Padding = new Padding(10) };
        _companyNameInput = new TextBox { Width = 420, MaxLength = 160 };
        var companyTools = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(4), BackColor = Canvas };
        var saveCompany = PrimaryButton("Salvar nome da empresa");
        saveCompany.Click += async (_, _) => await RunGuardedAsync(SaveCompanyAsync);
        companyTools.Controls.Add(new Label { Text = "Nome da empresa", AutoSize = true, Margin = new Padding(4, 12, 4, 0) });
        companyTools.Controls.Add(_companyNameInput);
        companyTools.Controls.Add(saveCompany);

        var logoTools = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(4), BackColor = Canvas };
        var uploadLogo = SecondaryButton("Enviar logomarca PNG/JPEG");
        var deleteLogo = SecondaryButton("Remover logomarca");
        uploadLogo.Click += async (_, _) => await RunGuardedAsync(UploadCompanyLogoAsync);
        deleteLogo.Click += async (_, _) => await RunGuardedAsync(DeleteCompanyLogoAsync);
        logoTools.Controls.AddRange([uploadLogo, deleteLogo]);
        _companyLogoPicture = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White, AccessibleName = "Pré-visualização da logomarca da empresa" };
        companyPage.Controls.Add(_companyLogoPicture); companyPage.Controls.Add(logoTools); companyPage.Controls.Add(companyTools);

        var adminsPage = new TabPage("Administradores") { BackColor = Canvas, Padding = new Padding(10) };
        var adminTools = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = Canvas, Padding = new Padding(3, 4, 0, 6) };
        var addAdmin = PrimaryButton("Criar administrador"); var toggleAdmin = SecondaryButton("Ativar / desativar"); var resetPassword = SecondaryButton("Redefinir senha");
        addAdmin.Click += async (_, _) => await RunGuardedAsync(AddAdministratorAsync);
        toggleAdmin.Click += async (_, _) => await RunGuardedAsync(ToggleAdministratorAsync);
        resetPassword.Click += async (_, _) => await RunGuardedAsync(ResetAdministratorPasswordAsync);
        adminTools.Controls.AddRange([addAdmin, toggleAdmin, resetPassword]);
        _adminGrid = CreateGrid();
        _adminGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "username", HeaderText = "Usuário", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _adminGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "active", HeaderText = "Ativo", Width = 110 });
        _adminGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "created", HeaderText = "Criado em", Width = 240 });
        adminsPage.Controls.Add(_adminGrid); adminsPage.Controls.Add(adminTools);

        var backupsPage = new TabPage("Backups") { BackColor = Canvas, Padding = new Padding(10) };
        BuildBackupsTab(backupsPage);

        var filesPage = new TabPage("Arquivos do sistema") { BackColor = Canvas, Padding = new Padding(10) };
        BuildFileInventoryTab(filesPage);

        var networkPage = new TabPage("Rede local") { BackColor = Canvas, Padding = new Padding(10) };
        var preferences = NetworkPreferences.Load();
        var networkTools = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 108, AutoScroll = true, WrapContents = true, BackColor = Canvas, Padding = new Padding(3, 4, 0, 0) };
        var addressChoices = NetworkPreferences.GetAddressChoices().ToList();
        if (!string.IsNullOrWhiteSpace(preferences.PublicBindAddress) && addressChoices.All(choice => choice.Address != preferences.PublicBindAddress))
            addressChoices.Add(new($"Indisponível ({preferences.PublicBindAddress})", preferences.PublicBindAddress));
        var networkInterface = new ComboBox { Width = 330, DropDownStyle = ComboBoxStyle.DropDownList, DataSource = addressChoices, DisplayMember = nameof(NetworkAddressChoice.Label), AccessibleName = "Interface de rede pública" };
        networkInterface.SelectedItem = addressChoices.FirstOrDefault(choice => choice.Address == preferences.PublicBindAddress) ?? addressChoices[0];
        var publicPort = new NumericUpDown { Minimum = 1, Maximum = 65535, Width = 100, Value = preferences.PublicPort ?? Math.Clamp(_server?.PublicPort ?? 53070, 1, 65535) };
        var autoStart = new CheckBox { Text = "Iniciar servidor ao abrir o MultiScala", AutoSize = true, Checked = preferences.AutoStart, Margin = new Padding(8, 8, 8, 0) };
        var refreshNetwork = SecondaryButton("Atualizar rede");
        var makeQr = SecondaryButton("Gerar QR Code");
        var verifyPort = SecondaryButton("Verificar porta");
        var applyNetwork = PrimaryButton("Aplicar e reiniciar");
        var stopNetwork = SecondaryButton("Parar servidor");
        var startNetwork = SecondaryButton("Iniciar servidor");
        refreshNetwork.Click += async (_, _) =>
        {
            RefreshNetworkInterfaceChoices(networkInterface);
            await RunGuardedAsync(ReloadNetworkSummaryAsync);
        };
        makeQr.Click += (_, _) =>
        {
            try { GeneratePublicQrCode(); }
            catch (Exception exception) { ShowError("Não foi possível gerar o QR Code: " + exception.Message); }
        };
        verifyPort.Click += (_, _) => VerifyConfiguredPublicPort(publicPort, networkInterface);
        applyNetwork.Click += async (_, _) => await RunGuardedAsync(() => ApplyNetworkSettingsAsync(publicPort, networkInterface, autoStart));
        stopNetwork.Click += async (_, _) => await RunGuardedAsync(StopManagedServerAsync);
        startNetwork.Click += async (_, _) => await RunGuardedAsync(StartManagedServerAsync);
        networkTools.Controls.AddRange([
            new Label { Text = "Interface pública", AutoSize = true, Margin = new Padding(4, 9, 0, 0) }, networkInterface,
            new Label { Text = "Porta pública", AutoSize = true, Margin = new Padding(8, 9, 0, 0) }, publicPort, autoStart,
            verifyPort, applyNetwork, startNetwork, stopNetwork, refreshNetwork, makeQr
        ]);
        _networkSummary = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.TopLeft, Padding = new Padding(8), ForeColor = Navy, Font = new Font("Segoe UI", 11f) };
        _qrPicture = new PictureBox { Dock = DockStyle.Right, Width = 230, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White, AccessibleName = "QR Code da página pública" };
        networkPage.Controls.Add(_networkSummary); networkPage.Controls.Add(_qrPicture); networkPage.Controls.Add(networkTools);

        var firewallPage = new TabPage("Firewall") { BackColor = Canvas, Padding = new Padding(10) };
        BuildFirewallTab(firewallPage);

        var updatesPage = new TabPage("Histórico e confiança") { BackColor = Canvas, Padding = new Padding(10) };
        BuildUpdateHistoryTab(updatesPage);
        subTabs.Selected += (_, args) =>
        {
            if (ReferenceEquals(args.TabPage, filesPage)) _ = RunGuardedAsync(ReloadFileInventoryAsync);
            if (ReferenceEquals(args.TabPage, updatesPage)) _ = RunGuardedAsync(ReloadUpdateHistoryAsync);
        };
        subTabs.TabPages.AddRange([companyPage, adminsPage, backupsPage, filesPage, networkPage, firewallPage, updatesPage]);
        page.Controls.Add(subTabs);
    }

    private void BuildFileInventoryTab(TabPage page)
    {
        var tools = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, AutoScroll = true, BackColor = Canvas, Padding = new Padding(3, 4, 0, 0) };
        var refresh = PrimaryButton("Atualizar inventário");
        refresh.AccessibleDescription = "Varre novamente os arquivos do pacote MultiScala e as pastas de dados administradas pelo aplicativo.";
        refresh.Click += async (_, _) => await RunGuardedAsync(ReloadFileInventoryAsync);
        tools.Controls.Add(refresh);

        var databaseTitle = new Label
        {
            Dock = DockStyle.Top,
            Height = 25,
            Text = "BANCO DE DADOS EM USO",
            ForeColor = Navy,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        _fileInventoryDatabasePath = new TextBox
        {
            Dock = DockStyle.Top,
            Height = 28,
            ReadOnly = true,
            BackColor = Color.White,
            AccessibleName = "Caminho absoluto do banco de dados que o MultiScala está usando"
        };
        var description = new Label
        {
            Dock = DockStyle.Top,
            Height = 36,
            Text = "Arquivos do pacote instalado e das pastas gerenciadas pelo MultiScala. A grade mostra caminhos absolutos; conteúdo dos arquivos e credenciais não são exibidos.",
            ForeColor = Navy,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _fileInventoryGrid = CreateGrid();
        _fileInventoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "path", HeaderText = "Caminho absoluto", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 320 });
        _fileInventoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "category", HeaderText = "Categoria", Width = 175 });
        _fileInventoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "exists", HeaderText = "Estado", Width = 110 });
        _fileInventoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "size", HeaderText = "Tamanho", Width = 110 });
        _fileInventoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "modified", HeaderText = "Modificado (local)", Width = 175 });
        _fileInventoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "details", HeaderText = "Detalhe", Width = 320 });
        _fileInventoryStatus = new TextBox
        {
            Dock = DockStyle.Bottom,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Height = 104,
            BackColor = Color.White,
            ForeColor = Navy,
            AccessibleName = "Resumo da varredura e erros de leitura do inventário",
            Text = "Abra esta aba ou clique em Atualizar inventário para identificar os caminhos em uso."
        };

        page.Controls.Add(_fileInventoryGrid);
        page.Controls.Add(_fileInventoryStatus);
        page.Controls.Add(_fileInventoryDatabasePath);
        page.Controls.Add(databaseTitle);
        page.Controls.Add(description);
        page.Controls.Add(tools);
    }

    private async Task SelectMasterDatabaseAsync()
    {
        if (_user?.Role != "Master") throw new InvalidOperationException("Somente uma conta Master pode trocar o banco de dados.");
        using var picker = new OpenFileDialog
        {
            Title = "Selecionar banco MultiScala existente",
            Filter = "Bancos SQLite (*.db;*.sqlite;*.sqlite3)|*.db;*.sqlite;*.sqlite3|Todos os arquivos (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (picker.ShowDialog(this) != DialogResult.OK) return;

        var fullPath = Path.GetFullPath(picker.FileName);
        if (string.Equals(fullPath, _fileInventoryDatabasePath.Text, StringComparison.OrdinalIgnoreCase))
        {
            _fileInventoryStatus.Text = "Este já é o banco atualmente em uso; nenhuma alteração foi feita.";
            return;
        }
        if (MessageBox.Show(this,
            $"O MultiScala validará o arquivo em modo somente leitura antes da troca.\r\n\r\nBanco atual: {_fileInventoryDatabasePath.Text}\r\nBanco selecionado: {fullPath}\r\n\r\nA troca invalida esta sessão administrativa e exige novo login. Nenhum dos arquivos será excluído ou sobrescrito. Continuar?",
            "Confirmar troca de banco", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
        {
            _fileInventoryStatus.Text = "Troca cancelada; o banco atual permanece em uso.";
            return;
        }

        DatabaseSelectionDto selection;
        try { selection = await RequiredApi().SelectMasterDatabaseAsync(fullPath); }
        catch (ApiException exception)
        {
            throw new InvalidOperationException($"A troca foi cancelada; o banco atual permanece em uso. {DescribeDatabaseSelectionFailure(exception.Message)}", exception);
        }
        if (!selection.Selected) throw new InvalidOperationException("O servidor não confirmou a troca de banco.");
        _user = null;
        _currentSchedule = null;
        _automaticUpdateCheckStarted = 0;
        _updateNotification.Visible = false;
        if (selection.Configured)
            ShowLogin($"Banco MultiScala validado e selecionado: {fullPath}. Entre com uma conta Master desse banco.");
        else
            ShowSetup(fullPath);
        _footer.Text = selection.Configured
            ? $"Banco alterado para {fullPath}. A sessão anterior foi encerrada e os dois arquivos foram preservados."
            : $"Banco MultiScala vazio selecionado: {fullPath}. Cadastre nele a primeira conta Master; o arquivo existente não será substituído.";
    }

    private async Task ReloadFileInventoryAsync()
    {
        if (_user?.Role != "Master" || _fileInventoryGrid.Columns.Count == 0) return;
        var inventory = await RequiredApi().GetSystemFileInventoryAsync();
        _fileInventoryDatabasePath.Text = inventory.DatabasePath;
        _fileInventoryGrid.Rows.Clear();
        foreach (var entry in inventory.Files)
        {
            var size = entry.SizeBytes is long bytes ? FormatByteSize(bytes) : "—";
            var modified = entry.LastModifiedUtc?.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.CurrentCulture) ?? "—";
            _fileInventoryGrid.Rows.Add(entry.Path, entry.Category, entry.Exists ? "Existe" : "Não encontrado", size, modified, string.Empty);
        }
        foreach (var error in inventory.Errors)
        {
            var row = _fileInventoryGrid.Rows.Add(error.Path, error.Category, "Erro de leitura", "—", "—", error.Message);
            _fileInventoryGrid.Rows[row].DefaultCellStyle.BackColor = Color.FromArgb(255, 238, 238);
            _fileInventoryGrid.Rows[row].DefaultCellStyle.ForeColor = Color.FromArgb(160, 30, 35);
        }
        var missing = inventory.Files.Count(entry => !entry.Exists);
        var report = $"Varredura concluída em {inventory.GeneratedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}. {inventory.Files.Count} caminhos listados: {inventory.Files.Count - missing} existentes e {missing} caminhos esperados ainda ausentes. Erros de acesso/leitura: {inventory.Errors.Count}.";
        if (inventory.Errors.Count > 0)
            report += Environment.NewLine + string.Join(Environment.NewLine, inventory.Errors.Select(error => $"{error.Path}: {error.Message}"));
        _fileInventoryStatus.Text = report;
    }

    private void BuildSoftwarePage(TabPage page)
    {
        var tools = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 62, AutoScroll = true, WrapContents = true, BackColor = Canvas, Padding = new Padding(3, 4, 0, 0) };
        var check = _checkUpdatesButton = PrimaryButton("Consultar release estável");
        _stageUpdateButton = SecondaryButton("Baixar e preparar"); _stageUpdateButton.Enabled = false;
        _installUpdateButton = PrimaryButton("Autorizar instalação"); _installUpdateButton.Enabled = false;
        check.AccessibleDescription = "Consulta a última release estável e valida assinatura, integridade e compatibilidade do banco. Não instala.";
        _stageUpdateButton.AccessibleDescription = "Baixa e prepara o pacote verificado; ainda não substitui a instalação.";
        _installUpdateButton.AccessibleDescription = "Solicita autorização explícita para backup, instalação transacional e reinício.";
        check.Click += async (_, _) => await RunGuardedAsync(CheckUpdatesAsync);
        _stageUpdateButton.Click += async (_, _) => await RunGuardedAsync(StageUpdateAsync);
        _installUpdateButton.Click += async (_, _) => await RunGuardedAsync(InstallStagedUpdateAsync);
        tools.Controls.Add(check); tools.Controls.Add(_stageUpdateButton); tools.Controls.Add(_installUpdateButton);
        string trustNotice;
        try
        {
            _ = UpdateTrustAnchor.PublicKeyPem;
            trustNotice = "As verificações de release estão disponíveis; nenhuma atualização será instalada sem confirmação explícita.";
        }
        catch (UpdateVerificationException exception)
        {
            check.Enabled = false;
            trustNotice = "Atualizações indisponíveis nesta compilação: " + exception.Message;
        }
        _updateStatus = new Label
        {
            Dock = DockStyle.Top,
            Height = 82,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Navy,
            Padding = new Padding(8),
            AccessibleName = "Versão instalada e estado das atualizações",
            Text = $"Versão instalada: {GetInstalledVersion()}.\r\n{trustNotice}"
        };
        _changelogView = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 9f), BackColor = Color.White, AccessibleName = "Histórico de alterações do MultiScala", AccessibleDescription = "CHANGELOG incluído no pacote instalado; somente leitura." };
        using var stream = typeof(MainForm).Assembly.GetManifestResourceStream("MultiScala.Desktop.CHANGELOG.md");
        if (stream is not null) using (var reader = new StreamReader(stream)) _changelogView.Text = reader.ReadToEnd();
        else _changelogView.Text = "CHANGELOG.md não foi incluído neste pacote.";
        page.Controls.Add(_changelogView); page.Controls.Add(_updateStatus); page.Controls.Add(tools);
    }

    private void BuildUpdateHistoryTab(TabPage page)
    {
        var tools = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, AutoScroll = true, BackColor = Canvas, Padding = new Padding(3, 4, 0, 0) };
        var refresh = PrimaryButton("Atualizar histórico e backups");
        refresh.Click += async (_, _) => await RunGuardedAsync(ReloadUpdateHistoryAsync);
        tools.Controls.Add(refresh);

        _updateTrustStatus = new Label
        {
            Dock = DockStyle.Top,
            Height = 78,
            Padding = new Padding(8),
            ForeColor = Navy,
            TextAlign = ContentAlignment.MiddleLeft,
            AccessibleName = "Estado avançado da chave confiável de atualização",
            Text = DescribeUpdateTrustAnchor()
        };

        _updateHistoryGrid = CreateGrid();
        _updateHistoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "time", HeaderText = "Data/hora local", Width = 190 });
        _updateHistoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "status", HeaderText = "Resultado", Width = 190 });
        _updateHistoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "version", HeaderText = "Versão", Width = 110 });
        _updateHistoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "details", HeaderText = "Detalhe seguro", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 240 });
        _updateHistoryGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "backup", HeaderText = "Backup associado", Width = 280 });

        _updateHistoryBackupsGrid = CreateGrid();
        _updateHistoryBackupsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "backupId", HeaderText = "Identificador", Width = 270 });
        _updateHistoryBackupsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "created", HeaderText = "Criado em (local)", Width = 190 });
        _updateHistoryBackupsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "size", HeaderText = "Tamanho", Width = 110 });
        _updateHistoryBackupsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "linked", HeaderText = "Relação com atualização", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 170 });

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            Size = new Size(1200, 600),
            SplitterDistance = 780,
            SplitterWidth = 8,
            Panel1MinSize = 500,
            Panel2MinSize = 420,
            BackColor = Canvas
        };
        var eventPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 5, 0), BackColor = Canvas };
        eventPanel.Controls.Add(_updateHistoryGrid);
        eventPanel.Controls.Add(new Label { Dock = DockStyle.Top, Height = 28, Text = "TENTATIVAS E RESULTADOS DO ATUALIZADOR", ForeColor = Navy, Font = new Font("Segoe UI", 9f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft });
        var backupPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(5, 0, 0, 0), BackColor = Canvas };
        backupPanel.Controls.Add(_updateHistoryBackupsGrid);
        backupPanel.Controls.Add(new Label { Dock = DockStyle.Top, Height = 28, Text = "INVENTÁRIO DE BACKUPS", ForeColor = Navy, Font = new Font("Segoe UI", 9f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft });
        split.Panel1.Controls.Add(eventPanel);
        split.Panel2.Controls.Add(backupPanel);

        _updateHistoryStatus = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 46,
            Padding = new Padding(8),
            ForeColor = Navy,
            TextAlign = ContentAlignment.MiddleLeft,
            Text = "O histórico é local, somente leitura e não contém caminhos ou mensagens privadas."
        };
        page.Controls.Add(split);
        page.Controls.Add(_updateHistoryStatus);
        page.Controls.Add(_updateTrustStatus);
        page.Controls.Add(tools);
    }

    private static string DescribeUpdateTrustAnchor()
    {
        try
        {
            var key = UpdateTrustAnchor.PublicKeyPem;
            var fingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)));
            return $"Chave pública confiável provisionada. Impressão SHA-256 do PEM: {fingerprint}. A chave é somente leitura nesta interface; nenhuma chave de assinatura pode ser alterada aqui.";
        }
        catch (UpdateVerificationException exception)
        {
            return $"Estado da confiança: não provisionada. {exception.Message} A instalação e o estágio de pacotes permanecem bloqueados; nenhuma substituição de chave é oferecida.";
        }
    }

    private async Task ReloadUpdateHistoryAsync()
    {
        if (_user?.Role != "Master" || _updateHistoryGrid.Columns.Count == 0) return;
        _updateTrustStatus.Text = DescribeUpdateTrustAnchor();
        _updateHistoryGrid.Rows.Clear();
        _updateHistoryBackupsGrid.Rows.Clear();

        var historyPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MultiScala", "updates", "history.jsonl");
        var history = new List<UpdateHistoryRow>();
        var malformed = 0;
        string? historyReadError = null;
        try
        {
            if (File.Exists(historyPath))
            {
                var info = new FileInfo(historyPath);
                if (info.Length > 8 * 1024 * 1024)
                    throw new InvalidDataException("O histórico excede 8 MiB; não foi carregado para evitar uso excessivo de memória.");
                var jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                foreach (var line in await File.ReadAllLinesAsync(historyPath))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    try
                    {
                        var item = JsonSerializer.Deserialize<UpdateHistoryRow>(line, jsonOptions);
                        if (item is null || item.AtUtc == default || !IsAllowedUpdateHistoryStatus(item.Status)) { malformed++; continue; }
                        history.Add(item);
                    }
                    catch (JsonException) { malformed++; }
                }
                foreach (var item in history.OrderByDescending(value => value.AtUtc).Take(500))
                {
                    var backup = string.IsNullOrWhiteSpace(item.BackupId) ? "—" : item.BackupId;
                    _updateHistoryGrid.Rows.Add(item.AtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"), DescribeUpdateHistoryStatus(item.Status), item.Version ?? "—",
                        DescribeUpdateHistoryError(item.ErrorCode), backup);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            historyReadError = exception.Message;
        }

        IReadOnlyList<BackupInfoDto> backups = [];
        string? backupReadError = null;
        try { backups = await RequiredApi().GetBackupsAsync(); }
        catch (Exception exception) { backupReadError = exception is ApiException apiException ? apiException.Message : "Falha ao consultar o inventário de backups."; }
        foreach (var backup in backups.OrderByDescending(value => value.CreatedAtUtc))
        {
            var linkedEvents = history.Where(item => string.Equals(item.BackupId, backup.Id, StringComparison.Ordinal)).ToArray();
            var relation = linkedEvents.Length == 0
                ? "Sem vínculo explícito com evento de atualização"
                : string.Join(", ", linkedEvents.Select(item => $"{DescribeUpdateHistoryStatus(item.Status)} {item.Version}"));
            _updateHistoryBackupsGrid.Rows.Add(backup.Id, backup.CreatedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"), FormatByteSize(backup.SizeBytes), relation);
        }

        var availableHistory = historyReadError is not null
            ? $"Não foi possível ler o histórico local: {historyReadError}"
            : File.Exists(historyPath) ? $"{history.Count} evento(s) lido(s); exibidos os 500 mais recentes." : "Ainda não há histórico local de atualização.";
        if (malformed > 0) availableHistory += $" {malformed} linha(s) inválida(s) foram ignoradas.";
        if (backups.Count == 0) availableHistory += backupReadError is null ? " Nenhum backup encontrado." : $" Inventário de backups indisponível: {backupReadError}";
        _updateHistoryStatus.Text = availableHistory + " IDs de backup só são associados quando constam no próprio evento; a lista não infere vínculos por horário.";
    }

    private static bool IsAllowedUpdateHistoryStatus(string status) =>
        status is "attempt" or "staged" or "success" or "failure" or "rollback";

    private static string DescribeUpdateHistoryStatus(string status) => status switch
    {
        "attempt" => "Iniciada",
        "staged" => "Pacote verificado e preparado",
        "success" => "Instalada com sucesso",
        "failure" => "Falha",
        "rollback" => "Reversão automática",
        _ => "Estado desconhecido"
    };

    private static string DescribeUpdateHistoryError(string? code) => code switch
    {
        "disk_space_insufficient" => "Espaço em disco insuficiente; libere espaço e tente novamente.",
        "disk_space_unavailable" => "Não foi possível medir o espaço livre; confira o volume de destino.",
        "trust_key_not_provisioned" => "Chave confiável não provisionada; a verificação foi bloqueada.",
        "github_rate_limited" => "Limite de consultas do GitHub; tente novamente mais tarde.",
        "package_hash_mismatch" or "package_size_mismatch" => "Integridade do pacote não corresponde ao manifesto assinado.",
        "process_still_running" => "O aplicativo ainda estava aberto; feche-o antes de aplicar.",
        "update_rollback_db_failed" => "A reversão do banco falhou; o backup foi preservado e a inicialização requer recuperação.",
        "update_failed" => "A operação de atualização falhou; consulte o código seguro e tente novamente.",
        null or "" => "—",
        _ => $"Código seguro: {code}"
    };

    private static string GetInstalledVersion() => typeof(MainForm).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
        .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion
        ?? typeof(MainForm).Assembly.GetName().Version?.ToString(3)
        ?? Application.ProductVersion;

    private void BuildFirewallTab(TabPage page)
    {
        var tools = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, AutoScroll = true, BackColor = Canvas, Padding = new Padding(3, 4, 0, 0) };
        var inspect = SecondaryButton("Inspecionar firewall");
        var apply = PrimaryButton("Autorizar acesso público na rede local");
        var remove = SecondaryButton("Remover regras MultiScala");
        inspect.Click += async (_, _) => await RunGuardedAsync(InspectFirewallAsync);
        apply.Click += async (_, _) => await RunGuardedAsync(ApplyFirewallRuleAsync);
        remove.Click += async (_, _) => await RunGuardedAsync(RemoveFirewallRulesAsync);
        tools.Controls.AddRange([inspect, apply, remove]);
        _firewallSummary = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.TopLeft,
            Padding = new Padding(10),
            ForeColor = Navy,
            Text = "Nenhuma alteração será feita automaticamente. A regra proposta fica limitada ao executável do servidor, porta TCP pública, perfil Privado e sub-rede local. Use Inspecionar para apenas consultar o estado atual."
        };
        page.Controls.Add(_firewallSummary); page.Controls.Add(tools);
    }

    private async Task ReloadMasterAsync()
    {
        if (_user?.Role != "Master") return;
        _companyNameInput.Text = (await RequiredApi().GetCompanyAsync()).CompanyName;
        await ReloadCompanyLogoAsync();
        await ReloadAdministratorsAsync();
        await ReloadBackupsAsync();
        await ReloadNetworkSummaryAsync();
        await ReloadUpdateHistoryAsync();
    }

    private void BuildBackupsTab(TabPage page)
    {
        var tools = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = Canvas, Padding = new Padding(3, 4, 0, 6) };
        var refresh = SecondaryButton("Atualizar lista");
        var create = PrimaryButton("Criar backup agora");
        var verify = SecondaryButton("Verificar integridade");
        var restore = SecondaryButton("Restaurar backup selecionado");
        refresh.Click += async (_, _) => await RunGuardedAsync(ReloadBackupsAsync);
        create.Click += async (_, _) => await RunGuardedAsync(CreateBackupAsync);
        verify.Click += async (_, _) => await RunGuardedAsync(VerifySelectedBackupAsync);
        restore.Click += async (_, _) => await RunGuardedAsync(RestoreSelectedBackupAsync);
        tools.Controls.AddRange([refresh, create, verify, restore]);
        _backupGrid = CreateGrid();
        _backupGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "id", HeaderText = "Identificador", Width = 290 });
        _backupGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "created", HeaderText = "Criado em (local)", Width = 240 });
        _backupGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "size", HeaderText = "Tamanho", Width = 130 });
        page.Controls.Add(_backupGrid);
        _backupStatus = new Label { Dock = DockStyle.Bottom, Height = 46, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Navy, Padding = new Padding(6), Text = "A restauração exige confirmação reforçada e invalida as sessões atuais." };
        page.Controls.Add(_backupStatus);
        page.Controls.Add(tools);
    }

    private async Task ReloadBackupsAsync()
    {
        if (_user?.Role != "Master" || _backupGrid.Columns.Count == 0) return;
        _backupGrid.Rows.Clear();
        foreach (var backup in await RequiredApi().GetBackupsAsync())
        {
            var index = _backupGrid.Rows.Add(backup.Id, backup.CreatedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"), FormatByteSize(backup.SizeBytes));
            _backupGrid.Rows[index].Tag = backup;
        }
        _backupStatus.Text = $"{_backupGrid.Rows.Count} backup(s). Os arquivos são gerenciados pelo serviço; a interface não expõe caminhos locais.";
    }

    private async Task CreateBackupAsync()
    {
        var backup = await RequiredApi().CreateBackupAsync();
        await ReloadBackupsAsync();
        _backupStatus.Text = $"Backup consistente criado: {backup.Id} \u2014 {FormatByteSize(backup.SizeBytes)} \u2014 {backup.CreatedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}.";
    }

    private async Task VerifySelectedBackupAsync()
    {
        if (_backupGrid.CurrentRow?.Tag is not BackupInfoDto backup) { _backupStatus.Text = "Selecione um backup para verificar."; return; }
        var result = await RequiredApi().VerifyBackupAsync(backup.Id);
        _backupStatus.Text = $"Verificação {(result.IsValid ? "aprovada" : "reprovada")}: {result.Result}";
    }

    private async Task RestoreSelectedBackupAsync()
    {
        if (_backupGrid.CurrentRow?.Tag is not BackupInfoDto backup) { _backupStatus.Text = "Selecione um backup para restaurar."; return; }
        var verification = await RequiredApi().VerifyBackupAsync(backup.Id);
        if (!verification.IsValid)
        {
            _backupStatus.Text = "Restauração bloqueada: verificação de integridade reprovada. " + verification.Result;
            return;
        }
        var requiredPhrase = "RESTAURAR " + backup.Id[..Math.Min(8, backup.Id.Length)];
        var typed = new TextBox { MaxLength = 80, Width = 300 };
        if (!ShowFieldsDialog("Confirmação de restauração", [("Digite exatamente: " + requiredPhrase, typed)])) return;
        if (!string.Equals(typed.Text.Trim(), requiredPhrase, StringComparison.Ordinal))
        {
            _backupStatus.Text = "Restauração cancelada: a frase de confirmação não corresponde.";
            return;
        }
        var challenge = await RequiredApi().CreateBackupRestoreChallengeAsync(backup.Id);
        if (challenge.ExpiresAt <= DateTimeOffset.UtcNow) throw new InvalidOperationException("O desafio de restauração já expirou. Tente novamente.");
        var confirm = MessageBox.Show(this,
            $"Última confirmação: substituir o banco atual pelo backup verificado?\r\n\r\nBackup: {backup.Id}\r\nCriado em: {backup.CreatedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}\r\nTamanho: {FormatByteSize(backup.SizeBytes)}\r\nDesafio válido até: {challenge.ExpiresAt.ToLocalTime():HH:mm:ss}\r\n\r\nO serviço criará um backup pré-restauração e invalidará todas as sessões. Será necessário entrar novamente.",
            "Confirmar restauração destrutiva", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) { _backupStatus.Text = "Restauração cancelada. Nenhum dado foi alterado."; return; }
        var result = await RequiredApi().RestoreBackupAsync(backup.Id, challenge.Challenge);
        _user = null;
        ShowLogin($"Banco restaurado. Todas as sessões foram invalidadas; entre novamente. Backup pré-restauração: {result.PreRestoreBackupId}.");
    }

    private static string FormatByteSize(long bytes) => bytes < 1024 * 1024 ? $"{bytes / 1024d:0.##} KiB" : $"{bytes / (1024d * 1024d):0.##} MiB";

    private async Task SaveCompanyAsync()
    {
        var name = _companyNameInput.Text.Trim();
        if (name.Length == 0) throw new InvalidOperationException("Informe o nome da empresa.");
        var saved = await RequiredApi().UpdateCompanyAsync(name);
        _companyNameInput.Text = saved.CompanyName;
        _footer.Text = "Identidade da empresa atualizada.";
    }

    private async Task ReloadCompanyLogoAsync()
    {
        var bytes = await RequiredApi().GetCompanyLogoAsync();
        var next = bytes is { Length: > 0 } ? LoadImageClone(bytes) : null;
        _companyLogoPicture.Image?.Dispose();
        _companyLogoPicture.Image = next;
    }

    private async Task UploadCompanyLogoAsync()
    {
        using var dialog = new OpenFileDialog { Title = "Selecionar logomarca da empresa", Filter = "Imagens PNG ou JPEG|*.png;*.jpg;*.jpeg", CheckFileExists = true, Multiselect = false };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var info = new FileInfo(dialog.FileName);
        if (info.Length is <= 0 or > 2 * 1024 * 1024) throw new InvalidOperationException("A imagem precisa ter entre 1 byte e 2 MiB.");
        var bytes = await File.ReadAllBytesAsync(dialog.FileName);
        string contentType;
        if (bytes.Length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) contentType = "image/png";
        else if (bytes.Length >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff) contentType = "image/jpeg";
        else throw new InvalidOperationException("O arquivo não tem assinatura PNG/JPEG válida.");
        using (var image = Image.FromStream(new MemoryStream(bytes), useEmbeddedColorManagement: false, validateImageData: true))
        {
            if (image.Width > 8192 || image.Height > 8192) throw new InvalidOperationException("A imagem não pode exceder 8192?-8192 pixels.");
        }
        await RequiredApi().UploadCompanyLogoAsync(bytes, contentType);
        await ReloadCompanyLogoAsync();
        _footer.Text = "Logomarca enviada e validada pelo servidor.";
    }

    private async Task DeleteCompanyLogoAsync()
    {
        if (_companyLogoPicture.Image is null) { _footer.Text = "Nenhuma logomarca configurada."; return; }
        if (MessageBox.Show(this, "Remover a logomarca da empresa?", "Confirmar remoção", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        await RequiredApi().DeleteCompanyLogoAsync();
        await ReloadCompanyLogoAsync();
        _footer.Text = "Logomarca removida.";
    }

    private static Image LoadImageClone(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);
        return new Bitmap(image);
    }

    private async Task ReloadAdministratorsAsync()
    {
        if (_adminGrid.Columns.Count == 0 || _user?.Role != "Master") return;
        _adminGrid.Rows.Clear();
        foreach (var admin in await RequiredApi().GetAdministratorsAsync())
        {
            var index = _adminGrid.Rows.Add(admin.Username, admin.Active, admin.CreatedAt);
            _adminGrid.Rows[index].Tag = admin;
        }
    }

    private async Task AddAdministratorAsync()
    {
        var username = new TextBox { MaxLength = 100 };
        var password = new TextBox { UseSystemPasswordChar = true, MaxLength = 256 };
        if (!ShowFieldsDialog("Criar conta administrativa", [("Usuário", username), ("Senha (mínimo 12 caracteres)", password)])) return;
        await RequiredApi().AddAdministratorAsync(new AdminAccountRequest(username.Text.Trim(), password.Text));
        await ReloadAdministratorsAsync();
    }

    private async Task ToggleAdministratorAsync()
    {
        if (_adminGrid.CurrentRow?.Tag is not AdminAccountDto admin) return;
        if (string.Equals(admin.Username, _user?.Username, StringComparison.OrdinalIgnoreCase) && admin.Active)
        {
            ShowError("Não é possível desativar sua própria conta enquanto está autenticado.");
            return;
        }
        var action = admin.Active ? "desativar" : "ativar";
        if (MessageBox.Show(this, $"Deseja {action} a conta `u201c{admin.Username}`u201d?", "Confirmar alteração de conta", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        await RequiredApi().UpdateAdministratorAsync(admin.Id, !admin.Active);
        await ReloadAdministratorsAsync();
    }

    private async Task ResetAdministratorPasswordAsync()
    {
        if (_adminGrid.CurrentRow?.Tag is not AdminAccountDto admin) return;
        var password = new TextBox { UseSystemPasswordChar = true, MaxLength = 256 };
        if (!ShowFieldsDialog($"Redefinir senha \u2014 {admin.Username}", [("Nova senha (mínimo 12)", password)])) return;
        if (password.Text.Length < 12) throw new InvalidOperationException("A senha precisa ter pelo menos 12 caracteres.");
        if (MessageBox.Show(this, $"Redefinir a senha de `u201c{admin.Username}`u201d? A pessoa precisará usar a nova senha.", "Confirmar redefinição", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        await RequiredApi().ResetAdministratorPasswordAsync(admin.Id, password.Text);
    }

    private async Task ReloadNetworkSummaryAsync()
    {
        if (_networkSummary is null) return;
        var network = await RequiredApi().GetNetworkInfoAsync();
        if (network is null)
        {
            _networkSummary.Text = "O servidor não retornou informações de rede.";
            return;
        }
        var urls = string.Join(Environment.NewLine, network.PublicUrls ?? []);
        var bindings = string.Join(Environment.NewLine, network.Bindings ?? []);
        var selectedAddress = _server?.PublicBindAddress;
        var interfaceBinding = string.IsNullOrWhiteSpace(selectedAddress) ? "Todas as interfaces IPv4" : selectedAddress;
        _networkSummary.Text = $"Servidor local: {(network.DualListenerEnabled ? "dois listeners isolados" : "listener único")}\r\nInterface de escuta pública: {interfaceBinding}\r\nPorta pública: {network.PublicPort}\r\nEndereços para consulta:\r\n{(urls.Length == 0 ? "Nenhum endereço de rede detectado." : urls)}\r\n\r\nBindings informados pelo servidor:\r\n{(bindings.Length == 0 ? "Não informados" : bindings)}\r\n\r\nO firewall não foi alterado. Use Copiar URL no cabeçalho para compartilhar o endereço.";
    }

    private void GeneratePublicQrCode()
    {
        if (!Uri.TryCreate(_publicAddress.Text, UriKind.Absolute, out var uri))
        {
            _footer.Text = "A página pública ainda não possui um endereço para codificar.";
            return;
        }
        var bytes = QrCodeService.CreatePng(uri.AbsoluteUri);
        using var stream = new MemoryStream(bytes);
        using var source = Image.FromStream(stream);
        var next = new Bitmap(source);
        _qrPicture.Image?.Dispose();
        _qrPicture.Image = next;
        _footer.Text = "QR Code gerado localmente para a página pública; nenhum endereço foi enviado a um serviço externo.";
    }

    private async Task InspectFirewallAsync()
    {
        var diagnostics = await new WindowsFirewallManager().InspectAsync();
        var profiles = diagnostics.Profiles.Select(profile => $"PERFIL: {profile.Name} \u2013 interface {profile.InterfaceAlias} \u2013 tipo {profile.NetworkCategory} \u2013 IPv4 {profile.IPv4Addresses}");
        var rules = diagnostics.Rules.Select(rule => $"REGRA: {rule.Name} \u2013 {(rule.Enabled ? "Ativa" : "Inativa")} \u2013 {rule.Action} \u2013 {rule.Protocol}/{rule.LocalPort} \u2013 perfil {rule.Profile} \u2013 remoto {rule.RemoteAddress}\r\n  Executável: {rule.Program}");
        _firewallSummary.Text = $"INSPEÇÃO SOMENTE LEITURA \u2014 nenhuma regra foi alterada.\r\n\r\n{(profiles.Any() ? string.Join(Environment.NewLine, profiles) : "Nenhum perfil de rede ativo encontrado.")}\r\n\r\n{(rules.Any() ? string.Join(Environment.NewLine, rules) : "Nenhuma regra gerenciada do MultiScala encontrada.")}";
    }

    private async Task ApplyFirewallRuleAsync()
    {
        var network = await RequiredApi().GetNetworkInfoAsync() ?? throw new InvalidOperationException("O servidor não informou a porta pública.");
        var serverPath = Path.Combine(AppContext.BaseDirectory, "MultiScala.Server.exe");
        var confirm = MessageBox.Show(this,
            $"O MultiScala solicitará elevação do Windows para criar uma regra TCP de entrada apenas para:\r\n\r\nExecutável: {serverPath}\r\nPorta pública: {network.PublicPort}\r\nPerfil: Privado\r\nOrigem remota: sub-rede local (LocalSubnet)\r\nAtravessamento de borda: bloqueado\r\n\r\nNenhuma porta administrativa será aberta. Autorizar a alteração?",
            "Confirmar regra restrita de firewall", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;
        var result = await new WindowsFirewallManager().ApplyOrUpdateAsync(serverPath, network.PublicPort, userConfirmed: true);
        _firewallSummary.Text = result.Message;
    }

    private async Task RemoveFirewallRulesAsync()
    {
        var confirm = MessageBox.Show(this,
            "Remover somente as regras persistentes gerenciadas pelo MultiScala (grupo MultiScala.Public.Tcp.*)? Isso pode interromper a consulta pública pela rede local.",
            "Confirmar remoção das regras", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;
        var result = await new WindowsFirewallManager().RemoveManagedRulesAsync(userConfirmed: true);
        _firewallSummary.Text = result.Message;
    }

    private async Task CheckUpdatesInBackgroundAsync()
    {
        if (_user?.Role is not ("Master" or "Administrator") || _updateStatus.IsDisposed || Interlocked.Exchange(ref _automaticUpdateCheckStarted, 1) != 0) return;
        _updateStatus.Text = "Consultando a release estável em segundo plano. Isso não bloqueia o painel nem instala atualizações.";
        await CheckUpdatesAsync();
    }

    private async Task CheckUpdatesAsync()
    {
        if (Interlocked.Exchange(ref _updateCheckInProgress, 1) != 0) return;
        _checkUpdatesButton.Enabled = false;
        _updateNotification.Visible = false;
        try
        {
            if (_user?.Role is not ("Master" or "Administrator")) throw new UnauthorizedAccessException("Somente Master e Administrador podem consultar ou preparar atualizações.");
            var status = await RequiredApi().GetStatusAsync();
            var schema = await RequiredApi().GetDatabaseSchemaVersionAsync();
            if (schema.DatabaseSchemaVersion < 1) throw new InvalidOperationException("O servidor não informou uma versão válida do esquema do banco; a compatibilidade não pode ser presumida.");
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            var client = new GitHubUpdateClient(http, UpdateTrustAnchor.PublicKeyPem);
            var result = await client.CheckLatestAsync(status.Version, schema.DatabaseSchemaVersion);
            _stagedUpdate = null;
            _updateCandidate = null;
            _stageUpdateButton.Enabled = result.Release is { UpdateAvailable: true, DatabaseCompatible: true };
            _installUpdateButton.Enabled = false;
            _updateStatus.Text = result.Release is null ? $"Versão {status.Version}; esquema do banco {schema.DatabaseSchemaVersion}. {result.Message}" :
                $"Instalada: {status.Version} \u2014 Release: {result.Release.Manifest.Version}\r\nEsquema do banco: {schema.DatabaseSchemaVersion} \u2014 Compatível: {(result.Release.DatabaseCompatible ? "sim" : "não")} \u2014 Publicada em {result.Release.Manifest.PublishedAtUtc:yyyy-MM-dd}\r\n{result.Release.Manifest.Changelog}";
            _updateCandidate = result.Release is { UpdateAvailable: true, DatabaseCompatible: true } release ? new UpdateCandidate(release) : null;
            if (_updateCandidate is not null)
            {
                _updateNotification.Text = $"Atualização {result.Release!.Manifest.Version} disponível";
                _updateNotification.Visible = true;
                _footer.Text = $"Nova versão estável {result.Release.Manifest.Version} verificada. Abra \u201cVersão e atualizações\u201d para revisar e preparar; nada será instalado automaticamente.";
            }
        }
        catch (UpdateVerificationException exception)
        {
            _stageUpdateButton.Enabled = false; _installUpdateButton.Enabled = false; _stagedUpdate = null; _updateCandidate = null;
            _updateStatus.Text = $"Atualização bloqueada por verificação: {exception.Message}";
        }
        catch (Exception exception)
        {
            _stageUpdateButton.Enabled = false; _installUpdateButton.Enabled = false; _stagedUpdate = null; _updateCandidate = null;
            _updateStatus.Text = "Não foi possível consultar atualização: " + exception.Message;
        }
        finally
        {
            Volatile.Write(ref _updateCheckInProgress, 0);
            if (!_checkUpdatesButton.IsDisposed) _checkUpdatesButton.Enabled = IsUpdateTrustAnchorAvailable();
        }
    }

    private static bool IsUpdateTrustAnchorAvailable()
    {
        try { _ = UpdateTrustAnchor.PublicKeyPem; return true; }
        catch (UpdateVerificationException) { return false; }
    }

    private async Task StageUpdateAsync()
    {
        if (_user?.Role is not ("Master" or "Administrator")) throw new UnauthorizedAccessException("Somente Master e Administrador podem preparar uma atualização.");
        if (_updateCandidate is not UpdateCandidate candidate) return;
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MultiScala", "updates", "staging");
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        var client = new GitHubUpdateClient(http, UpdateTrustAnchor.PublicKeyPem);
        VerifiedUpdatePackage staged;
        try { staged = await client.DownloadAndStageAsync(candidate.Release, root); }
        catch (UpdateVerificationException exception)
        {
            _stageUpdateButton.Enabled = false;
            _installUpdateButton.Enabled = false;
            _updateStatus.Text = $"Preparação bloqueada ({exception.Code}): {DescribeUpdateHistoryError(exception.Code)}";
            if (_user?.Role == "Master") await ReloadUpdateHistoryAsync();
            return;
        }
        _stagedUpdate = staged;
        _updateCandidate = null;
        _installUpdateButton.Enabled = true;
        _stageUpdateButton.Enabled = false;
        _updateStatus.Text += "\r\nPacote verificado e preparado. A instalação continua pendente de autorização explícita.";
    }

    private async Task InstallStagedUpdateAsync()
    {
        if (_user?.Role is not ("Master" or "Administrator")) throw new UnauthorizedAccessException("Somente Master e Administrador podem autorizar uma atualização.");
        if (_stagedUpdate is not VerifiedUpdatePackage staged) return;
        var helper = Path.Combine(AppContext.BaseDirectory, "MultiScala.UpdateHelper.exe");
        if (!File.Exists(helper)) throw new FileNotFoundException("O pacote não contém o atualizador auxiliar. A instalação não foi iniciada.", helper);
        var database = GetConfiguredDatabasePath();
        var backupDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MultiScala", "backups");
        var confirm = MessageBox.Show(this,
            $"A release {staged.Release.Manifest.Version} passou pela verificação de assinatura e compatibilidade do banco. O instalador fará backup antes de atualizar e poderá reiniciar o aplicativo. Instalar agora?",
            "Autorizar instalação da atualização", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;
        UpdateHelperLauncher.StartAuthorized(true, helper, staged.StagingDirectory, AppContext.BaseDirectory, Environment.ProcessId, database, backupDirectory);
        _footer.Text = "Atualização autorizada. O aplicativo será fechado para a instalação segura.";
        Close();
        await Task.CompletedTask;
    }

    private static string GetConfiguredDatabasePath()
    {
        var dataDirectory = Path.GetFullPath(Environment.GetEnvironmentVariable("MULTISCALA_DATA_DIR") is { Length: > 0 } overridePath
            ? overridePath : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MultiScala"));
        var configPath = Path.Combine(dataDirectory, "app-state.json");
        if (File.Exists(configPath))
        {
            using var json = JsonDocument.Parse(File.ReadAllText(configPath));
            var databaseProperty = json.RootElement.EnumerateObject().FirstOrDefault(property => string.Equals(property.Name, "DatabasePath", StringComparison.OrdinalIgnoreCase));
            if (databaseProperty.Value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(databaseProperty.Value.GetString()))
                return Path.GetFullPath(databaseProperty.Value.GetString()!);
        }
        return Path.Combine(dataDirectory, "multiscala.db");
    }

    private sealed record UpdateCandidate(VerifiedRelease Release);
    private sealed record UpdateHistoryRow(DateTimeOffset AtUtc, string Status, string? Version, string? ErrorCode, string? BackupId = null);

    private static DataGridView EditableGrid()
    {
        var grid = CreateGrid();
        grid.ReadOnly = false;
        grid.AllowUserToAddRows = true;
        grid.AllowUserToDeleteRows = true;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        return grid;
    }

    private static Panel SectionPanel(string title, Control grid, string[]? actions)
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Canvas, Padding = new Padding(0, 0, 4, 4) };
        var heading = new Label { Text = title, Dock = DockStyle.Top, Height = 30, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = Navy };
        panel.Controls.Add(grid); panel.Controls.Add(heading);
        if (actions is { Length: > 0 })
        {
            var tools = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, BackColor = Canvas };
            foreach (var action in actions) tools.Controls.Add(SecondaryButton(action));
            panel.Controls.Add(tools);
        }
        return panel;
    }

    private bool ShowFieldsDialog(string title, (string Label, Control Control)[] fields)
    {
        using var dialog = new Form { Text = title, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, ClientSize = new Size(570, Math.Clamp(110 + fields.Length * 58, 280, 860)), BackColor = Color.White, Font = Font };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(22), ColumnCount = 2, RowCount = fields.Length + 2, BackColor = Color.White };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 175)); layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        var heading = TitleLabel(title); heading.Font = new Font("Segoe UI", 14, FontStyle.Bold); layout.Controls.Add(heading, 0, 0); layout.SetColumnSpan(heading, 2);
        for (var i = 0; i < fields.Length; i++)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            AddEditorField(layout, i + 1, fields[i].Label, fields[i].Control);
        }
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var save = PrimaryButton("Salvar"); save.DialogResult = DialogResult.OK;
        var cancel = SecondaryButton("Cancelar"); cancel.DialogResult = DialogResult.Cancel;
        actions.Controls.Add(save); actions.Controls.Add(cancel); layout.Controls.Add(actions, 0, fields.Length + 1); layout.SetColumnSpan(actions, 2);
        dialog.AcceptButton = save; dialog.CancelButton = cancel; dialog.Controls.Add(layout);
        return dialog.ShowDialog(this) == DialogResult.OK;
    }

    private static NumericUpDown Numeric(decimal min, decimal max, decimal value, decimal increment, int decimals) => new() { Minimum = min, Maximum = max, Value = Math.Clamp(value, min, max), Increment = increment, DecimalPlaces = decimals, Width = 132, ThousandsSeparator = true };
    private static Label FieldLabel(string value) => new() { Text = value, AutoSize = true, Margin = new Padding(6, 13, 0, 0), ForeColor = Navy };
    private static int? OptionalNumber(NumericUpDown value) => value.Value <= 0 ? null : decimal.ToInt32(value.Value);
    private static DateTimePicker DatePicker(string? date)
    {
        var picker = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd", MinDate = new DateTime(1900, 1, 1), MaxDate = new DateTime(9998, 12, 31), Width = 200 };
        var desired = DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed.ToDateTime(TimeOnly.MinValue) : DateTime.Today;
        picker.Value = desired < picker.MinDate ? picker.MinDate : desired > picker.MaxDate ? picker.MaxDate : desired;
        return picker;
    }
    private static string AvailabilityLabel(string kind) => kind switch { "vacation" => "Férias", "leave" => "Licença/afastamento", "blocked" => "Indisponibilidade", "preferred_off" => "Preferência de folga", "required_off" => "Folga obrigatéria", "special_occurrence" => "Ocorrência especial", _ => kind };
    private static string HolidayLabel(string kind) => kind switch { "national" => "Nacional", "state" => "Estadual", "municipal" => "Municipal", "optional" => "Ponto facultativo", "custom" => "Personalizado", _ => kind };
    private sealed record EmployeeChoice(string Id, string Name) { public override string ToString() => Name; }
    private sealed record AvailabilityKindChoice(string Name, string Kind, string? CategoryId, AbsenceCategoryDto? Category);
}





