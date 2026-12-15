using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Net;
using MultiScala.Infrastructure.Pdf;

namespace MultiScala.Desktop;

internal sealed partial class MainForm : Form
{
    private static readonly Color Navy = Color.FromArgb(17, 37, 66);
    private static readonly Color Blue = Color.FromArgb(16, 112, 224);
    private static readonly Color Canvas = Color.FromArgb(245, 248, 252);
    private static readonly Color Line = Color.FromArgb(220, 228, 238);

    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = Canvas, Padding = new Padding(28, 24, 28, 24), AutoScroll = true };
    private readonly Label _connectionStatus = new() { AutoSize = true, ForeColor = Color.WhiteSmoke, Text = "Iniciando servidor local…", Margin = new Padding(10, 18, 10, 0) };
    private readonly TextBox _publicAddress = new() { ReadOnly = true, Width = 210, Height = 32, AccessibleName = "Endereço da consulta pública", Margin = new Padding(5, 16, 0, 0), BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
    private readonly Button _copyPublicAddress = new() { Text = "Copiar URL", AutoSize = false, Width = 88, Height = 32, Enabled = false, Margin = new Padding(6, 16, 0, 0), FlatStyle = FlatStyle.Flat, BackColor = Color.White, ForeColor = Navy, Cursor = Cursors.Hand };
    private readonly Button _openPublicPage = new() { Text = "Abrir página pública", AutoSize = false, Width = 124, Height = 32, Enabled = false, Margin = new Padding(6, 16, 10, 0), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(16, 112, 224), ForeColor = Color.White, Cursor = Cursors.Hand };
    private readonly Label _footer = new() { Dock = DockStyle.Bottom, Height = 30, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(14, 0, 0, 0), ForeColor = Color.FromArgb(70, 88, 110), BackColor = Color.White };
    private readonly ToolTip _scheduleToolTip = new() { AutoPopDelay = 15000, InitialDelay = 400, ReshowDelay = 100, ShowAlways = true };
    private readonly Label _title = new() { Text = "MultiScala", AutoSize = true, Font = new Font("Segoe UI", 17, FontStyle.Bold), ForeColor = Color.White, Margin = new Padding(4, 13, 12, 0) };
    private FlowLayoutPanel? _addressPanel;
    private TabControl? _workspaceTabs;
    private readonly Button _updateNotification = new() { Text = "Atualização disponível", AutoSize = false, Width = 220, Height = 30, Visible = false, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(255, 242, 204), ForeColor = Color.FromArgb(112, 73, 0), Cursor = Cursors.Hand, Margin = new Padding(8, 10, 0, 0), AccessibleName = "Notificação de atualização estável disponível" };
    private readonly PictureBox _headerQrPicture = CreateHeaderQrPictureBox();

    private ServerHost? _server;
    private AdminApiClient? _api;
    private UserDto? _user;
    private ScheduleDto? _currentSchedule;
    private IReadOnlyList<DepartmentDto> _departments = [];
    private IReadOnlyList<EmployeeDto> _employees = [];
    private IReadOnlyDictionary<string, string> _employeeGroupNames = new Dictionary<string, string>(StringComparer.Ordinal);
    private IReadOnlyDictionary<string, string> _employeeSubgroupNames = new Dictionary<string, string>(StringComparer.Ordinal);
    private IReadOnlyList<WorkGroupDto> _workGroups = [];
    private IReadOnlyList<SubgroupDto> _workSubgroups = [];
    private IReadOnlyList<SundayGroupDto> _sundayGroups = [];
    private DataGridView _employeeGroupAssignmentsGrid = new();
    private DataGridView _sundayGroupsGrid = new();
    private IReadOnlyDictionary<string, string> _shiftNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<ScheduleSummaryDto> _schedules = [];
    private DataGridView _departmentGrid = new();
    private DataGridView _employeeGrid = new();
    private DataGridView _employeeInactiveGrid = new();
    private TabControl _employeeViews = new();
    private DataGridView _scheduleGrid = new();
    private DataGridView _calendarGrid = new();
    private DataGridView _groupsGrid = new();
    private DataGridView _availabilityGrid = new();
    private DataGridView _holidaysGrid = new();
    private DataGridView _auditGrid = new();
    private DataGridView _adminGrid = new();
    private DataGridView _backupGrid = new();
    private TextBox _employeeSearch = new();
    private ComboBox _employeeDepartmentFilter = new();
    private Label _schedulePreviewBanner = new();
    private TextBox _companyNameInput = new();
    private PictureBox _companyLogoPicture = new();
    private Label _backupStatus = new();
    private Label _networkSummary = new();
    private PictureBox _qrPicture = new();
    private Label _firewallSummary = new();
    private Label _updateStatus = new();
    private TextBox _changelogView = new();
    private Button _stageUpdateButton = new();
    private Button _installUpdateButton = new();
    private Button _checkUpdatesButton = new();
    private MultiScala.Infrastructure.Updates.VerifiedUpdatePackage? _stagedUpdate;
    private object? _updateCandidate;
    private DataGridView _shiftsGrid = new();
    private DataGridView _staffingGrid = new();
    private DataGridView _exceptionsGrid = new();
    private NumericUpDown _weeklyHours = new();
    private NumericUpDown _shiftTargetMinutes = new();
    private NumericUpDown _sundayStaffing = new();
    private NumericUpDown _maxConsecutiveDays = new();
    private CheckBox _sundayStaffingEnabled = new();
    private CheckBox _strictSundayRotation = new();
    private CheckBox _maxConsecutiveEnabled = new();
    private ComboBox _employeeDepartment = new();
    private ComboBox _scheduleDepartment = new();
    private ComboBox _schedulePicker = new();
    private ComboBox _patternPicker = new();
    private NumericUpDown _yearPicker = new();
    private ComboBox _monthPicker = new();
    private ComboBox _scheduleViewPicker = new();
    private TextBox _scheduleEmployeeFilter = new();
    private RichTextBox _validationErrors = new();
    private RichTextBox _validationWarnings = new();
    private RichTextBox _validationLog = new();
    private RichTextBox _structureSummary = new();
    private RichTextBox _coverageSummary = new();
    private RichTextBox _employeeMetricsOutput = new();
    private Label _validationErrorCount = new();
    private Label _validationWarningCount = new();
    private Button _validateSchedule = new();
    private Button _publishSchedule = new();
    private Button _restoreSchedule = new();
    private Button _proposalSchedule = new();
    private Button _closeSchedule = new();
    private bool _busy;
    private IReadOnlyDictionary<DateOnly, string> _holidayDates = new Dictionary<DateOnly, string>();
    private bool _updatingEmployeeFilters;
    private int _automaticUpdateCheckStarted;
    private int _updateCheckInProgress;

    public MainForm()
    {
        Text = "MultiScala — Escalas de trabalho";
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "multiscala.ico");
        if (File.Exists(iconPath)) Icon = new Icon(iconPath);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1280, 820);
        Size = new Size(1600, 1000);
        BackColor = Canvas;
        Font = new Font("Segoe UI", 9.5f);
        BuildShell();
        InitializeHeaderQrLifecycle();
        _content.Resize += (_, _) => CenterCurrentPage();
        Shown += async (_, _) => await StartAsync();
        FormClosing += (_, _) => StopServer();
    }

    private void BuildShell()
    {
        var header = new Panel { Dock = DockStyle.Top, Height = 88, BackColor = Navy, Padding = new Padding(14, 6, 8, 6) };
        var logo = new PictureBox { Dock = DockStyle.Left, Width = 82, SizeMode = PictureBoxSizeMode.Zoom, Margin = new Padding(0, 0, 10, 0), BackColor = Navy };
        var logoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "multiscala-logo.png");
        if (File.Exists(logoPath))
        {
            using var source = Image.FromFile(logoPath);
            logo.Image = new Bitmap(source);
        }

        var statusPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Navy, Padding = new Padding(14, 8, 0, 0) };
        _title.Font = new Font("Segoe UI", 18, FontStyle.Bold);
        _title.Margin = new Padding(0, 0, 0, 0);
        statusPanel.Controls.Add(_title);
        statusPanel.Controls.Add(_connectionStatus);
        _connectionStatus.Margin = new Padding(2, 0, 0, 2);
        _connectionStatus.Font = new Font("Segoe UI", 9f);
        _addressPanel = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 510, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = Navy, Padding = Padding.Empty, Visible = false };
        _addressPanel.Controls.Add(_publicAddress);
        _addressPanel.Controls.Add(_copyPublicAddress);
        _addressPanel.Controls.Add(_openPublicPage);
        _addressPanel.Controls.Add(_headerQrPicture);
        _headerQrPicture.Click += (_, _) => ShowExpandedHeaderQrCode();
        _copyPublicAddress.Click += (_, _) => CopyPublicAddress();
        _openPublicPage.Click += (_, _) => OpenPublicPage();

        header.Controls.Add(_addressPanel);
        header.Controls.Add(statusPanel);
        header.Controls.Add(logo);
        Controls.Add(_content);
        Controls.Add(_footer);
        Controls.Add(header);
        _footer.Text = "Aplicativo desktop local · o endereço público só funciona enquanto o servidor estiver ativo";
    }

    private async Task StartAsync(bool forceStart = false)
    {
        SetBusy(true, "Iniciando servidor local…");
        try
        {
            var networkPreferences = NetworkPreferences.Load();
            if (!forceStart && !networkPreferences.AutoStart)
            {
                ShowManagedServerStopped();
                return;
            }
            _server = await ServerHost.StartAsync(networkPreferences);
            _api = new AdminApiClient(_server.AdminBaseUri);
            var status = await _api.GetStatusAsync();
            _connectionStatus.Text = $"Servidor local ativo · {status.Version}";
            _connectionStatus.ForeColor = Color.LightGreen;
            await ApplyPublicAddressAsync(_server.PublicBaseUri.AbsoluteUri);
            StartHeaderServerMonitoring();
            if (status.Configured) ShowLogin(); else ShowSetup();
        }
        catch (Exception exception)
        {
            ClearPublicAddressAndQr();
            _connectionStatus.Text = "Servidor não iniciado";
            _connectionStatus.ForeColor = Color.FromArgb(255, 190, 160);
            ShowStartupError(exception);
        }
        finally { SetBusy(false); }
    }

    private void ShowStartupError(Exception exception)
    {
        var message = exception.Message;
        _content.Controls.Clear();
        var page = CenteredPage(700, 370);
        var existingServer = (exception as ExistingMultiScalaServerException)?.Server;
        var isExistingServer = existingServer is not null;
        page.Controls.Add(TitleLabel(isExistingServer ? "O servidor local já está em uso" : "Não foi possível iniciar o MultiScala"), 0, 0);
        var guidance = isExistingServer
            ? existingServer!.CanStop
                ? "Você pode encerrar esta instância por aqui. O MultiScala só fará isso após confirmação e depois de verificar novamente o processo e a porta."
                : "Não foi possível identificar com segurança o processo proprietário. Feche a instância no terminal em que ela foi iniciada ou no Gerenciador de Tarefas e tente novamente."
            : "Confira a mensagem abaixo. Você pode corrigir o problema e tentar novamente; fechar esta janela não altera seus dados.";
        page.Controls.Add(BodyLabel((isExistingServer ? message : "Detalhes: " + message) + Environment.NewLine + Environment.NewLine + guidance), 0, 1);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, AutoSize = true };
        if (existingServer?.CanStop == true)
        {
            var stopAndStart = PrimaryButton("Encerrar instância e iniciar");
            stopAndStart.Click += async (_, _) => await StopDetectedServerAndRetryAsync(existingServer);
            buttons.Controls.Add(stopAndStart);
        }
        var configureNetwork = SecondaryButton("Configurar rede local");
        configureNetwork.Click += (_, _) => ShowNetworkConfigurationRecovery(message);
        buttons.Controls.Add(configureNetwork);
        var retry = PrimaryButton("Tentar novamente");
        retry.Click += async (_, _) => await StartAsync(forceStart: true);
        var close = SecondaryButton("Fechar");
        close.Click += (_, _) => Close();
        buttons.Controls.Add(retry);
        buttons.Controls.Add(close);
        page.Controls.Add(buttons, 0, 2);
        _content.Controls.Add(page);
        CenterCurrentPage();
        _footer.Text = "A administração será exibida nesta janela; a página pública só ficará disponível depois que o servidor iniciar.";
    }

    private async Task StopDetectedServerAndRetryAsync(DetectedMultiScalaServer server)
    {
        var confirm = MessageBox.Show(this,
            $"O aplicativo verificou esta instância local:\r\n\r\n{server.Description}\r\n\r\nDeseja encerrar somente esse processo e iniciar o servidor desta janela? Operações em andamento na instância antiga serão interrompidas; os dados já gravados no banco serão preservados.",
            "Confirmar encerramento da instância", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes || _busy) return;

        SetBusy(true, "Encerrando a instância confirmada…");
        try
        {
            await ServerHost.StopDetectedServerAsync(server);
            await StartAsync(forceStart: true);
        }
        catch (Exception exception)
        {
            ShowError("Não foi possível encerrar a instância detectada. Nenhum processo diferente será encerrado. " + exception.Message);
        }
        finally { SetBusy(false); }
    }

    private void ShowSetup(string? selectedExistingDatabasePath = null)
    {
        _content.Controls.Clear();
        var page = CenteredPage(580, 560);
        page.Controls.Add(TitleLabel("Configuração inicial"), 0, 0);
        page.Controls.Add(BodyLabel("Crie a conta Master e configure a empresa. Use uma senha forte com pelo menos 12 caracteres."), 0, 1);
        var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, AutoSize = true, Margin = new Padding(0, 10, 0, 8) };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddField(fields, 0, "Usuário Master", new TextBox { Name = "masterName", Text = "master", Dock = DockStyle.Fill, MaxLength = 100 });
        var password = new TextBox { Name = "password", Dock = DockStyle.Fill, MaxLength = 256, UseSystemPasswordChar = true };
        AddField(fields, 1, "Senha", password);
        AddField(fields, 2, "Empresa", new TextBox { Name = "companyName", Dock = DockStyle.Fill, MaxLength = 160 });
        var databasePath = new TextBox { Name = "databasePath", Dock = DockStyle.Fill, Text = selectedExistingDatabasePath ?? string.Empty, ReadOnly = selectedExistingDatabasePath is not null, PlaceholderText = "Opcional - escolha uma pasta ou informe o arquivo SQLite", AccessibleName = "Caminho do arquivo do banco SQLite" };
        var browse = SecondaryButton("Procurar…");
        browse.AutoSize = false;
        browse.Width = 104;
        browse.Dock = DockStyle.Fill;
        browse.Margin = new Padding(2, 0, 2, 0);
        browse.AccessibleName = "Selecionar pasta do banco de dados";
        browse.AccessibleDescription = "Escolha uma pasta; o MultiScala criará nela o arquivo multiscala.db somente após o cadastro da conta Master.";
        browse.Click += (_, _) =>
        {
            using var picker = new FolderBrowserDialog
            {
                Description = "Escolha a pasta onde o MultiScala poderá criar multiscala.db após confirmar a configuração inicial.",
                ShowNewFolderButton = true
            };
            var currentPath = databasePath.Text.Trim();
            if (Path.IsPathRooted(currentPath))
            {
                var currentDirectory = Directory.Exists(currentPath) ? currentPath : Path.GetDirectoryName(currentPath);
                if (!string.IsNullOrWhiteSpace(currentDirectory) && Directory.Exists(currentDirectory)) picker.SelectedPath = currentDirectory;
            }
            if (picker.ShowDialog(this) == DialogResult.OK) databasePath.Text = Path.Combine(picker.SelectedPath, "multiscala.db");
        };
        var databaseRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(4, 7, 4, 7) };
        databaseRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        databaseRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        databaseRow.Controls.Add(databasePath, 0, 0);
        databaseRow.Controls.Add(browse, 1, 0);
        AddField(fields, 3, "Arquivo SQLite (opcional)", databaseRow);
        page.Controls.Add(fields, 0, 2);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
        var create = PrimaryButton("Criar conta Master");
        create.Click += async (_, _) => await RunGuardedAsync(async () =>
        {
            var username = FindTextBox(page, "masterName").Text.Trim();
            var company = FindTextBox(page, "companyName").Text.Trim();
            var secret = password.Text;
            var path = FindTextBox(page, "databasePath").Text.Trim();
            if (selectedExistingDatabasePath is null && !string.IsNullOrWhiteSpace(path))
            {
                path = Path.GetFullPath(path);
                if (Directory.Exists(path))
                {
                    path = Path.Combine(path, "multiscala.db");
                    FindTextBox(page, "databasePath").Text = path;
                }
                var parentDirectory = Path.GetDirectoryName(path);
                if (string.IsNullOrWhiteSpace(Path.GetFileName(path)) || string.IsNullOrWhiteSpace(parentDirectory))
                    throw new InvalidOperationException("Informe o caminho completo do arquivo SQLite ou selecione uma pasta para criar multiscala.db.");
                if (File.Exists(path))
                    throw new InvalidOperationException("Já existe um arquivo nesse caminho. Ele não será substituído; escolha outra pasta ou outro nome para o banco.");
            }
            _user = await RequiredApi().SetupAsync(new SetupRequest(username, secret, company,
                selectedExistingDatabasePath is null && !string.IsNullOrWhiteSpace(path) ? path : null));
            await EnterWorkspaceAsync();
        });
        var openExisting = SecondaryButton("Abrir banco existente...");
        create.Text = selectedExistingDatabasePath is null ? "Criar conta Master" : "Criar Master neste banco";
        openExisting.Enabled = selectedExistingDatabasePath is null;
        browse.Enabled = selectedExistingDatabasePath is null;
        openExisting.AccessibleDescription = "Seleciona um arquivo SQLite MultiScala existente, valida-o sem gravar e abre-o sem substituir seus dados.";
        openExisting.Click += async (_, _) => await RunGuardedAsync(async () =>
        {
            using var picker = new OpenFileDialog
            {
                Title = "Abrir banco MultiScala existente",
                Filter = "Bancos SQLite (*.db;*.sqlite;*.sqlite3)|*.db;*.sqlite;*.sqlite3|Todos os arquivos (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            var fullPath = Path.GetFullPath(picker.FileName);
            var inspection = await RequiredApi().InspectSetupDatabaseAsync(fullPath);
            if (!inspection.Valid)
            {
                ShowError($"Banco rejeitado (versão {inspection.UserVersion}): {DescribeDatabasePreflightReason(inspection.Reason)} Nenhum dado foi alterado.");
                return;
            }
            DatabaseSelectionDto selection;
            try { selection = await RequiredApi().SelectSetupDatabaseAsync(fullPath); }
            catch (ApiException exception)
            {
                throw new InvalidOperationException($"A seleção foi cancelada e o banco em uso não mudou. {DescribeDatabaseSelectionFailure(exception.Message)}", exception);
            }
            if (!selection.Selected) throw new InvalidOperationException("O servidor não confirmou a seleção do banco validado.");
            if (selection.Configured)
            {
                ShowLogin($"Banco validado e aberto: {fullPath}. Entre com uma conta Master existente.");
                return;
            }
            selectedExistingDatabasePath = fullPath;
            databasePath.Text = fullPath;
            databasePath.ReadOnly = true;
            create.Text = "Criar Master neste banco";
            openExisting.Enabled = false;
            browse.Enabled = false;
            _footer.Text = $"Banco MultiScala vazio selecionado: {fullPath}. Criar Master adicionará somente o primeiro usuário; o arquivo não será substituído.";
        });
        actions.Controls.Add(create);
        actions.Controls.Add(openExisting);
        page.Controls.Add(actions, 0, 3);
        _content.Controls.Add(page);
        CenterCurrentPage();
        _footer.Text = "O banco SQLite fica fora da pasta do aplicativo e não será substituído caso já exista.";
    }

    private static string DescribeDatabasePreflightReason(string? reason) => reason switch
    {
        "missing_file" => "o arquivo não existe. Escolha um banco SQLite existente.",
        "invalid_path" => "o caminho é inválido. Confira o nome do arquivo e a pasta selecionada.",
        "locked_or_unavailable" => "o arquivo está bloqueado ou indisponível. Feche quem o estiver usando e confira as permissões.",
        "not_sqlite_or_corrupt" => "o arquivo não é um banco SQLite válido ou está corrompido. Nenhum reparo foi tentado.",
        "integrity_failed" => "a verificação de integridade do SQLite falhou. Use uma cópia íntegra ou restaure um backup verificado.",
        "future_schema" => "o banco foi criado por uma versão mais nova do MultiScala. Atualize o aplicativo antes de abri-lo.",
        "unsupported_schema" => "a versão do esquema não é compatível com esta instalação.",
        "missing_required_tables" => "faltam tabelas necessárias; o arquivo não foi reconhecido como um banco MultiScala completo.",
        "schema_version_mismatch" => "a versão declarada e a estrutura encontrada não correspondem; não foi feita nenhuma alteração.",
        "valid" => "banco MultiScala válido.",
        null or "" => "o arquivo não passou na validação. Escolha outro banco MultiScala.",
        _ => $"motivo retornado pelo servidor: {reason}"
    };

    private static string DescribeDatabaseSelectionFailure(string message)
    {
        string[] reasons = ["missing_file", "invalid_path", "locked_or_unavailable", "not_sqlite_or_corrupt", "integrity_failed", "future_schema", "unsupported_schema", "missing_required_tables", "schema_version_mismatch"];
        var reason = reasons.FirstOrDefault(value => message.Contains(value, StringComparison.OrdinalIgnoreCase));
        return reason is null ? message : DescribeDatabasePreflightReason(reason);
    }

    private void ShowLogin(string? error = null)
    {
        _content.Controls.Clear();
        var page = CenteredPage(520, 420);
        page.Controls.Add(TitleLabel("Entrar no MultiScala"), 0, 0);
        page.Controls.Add(BodyLabel(error ?? "A administração é feita nesta janela desktop. A consulta pública usa um endereço separado."), 0, 1);
        var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, AutoSize = true, Margin = new Padding(0, 14, 0, 10) };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var username = new TextBox { Name = "loginName", Text = "master", Dock = DockStyle.Fill, MaxLength = 100 };
        var password = new TextBox { Name = "loginPassword", Dock = DockStyle.Fill, UseSystemPasswordChar = true, MaxLength = 256 };
        AddField(fields, 0, "Usuário", username);
        AddField(fields, 1, "Senha", password);
        page.Controls.Add(fields, 0, 2);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
        var login = PrimaryButton("Entrar");
        login.Click += async (_, _) => await RunGuardedAsync(async () =>
        {
            _user = await RequiredApi().LoginAsync(new LoginRequest(username.Text.Trim(), password.Text));
            await EnterWorkspaceAsync();
        });
        password.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await RunGuardedAsync(async () => { _user = await RequiredApi().LoginAsync(new LoginRequest(username.Text.Trim(), password.Text)); await EnterWorkspaceAsync(); }); }
        };
        actions.Controls.Add(login);
        page.Controls.Add(actions, 0, 3);
        _content.Controls.Add(page);
        CenterCurrentPage();
        _footer.Text = "O servidor local está ativo; a janela preta do servidor não é a interface do aplicativo.";
    }

    private async Task EnterWorkspaceAsync()
    {
        var stage = "consultar rede";
        try
        {
            var api = RequiredApi();
            var network = await api.GetNetworkInfoAsync();
            var publicUrl = network?.PublicUrls?.FirstOrDefault();
            if (string.IsNullOrWhiteSpace(publicUrl)) publicUrl = _server?.PublicBaseUri.AbsoluteUri;
            if (!string.IsNullOrWhiteSpace(publicUrl)) await ApplyPublicAddressAsync(publicUrl);

            // Build and populate the authenticated surface before replacing the
            // login page. If any initial request or control binding fails, the
            // operator retains a usable window and can retry without a blank page.
            stage = "montar o painel administrativo";
            var workspace = BuildWorkspace();
            stage = "carregar setores";
            await ReloadDepartmentsAsync();
            stage = "carregar colaboradores";
            await ReloadEmployeesAsync();
            stage = "carregar escalas";
            await ReloadSchedulesAsync();
            stage = "carregar regras de escala";
            await ReloadSchedulingConfigAsync();
            stage = "carregar grupos e subgrupos";
            await ReloadGroupsAsync();
            stage = "carregar férias e ocorrências";
            await ReloadAvailabilityAsync();
            stage = "carregar feriados";
            await ReloadHolidaysAsync();
            if (_user?.Role == "Master")
            {
                stage = "carregar auditoria";
                await ReloadAuditAsync();
                stage = "carregar configurações Master";
                await ReloadMasterAsync();
            }

            _connectionStatus.Text = $"Conectado como {_user?.Username} · servidor ativo";
            _content.Controls.Clear();
            _content.Controls.Add(workspace);
            if (_user?.Role is "Master" or "Administrator")
                _ = CheckUpdatesInBackgroundAsync();
            _footer.Text = "Dê duplo clique em um dia no rascunho para alternar trabalho/folga; valide antes de publicar.";
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"Falha ao abrir o painel após a autenticação, durante: {stage}. A tela de acesso foi mantida para permitir nova tentativa.", exception);
        }
    }

    private Control BuildWorkspace()
    {
        var workspace = new Panel { Dock = DockStyle.Fill, BackColor = Canvas };
        var appBar = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = Canvas };
        var sectionTitle = new Label { Text = "PAINEL DE ADMINISTRAÇÃO", AutoSize = true, Font = new Font("Segoe UI", 10, FontStyle.Bold), ForeColor = Color.FromArgb(85, 104, 128), Location = new Point(4, 17) };
        var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(18, 8), Font = new Font("Segoe UI", 9.5f), ShowToolTips = true };
        _workspaceTabs = tabs;
        var departments = new TabPage("Setores") { BackColor = Canvas, Padding = new Padding(10) };
        var employees = new TabPage("Colaboradores") { BackColor = Canvas, Padding = new Padding(10) };
        var schedules = new TabPage("Escalas") { BackColor = Canvas, Padding = new Padding(10) };
        var rules = new TabPage("Regras de escala (folgas)") { BackColor = Canvas, Padding = new Padding(10), ToolTipText = "Inclui as abas Folgas por dia e Folga retroativa." };
        rules.AccessibleName = "Regras de escala: folgas por dia e folga retroativa";
        rules.AccessibleDescription = rules.ToolTipText;
        var groups = new TabPage("Grupos") { BackColor = Canvas, Padding = new Padding(10) };
        var availability = new TabPage("Férias e ocorrências") { BackColor = Canvas, Padding = new Padding(10) };
        var holidays = new TabPage("Feriados") { BackColor = Canvas, Padding = new Padding(10) };
        var validationCodes = new TabPage("Códigos de validação") { BackColor = Canvas, Padding = new Padding(10) };
        var audit = new TabPage("Auditoria") { BackColor = Canvas, Padding = new Padding(10) };
        var master = new TabPage("Master") { BackColor = Canvas, Padding = new Padding(10) };
        var software = new TabPage("Versão e atualizações") { BackColor = Canvas, Padding = new Padding(10) };
        BuildDepartmentsTab(departments);
        BuildEmployeesTab(employees);
        BuildSchedulesTab(schedules);
        BuildSchedulingRulesTab(rules);
        BuildGroupsTab(groups);
        BuildAvailabilityTab(availability);
        BuildHolidaysTab(holidays);
        BuildValidationCatalogTab(validationCodes);
        BuildAuditTab(audit);
        BuildMasterTab(master);
        BuildSoftwarePage(software);
        tabs.TabPages.Add(departments);
        tabs.TabPages.Add(employees);
        tabs.TabPages.Add(schedules);
        tabs.TabPages.Add(rules);
        tabs.TabPages.Add(groups);
        tabs.TabPages.Add(availability);
        tabs.TabPages.Add(holidays);
        tabs.TabPages.Add(validationCodes);
        if (_user?.Role == "Master") tabs.TabPages.Add(audit);
        if (_user?.Role == "Master") tabs.TabPages.Add(master);
        if (_user?.Role is "Master" or "Administrator") tabs.TabPages.Add(software);
        var helpBtn = new Button
        {
            Text = "?  Ajuda",
            AutoSize = false,
            Width = 90,
            Height = 32,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(224, 231, 245),
            ForeColor = Color.FromArgb(30, 60, 110),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
        };
        helpBtn.FlatAppearance.BorderColor = Color.FromArgb(180, 200, 230);
        helpBtn.FlatAppearance.BorderSize = 1;
        helpBtn.Click += (_, _) => { using var h = new HelpForm(); h.ShowDialog(this); };
        var logOut = SecondaryButton("Sair");
        logOut.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        logOut.Location = new Point(Width - logOut.Width - 50, 8);
        logOut.Click += async (_, _) => await RunGuardedAsync(async () =>
        {
            await RequiredApi().LogoutAsync();
            _user = null;
            ShowLogin();
        });
        appBar.Controls.Add(sectionTitle);
        appBar.Controls.Add(_updateNotification);
        _updateNotification.Location = new Point(250, 12);
        _updateNotification.Click += (_, _) =>
        {
            var softwareTab = _workspaceTabs?.TabPages.Cast<TabPage>().FirstOrDefault(tab => tab.Text == "Versão e atualizações");
            if (softwareTab is not null && _workspaceTabs is not null) _workspaceTabs.SelectedTab = softwareTab;
        };
        helpBtn.Location = new Point(Width - helpBtn.Width - logOut.Width - 24, 11);
        appBar.Controls.Add(helpBtn);
        appBar.Controls.Add(logOut);
        appBar.Resize += (_, _) =>
        {
            logOut.Location = new Point(appBar.ClientSize.Width - logOut.Width - 8, 6);
            helpBtn.Location = new Point(logOut.Left - helpBtn.Width - 8, 11);
        };
        workspace.Controls.Add(tabs);
        workspace.Controls.Add(appBar);
        return workspace;
    }

    private void BuildDepartmentsTab(TabPage page)
    {
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, Padding = new Padding(2, 3, 0, 6) };
        var name = new TextBox { Width = 350, PlaceholderText = "Nome do setor" };
        var contractOverride = new CheckBox { Text = "Jornada própria", AutoSize = true, Margin = new Padding(6, 11, 0, 0), AccessibleName = "Definir jornada semanal própria do setor; desmarcado herda o padrão" };
        var contractHours = new NumericUpDown { Minimum = 0.25m, Maximum = 168, Value = 42, Increment = 0.25m, DecimalPlaces = 2, Width = 110, Enabled = false };
        contractOverride.CheckedChanged += (_, _) => contractHours.Enabled = contractOverride.Checked;
        var add = PrimaryButton("Adicionar setor");
        var edit = SecondaryButton("Editar selecionado");
        var deactivate = SecondaryButton("Desativar selecionado");
        add.Click += async (_, _) => await RunGuardedAsync(async () =>
        {
            var contractMinutes = contractOverride.Checked ? decimal.ToInt32(decimal.Round(contractHours.Value * 60m, 0, MidpointRounding.AwayFromZero)) : (int?)null;
            await RequiredApi().AddDepartmentAsync(name.Text.Trim(), contractMinutes);
            name.Clear();
            await ReloadDepartmentsAsync();
            await ReloadEmployeesAsync();
        });
        edit.Click += async (_, _) => await RunGuardedAsync(EditSelectedDepartmentAsync);
        deactivate.Click += async (_, _) => await RunGuardedAsync(async () =>
        {
            if (_departmentGrid.CurrentRow?.Tag is not DepartmentDto selected) return;
            if (MessageBox.Show(this, $"Desativar o setor {selected.Name}?", "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            await RequiredApi().DeactivateDepartmentAsync(selected.Id);
            await ReloadDepartmentsAsync();
            await ReloadEmployeesAsync();
        });
        toolbar.Controls.Add(name);
        toolbar.Controls.Add(contractOverride);
        toolbar.Controls.Add(contractHours);
        toolbar.Controls.Add(add);
        toolbar.Controls.Add(edit);
        toolbar.Controls.Add(deactivate);
        _departmentGrid = CreateGrid();
        _departmentGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "Setor", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _departmentGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "weekly", HeaderText = "Jornada semanal", Width = 170 });
        _departmentGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "active", HeaderText = "Situação", Width = 140 });
        page.Controls.Add(_departmentGrid);
        page.Controls.Add(toolbar);
    }

    private void BuildEmployeesTab(TabPage page)
    {
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, Padding = new Padding(2, 4, 0, 6) };
        var name = new TextBox { Width = 250, PlaceholderText = "Nome do colaborador" };
        _employeeDepartment = new ComboBox { Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
        var individualContract = new CheckBox { Text = "Jornada individual", AutoSize = true, Margin = new Padding(6, 11, 0, 0), AccessibleName = "Definir jornada contratual individual; desmarcado herda grupo, setor ou padrão" };
        var weeklyHours = new NumericUpDown { Minimum = 0.25m, Maximum = 168, Value = 42, Increment = 0.25m, DecimalPlaces = 2, Width = 125, ThousandsSeparator = true, Enabled = false };
        individualContract.CheckedChanged += (_, _) => weeklyHours.Enabled = individualContract.Checked;
        var employmentStart = OptionalDatePicker();
        var employmentEnd = OptionalDatePicker();
        var add = PrimaryButton("Cadastrar");
        var edit = SecondaryButton("Editar selecionado");
        var deactivate = SecondaryButton("Remover do quadro");
        var reactivate = SecondaryButton("Reativar selecionado");
        reactivate.Enabled = false;
        var hoursExceptions = SecondaryButton("Jornada por data…");
        hoursExceptions.AccessibleDescription = "Definir jornadas contratuais estimadas em datas específicas do colaborador.";
        _scheduleToolTip.SetToolTip(hoursExceptions, "Exceções de jornada por data alteram a estimativa contratual daquele dia; não mudam o turno já definido na escala.");
        deactivate.AccessibleName = "Remover colaborador selecionado do quadro ativo";
        _scheduleToolTip.SetToolTip(deactivate, "Retira o colaborador do quadro ativo e de novas escalas. As escalas e marcações históricas permanecem preservadas; não é exclusão permanente.");
        reactivate.AccessibleName = "Reativar colaborador selecionado no quadro";
        _scheduleToolTip.SetToolTip(reactivate, "Inclui novamente um colaborador inativo no quadro para futuras escalas; os dados existentes são preservados.");
        var constraints = SecondaryButton("Restrições entre colaboradores…");
        constraints.AccessibleDescription = "Consultar, incluir ou remover regras de trabalho conjunto e de dias de folga entre colaboradores.";
        constraints.Click += async (_, _) => await RunGuardedAsync(ManageEmployeeConstraintsAsync);
        add.Click += async (_, _) => await RunGuardedAsync(async () =>
        {
            var department = _employeeDepartment.SelectedItem as DepartmentChoice;
            var contractMinutes = individualContract.Checked ? decimal.ToInt32(decimal.Round(weeklyHours.Value * 60m, 0, MidpointRounding.AwayFromZero)) : (int?)null;
            ValidateEmploymentDates(employmentStart, employmentEnd);
            await RequiredApi().AddEmployeeAsync(name.Text.Trim(), department?.Id, contractMinutes,
                contractWeeklyMinutes: contractMinutes,
                employmentStartDate: FormatOptionalDate(employmentStart), employmentEndDate: FormatOptionalDate(employmentEnd));
            name.Clear();
            employmentStart.Checked = false;
            employmentEnd.Checked = false;
            await ReloadEmployeesAsync();
        });
        edit.Click += async (_, _) => await RunGuardedAsync(EditSelectedEmployeeAsync);
        hoursExceptions.Click += async (_, _) => await RunGuardedAsync(ManageSelectedEmployeeHoursExceptionsAsync);
        deactivate.Click += async (_, _) => await RunGuardedAsync(async () =>
        {
            if (_employeeGrid.CurrentRow?.Tag is not EmployeeDto selected)
            {
                _footer.Text = "Selecione um colaborador na tabela antes de removê-lo do quadro.";
                return;
            }
            if (!selected.Active)
            {
                _footer.Text = $"{selected.Name} já está fora do quadro ativo; os registros históricos permanecem preservados.";
                return;
            }
            var confirmation = $"Remover {selected.Name} do quadro ativo?\r\n\r\n" +
                "Ele não será incluído em novas escalas. As escalas e marcações históricas serão mantidas; nenhum registro será apagado permanentemente.";
            if (MessageBox.Show(this, confirmation, "Confirmar remoção do quadro", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                _footer.Text = $"Remoção de {selected.Name} cancelada; o colaborador continua ativo no quadro.";
                return;
            }
            _footer.Text = $"Removendo {selected.Name} do quadro ativo… O histórico será preservado.";
            await RequiredApi().DeactivateEmployeeAsync(selected.Id);
            await ReloadEmployeesAsync();
            _employeeViews.SelectedIndex = 1;
            var updatedRow = _employeeGrid.Rows.Cast<DataGridViewRow>()
                .FirstOrDefault(row => (row.Tag as EmployeeDto)?.Id == selected.Id);
            if (updatedRow is not null)
            {
                updatedRow.Selected = true;
                if (updatedRow.Cells.Count > 0) _employeeGrid.CurrentCell = updatedRow.Cells[0];
            }
            _footer.Text = $"{selected.Name} foi removido do quadro ativo e não entrará em novas escalas. Histórico preservado; situação atualizada para Inativo.";
        });
        reactivate.Click += async (_, _) => await RunGuardedAsync(async () =>
        {
            if (_employeeGrid.CurrentRow?.Tag is not EmployeeDto selected)
            {
                _footer.Text = "Selecione um colaborador inativo na tabela antes de reativá-lo.";
                return;
            }
            if (selected.Active)
            {
                _footer.Text = $"{selected.Name} já está ativo no quadro.";
                return;
            }
            if (MessageBox.Show(this,
                $"Reativar {selected.Name} no quadro?\r\n\r\nEle poderá participar de novas escalas. Os registros históricos serão preservados.",
                "Confirmar reativação", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                _footer.Text = $"Reativação de {selected.Name} cancelada; ele continua fora do quadro ativo.";
                return;
            }
            _footer.Text = $"Reativando {selected.Name} no quadro…";
            var updated = await RequiredApi().UpdateEmployeeAsync(selected, active: true);
            if (updated.Id != selected.Id || !updated.Active)
                throw new InvalidOperationException("A API não confirmou a reativação do colaborador.");
            await ReloadEmployeesAsync();
            _employeeViews.SelectedIndex = 0;
            var updatedRow = _employeeGrid.Rows.Cast<DataGridViewRow>()
                .FirstOrDefault(row => (row.Tag as EmployeeDto)?.Id == selected.Id);
            if (updatedRow is not null)
            {
                updatedRow.Selected = true;
                if (updatedRow.Cells.Count > 0) _employeeGrid.CurrentCell = updatedRow.Cells[0];
            }
            _footer.Text = $"{selected.Name} foi reativado no quadro e poderá entrar em novas escalas. Histórico preservado.";
        });
        toolbar.Controls.Add(name);
        toolbar.Controls.Add(_employeeDepartment);
        toolbar.Controls.Add(individualContract);
        toolbar.Controls.Add(weeklyHours);
        toolbar.Controls.Add(new Label { Text = "h/semana", AutoSize = true, Margin = new Padding(2, 12, 0, 0) });
        toolbar.Controls.Add(new Label { Text = "Admissão", AutoSize = true, Margin = new Padding(4, 12, 0, 0) });
        toolbar.Controls.Add(employmentStart);
        toolbar.Controls.Add(new Label { Text = "Desligamento", AutoSize = true, Margin = new Padding(4, 12, 0, 0) });
        toolbar.Controls.Add(employmentEnd);
        toolbar.Controls.Add(add);
        toolbar.Controls.Add(edit);
        toolbar.Controls.Add(deactivate);
        toolbar.Controls.Add(reactivate);
        toolbar.Controls.Add(hoursExceptions);
        toolbar.Controls.Add(constraints);

        var filters = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, Padding = new Padding(2, 5, 0, 6), BackColor = Canvas };
        _employeeSearch = new TextBox { Width = 260, PlaceholderText = "Buscar colaborador, grupo ou setor…", AccessibleName = "Pesquisar colaboradores por nome, grupo ou setor" };
        _employeeSearch.TextChanged += (_, _) => ApplyEmployeeTableFilters();
        _employeeDepartmentFilter = new ComboBox { Width = 220, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Filtrar colaboradores por setor" };
        _employeeDepartmentFilter.Items.Add("Todos os setores");
        _employeeDepartmentFilter.SelectedIndex = 0;
        _employeeDepartmentFilter.SelectedIndexChanged += EmployeeDepartmentFilter_SelectedIndexChanged;
        filters.Controls.Add(new Label { Text = "PESQUISAR", AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Color.FromArgb(85, 104, 128), Margin = new Padding(0, 11, 4, 0) });
        filters.Controls.Add(_employeeSearch);
        filters.Controls.Add(new Label { Text = "SETOR", AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Color.FromArgb(85, 104, 128), Margin = new Padding(8, 11, 2, 0) });
        filters.Controls.Add(_employeeDepartmentFilter);
        var activeGrid = CreateEmployeeGrid();
        _employeeInactiveGrid = CreateEmployeeGrid();
        _employeeGrid = activeGrid;
        var activePage = new TabPage("Ativos") { BackColor = Canvas, Padding = new Padding(2) };
        activePage.Controls.Add(activeGrid);
        var inactivePage = new TabPage("Inativos · histórico preservado") { BackColor = Canvas, Padding = new Padding(2) };
        inactivePage.Controls.Add(_employeeInactiveGrid);
        _employeeViews = new TabControl { Dock = DockStyle.Fill, AccessibleName = "Quadro ativo e arquivo de colaboradores inativos" };
        _employeeViews.TabPages.AddRange([activePage, inactivePage]);
        _employeeViews.SelectedIndexChanged += (_, _) =>
        {
            var showActive = _employeeViews.SelectedTab == activePage;
            _employeeGrid = showActive ? activeGrid : _employeeInactiveGrid;
            deactivate.Enabled = showActive;
            reactivate.Enabled = !showActive;
            ApplyEmployeeTableFilters();
        };
        page.Controls.Add(_employeeViews);
        page.Controls.Add(filters);
        page.Controls.Add(toolbar);
    }

    private void BuildSchedulesTab(TabPage page)
    {
        var toolbar = new TableLayoutPanel { Dock = DockStyle.Top, Height = 164, BackColor = Canvas, Padding = new Padding(0, 0, 0, 4), ColumnCount = 1, RowCount = 3 };
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var row = 0; row < 3; row++) toolbar.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        var createRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(2, 5, 0, 0), BackColor = Canvas };
        var currentRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoScroll = true, Padding = new Padding(2, 5, 0, 0), BackColor = Canvas };
        var viewRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoScroll = true, Padding = new Padding(2, 5, 0, 0), BackColor = Canvas };
        _monthPicker = new ComboBox { Width = 145, DropDownStyle = ComboBoxStyle.DropDownList };
        _scheduleToolTip.SetToolTip(_monthPicker, "Mês para o qual Gerar rascunho criará ou abrirá uma escala.");
        _monthPicker.Items.AddRange(CultureInfo.GetCultureInfo("pt-BR").DateTimeFormat.MonthNames.Where(month => !string.IsNullOrEmpty(month)).Select(CultureInfo.CurrentCulture.TextInfo.ToTitleCase).Cast<object>().ToArray());
        _monthPicker.SelectedIndex = DateTime.Today.Month - 1;
        _yearPicker = new NumericUpDown { Minimum = 2000, Maximum = 2100, Value = DateTime.Today.Year, Width = 90 };
        _scheduleToolTip.SetToolTip(_yearPicker, "Ano para o qual Gerar rascunho criará ou abrirá uma escala.");
        _scheduleDepartment = new ComboBox { Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
        _scheduleDepartment.AccessibleDescription = "Setor usado ao gerar um rascunho e filtrar escalas existentes.";
        _scheduleToolTip.SetToolTip(_scheduleDepartment, _scheduleDepartment.AccessibleDescription);
        _patternPicker = new ComboBox { Width = 150, DropDownStyle = ComboBoxStyle.DropDownList, DropDownWidth = 300 };
        _patternPicker.Items.AddRange(Enumerable.Range(1, 7).Select(value => $"Variação {value}").Cast<object>().ToArray());
        _patternPicker.SelectedIndex = 0;
        _patternPicker.AccessibleDescription = "Escolha a rotação das folgas; todas as opções mantêm a estrutura semanal 5×2.";
        _scheduleToolTip.SetToolTip(_patternPicker, "Escolha a variação da distribuição inicial das folgas. Todas mantêm a regra 5×2.");
        var generate = PrimaryButton("Gerar rascunho");
        SetScheduleActionHelp(generate, "Cria uma escala editável para o mês, setor e variação selecionados. Se já existir um rascunho aberto nesse período, ele será carregado para edição, sem ser substituído.");
        _scheduleViewPicker = new ComboBox { Width = 200, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Formato da escala" };
        _scheduleViewPicker.Items.AddRange(["Matriz por colaborador", "Calendário semanal"]);
        _scheduleViewPicker.SelectedIndex = 0;
        _scheduleEmployeeFilter = new TextBox { Width = 260, PlaceholderText = "Filtrar colaborador…", AccessibleName = "Filtrar colaborador da escala" };
        _schedulePicker = new ComboBox { Width = 270, DropDownStyle = ComboBoxStyle.DropDownList };
        _schedulePicker.AccessibleDescription = "O período e setor da nova escala selecionam automaticamente a opção existente correspondente, priorizando rascunhos. O histórico completo permanece disponível nesta lista.";
        var load = SecondaryButton("Abrir escala");
        load.Enabled = false;
        SetScheduleActionHelp(load, "Carrega na grade a escala selecionada em Existentes para consultar, validar ou editar se ela for um rascunho.");
        _schedulePicker.SelectedIndexChanged += (_, _) =>
        {
            load.Enabled = _schedulePicker.SelectedItem is ScheduleChoice;
            if (load.Enabled && _currentSchedule?.Id != (_schedulePicker.SelectedItem as ScheduleChoice)?.Schedule.Id)
                _footer.Text = "Escala selecionada. Clique em Abrir escala para carregá-la na grade.";
        };
        _monthPicker.SelectedIndexChanged += (_, _) => SelectScheduleForNewFilters();
        _yearPicker.ValueChanged += (_, _) => SelectScheduleForNewFilters();
        _scheduleDepartment.SelectedIndexChanged += (_, _) => SelectScheduleForNewFilters();
        load.Click += async (_, _) => await RunGuardedAsync(async () =>
        {
            if (_schedulePicker.SelectedItem is not ScheduleChoice choice)
            {
                _footer.Text = "Selecione uma escala na lista Existentes antes de abrir.";
                return;
            }
            _footer.Text = $"Carregando escala {choice.Label}…";
            await LoadScheduleAsync(choice.Schedule.Id);
            _footer.Text = _currentSchedule?.Status switch
            {
                "draft" => $"Rascunho carregado: {choice.Label}. Duplo clique edita uma célula; botão direito bloqueia/desbloqueia para a próxima proposta.",
                "published" => $"Publicada carregada para consulta: {choice.Label}. Para editar, use Restaurar como rascunho; a publicação original não muda.",
                "closed" => $"Escala encerrada carregada do histórico: {choice.Label}. Gere um novo rascunho para continuar.",
                _ => $"Escala carregada na grade: {choice.Label}."
            };
        });
        _validateSchedule = SecondaryButton("Validar 5×2");
        _publishSchedule = PrimaryButton("Publicar");
        _restoreSchedule = SecondaryButton("Restaurar como rascunho");
        _proposalSchedule = SecondaryButton("RESOLUÇÃO DE CONFLITOS");
        SetScheduleActionHelp(_validateSchedule, "Executa novamente a validação da escala aberta e atualiza erros, avisos, estrutura 5×2, cobertura e métricas nos painéis abaixo da grade.");
        SetScheduleActionHelp(_publishSchedule, "Publica a escala aberta somente se passar pelas regras obrigatórias. A publicação fica imutável e é exibida na página pública.");
        SetScheduleActionHelp(_restoreSchedule, "Cria ou abre um rascunho editável baseado na escala publicada. A versão publicada original permanece intacta até uma nova publicação.");
        SetScheduleActionHelp(_proposalSchedule, "Verifica os erros da escala aberta e, se houver conflitos, cria uma proposta separada que preserva edições manuais e bloqueios, recalculando o restante segundo as regras e o 5×2. Mostra os conflitos e as diferenças antes de abrir a proposta. Nunca altera nem publica a origem.");
        _proposalSchedule.Click += async (_, _) => await RunGuardedAsync(ResolveScheduleConflictsAsync);
        _closeSchedule = SecondaryButton("Encerrar escala");
        SetScheduleActionHelp(_closeSchedule, "Encerra a escala mantendo-a no histórico. Uma publicação deixa de aparecer na consulta pública; um rascunho encerrado não poderá ser publicado.");
        createRow.Controls.Add(new Label { Text = "NOVA ESCALA", AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Color.FromArgb(85, 104, 128), Margin = new Padding(0, 15, 4, 0) });
        createRow.Controls.Add(new Label { Text = "Mês", AutoSize = true, Margin = new Padding(4, 12, -4, 0) });
        createRow.Controls.Add(_monthPicker);
        createRow.Controls.Add(new Label { Text = "Ano", AutoSize = true, Margin = new Padding(4, 12, -4, 0) });
        createRow.Controls.Add(_yearPicker);
        createRow.Controls.Add(_scheduleDepartment);
        createRow.Controls.Add(_patternPicker);
        createRow.Controls.Add(generate);
        viewRow.Controls.Add(new Label { Text = "VISUALIZAÇÃO", AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Color.FromArgb(85, 104, 128), Margin = new Padding(0, 15, 4, 0) });
        viewRow.Controls.Add(_scheduleViewPicker);
        viewRow.Controls.Add(new Label { Text = "COLABORADOR", AutoSize = true, Margin = new Padding(12, 12, 0, 0) });
        viewRow.Controls.Add(_scheduleEmployeeFilter);
        var exportMatrix = SecondaryButton("Exportar PDF · matriz");
        var exportCalendar = SecondaryButton("Exportar PDF · calendário");
        SetScheduleActionHelp(exportMatrix, "Abre a janela para salvar um PDF tabular da escala carregada. Rascunhos são exportados como pré-visualização.");
        SetScheduleActionHelp(exportCalendar, "Abre a janela para salvar um PDF em formato de calendário da escala carregada. Rascunhos são exportados como pré-visualização.");
        exportMatrix.Click += async (_, _) => await RunGuardedAsync(() => ExportSchedulePdfAsync(SchedulePdfFormat.Matrix));
        exportCalendar.Click += async (_, _) => await RunGuardedAsync(() => ExportSchedulePdfAsync(SchedulePdfFormat.Calendar));
        viewRow.Controls.Add(exportMatrix); viewRow.Controls.Add(exportCalendar);
        viewRow.Controls.Add(new Label { Text = "● Trabalho", AutoSize = true, ForeColor = Color.FromArgb(24, 142, 72), Font = new Font("Segoe UI", 9f, FontStyle.Bold), Margin = new Padding(14, 11, 2, 0), AccessibleName = "Legenda: círculo verde significa trabalho" });
        viewRow.Controls.Add(new Label { Text = "● Folga", AutoSize = true, ForeColor = Color.FromArgb(190, 40, 52), Font = new Font("Segoe UI", 9f, FontStyle.Bold), Margin = new Padding(4, 11, 2, 0), AccessibleName = "Legenda: círculo vermelho significa folga ordinária" });
        currentRow.Controls.Add(new Label { Text = "EXISTENTES", AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Color.FromArgb(85, 104, 128), Margin = new Padding(0, 15, 4, 0) });
        _schedulePicker.Width = 245;
        currentRow.Controls.Add(_schedulePicker);
        currentRow.Controls.Add(load);
        currentRow.Controls.Add(_validateSchedule);
        currentRow.Controls.Add(_publishSchedule);
        currentRow.Controls.Add(_restoreSchedule);
        currentRow.Controls.Add(_proposalSchedule);
        currentRow.Controls.Add(_closeSchedule);
        toolbar.Controls.Add(createRow, 0, 0);
        toolbar.Controls.Add(currentRow, 0, 1);
        toolbar.Controls.Add(viewRow, 0, 2);

        _scheduleGrid = CreateGrid();
        _scheduleGrid.CellPainting += ScheduleGrid_CellPainting;
        _scheduleGrid.AllowUserToAddRows = false;
        _scheduleGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        _scheduleGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "employee", HeaderText = "COLABORADOR", Frozen = true, Width = 220, SortMode = DataGridViewColumnSortMode.NotSortable });
        _scheduleGrid.ColumnHeadersHeight = 48;
        _scheduleGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        _calendarGrid = CreateGrid();
        _calendarGrid.ReadOnly = true;
        _calendarGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _calendarGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        _calendarGrid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _calendarGrid.DefaultCellStyle.Padding = new Padding(6);
        _schedulePreviewBanner = new Label
        {
            Dock = DockStyle.Top,
            Height = 48,
            Visible = false,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(14, 4, 10, 4),
            BackColor = Color.FromArgb(255, 244, 202),
            ForeColor = Color.FromArgb(112, 73, 0),
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            AccessibleName = "Aviso: pré-visualização de rascunho não publicado"
        };
        var scheduleGridHost = new Panel { Dock = DockStyle.Fill, BackColor = Canvas };
        scheduleGridHost.Controls.Add(_calendarGrid);
        scheduleGridHost.Controls.Add(_scheduleGrid);
        scheduleGridHost.Controls.Add(_schedulePreviewBanner);
        _calendarGrid.Visible = false;
        _scheduleViewPicker.SelectedIndexChanged += (_, _) => ApplyScheduleView();
        _scheduleEmployeeFilter.TextChanged += (_, _) => ApplyScheduleFilter();
        _validationErrors = CreateValidationRichTextBox(Color.FromArgb(255, 246, 245));
        _validationWarnings = CreateValidationRichTextBox(Color.FromArgb(255, 250, 235));
        _validationLog = CreateValidationRichTextBox(Color.White);
        _structureSummary = CreateValidationRichTextBox(Color.White);
        _coverageSummary = CreateValidationRichTextBox(Color.White);
        _employeeMetricsOutput = CreateValidationRichTextBox(Color.White);
        _employeeMetricsOutput.Font = new Font("Segoe UI", 9f);
        _validationErrors.Text = "Nenhum erro estrutural.";
        _validationWarnings.Text = "Nenhum aviso consultivo.";
        _validationErrorCount.Text = "ERROS (0)";
        _validationWarningCount.Text = "AVISOS (0)";
        _validationLog.Text = "Abra ou valide uma escala para consultar os detalhes.";
        _structureSummary.Text = "Abra uma escala para ver o estado 5×2 e as semanas verificadas.";
        _coverageSummary.Text = "Abra uma escala para ver cobertura e regras.";
        _employeeMetricsOutput.Text = "Abra uma escala para consultar as métricas por colaborador.";
        // Faixa superior com quatro painéis (erros/avisos unificados) e faixa inferior, sempre visível, para
        // a lista detalhada de erros/avisos — conforme a hierarquia do layout de referência.
        var scheduleDetails = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 290, ColumnCount = 1, RowCount = 2, BackColor = Canvas, Padding = new Padding(0, 4, 0, 0) };
        scheduleDetails.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        scheduleDetails.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        scheduleDetails.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        var summaryPanels = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, BackColor = Canvas, Padding = new Padding(0, 0, 0, 3) };
        summaryPanels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28));
        summaryPanels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16));
        summaryPanels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        summaryPanels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        summaryPanels.Controls.Add(CreateCombinedValidationPanel(), 0, 0);
        summaryPanels.Controls.Add(CreateValidationPanel("ESTRUTURA 5×2", _structureSummary, Navy), 1, 0);
        summaryPanels.Controls.Add(CreateValidationPanel("COBERTURA E REGRAS", _coverageSummary, Color.FromArgb(111, 49, 155)), 2, 0);
        summaryPanels.Controls.Add(CreateValidationPanel("MÉTRICAS POR COLABORADOR", _employeeMetricsOutput, Navy), 3, 0);
        scheduleDetails.Controls.Add(summaryPanels, 0, 0);
        scheduleDetails.Controls.Add(CreateValidationPanel("DETALHES DA VALIDAÇÃO", _validationLog, Navy), 0, 1);

        generate.Click += async (_, _) => await RunGuardedAsync(async () =>
        {
            var department = _scheduleDepartment.SelectedItem as DepartmentChoice;
            var year = (int)_yearPicker.Value;
            var month = _monthPicker.SelectedIndex + 1;
            try
            {
                _footer.Text = $"Gerando rascunho de {year:D4}-{month:D2} para {department?.Name ?? "todos os setores"}…";
                var schedule = await RequiredApi().GenerateScheduleAsync(year, month, department?.Id, Math.Max(0, _patternPicker.SelectedIndex));
                await ReloadSchedulesAsync(schedule.Id);
                _footer.Text = $"Rascunho de {year:D4}-{month:D2} gerado e aberto na grade. Edite, valide e publique quando estiver pronto.";
            }
            catch (ApiException exception) when (exception.StatusCode == HttpStatusCode.Conflict)
            {
                await ReloadSchedulesAsync();
                var existingDraft = FindSchedule(year, month, department?.Id, "draft");
                if (existingDraft is null) throw;
                await ReloadSchedulesAsync(existingDraft.Id);
                _footer.Text = "Já havia um rascunho para este período e setor. Ele foi aberto para edição; duplo clique em um dia alterna trabalho/folga.";
            }
        });
        _validateSchedule.Click += async (_, _) => await RunGuardedAsync(ValidateCurrentScheduleAsync);
        _publishSchedule.Click += async (_, _) => await RunGuardedAsync(PublishCurrentScheduleAsync);
        _restoreSchedule.Click += async (_, _) => await RunGuardedAsync(async () =>
        {
            if (_currentSchedule is null) return;
            var publishedSchedule = _currentSchedule;
            await ReloadSchedulesAsync();
            var alreadyRestored = FindSchedule(publishedSchedule.Year, publishedSchedule.Month, publishedSchedule.DepartmentId, "draft");
            if (alreadyRestored is not null)
            {
                await ReloadSchedulesAsync(alreadyRestored.Id);
                _footer.Text = "Já existe um rascunho deste período. Ele foi aberto para edição; a publicação original permanece intacta.";
                return;
            }
            try
            {
                var restored = await RequiredApi().RestoreScheduleAsync(publishedSchedule.Id);
                await ReloadSchedulesAsync(restored.Id);
                _footer.Text = "Cópia restaurada como rascunho. Edite e valide; a versão publicada continua disponível até uma nova publicação.";
            }
            catch (ApiException exception) when (exception.StatusCode == HttpStatusCode.Conflict)
            {
                await ReloadSchedulesAsync();
                var existingDraft = FindSchedule(publishedSchedule.Year, publishedSchedule.Month, publishedSchedule.DepartmentId, "draft");
                if (existingDraft is null) throw;
                await ReloadSchedulesAsync(existingDraft.Id);
                _footer.Text = "Já existe um rascunho deste período. Ele foi aberto para edição; a publicação original permanece intacta.";
            }
        });
        _closeSchedule.Click += async (_, _) => await RunGuardedAsync(async () =>
        {
            if (_currentSchedule is null) return;
            var action = _currentSchedule.Status == "published" ? "encerrar a publicação desta escala" : "encerrar este rascunho";
            var warning = _currentSchedule.Status == "published"
                ? "A escala deixará de aparecer na consulta pública. O registro será mantido no histórico."
                : "O rascunho e suas alterações serão preservados no histórico, mas não poderão ser publicados.";
            if (MessageBox.Show(this, $"Deseja {action}?\r\n\r\n{warning}", "Confirmar encerramento", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                _footer.Text = "Encerramento cancelado; a escala não foi alterada.";
                return;
            }
            var closed = await RequiredApi().CloseScheduleAsync(_currentSchedule.Id);
            await ReloadSchedulesAsync(closed.Id);
            _footer.Text = closed.Status == "closed"
                ? "Escala encerrada e mantida no histórico. A publicação, se existia, não está mais disponível na consulta pública."
                : "A escala não foi encerrada. Confira o estado selecionado e tente novamente.";
        });
        _scheduleGrid.CellDoubleClick += async (_, e) => await RunGuardedAsync(async () =>
        {
            if (_currentSchedule?.Status != "draft" || e.RowIndex < 0 || e.ColumnIndex <= 0) return;
            if (_scheduleGrid.Rows[e.RowIndex].Tag is not string employeeId || _scheduleGrid.Columns[e.ColumnIndex].Tag is not DateOnly date) return;
            var entry = _currentSchedule.Entries.FirstOrDefault(value => value.EmployeeId == employeeId && value.Date == date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            if (entry is null) return;
            if (entry.IsLocked || entry.IsManualAnchor)
            {
                _footer.Text = entry.IsLocked
                    ? "Esta célula tem bloqueio administrativo explícito. Use o botão direito para removê-lo antes de editar."
                    : "Esta célula foi ajustada manualmente e está ancorada para preservar sua escolha. Use o botão direito para liberar a âncora antes de editar.";
                return;
            }
            await RequiredApi().UpdateEntryAsync(_currentSchedule.Id, entry.Id, entry.Status == "work" ? "off" : "work");
            await LoadScheduleAsync(_currentSchedule.Id);
        });
        var lockMenu = new ContextMenuStrip();
        lockMenu.Items.Add("Bloquear célula", null, async (_, _) => await RunGuardedAsync(() => SetSelectedCellLockAsync(true)));
        lockMenu.Items.Add("Desbloquear célula", null, async (_, _) => await RunGuardedAsync(() => SetSelectedCellLockAsync(false)));
        lockMenu.Items.Add(new ToolStripSeparator());
        var shiftMenu = new ToolStripMenuItem("Alterar turno desta data…");
        lockMenu.Items.Add(shiftMenu);
        lockMenu.Items.Add(new ToolStripSeparator());
        var occurrenceItem = new ToolStripMenuItem("Registrar ocorrência neste dia…");
        occurrenceItem.Click += async (_, _) => await RunGuardedAsync(async () =>
        {
            if (_currentSchedule?.Status != "draft") return;
            var row = _scheduleGrid.CurrentCell?.RowIndex ?? -1;
            var col = _scheduleGrid.CurrentCell?.ColumnIndex ?? -1;
            if (row < 0 || col <= 0) return;
            var empId = _scheduleGrid.Rows[row].Tag as string;
            if (string.IsNullOrEmpty(empId)) return;
            if (_scheduleGrid.Columns[col].Tag is not DateOnly clickedDate || clickedDate == default) return;
            if (_absenceCategories.Count == 0)
                _absenceCategories = await RequiredApi().GetAbsenceCategoriesAsync();
            var activeCategories = _absenceCategories.Where(c => c.IsActive).ToList();
            if (activeCategories.Count == 0) { _footer.Text = "Nenhuma categoria de ocorrência ativa cadastrada."; return; }
            var catCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300, DataSource = activeCategories, DisplayMember = nameof(AbsenceCategoryDto.Name) };
            catCombo.Format += (_, fe) => { if (fe.ListItem is AbsenceCategoryDto c) fe.Value = $"{c.Name} ({c.Abbreviation})"; };
            var startPicker = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd", Value = clickedDate.ToDateTime(TimeOnly.MinValue), Width = 180 };
            var endPicker = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd", Value = clickedDate.ToDateTime(TimeOnly.MinValue), Width = 180 };
            var publicCheck = new CheckBox { Text = "Visível ao público", Checked = true, AutoSize = true };
            var noteBox = new TextBox { Width = 300, MaxLength = 240, PlaceholderText = "Observação pública (opcional)" };
            using var dlg = new Form { Text = "Registrar ocorrência", StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, ClientSize = new Size(480, 310), BackColor = Color.White, Font = Font };
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 2, RowCount = 7, BackColor = Color.White };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160)); layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            void AddRow(int r, string lbl, Control ctrl) { layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44)); var l = new Label { Text = lbl, AutoSize = true, Margin = new Padding(0, 12, 0, 0) }; layout.Controls.Add(l, 0, r); layout.Controls.Add(ctrl, 1, r); }
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 10));
            layout.Controls.Add(new Label { Text = string.Empty }, 0, 0);
            AddRow(1, "Categoria", catCombo);
            AddRow(2, "Data inicial", startPicker);
            AddRow(3, "Data final", endPicker);
            AddRow(4, "Visibilidade", publicCheck);
            AddRow(5, "Observação", noteBox);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            var saveBtn = new Button { Text = "Salvar", DialogResult = DialogResult.OK, Width = 90, Height = 32 };
            var cancelBtn = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Width = 90, Height = 32 };
            actions.Controls.Add(saveBtn); actions.Controls.Add(cancelBtn);
            layout.Controls.Add(actions, 0, 6); layout.SetColumnSpan(actions, 2);
            dlg.AcceptButton = saveBtn; dlg.CancelButton = cancelBtn; dlg.Controls.Add(layout);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            if (catCombo.SelectedItem is not AbsenceCategoryDto selectedCat) return;
            var startStr = DateOnly.FromDateTime(startPicker.Value).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var endStr = DateOnly.FromDateTime(endPicker.Value).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (string.Compare(startStr, endStr, StringComparison.Ordinal) > 0) { _footer.Text = "A data inicial não pode ser posterior à data final."; return; }
            var note = string.IsNullOrWhiteSpace(noteBox.Text) ? null : noteBox.Text.Trim();
            await RequiredApi().AddAvailabilityAsync(new AvailabilityRequest(empId, startStr, endStr, "special_occurrence", selectedCat.BlocksWork, note, selectedCat.Id));
            await LoadScheduleAsync(_currentSchedule!.Id);
            _footer.Text = $"Ocorrência '{selectedCat.Name}' registrada com sucesso.";
        });
        lockMenu.Items.Add(occurrenceItem);
        _scheduleGrid.CellMouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0 || e.ColumnIndex <= 0) return;
            _scheduleGrid.CurrentCell = _scheduleGrid[e.ColumnIndex, e.RowIndex];
            var entry = GetSelectedScheduleEntry();
            if (entry is null || _currentSchedule?.Status != "draft") return;
            lockMenu.Items[0].Text = entry.IsManualAnchor ? "Fixar como bloqueio administrativo" : "Bloquear célula";
            lockMenu.Items[1].Text = entry.IsManualAnchor ? "Liberar edição manual" : "Desbloquear célula";
            lockMenu.Items[0].Enabled = !entry.IsLocked;
            lockMenu.Items[1].Enabled = entry.IsLocked || entry.IsManualAnchor;
            shiftMenu.DropDownItems.Clear();
            shiftMenu.Enabled = !entry.IsLocked && !entry.IsManualAnchor && entry.Status == "work";
            if (shiftMenu.Enabled)
            {
                var entryDate = DateOnly.ParseExact(entry.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
                var choices = GetConfiguredShiftChoicesForDate(entryDate);
                if (choices.Count == 0)
                {
                    shiftMenu.Enabled = false;
                    shiftMenu.Text = "Sem turnos configurados nesta data";
                }
                else
                {
                    shiftMenu.Text = "Alterar turno desta data…";
                    foreach (var choice in choices)
                    {
                        var shiftItem = new ToolStripMenuItem(choice.Name) { Tag = choice.Id, Checked = choice.Id == entry.ShiftId };
                        shiftItem.Click += async (_, _) => await RunGuardedAsync(async () =>
                        {
                            if (_currentSchedule?.Status != "draft" || entry.IsLocked || entry.IsManualAnchor || string.IsNullOrWhiteSpace(choice.Id)) return;
                            await RequiredApi().UpdateEntryAsync(_currentSchedule.Id, entry.Id, "work", choice.Id);
                            await LoadScheduleAsync(_currentSchedule.Id);
                        });
                        shiftMenu.DropDownItems.Add(shiftItem);
                    }
                }
            }
            else shiftMenu.Text = "Alterar turno desta data…";
            lockMenu.Show(_scheduleGrid, _scheduleGrid.PointToClient(Cursor.Position));
        };

        var detailsSplitter = new Splitter { Dock = DockStyle.Bottom, Height = 5, BackColor = Color.FromArgb(210, 215, 225), Cursor = Cursors.HSplit, MinExtra = 100, MinSize = 80 };
        page.Controls.Add(scheduleDetails);
        page.Controls.Add(detailsSplitter);
        page.Controls.Add(scheduleGridHost);
        page.Controls.Add(toolbar);
        SetScheduleActions("closed");
    }

    private async Task ReloadDepartmentsAsync()
    {
        _departments = await RequiredApi().GetDepartmentsAsync();
        if (_departmentGrid.Columns.Count > 0)
        {
            _departmentGrid.Rows.Clear();
            foreach (var department in _departments)
            {
                var row = _departmentGrid.Rows[_departmentGrid.Rows.Add(department.Name,
                    department.ContractWeeklyMinutes is { } minutes ? FormatWeeklyMinutes(minutes) : "Herdada do padrão",
                    department.Active ? "Ativo" : "Inativo")];
                row.Tag = department;
            }
        }
        UpdateDepartmentChoices();
    }

    private void UpdateDepartmentChoices()
    {
        var active = _departments.Where(department => department.Active).Select(department => new DepartmentChoice(department.Id, department.Name)).ToList();
        _employeeDepartment.DataSource = active.ToList();
        _employeeDepartment.DisplayMember = nameof(DepartmentChoice.Name);
        _scheduleDepartment.DataSource = new List<DepartmentChoice> { new(null, "Todos os setores") }.Concat(active).ToList();
        _scheduleDepartment.DisplayMember = nameof(DepartmentChoice.Name);
        UpdateStaffingDepartmentChoices();
    }

    private DataGridView CreateEmployeeGrid()
    {
        var grid = CreateGrid();
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "Colaborador", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, SortMode = DataGridViewColumnSortMode.Automatic });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "department", HeaderText = "Setor", Width = 220, SortMode = DataGridViewColumnSortMode.Automatic });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "weekly", HeaderText = "Jornada/semana", Width = 150, SortMode = DataGridViewColumnSortMode.Automatic });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "group", HeaderText = "Grupo", Width = 180, SortMode = DataGridViewColumnSortMode.Automatic });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "subgroup", HeaderText = "Subgrupo", Width = 180, SortMode = DataGridViewColumnSortMode.Automatic });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "employmentStart", HeaderText = "Admissão", Width = 115, SortMode = DataGridViewColumnSortMode.Automatic });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "employmentEnd", HeaderText = "Desligamento", Width = 125, SortMode = DataGridViewColumnSortMode.Automatic });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "active", HeaderText = "Situação", Width = 140, SortMode = DataGridViewColumnSortMode.Automatic });
        grid.SortCompare += (_, e) =>
        {
            if (e.Column.Name != "weekly") return;
            var left = grid.Rows[e.RowIndex1].Tag as EmployeeDto;
            var right = grid.Rows[e.RowIndex2].Tag as EmployeeDto;
            if (left is not null && right is not null)
            {
                e.SortResult = left.WeeklyMinutes.CompareTo(right.WeeklyMinutes);
                e.Handled = true;
            }
        };
        return grid;
    }

    private static DateTimePicker OptionalDatePicker(string? isoDate = null)
    {
        var picker = new DateTimePicker
        {
            Format = DateTimePickerFormat.Short,
            ShowCheckBox = true,
            Checked = false,
            Width = 140,
            Value = DateTime.Today
        };
        if (DateOnly.TryParseExact(isoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            picker.Value = parsed.ToDateTime(TimeOnly.MinValue);
            picker.Checked = true;
        }
        return picker;
    }

    private static string? FormatOptionalDate(DateTimePicker picker) =>
        picker.Checked ? picker.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null;

    private static string FormatOptionalDate(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date.ToString("dd/MM/yyyy", CultureInfo.GetCultureInfo("pt-BR"))
            : "—";

    private static void ValidateEmploymentDates(DateTimePicker start, DateTimePicker end)
    {
        if (start.Checked && end.Checked && end.Value.Date < start.Value.Date)
            throw new InvalidOperationException("A data de desligamento não pode ser anterior à data de admissão.");
    }

    private async Task ReloadEmployeesAsync()
    {
        _employees = await RequiredApi().GetEmployeesAsync();
        if (_employeeGrid.Columns.Count == 0) return;
        var groups = await RequiredApi().GetGroupsAsync();
        var groupsById = groups.ToDictionary(item => item.Id, item => item.Name, StringComparer.Ordinal);
        var subgroupsById = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var group in groups.Where(item => _employees.Any(employee => employee.GroupId == item.Id)))
        {
            foreach (var subgroup in await RequiredApi().GetSubgroupsAsync(group.Id))
                subgroupsById[subgroup.Id] = subgroup.Name;
        }
        _employeeGroupNames = groupsById;
        _employeeSubgroupNames = subgroupsById;
        var selectedDepartment = _employeeDepartmentFilter.SelectedItem as string;
        var departmentNames = _employees.Select(employee => employee.DepartmentName ?? "Sem setor")
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .OrderBy(value => value, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
        _updatingEmployeeFilters = true;
        try
        {
            _employeeDepartmentFilter.Items.Clear();
            _employeeDepartmentFilter.Items.Add("Todos os setores");
            _employeeDepartmentFilter.Items.AddRange(departmentNames);
            _employeeDepartmentFilter.SelectedItem = selectedDepartment is not null && _employeeDepartmentFilter.Items.Contains(selectedDepartment)
                ? selectedDepartment
                : "Todos os setores";
        }
        finally { _updatingEmployeeFilters = false; }
        PopulateEmployeeGrid();
    }

    private void PopulateEmployeeGrid()
    {
        _employeeGrid.Rows.Clear();
        var nameFilter = _employeeSearch.Text.Trim();
        var departmentFilter = _employeeDepartmentFilter.SelectedItem as string;
        var showActive = _employeeViews.SelectedIndex == 0;
        foreach (var employee in _employees)
        {
            if (employee.Active != showActive) continue;
            var groupName = employee.GroupId is null ? "Sem grupo" : _employeeGroupNames.GetValueOrDefault(employee.GroupId, "Grupo indisponível");
            var subgroupName = employee.SubgroupId is null ? "Sem subgrupo" : _employeeSubgroupNames.GetValueOrDefault(employee.SubgroupId, "Subgrupo indisponível");
            var employeeDepartment = employee.DepartmentName ?? "Sem setor";
            var matchesSearch = nameFilter.Length == 0 || employee.Name.Contains(nameFilter, StringComparison.CurrentCultureIgnoreCase)
                || employeeDepartment.Contains(nameFilter, StringComparison.CurrentCultureIgnoreCase)
                || groupName.Contains(nameFilter, StringComparison.CurrentCultureIgnoreCase)
                || subgroupName.Contains(nameFilter, StringComparison.CurrentCultureIgnoreCase);
            var matchesDepartment = string.IsNullOrEmpty(departmentFilter) || departmentFilter == "Todos os setores" || employeeDepartment.Equals(departmentFilter, StringComparison.CurrentCultureIgnoreCase);
            if (!matchesSearch || !matchesDepartment) continue;
            var rowIndex = _employeeGrid.Rows.Add(employee.Name, employeeDepartment, FormatWeeklyMinutes(employee.WeeklyMinutes), groupName, subgroupName,
                FormatOptionalDate(employee.EmploymentStartDate), FormatOptionalDate(employee.EmploymentEndDate), employee.Active ? "Ativo" : "Inativo");
            _employeeGrid.Rows[rowIndex].Tag = employee;
        }
    }

    private void EmployeeDepartmentFilter_SelectedIndexChanged(object? sender, EventArgs e) => ApplyEmployeeTableFilters();

    private void ApplyEmployeeTableFilters()
    {
        if (_updatingEmployeeFilters || _employeeGrid.Columns.Count == 0) return;
        if (IsHandleCreated && InvokeRequired)
        {
            BeginInvoke(new Action(ApplyEmployeeTableFilters));
            return;
        }
        PopulateEmployeeGrid();
    }

    private async Task EditSelectedDepartmentAsync()
    {
        if (_departmentGrid.CurrentRow?.Tag is not DepartmentDto selected) return;
        using var dialog = CreateEditDialog("Editar setor", out var fields);
        var name = new TextBox { Dock = DockStyle.Fill, Text = selected.Name, MaxLength = 100 };
        var inheritContract = new CheckBox { Text = "Herdar do padrão", AutoSize = true, Checked = selected.ContractWeeklyMinutes is null };
        var contractHours = new NumericUpDown { Dock = DockStyle.Left, Minimum = 0.25m, Maximum = 168, Value = Math.Clamp((selected.ContractWeeklyMinutes ?? 2520) / 60m, 0.25m, 168m), Increment = 0.25m, DecimalPlaces = 2, Enabled = selected.ContractWeeklyMinutes is not null };
        inheritContract.CheckedChanged += (_, _) => contractHours.Enabled = !inheritContract.Checked;
        AddEditorField(fields, 1, "Nome", name);
        AddEditorField(fields, 2, "Jornada semanal (horas)", contractHours);
        AddEditorField(fields, 3, "Herança", inheritContract);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        int? contractMinutes = inheritContract.Checked ? null : decimal.ToInt32(decimal.Round(contractHours.Value * 60m, 0, MidpointRounding.AwayFromZero));
        await RequiredApi().UpdateDepartmentAsync(selected.Id, name.Text.Trim(), selected.Active, contractMinutes);
        await ReloadDepartmentsAsync();
        await ReloadEmployeesAsync();
    }

    private async Task EditSelectedEmployeeAsync()
    {
        if (_employeeGrid.CurrentRow?.Tag is not EmployeeDto selected) return;
        using var dialog = CreateEditDialog("Editar colaborador", out var fields);
        var name = new TextBox { Dock = DockStyle.Fill, Text = selected.Name, MaxLength = 160 };
        var hours = new NumericUpDown { Dock = DockStyle.Left, Minimum = 0, Maximum = 168, Value = Math.Clamp(selected.WeeklyMinutes / 60m, 0m, 168m), Width = 180, Increment = 0.25m, DecimalPlaces = 2, ThousandsSeparator = true };
        var individualContract = new CheckBox { Text = "Usar jornada contratual individual (desmarcado herda grupo/setor/padrão)", Checked = selected.ContractWeeklyMinutes is not null, AutoSize = true };
        var contractHours = new NumericUpDown { Dock = DockStyle.Left, Minimum = 0.25m, Maximum = 168, Value = Math.Clamp((selected.ContractWeeklyMinutes ?? selected.WeeklyMinutes) / 60m, 0.25m, 168m), Width = 180, Increment = 0.25m, DecimalPlaces = 2, ThousandsSeparator = true, Enabled = selected.ContractWeeklyMinutes is not null };
        individualContract.CheckedChanged += (_, _) => contractHours.Enabled = individualContract.Checked;
        var employmentStart = OptionalDatePicker(selected.EmploymentStartDate);
        var employmentEnd = OptionalDatePicker(selected.EmploymentEndDate);
        var departments = new List<DepartmentChoice> { new(null, "Sem setor") };
        departments.AddRange(_departments.Where(item => item.Active || item.Id == selected.DepartmentId).Select(item => new DepartmentChoice(item.Id, item.Name)));
        var department = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, DataSource = departments, DisplayMember = nameof(DepartmentChoice.Name) };
        department.SelectedItem = departments.FirstOrDefault(item => item.Id == selected.DepartmentId) ?? departments[0];
        var group = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        var subgroup = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        var loadingAssignments = false;
        Task assignmentReload = Task.CompletedTask;
        async Task LoadSubgroupsAsync(string? groupId, string? subgroupId = null)
        {
            var choices = new List<SubgroupChoice> { new(null, "Sem subgrupo") };
            if (!string.IsNullOrWhiteSpace(groupId)) choices.AddRange((await RequiredApi().GetSubgroupsAsync(groupId)).Select(item => new SubgroupChoice(item.Id, item.Name)));
            subgroup.DataSource = choices;
            subgroup.DisplayMember = nameof(SubgroupChoice.Name);
            subgroup.SelectedItem = choices.FirstOrDefault(item => item.Id == subgroupId) ?? choices[0];
            subgroup.Enabled = !string.IsNullOrWhiteSpace(groupId);
        }
        async Task LoadGroupsAsync(string? departmentId, string? groupId = null, string? subgroupId = null)
        {
            loadingAssignments = true;
            try
            {
                var choices = new List<GroupChoice> { new(null, "Sem grupo") };
                if (!string.IsNullOrWhiteSpace(departmentId)) choices.AddRange((await RequiredApi().GetGroupsAsync(departmentId)).Select(item => new GroupChoice(item.Id, item.Name)));
                group.DataSource = choices;
                group.DisplayMember = nameof(GroupChoice.Name);
                group.SelectedItem = choices.FirstOrDefault(item => item.Id == groupId) ?? choices[0];
                await LoadSubgroupsAsync((group.SelectedItem as GroupChoice)?.Id, subgroupId);
            }
            finally { loadingAssignments = false; }
        }
        await LoadGroupsAsync(selected.DepartmentId, selected.GroupId, selected.SubgroupId);
        group.SelectedValueChanged += (_, _) =>
        {
            if (!loadingAssignments) assignmentReload = LoadSubgroupsAsync((group.SelectedItem as GroupChoice)?.Id);
        };
        department.SelectedValueChanged += (_, _) =>
        {
            if (!loadingAssignments) assignmentReload = LoadGroupsAsync((department.SelectedItem as DepartmentChoice)?.Id);
        };
        AddEditorField(fields, 1, "Nome", name);
        AddEditorField(fields, 2, "Setor", department);
        AddEditorField(fields, 3, "Horas por semana", hours);
        AddEditorField(fields, 4, "Grupo", group);
        AddEditorField(fields, 5, "Subgrupo", subgroup);
        AddEditorField(fields, 6, "Jornada própria", individualContract);
        AddEditorField(fields, 7, "Horas contratuais/semana", contractHours);
        AddEditorField(fields, 8, "Data de admissão", employmentStart);
        AddEditorField(fields, 9, "Data de desligamento", employmentEnd);
        var saveButton = dialog.Controls.OfType<TableLayoutPanel>().SelectMany(control => control.Controls.OfType<FlowLayoutPanel>()).SelectMany(panel => panel.Controls.OfType<Button>()).First(button => button.Text == "Salvar alterações");
        saveButton.DialogResult = DialogResult.None;
        saveButton.Click += async (_, _) =>
        {
            saveButton.Enabled = false;
            try
            {
                await assignmentReload;
                dialog.DialogResult = DialogResult.OK;
            }
            catch (Exception exception)
            {
                MessageBox.Show(dialog, exception.Message, "Não foi possível carregar setor/grupo", MessageBoxButtons.OK, MessageBoxIcon.Error);
                saveButton.Enabled = true;
            }
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        ValidateEmploymentDates(employmentStart, employmentEnd);
        var selectedDepartment = department.SelectedItem as DepartmentChoice;
        var updated = await RequiredApi().UpdateEmployeeAsync(selected with
        {
            Name = name.Text.Trim(),
            DepartmentId = selectedDepartment?.Id,
            WeeklyMinutes = individualContract.Checked
                ? decimal.ToInt32(decimal.Round(contractHours.Value * 60m, 0, MidpointRounding.AwayFromZero))
                : decimal.ToInt32(decimal.Round(hours.Value * 60m, 0, MidpointRounding.AwayFromZero)),
            ContractWeeklyMinutes = individualContract.Checked ? decimal.ToInt32(decimal.Round(contractHours.Value * 60m, 0, MidpointRounding.AwayFromZero)) : null,
            EmploymentStartDate = FormatOptionalDate(employmentStart),
            EmploymentEndDate = FormatOptionalDate(employmentEnd),
            GroupId = (group.SelectedItem as GroupChoice)?.Id,
            SubgroupId = (subgroup.SelectedItem as SubgroupChoice)?.Id
        }, selected.Active);
        if (updated.Id != selected.Id) throw new InvalidOperationException("A API não confirmou a atualização do colaborador.");
        await ReloadEmployeesAsync();
        await ReloadSchedulesAsync(_currentSchedule?.Id);
    }

    private async Task ManageSelectedEmployeeHoursExceptionsAsync()
    {
        if (_employeeGrid.CurrentRow?.Tag is not EmployeeDto employee)
        {
            _footer.Text = "Selecione um colaborador na área de ativos ou inativos antes de editar a jornada por data.";
            return;
        }

        using var dialog = new Form
        {
            Text = $"Jornada contratual por data — {employee.Name}",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.Sizable,
            MinimizeBox = false,
            MaximizeBox = true,
            ClientSize = new Size(760, 480),
            MinimumSize = new Size(640, 400),
            BackColor = Canvas,
            Font = Font
        };
        var grid = CreateGrid();
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "date", HeaderText = "Data", Width = 180 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "weekly", HeaderText = "Jornada contratual semanal", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        var tools = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, Padding = new Padding(6, 4, 0, 6), BackColor = Canvas };
        var add = PrimaryButton("Adicionar data");
        var edit = SecondaryButton("Editar horas");
        var remove = SecondaryButton("Excluir exceção");
        var note = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 55,
            Padding = new Padding(8),
            ForeColor = Navy,
            Text = "A exceção altera a jornada contratual usada na estimativa para a data escolhida. Ela não altera o turno congelado na escala publicada ou em rascunho.",
            AccessibleName = "Limite da exceção de jornada por data"
        };
        tools.Controls.AddRange([add, edit, remove]);
        dialog.Controls.Add(grid);
        dialog.Controls.Add(note);
        dialog.Controls.Add(tools);

        async Task ReloadAsync()
        {
            grid.Rows.Clear();
            foreach (var item in await RequiredApi().GetEmployeeHoursExceptionsAsync(employee.Id))
            {
                var row = grid.Rows[grid.Rows.Add(FormatOptionalDate(item.Date), FormatWeeklyMinutes(item.WeeklyMinutes))];
                row.Tag = item;
            }
        }

        async Task SaveAsync(EmployeeHoursExceptionDto? existing)
        {
            if (!TryEditEmployeeHoursException(existing, out var date, out var weeklyMinutes)) return;
            if (existing is null && grid.Rows.Cast<DataGridViewRow>().Any(row => (row.Tag as EmployeeHoursExceptionDto)?.Date == date))
                throw new InvalidOperationException("Já existe uma exceção para essa data. Selecione-a em Editar horas para alterá-la.");
            await RequiredApi().SaveEmployeeHoursExceptionAsync(employee.Id, date, weeklyMinutes);
            await ReloadAsync();
        }

        add.Click += async (_, _) =>
        {
            try { await SaveAsync(null); }
            catch (Exception exception) { ShowError("Não foi possível salvar a exceção de jornada: " + exception.Message); }
        };
        edit.Click += async (_, _) =>
        {
            if (grid.CurrentRow?.Tag is not EmployeeHoursExceptionDto current)
            {
                _footer.Text = "Selecione uma data existente para alterar as horas.";
                return;
            }
            try { await SaveAsync(current); }
            catch (Exception exception) { ShowError("Não foi possível editar a exceção de jornada: " + exception.Message); }
        };
        remove.Click += async (_, _) =>
        {
            if (grid.CurrentRow?.Tag is not EmployeeHoursExceptionDto current)
            {
                _footer.Text = "Selecione uma exceção de jornada para excluí-la.";
                return;
            }
            if (MessageBox.Show(dialog, $"Excluir a jornada excepcional de {employee.Name} em {FormatOptionalDate(current.Date)}?", "Confirmar exclusão", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try
            {
                await RequiredApi().DeleteEmployeeHoursExceptionAsync(employee.Id, current.Date);
                await ReloadAsync();
            }
            catch (Exception exception) { ShowError("Não foi possível excluir a exceção de jornada: " + exception.Message); }
        };

        await ReloadAsync();
        dialog.ShowDialog(this);
    }

    private bool TryEditEmployeeHoursException(EmployeeHoursExceptionDto? existing, out string date, out int weeklyMinutes)
    {
        var dateInput = OptionalDatePicker(existing?.Date);
        dateInput.Enabled = existing is null;
        var hours = new NumericUpDown
        {
            Minimum = 0.25m,
            Maximum = 168,
            Increment = 0.25m,
            DecimalPlaces = 2,
            Width = 180,
            Value = Math.Clamp((existing?.WeeklyMinutes ?? 2520) / 60m, 0.25m, 168m)
        };
        var accepted = ShowFieldsDialog(existing is null ? "Nova jornada para uma data" : "Editar jornada da data", [
            ("Data (AAAA-MM-DD)", dateInput),
            ("Jornada semanal para a estimativa (horas)", hours)
        ]);
        date = string.Empty;
        weeklyMinutes = 0;
        if (!accepted) return false;
        if (existing is null && !dateInput.Checked)
        {
            ShowError("Escolha a data da exceção de jornada.");
            return false;
        }
        date = existing?.Date ?? dateInput.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        weeklyMinutes = decimal.ToInt32(decimal.Round(hours.Value * 60m, 0, MidpointRounding.AwayFromZero));
        return true;
    }

    private Form CreateEditDialog(string title, out TableLayoutPanel fields)
    {
        var dialog = new Form
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(560, 440),
            BackColor = Color.White,
            Font = Font
        };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 2, RowCount = 7, BackColor = Color.White };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var heading = TitleLabel(title);
        heading.Font = new Font("Segoe UI", 15, FontStyle.Bold);
        layout.Controls.Add(heading, 0, 0);
        layout.SetColumnSpan(heading, 2);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var save = PrimaryButton("Salvar alterações");
        var cancel = SecondaryButton("Cancelar");
        save.DialogResult = DialogResult.OK;
        cancel.DialogResult = DialogResult.Cancel;
        actions.Controls.Add(save);
        actions.Controls.Add(cancel);
        layout.Controls.Add(actions, 0, 6);
        layout.SetColumnSpan(actions, 2);
        dialog.AcceptButton = save;
        dialog.CancelButton = cancel;
        dialog.Controls.Add(layout);
        fields = layout;
        return dialog;
    }

    private static void AddEditorField(TableLayoutPanel table, int row, string label, Control control)
    {
        table.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Navy }, 0, row);
        control.Margin = new Padding(4, 7, 4, 7);
        table.Controls.Add(control, 1, row);
    }

    private static string FormatWeeklyMinutes(int minutes) => $"{minutes / 60}h{minutes % 60:D2}";

    private async Task ReloadSchedulesAsync(string? selectId = null)
    {
        _schedules = await RequiredApi().GetSchedulesAsync();
        var options = _schedules.Select(schedule => new ScheduleChoice(schedule)).ToList();
        _schedulePicker.DataSource = options;
        _schedulePicker.DisplayMember = nameof(ScheduleChoice.Label);
        if (selectId is not null)
        {
            var match = options.FirstOrDefault(option => option.Schedule.Id == selectId);
            if (match is not null) _schedulePicker.SelectedItem = match;
            await LoadScheduleAsync(selectId);
            _footer.Text = _currentSchedule?.Status == "published"
                ? "Escala publicada aberta somente para consulta. Para editar, use Restaurar como rascunho; a publicação original permanece intacta."
                : "Escala carregada na grade.";
        }
        else if (options.Count > 0)
        {
            SelectScheduleForNewFilters();
            _currentSchedule = null;
            _schedulePreviewBanner.Visible = false;
            _scheduleGrid.Rows.Clear();
            _scheduleGrid.Columns.Clear();
            _scheduleGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "employee", HeaderText = "COLABORADOR", Frozen = true, Width = 220, SortMode = DataGridViewColumnSortMode.NotSortable });
            _calendarGrid.Rows.Clear();
            _calendarGrid.Columns.Clear();
            _validationErrors.Text = "Selecione e abra uma escala para exibir erros.";
            _validationWarnings.Text = "Os avisos aparecerão após abrir a escala.";
            _structureSummary.Text = "A estrutura 5×2 será apresentada após abrir a escala.";
            _coverageSummary.Text = "A cobertura e as regras serão apresentadas após abrir a escala.";
            ClearScheduleDetails("Selecione e abra uma escala para consultar os dados.");
            SetScheduleActions("closed");
        }
        else
        {
            _currentSchedule = null;
            _schedulePreviewBanner.Visible = false;
            _scheduleGrid.Rows.Clear();
            _scheduleGrid.Columns.Clear();
            _scheduleGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "employee", HeaderText = "COLABORADOR", Frozen = true, Width = 220 });
            _validationErrors.Text = "Ainda não há escala para validar.";
            _validationWarnings.Text = "Nenhum aviso disponível.";
            _structureSummary.Text = "Gere um rascunho para avaliar a estrutura 5×2.";
            _coverageSummary.Text = "A cobertura será avaliada junto com a escala.";
            ClearScheduleDetails("Gere ou abra uma escala para consultar os dados.");
            SetScheduleActions("closed");
        }
    }

    private ScheduleSummaryDto? FindSchedule(int year, int month, string? departmentId, string status) =>
        _schedules.Where(schedule => schedule.Year == year && schedule.Month == month
                && schedule.DepartmentId == departmentId && schedule.Status == status)
            .OrderByDescending(schedule => schedule.CreatedAt, StringComparer.Ordinal)
            .FirstOrDefault();

    private void SelectScheduleForNewFilters()
    {
        if (_schedulePicker.DataSource is not IEnumerable<ScheduleChoice> options
            || _monthPicker.SelectedIndex < 0)
            return;

        var year = (int)_yearPicker.Value;
        var month = _monthPicker.SelectedIndex + 1;
        var departmentId = (_scheduleDepartment.SelectedItem as DepartmentChoice)?.Id;
        var matching = options
            .Where(option => option.Schedule.Year == year && option.Schedule.Month == month && option.Schedule.DepartmentId == departmentId)
            .OrderBy(option => option.Schedule.Status switch { "draft" => 0, "published" => 1, _ => 2 })
            .ThenByDescending(option => option.Schedule.CreatedAt, StringComparer.Ordinal)
            .FirstOrDefault();

        if (matching is null)
        {
            _schedulePicker.SelectedIndex = -1;
            _footer.Text = $"Nenhuma escala existente em {year:D4}-{month:D2} para o setor selecionado. O histórico completo continua disponível em Existentes.";
            return;
        }

        _schedulePicker.SelectedItem = matching;
        _footer.Text = matching.Schedule.Status switch
        {
            "draft" => $"Há um rascunho em {year:D4}-{month:D2}. Selecione Abrir escala para continuar a edição.",
            "published" => $"Há uma escala publicada em {year:D4}-{month:D2}. Para editar, abra-a e use Restaurar como rascunho; a publicação original não será alterada.",
            _ => $"Há uma escala encerrada em {year:D4}-{month:D2}. Gere uma nova variação para criar outro rascunho."
        };
    }

    private async Task LoadScheduleAsync(string id)
    {
        _currentSchedule = await RequiredApi().GetScheduleAsync(id);
        try
        {
            var holidays = await RequiredApi().GetScheduleHolidaysAsync(id);
            var dict = new Dictionary<DateOnly, string>();
            foreach (var h in holidays)
                if (DateOnly.TryParse(h.Date, out var d))
                    dict[d] = h.Name ?? h.Kind ?? string.Empty;
            _holidayDates = dict;
        }
        catch { _holidayDates = new Dictionary<DateOnly, string>(); }
        RenderSchedule(_currentSchedule);
        SetScheduleActions(_currentSchedule.Status);
        await RefreshScheduleDetailsAsync(id);
    }

    private async Task ResolveScheduleConflictsAsync()
    {
        if (_currentSchedule is not { Status: "draft" } source)
        {
            _footer.Text = "Abra um rascunho aberto para verificar e resolver conflitos.";
            return;
        }

        _footer.Text = "Verificando conflitos conforme as regras configuradas…";
        var api = RequiredApi();
        var sourceValidation = await api.ValidateScheduleAsync(source.Id);
        await RefreshScheduleDetailsAsync(source.Id, sourceValidation);
        var conflicts = sourceValidation.Issues.Where(issue => issue.Severity == "error").ToArray();
        if (conflicts.Length == 0)
        {
            _footer.Text = "Resolução de conflitos concluída: nenhum conflito obrigatório encontrado; nenhuma nova escala foi criada.";
            MessageBox.Show(this, "A escala não tem conflitos obrigatórios com as regras atuais. Nenhuma nova escala foi criada.", "Resolução de conflitos", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var conflictSummary = string.Join(Environment.NewLine, conflicts.Take(12).Select(issue => FormatValidationIssue(issue).Text));
        if (conflicts.Length > 12) conflictSummary += $"{Environment.NewLine}… e mais {conflicts.Length - 12} conflito(s). Consulte os painéis de validação abaixo do calendário.";
        var confirmText = $"Foram encontrados {conflicts.Length} conflito(s) obrigatório(s):\r\n\r\n{conflictSummary}\r\n\r\nO MultiScala tentará recalcular as células não ancoradas e criará um rascunho separado. Edições manuais e bloqueios serão preservados; a escala atual não será alterada nem publicada. Deseja continuar?";
        if (MessageBox.Show(this, confirmText, "RESOLUÇÃO DE CONFLITOS", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            _footer.Text = "Resolução cancelada. A escala atual e seus conflitos permanecem inalterados.";
            return;
        }

        ScheduleDto proposal;
        try
        {
            _footer.Text = "Recalculando a escala sem alterar a origem…";
            proposal = await api.GenerateProposalAsync(source.Id, Math.Max(0, _patternPicker.SelectedIndex));
        }
        catch (ApiException exception)
        {
            _footer.Text = "Não foi encontrada uma proposta compatível; nenhuma escala parcial foi criada e a origem permanece intacta.";
            var msg = exception.Message ?? string.Empty;
            if (msg.Contains("não possui horário configurado", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("turno", StringComparison.OrdinalIgnoreCase))
            {
                ShowScheduleRulesErrorDialog(msg, conflictSummary);
            }
            else
            {
                var detail = $"Não foi possível resolver todos os conflitos sem violar as regras configuradas. Nenhuma proposta parcial foi criada.\r\n\r\nDiagnóstico do motor:\r\n{exception.Message}\r\n\r\nConflitos encontrados na escala atual:\r\n{conflictSummary}";
                MessageBox.Show(this, detail, "Resolução de conflitos indisponível", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return;
        }

        var proposalValidation = await api.ValidateScheduleAsync(proposal.Id);
        var changes = BuildProposalDiff(source, proposal);
        var candidateIssues = proposalValidation.Issues.Where(issue => issue.Severity == "error").ToArray();
        var reviewText = new List<string>
        {
            $"Conflitos na origem: {conflicts.Length}",
            $"Rascunho proposto: {proposal.Year:D4}-{proposal.Month:D2} · {proposal.DepartmentName ?? "sem setor"}",
            $"Resultado da validação: {(proposalValidation.IsValid ? "sem erros obrigatórios" : $"{candidateIssues.Length} erro(s) ainda permanecem")}",
            $"Células alteradas em relação à origem: {changes.Count}",
            "A escala original continua intacta. A proposta não foi publicada.",
            "",
            "CONFLITOS ENCONTRADOS NA ORIGEM",
            conflictSummary,
            "",
            "ALTERAÇÕES DA PROPOSTA"
        };
        reviewText.AddRange(changes.Take(120));
        if (changes.Count > 120) reviewText.Add($"… e mais {changes.Count - 120} alteração(ões).");
        if (changes.Count == 0) reviewText.Add("O motor não alterou nenhuma célula.");
        if (candidateIssues.Length > 0)
        {
            reviewText.AddRange(["", "CONFLITOS QUE AINDA PERMANECEM NA PROPOSTA"]);
            reviewText.AddRange(candidateIssues.Take(30).Select(issue => FormatValidationIssue(issue).Text));
            if (candidateIssues.Length > 30) reviewText.Add($"… e mais {candidateIssues.Length - 30} conflito(s).");
        }

        var openProposal = ShowProposalResolutionReview(string.Join(Environment.NewLine, reviewText), proposalValidation.IsValid);
        if (!openProposal)
        {
            _footer.Text = $"Proposta criada como rascunho separado ({proposal.Id}), mas não aberta. A origem permanece intacta; revise-a na lista Existentes.";
            return;
        }

        await ReloadSchedulesAsync(proposal.Id);
        _footer.Text = proposalValidation.IsValid
            ? $"Proposta de resolução aberta como rascunho válido. A origem {source.Id} foi preservada; revise antes de publicar."
            : $"Proposta aberta para revisão manual; ainda existem {candidateIssues.Length} conflito(s). A origem {source.Id} permanece intacta e nada foi publicado.";
    }

    private static List<string> BuildProposalDiff(ScheduleDto source, ScheduleDto proposal)
    {
        var sourceEntries = source.Entries.ToDictionary(entry => (entry.EmployeeId, entry.Date));
        var proposalEntries = proposal.Entries.ToDictionary(entry => (entry.EmployeeId, entry.Date));
        var differences = new List<string>();
        foreach (var key in sourceEntries.Keys.Union(proposalEntries.Keys).OrderBy(key => key.Date, StringComparer.Ordinal).ThenBy(key => key.EmployeeId, StringComparer.Ordinal))
        {
            sourceEntries.TryGetValue(key, out var before);
            proposalEntries.TryGetValue(key, out var after);
            if (before is null || after is null || (before.Status == after.Status && before.ShiftId == after.ShiftId)) continue;
            var beforeLabel = before.Status == "off" ? "Folga" : $"Trabalho ({before.ShiftId})";
            var afterLabel = after.Status == "off" ? "Folga" : $"Trabalho ({after.ShiftId})";
            var date = DateOnly.ParseExact(key.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture).ToString("dd/MM/yyyy", CultureInfo.GetCultureInfo("pt-BR"));
            differences.Add($"{date} · {after.EmployeeName}: {beforeLabel} → {afterLabel}");
        }
        return differences;
    }

    private bool ShowProposalResolutionReview(string text, bool proposalIsValid)
    {
        using var dialog = new Form
        {
            Text = "Revisão da resolução de conflitos",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.Sizable,
            MinimizeBox = false,
            MaximizeBox = true,
            MinimumSize = new Size(760, 520),
            Size = new Size(Math.Min(1050, Math.Max(760, Width - 120)), Math.Min(760, Math.Max(520, Height - 100))),
            BackColor = Canvas
        };
        var description = new Label
        {
            Dock = DockStyle.Top,
            Height = 48,
            Padding = new Padding(12, 10, 12, 4),
            Text = proposalIsValid
                ? "A proposta foi verificada. Confira os conflitos encontrados e cada mudança antes de continuar."
                : "A proposta ainda contém conflitos. Você pode abri-la para revisão manual; ela não poderá ser publicada enquanto inválida.",
            ForeColor = Navy
        };
        var details = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            Font = new Font("Consolas", 9.5f),
            BackColor = Color.White,
            Text = text
        };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 54,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(8),
            BackColor = Canvas
        };
        var open = PrimaryButton("Abrir proposta");
        var keep = SecondaryButton("Manter escala atual");
        open.DialogResult = DialogResult.OK;
        keep.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(open);
        buttons.Controls.Add(keep);
        dialog.Controls.Add(details);
        dialog.Controls.Add(description);
        dialog.Controls.Add(buttons);
        dialog.AcceptButton = open;
        dialog.CancelButton = keep;
        return dialog.ShowDialog(this) == DialogResult.OK;
    }

    private void ShowScheduleRulesErrorDialog(string errorMessage, string conflictSummary)
    {
        using var dialog = new Form
        {
            Text = "Configuração de horários incompleta",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            Width = 580,
            Height = 310,
            BackColor = Canvas
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 3,
            ColumnCount = 1,
            Padding = new Padding(16, 12, 16, 8)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var lblError = new Label
        {
            Text = errorMessage,
            Dock = DockStyle.Fill,
            AutoSize = true,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(176, 36, 43),
            Padding = new Padding(0, 0, 0, 6)
        };
        var lblExplanation = new Label
        {
            Text = "O motor de escalonamento não conseguiu gerar uma proposta porque um ou mais colaboradores não possui turno de trabalho configurado para o período. Acesse as Regras de escala (folgas) e verifique se todos os colaboradores têm horários e turnos atribuídos para os dias da semana necessários.",
            Dock = DockStyle.Fill,
            AutoSize = true,
            Font = new Font("Segoe UI", 9f),
            Padding = new Padding(0, 0, 0, 10)
        };
        var btnPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Padding = new Padding(0, 4, 0, 0)
        };
        var btnClose = SecondaryButton("Fechar");
        btnClose.DialogResult = DialogResult.Cancel;
        var btnGoToRules = PrimaryButton("Ir para Regras de escala");
        btnGoToRules.Width = 190;
        btnGoToRules.Click += (_, _) =>
        {
            var rulesTab = _workspaceTabs?.TabPages.Cast<TabPage>().FirstOrDefault(t => t.Text == "Regras de escala (folgas)");
            if (rulesTab != null && _workspaceTabs != null) _workspaceTabs.SelectedTab = rulesTab;
            dialog.Close();
        };
        btnPanel.Controls.Add(btnClose);
        btnPanel.Controls.Add(btnGoToRules);

        layout.Controls.Add(lblError, 0, 0);
        layout.Controls.Add(lblExplanation, 0, 1);
        layout.Controls.Add(btnPanel, 0, 2);
        dialog.Controls.Add(layout);
        dialog.CancelButton = btnClose;
        dialog.ShowDialog(this);
    }

    private ScheduleEntryDto? GetSelectedScheduleEntry() =>
        _scheduleGrid.CurrentCell?.Tag as ScheduleEntryDto;

    private async Task SetSelectedCellLockAsync(bool isLocked)
    {
        if (_currentSchedule is not { Status: "draft" } schedule) return;
        var entry = GetSelectedScheduleEntry();
        if (entry is null) return;
        await RequiredApi().SetEntryLockAsync(schedule.Id, entry.Id, isLocked);
        await LoadScheduleAsync(schedule.Id);
        _footer.Text = isLocked
            ? "Valor fixado como bloqueio administrativo; será preservado como exceção explícita nas propostas."
            : "Âncora/bloqueio removido; a próxima proposta poderá recalcular esta célula.";
    }

    private void RenderSchedule(ScheduleDto schedule)
    {
        _schedulePreviewBanner.Visible = schedule.Status == "draft";
        _schedulePreviewBanner.Text = schedule.Status == "draft"
            ? $"PRÉ-VISUALIZAÇÃO — ESCALA NÃO PUBLICADA     {schedule.Year:D4}-{schedule.Month:D2} · {schedule.DepartmentName ?? "Todos os setores"}     Esta versão é um rascunho e não está disponível na consulta pública."
            : string.Empty;
        _scheduleGrid.SuspendLayout();
        try
        {
            _scheduleGrid.Rows.Clear();
            _scheduleGrid.Columns.Clear();
            _scheduleGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "employee", HeaderText = "COLABORADOR", Frozen = true, Width = 220, SortMode = DataGridViewColumnSortMode.NotSortable });
            var dateColumns = Enumerable.Range(1, DateTime.DaysInMonth(schedule.Year, schedule.Month)).ToDictionary(day => day, day => new DateOnly(schedule.Year, schedule.Month, day));
            foreach (var (day, date) in dateColumns)
            {
                var weekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
                var sunday = date.DayOfWeek == DayOfWeek.Sunday;
                var weekday = CultureInfo.GetCultureInfo("pt-BR").DateTimeFormat.GetAbbreviatedDayName(date.DayOfWeek).TrimEnd('.');
                var column = new DataGridViewTextBoxColumn
                {
                    Name = $"day{day}",
                    HeaderText = $"{day:D2}{Environment.NewLine}{weekday}",
                    Width = 46,
                    SortMode = DataGridViewColumnSortMode.NotSortable,
                    Tag = date
                };
                column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                column.HeaderCell.Style.WrapMode = DataGridViewTriState.True;
                column.HeaderCell.Style.Padding = new Padding(1);
                if (weekend) column.HeaderCell.Style.BackColor = Color.FromArgb(220, 231, 246);
                if (sunday)
                {
                    column.HeaderCell.Style.BackColor = Color.FromArgb(247, 210, 92);
                    column.HeaderCell.Style.ForeColor = Color.FromArgb(71, 52, 8);
                    column.HeaderCell.Style.Font = new Font(_scheduleGrid.Font, FontStyle.Bold);
                }
                column.ToolTipText = date.ToString("dddd, dd/MM/yyyy", CultureInfo.GetCultureInfo("pt-BR"));
                _scheduleGrid.Columns.Add(column);
            }

            var entriesByEmployee = schedule.Entries.GroupBy(entry => entry.EmployeeId).OrderBy(group => group.First().EmployeeName, StringComparer.CurrentCultureIgnoreCase);
            foreach (var employeeEntries in entriesByEmployee)
            {
                var entries = employeeEntries.ToDictionary(entry => entry.Date, StringComparer.Ordinal);
                var values = new object[dateColumns.Count + 1];
                values[0] = employeeEntries.First().EmployeeName;
                foreach (var (day, date) in dateColumns)
                {
                    var dateText = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    values[day] = entries.TryGetValue(dateText, out var entry)
                        ? entry.Status == "work" ? "Trabalho" : "Folga"
                        : "—";
                }
                var rowIndex = _scheduleGrid.Rows.Add(values);
                _scheduleGrid.Rows[rowIndex].Tag = employeeEntries.Key;
                for (var columnIndex = 1; columnIndex < values.Length; columnIndex++)
                {
                    var cell = _scheduleGrid.Rows[rowIndex].Cells[columnIndex];
                    var date = (DateOnly)_scheduleGrid.Columns[columnIndex].Tag!;
                    var isSunday = date.DayOfWeek == DayOfWeek.Sunday;
                    var dateKey = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    var cellEntry = entries.TryGetValue(dateKey, out var savedEntry) ? savedEntry : null;
                    cell.Tag = cellEntry;
                    cell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    cell.Style.Padding = Padding.Empty;
                    var isOff = cellEntry?.Status == "off";
                    if (cellEntry?.IsLocked == true)
                    {
                        cell.Style.BackColor = Color.FromArgb(214, 218, 231);
                        cell.Style.ForeColor = Color.FromArgb(38, 45, 71);
                        cell.Style.Font = new Font(_scheduleGrid.Font, FontStyle.Bold);
                        cell.ToolTipText = $"BLOQUEIO ADMINISTRATIVO · {(isOff ? "FOLGA" : DescribeWorkShift(cellEntry))} · botão direito para remover a exceção";
                        continue;
                    }
                    if (cellEntry?.IsManualAnchor == true)
                    {
                        cell.Style.BackColor = Color.FromArgb(239, 228, 250);
                        cell.Style.ForeColor = Color.FromArgb(86, 43, 122);
                        cell.Style.Font = new Font(_scheduleGrid.Font, FontStyle.Bold);
                        cell.ToolTipText = $"AJUSTE MANUAL PRESERVADO · {(isOff ? "FOLGA" : DescribeWorkShift(cellEntry))} · botão direito para liberar a âncora";
                        continue;
                    }
                    var alternateRow = rowIndex % 2 == 1;
                    cell.Style.BackColor = (isSunday, isOff, alternateRow) switch
                    {
                        (true, true, false) => Color.FromArgb(255, 232, 158),
                        (true, true, true) => Color.FromArgb(250, 220, 130),
                        (true, false, false) => Color.FromArgb(255, 244, 202),
                        (true, false, true) => Color.FromArgb(255, 236, 180),
                        (false, true, false) => Color.FromArgb(231, 241, 255),
                        (false, true, true) => Color.FromArgb(220, 234, 252),
                        (false, false, false) => Color.FromArgb(234, 246, 238),
                        _ => Color.FromArgb(222, 239, 229)
                    };
                    cell.Style.ForeColor = Color.FromArgb(30, 54, 82);
                    var status = cellEntry?.Status == "off" ? "FOLGA" : cellEntry?.Status == "work" ? DescribeWorkShift(cellEntry) : "ENTRADA AUSENTE";
                    cell.ToolTipText = isSunday ? $"DOMINGO · {status}" : status;
                }
            }
            _scheduleGrid.ClearSelection();
            RenderCalendarSchedule(schedule);
            ApplyScheduleView();
            ApplyScheduleFilter();
        }
        finally { _scheduleGrid.ResumeLayout(); }
    }

    private void ScheduleGrid_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.ColumnIndex < 1 || e.CellBounds.Width < 12 || e.CellBounds.Height < 12)
            return;

        if (e.Graphics is not { } graphics) return;
        var date = _scheduleGrid.Columns[e.ColumnIndex].Tag as DateOnly?;
        var isSunday = date?.DayOfWeek == DayOfWeek.Sunday;
        if (e.RowIndex < 0)
        {
            if (date is { } headerDate && HasScheduleDateValidationMarker(headerDate, out var headerCodes))
            {
                e.Paint(e.CellBounds, DataGridViewPaintParts.All);
                using var headerMarker = new SolidBrush(Color.FromArgb(196, 35, 45));
                graphics.FillRectangle(headerMarker, e.CellBounds.Left + 2, e.CellBounds.Bottom - 4, Math.Max(1, e.CellBounds.Width - 4), 3);
                _scheduleGrid.Columns[e.ColumnIndex].HeaderCell.ToolTipText = $"ERRO · {string.Join(", ", headerCodes)}";
                e.Handled = true;
            }
            return;
        }

        var rowBackground = e.RowIndex % 2 == 0
            ? Color.FromArgb(245, 248, 252)
            : Color.FromArgb(237, 241, 248);
        if (e.CellStyle is { } cellStyle)
        {
            cellStyle.BackColor = rowBackground;
            cellStyle.SelectionBackColor = rowBackground;
        }

        var entry = _scheduleGrid.Rows[e.RowIndex].Cells[e.ColumnIndex].Tag as ScheduleEntryDto;
        var employeeId = _scheduleGrid.Rows[e.RowIndex].Tag as string;
        var cellCodes = Array.Empty<string>();
        var hasCellMarker = date is { } cellDate && employeeId is not null && HasScheduleValidationMarker(employeeId, cellDate, out cellCodes);
        if (entry?.Status is "work" or "off")
        {
            e.PaintBackground(e.CellBounds, true);
            var hasAbbrBadge = entry.Status == "off" && !string.IsNullOrEmpty(entry.CategoryAbbreviation);
            if (hasAbbrBadge)
            {
                // Draw abbreviation badge instead of red dot for special absences
                var abbr = entry.CategoryAbbreviation!;
                Color badgeColor;
                if (!string.IsNullOrEmpty(entry.CategoryColor) && entry.CategoryColor.StartsWith('#') && entry.CategoryColor.Length == 7
                    && int.TryParse(entry.CategoryColor[1..3], System.Globalization.NumberStyles.HexNumber, null, out var r)
                    && int.TryParse(entry.CategoryColor[3..5], System.Globalization.NumberStyles.HexNumber, null, out var g)
                    && int.TryParse(entry.CategoryColor[5..7], System.Globalization.NumberStyles.HexNumber, null, out var b))
                    badgeColor = Color.FromArgb(r, g, b);
                else
                    badgeColor = Color.FromArgb(220, 55, 68);
                using var badgeBrush = new SolidBrush(Color.FromArgb(220, badgeColor));
                var badgeFont = new Font("Segoe UI", Math.Clamp(e.CellBounds.Height / 3.5f, 6f, 10f), FontStyle.Bold, GraphicsUnit.Point);
                var textSize = graphics.MeasureString(abbr, badgeFont);
                var bx = e.CellBounds.Left + (e.CellBounds.Width - (int)textSize.Width - 4) / 2;
                var by = e.CellBounds.Top + (e.CellBounds.Height - (int)textSize.Height - 2) / 2;
                var badgeRect = new Rectangle(bx, by, (int)textSize.Width + 4, (int)textSize.Height + 2);
                using var roundPen = new Pen(Color.FromArgb(80, badgeColor), 1);
                graphics.FillRectangle(badgeBrush, badgeRect);
                graphics.DrawRectangle(roundPen, badgeRect);
                using var textBrush = new SolidBrush(Color.FromArgb(30, 30, 30));
                graphics.DrawString(abbr, badgeFont, textBrush, bx + 2f, by + 1f);
                badgeFont.Dispose();
            }
            else
            {
                var diameter = Math.Clamp(Math.Min(e.CellBounds.Width, e.CellBounds.Height) / 3, 9, 15);
                var x = e.CellBounds.Left + (e.CellBounds.Width - diameter) / 2;
                var y = e.CellBounds.Top + (e.CellBounds.Height - diameter) / 2;
                var fill = entry.Status == "work" ? Color.FromArgb(34, 177, 92) : Color.FromArgb(220, 55, 68);
                using (var brush = new SolidBrush(fill)) graphics.FillEllipse(brush, x, y, diameter, diameter);
                using (var pen = new Pen(Color.FromArgb(100, 25, 40, 55), 1)) graphics.DrawEllipse(pen, x, y, diameter, diameter);
            }
            e.Paint(e.CellBounds, DataGridViewPaintParts.Border);
        }
        else
        {
            e.Paint(e.CellBounds, DataGridViewPaintParts.All);
        }

        if (isSunday)
        {
            using var sundayBrush = new SolidBrush(Color.FromArgb(224, 164, 20));
            graphics.FillRectangle(sundayBrush, e.CellBounds.Left + 1, e.CellBounds.Top + 1, 3, Math.Max(1, e.CellBounds.Height - 2));
        }
        if (date is { } holidayDate && _holidayDates.TryGetValue(holidayDate, out var holidayName))
        {
            using var holidayBrush = new SolidBrush(Color.FromArgb(255, 165, 0));
            graphics.FillRectangle(holidayBrush, e.CellBounds.Left + 1, e.CellBounds.Top + 1, Math.Max(1, e.CellBounds.Width - 2), 3);
            var cell = _scheduleGrid.Rows[e.RowIndex].Cells[e.ColumnIndex];
            if (!string.IsNullOrEmpty(holidayName))
            {
                var existing = cell.ToolTipText ?? string.Empty;
                var marker = $"{Environment.NewLine}FERIADO · ";
                var previousMarker = existing.IndexOf(marker, StringComparison.Ordinal);
                if (previousMarker >= 0) existing = existing[..previousMarker];
                cell.ToolTipText = $"{existing}{marker}{holidayName}";
            }
        }
        if (hasCellMarker)
        {
            using var conflictBrush = new SolidBrush(Color.FromArgb(196, 35, 45));
            graphics.FillRectangle(conflictBrush, e.CellBounds.Left + 5, e.CellBounds.Bottom - 4, Math.Max(1, e.CellBounds.Width - 7), 3);
            var cell = _scheduleGrid.Rows[e.RowIndex].Cells[e.ColumnIndex];
            var existing = cell.ToolTipText ?? string.Empty;
            var marker = $"{Environment.NewLine}ERRO · ";
            var previousMarker = existing.IndexOf(marker, StringComparison.Ordinal);
            if (previousMarker >= 0) existing = existing[..previousMarker];
            cell.ToolTipText = $"{existing}{marker}{string.Join(", ", cellCodes)}";
        }
        e.Handled = true;
    }

    private string DescribeWorkShift(ScheduleEntryDto? entry)
    {
        if (entry is null || entry.Status != "work") return "TRABALHO";
        var id = string.IsNullOrWhiteSpace(entry.ShiftId) ? "default" : entry.ShiftId;
        var label = _shiftNames.TryGetValue(id, out var name) ? name : id;
        return $"TRABALHO · {label} · {entry.StartTime ?? "—"}–{entry.EndTime ?? "—"}";
    }

    private List<DepartmentChoice> GetConfiguredShiftChoicesForDate(DateOnly date)
    {
        var choices = new List<DepartmentChoice>();
        var weekday = (int)date.DayOfWeek;
        var dayColumn = _shiftsGrid.Columns.Contains("days")
            ? "days"
            : _shiftsGrid.Columns.Contains("day") ? "day" : null;
        foreach (DataGridViewRow row in _shiftsGrid.Rows)
        {
            if (row.IsNewRow || dayColumn is null) continue;
            var configuredDays = row.Cells[dayColumn].Value?.ToString()?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (configuredDays is null || !configuredDays.Any(dayName => Array.IndexOf(WeekdayLabels, dayName) == weekday)) continue;
            var id = row.Cells["shiftId"].Value?.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(id)) continue;
            var name = row.Cells["shiftName"].Value?.ToString()?.Trim();
            choices.Add(new DepartmentChoice(id, string.IsNullOrWhiteSpace(name) ? id : name));
        }
        foreach (DataGridViewRow row in _exceptionsGrid.Rows)
        {
            if (row.IsNewRow || !DateOnly.TryParseExact(row.Cells["date"].Value?.ToString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var exceptionDate) || exceptionDate != date) continue;
            var id = row.Cells["shift"].Value?.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(id)) continue;
            var name = GetShiftChoices().FirstOrDefault(choice => string.Equals(choice.Id, id, StringComparison.OrdinalIgnoreCase))?.Name;
            choices.Add(new DepartmentChoice(id, string.IsNullOrWhiteSpace(name) ? id : name));
        }
        return choices.GroupBy(choice => choice.Id!, StringComparer.OrdinalIgnoreCase).Select(group => group.First()).ToList();
    }

    private void RenderCalendarSchedule(ScheduleDto schedule)
    {
        _calendarGrid.Rows.Clear();
        _calendarGrid.Columns.Clear();
        var weekdays = CultureInfo.GetCultureInfo("pt-BR").DateTimeFormat.DayNames;
        for (var weekday = 0; weekday < 7; weekday++)
        {
            var column = new DataGridViewTextBoxColumn
            {
                Name = $"weekday{weekday}",
                HeaderText = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(weekdays[weekday]),
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            if (weekday is 0 or 6) column.HeaderCell.Style.BackColor = Color.FromArgb(220, 231, 246);
            _calendarGrid.Columns.Add(column);
        }

        var first = new DateOnly(schedule.Year, schedule.Month, 1);
        var dayCount = DateTime.DaysInMonth(schedule.Year, schedule.Month);
        var offset = (int)first.DayOfWeek;
        var weekCount = (offset + dayCount + 6) / 7;
        for (var week = 0; week < weekCount; week++) _calendarGrid.Rows.Add();

        var entriesByDate = schedule.Entries
            .GroupBy(entry => entry.Date, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.OrderBy(entry => entry.EmployeeName, StringComparer.CurrentCultureIgnoreCase).ToList(), StringComparer.Ordinal);
        for (var day = 1; day <= dayCount; day++)
        {
            var date = new DateOnly(schedule.Year, schedule.Month, day);
            var week = (offset + day - 1) / 7;
            var weekday = (offset + day - 1) % 7;
            var key = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            entriesByDate.TryGetValue(key, out var entries);
            var filter = _scheduleEmployeeFilter.Text.Trim();
            var visibleEntries = (entries ?? []).Where(entry => filter.Length == 0 || entry.EmployeeName.Contains(filter, StringComparison.CurrentCultureIgnoreCase)).ToArray();
            var lines = visibleEntries.Select(entry => $"{entry.EmployeeName} — {(entry.Status == "work" ? "TRABALHO" : "FOLGA")}");
            var body = string.Join(Environment.NewLine, lines);
            _calendarGrid.Rows[week].Cells[weekday].Value = body.Length == 0 ? day.ToString(CultureInfo.InvariantCulture) : $"{day}{Environment.NewLine}{body}";
            _calendarGrid.Rows[week].Cells[weekday].ToolTipText = $"{date.ToString("dddd, dd/MM/yyyy", CultureInfo.GetCultureInfo("pt-BR"))}{(body.Length == 0 ? string.Empty : Environment.NewLine + body)}";
            _calendarGrid.Rows[week].Cells[weekday].Style.BackColor = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
                ? Color.FromArgb(243, 247, 252)
                : Color.White;
            _calendarGrid.Rows[week].Cells[weekday].Style.ForeColor = Color.FromArgb(30, 54, 82);
        }
        _calendarGrid.ClearSelection();
    }

    private void ApplyScheduleView()
    {
        var calendar = _scheduleViewPicker.SelectedIndex == 1;
        _calendarGrid.Visible = calendar;
        _scheduleGrid.Visible = !calendar;
        if (calendar) _calendarGrid.BringToFront(); else _scheduleGrid.BringToFront();
    }

    private void ApplyScheduleFilter()
    {
        if (_currentSchedule is not null) RenderCalendarSchedule(_currentSchedule);
        var filter = _scheduleEmployeeFilter.Text.Trim();
        foreach (DataGridViewRow row in _scheduleGrid.Rows)
        {
            var name = row.Cells.Count > 0 ? row.Cells[0].Value?.ToString() ?? string.Empty : string.Empty;
            row.Visible = filter.Length == 0 || name.Contains(filter, StringComparison.CurrentCultureIgnoreCase);
        }
    }

    private async Task ValidateCurrentScheduleAsync()
    {
        if (_currentSchedule is null)
        {
            _footer.Text = "Nenhuma escala aberta. Selecione uma em Existentes e clique em Abrir escala antes de validar.";
            return;
        }
        _footer.Text = "Validando a escala aberta… Os resultados serão atualizados nos painéis abaixo da grade.";
        await RefreshScheduleDetailsAsync(_currentSchedule.Id);
    }

    private async Task RefreshScheduleDetailsAsync(string scheduleId, ScheduleValidationDto? suppliedValidation = null)
    {
        var validation = suppliedValidation ?? await RequiredApi().ValidateScheduleAsync(scheduleId);
        var errors = validation.Issues.Where(issue => issue.Severity == "error").ToArray();
        var warnings = validation.Issues.Where(issue => issue.Severity != "error").ToArray();
        SetScheduleValidationMarkers(validation.Issues);
        _validationErrorCount.Text = $"ERROS ({errors.Length})";
        _validationWarningCount.Text = $"AVISOS ({warnings.Length})";
        // Unificar erros e avisos no mesmo painel com cores diferenciadas.
        var combinedIssues = SummarizeValidationIssues(errors).Concat(SummarizeValidationIssues(warnings)).ToArray();
        RenderValidationOutput(_validationErrors, combinedIssues, errors.Length == 0 && warnings.Length == 0 ? "Nenhum erro ou aviso." : string.Empty);
        _validationWarnings.Text = string.Empty; // ocultado; conteúdo exibido no painel unificado acima.
        RenderValidationOutput(_validationLog,
            errors.Select(FormatValidationIssue).Concat(warnings.Select(FormatValidationIssue)),
            "Nenhum erro ou aviso para esta escala.");

        var scheduleStatus = _currentSchedule?.Status switch
        {
            "draft" => "Rascunho editável",
            "published" => "Publicada · imutável",
            "closed" => "Encerrada · histórico",
            _ => "Escala carregada"
        };
        var weeklyRestSummary = _currentSchedule is { } currentSchedule
            ? BuildWeeklyRestSummary(currentSchedule, validation)
            : "Total de descansos indisponível: abra uma escala para consultar.";
        RenderValidationOutput(_structureSummary,
        [
            new($"{scheduleStatus}\n{(validation.IsValid ? "Estrutura 5×2 válida" : "Há problemas na estrutura 5×2")}", validation.IsValid ? Color.FromArgb(24, 120, 74) : Color.FromArgb(176, 36, 43), FontStyle.Bold),
            new($"Semanas completas: {validation.CheckedCompleteWeeks}\nSemanas de borda incompletas: {validation.BoundaryWeeksNotFullyEvaluated}", Color.FromArgb(45, 69, 96), FontStyle.Regular),
            new("Critério individual: 5 dias de trabalho e 2 descansos por semana completa.", Color.FromArgb(81, 91, 105), FontStyle.Regular),
            new(weeklyRestSummary, Color.FromArgb(45, 69, 96), FontStyle.Bold)
        ], "Estado da estrutura indisponível.");

        var coverageCodes = new HashSet<string>(StringComparer.Ordinal)
        {
            "group_min_staff", "group_max_staff", "subgroup_min_staff", "subgroup_max_staff",
            "daily_staffing_shortage", "sunday_staffing_shortage", "sunday_staffing_excess", "sunday_rotation_order", "blocked_availability"
        };
        var coverageIssues = validation.Issues.Where(issue => coverageCodes.Contains(issue.Code)).ToArray();
        RenderValidationOutput(_coverageSummary, coverageIssues.Select(FormatValidationIssue).ToArray(), "Sem conflito de cobertura ou disponibilidade.");
        RenderEmployeeMetrics(validation.EmployeeMetrics ?? []);
        _footer.Text = validation.IsValid
            ? $"Validação concluída: 5×2 válido nas {validation.CheckedCompleteWeeks} semanas completas; confira também avisos e métricas abaixo."
            : $"Validação concluída: {errors.Length} erro(s) impedem publicar. Leia os painéis abaixo e corrija a escala.";
    }

    private static string BuildWeeklyRestSummary(ScheduleDto schedule, ScheduleValidationDto validation)
    {
        var completeWeekStarts = new List<DateOnly>();
        var firstDay = new DateOnly(schedule.Year, schedule.Month, 1);
        var lastDay = new DateOnly(schedule.Year, schedule.Month, DateTime.DaysInMonth(schedule.Year, schedule.Month));
        var firstSunday = firstDay.AddDays((7 - (int)firstDay.DayOfWeek) % 7);
        for (var weekStart = firstSunday; weekStart.AddDays(6) <= lastDay; weekStart = weekStart.AddDays(7))
            completeWeekStarts.Add(weekStart);

        var rosterCount = validation.EmployeeMetrics?.Select(metric => metric.EmployeeId).Distinct(StringComparer.Ordinal).Count() ?? 0;
        if (rosterCount == 0)
            rosterCount = schedule.Entries.Select(entry => entry.EmployeeId).Distinct(StringComparer.Ordinal).Count();
        if (rosterCount == 0 || completeWeekStarts.Count == 0)
            return "Descansos por semana: sem colaboradores ou semanas completas no mês para totalizar.";

        var expected = rosterCount * 2;
        var lines = new List<string>
        {
            $"DESCANSOS TOTAIS (meta: 2 × {rosterCount} colaboradores = {expected} por semana completa):"
        };
        foreach (var weekStart in completeWeekStarts)
        {
            var weekEnd = weekStart.AddDays(6);
            var actual = schedule.Entries.Count(entry =>
                entry.Status == "off"
                && DateOnly.TryParseExact(entry.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                && date >= weekStart && date <= weekEnd);
            var difference = actual - expected;
            var status = difference == 0 ? "meta atingida" : difference < 0 ? $"faltam {-difference}" : $"excedem em {difference}";
            lines.Add($"{weekStart:dd/MM}–{weekEnd:dd/MM}: {actual}/{expected} · {status}");
        }
        lines.Add("Total agregado; confira também os erros individuais do 5×2 e as regras de cobertura.");
        return string.Join(Environment.NewLine, lines);
    }

    private void RenderEmployeeMetrics(IReadOnlyList<EmployeeScheduleMetricsDto> metrics)
    {
        if (metrics.Count == 0)
        {
            _employeeMetricsOutput.Text = "Não há métricas disponíveis para esta escala.";
            return;
        }
        var lines = new List<ValidationDisplayLine>
        {
            new("Horas e repouso são métricas consultivas; diferença mensal é estimativa proporcional.", Color.FromArgb(81, 91, 105), FontStyle.Italic)
        };
        foreach (var metric in metrics.OrderBy(metric => metric.EmployeeName, StringComparer.CurrentCultureIgnoreCase))
        {
            lines.Add(new ValidationDisplayLine(metric.EmployeeName, Color.FromArgb(40, 56, 73), FontStyle.Bold));
            var workHours = metric.MinutesScheduledInMonth / 60d;
            var contractHours = metric.MinutesContractedPerWeek / 60d;
            var diffHours = metric.MinutesDifferenceFromMonthEstimate / 60d;
            lines.Add(new ValidationDisplayLine(
                $"Trabalhou: {metric.WorkDays} dias | Folgas: {metric.OffDays} | Domingos trabalhados: {metric.SundaysWorked} | Horas previstas: {(int)workHours}:{metric.MinutesScheduledInMonth % 60:D2}",
                Color.FromArgb(60, 80, 100), FontStyle.Regular));
            lines.Add(new ValidationDisplayLine(
                $"Contrato: {contractHours:0.##} h/sem | Diferença estimada: {diffHours:+0.##;-0.##;0} h | Feriados: {metric.HolidaysWorked} | Férias: {metric.VacationDays} | Ocorrências: {metric.SpecialOccurrenceDays}",
                Color.FromArgb(81, 91, 105), FontStyle.Regular));
        }
        RenderValidationOutput(_employeeMetricsOutput, lines, "Não há métricas disponíveis para esta escala.");
    }

    private void ClearScheduleDetails(string message)
    {
        SetScheduleValidationMarkers([]);
        _validationErrorCount.Text = "ERROS (0)";
        _validationWarningCount.Text = "AVISOS (0)";
        _validationErrors.Text = message;
        _validationWarnings.Text = "Nenhum aviso consultivo.";
        _validationLog.Text = message;
        _structureSummary.Text = "Estrutura 5×2 ainda não avaliada.";
        _coverageSummary.Text = "Cobertura e regras ainda não avaliadas.";
        _employeeMetricsOutput.Text = "As métricas detalhadas aparecerão aqui após abrir uma escala.";
    }

    private static string HumanizeValidationMessage(string code, string message) =>
        message
            .Replace("EMPLOYEE RELATIONSHIP", "Restrição entre colaboradores", StringComparison.OrdinalIgnoreCase)
            .Replace("insufficient_staffing", "Dimensionamento insuficiente", StringComparison.OrdinalIgnoreCase)
            .Replace("sunday_staffing", "Equipe de domingo insuficiente", StringComparison.OrdinalIgnoreCase)
            .Replace("5x2_violation", "Violação do regime 5×2", StringComparison.OrdinalIgnoreCase);

    private ValidationDisplayLine FormatValidationIssue(ScheduleValidationIssue issue)
    {
        var entry = ValidationCodeCatalog.Find(issue.Code, issue.Severity);
        var color = issue.Severity == "error" ? Color.FromArgb(176, 36, 43) : Color.FromArgb(154, 97, 0);
        var dateText = DateOnly.TryParseExact(issue.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate)
            ? parsedDate.ToString("dd/MM/yyyy", CultureInfo.GetCultureInfo("pt-BR"))
            : issue.Date;
        var date = string.IsNullOrWhiteSpace(dateText) ? string.Empty : $" · {dateText}";
        var employeeName = string.IsNullOrWhiteSpace(issue.EmployeeId) ? null : _employees.FirstOrDefault(value => value.Id == issue.EmployeeId)?.Name;
        var employee = employeeName is null ? string.Empty : $" · Colaborador: {employeeName}";
        var humanMessage = HumanizeValidationMessage(issue.Code, issue.Message ?? string.Empty);
        return new ValidationDisplayLine($"{entry.Code} — {entry.Name}{date}{employee}\n{humanMessage}", color, issue.Severity == "error" ? FontStyle.Bold : FontStyle.Regular);
    }

    private static IReadOnlyList<ValidationDisplayLine> SummarizeValidationIssues(IEnumerable<ScheduleValidationIssue> issues) =>
        issues.Select(issue => (Issue: issue, Entry: ValidationCodeCatalog.Find(issue.Code, issue.Severity)))
            .GroupBy(item => item.Entry.Code)
            .Select(group => new ValidationDisplayLine(
                $"{group.Key} — {group.First().Entry.Name}: {group.Count()}",
                group.First().Issue.Severity == "error" ? Color.FromArgb(176, 36, 43) : Color.FromArgb(154, 97, 0),
                FontStyle.Bold))
            .ToArray();

    private static RichTextBox CreateValidationRichTextBox(Color backColor) => new()
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        ReadOnly = true,
        DetectUrls = false,
        ScrollBars = RichTextBoxScrollBars.Vertical,
        BackColor = backColor,
        BorderStyle = BorderStyle.FixedSingle,
        Font = new Font("Segoe UI", 9.5f),
        WordWrap = true,
        AccessibleRole = AccessibleRole.Text
    };

    private static Control CreateValidationPanel(string title, RichTextBox content, Color headingColor)
    {
        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(3), BackColor = Canvas };
        var heading = new Label { Text = title, Dock = DockStyle.Top, Height = 26, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = headingColor, AccessibleName = title };
        panel.Controls.Add(content);
        panel.Controls.Add(heading);
        return panel;
    }

    private Control CreateCombinedValidationPanel()
    {
        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(3), BackColor = Canvas };
        var heading = new Label { Text = "ERROS E AVISOS", Dock = DockStyle.Top, Height = 26, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Navy, AccessibleName = "Erros e avisos" };
        var columns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Canvas, Padding = Padding.Empty };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        columns.Controls.Add(CreateValidationSubpanel(_validationErrorCount, _validationErrors, Color.FromArgb(176, 36, 43)), 0, 0);
        columns.Controls.Add(CreateValidationSubpanel(_validationWarningCount, _validationWarnings, Color.FromArgb(154, 97, 0)), 1, 0);
        panel.Controls.Add(columns);
        panel.Controls.Add(heading);
        return panel;
    }

    private static Control CreateValidationSubpanel(Label heading, RichTextBox content, Color headingColor)
    {
        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(2), BackColor = Canvas };
        heading.Dock = DockStyle.Top;
        heading.Height = 22;
        heading.TextAlign = ContentAlignment.MiddleLeft;
        heading.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
        heading.ForeColor = headingColor;
        panel.Controls.Add(content);
        panel.Controls.Add(heading);
        return panel;
    }

    private static void RenderValidationOutput(RichTextBox output, IEnumerable<ValidationDisplayLine> lines, string emptyMessage)
    {
        output.SuspendLayout();
        try
        {
            var items = lines.ToArray();
            output.Clear();
            if (items.Length == 0)
            {
                output.SelectionColor = Color.FromArgb(81, 91, 105);
                output.AppendText(emptyMessage);
            }
            else
            {
                foreach (var line in items)
                {
                    output.SelectionStart = output.TextLength;
                    output.SelectionLength = 0;
                    output.SelectionColor = line.Color;
                    output.SelectionFont = new Font(output.Font, line.Style);
                    output.AppendText(line.Text + Environment.NewLine);
                }
            }
            output.SelectionStart = 0;
            output.SelectionLength = 0;
            output.SelectionColor = output.ForeColor;
        }
        finally { output.ResumeLayout(); }
    }

    private sealed record ValidationDisplayLine(string Text, Color Color, FontStyle Style);

    private async Task PublishCurrentScheduleAsync()
    {
        if (_currentSchedule is null)
        {
            _footer.Text = "Nenhuma escala aberta para publicar. Selecione um rascunho em Existentes e clique em Abrir escala.";
            return;
        }
        if (MessageBox.Show(this, "Publicar esta escala? A versão publicada ficará imutável. Rascunhos inválidos serão bloqueados.", "Confirmar publicação", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            _footer.Text = "Publicação cancelada; o rascunho permanece editável e não foi alterado.";
            return;
        }
        _footer.Text = "Publicando escala…";
        var scheduleId = _currentSchedule.Id;
        await RequiredApi().PublishScheduleAsync(scheduleId);
        await ReloadSchedulesAsync(scheduleId);
        _footer.Text = "Escala publicada e aberta somente para consulta. A versão publicada não pode ser editada; use Restaurar como rascunho para propor alterações.";
    }

    private void SetScheduleActions(string status)
    {
        _validateSchedule.Enabled = status == "draft";
        _publishSchedule.Enabled = status == "draft";
        _proposalSchedule.Enabled = status == "draft";
        _restoreSchedule.Enabled = status == "published";
        _closeSchedule.Enabled = status is "draft" or "published";
        if (status == "published")
        {
            SetScheduleActionHelp(_validateSchedule, "A validação de edição só é habilitada para rascunhos; esta publicação é imutável.");
            SetScheduleActionHelp(_publishSchedule, "Esta escala já está publicada e é imutável.");
            SetScheduleActionHelp(_proposalSchedule, "A resolução verifica conflitos em rascunhos. Para uma publicação, use Restaurar como rascunho primeiro; a versão publicada não será alterada.");
            _footer.Text = "Escala publicada: consulte ou exporte. Para editar, clique em Restaurar como rascunho; isso cria uma cópia editável.";
        }
        else if (status == "closed")
        {
            SetScheduleActionHelp(_validateSchedule, "A validação de edição só é habilitada para rascunhos; esta escala está encerrada.");
            SetScheduleActionHelp(_publishSchedule, "Uma escala encerrada não pode ser publicada; gere um novo rascunho.");
            SetScheduleActionHelp(_proposalSchedule, "Uma escala encerrada não pode originar proposta. Gere um novo rascunho para continuar.");
            _footer.Text = "Escala encerrada e preservada no histórico. Para gerar outra, selecione mês/setor e clique em Gerar rascunho.";
        }
        else
        {
            SetScheduleActionHelp(_validateSchedule, "Executa novamente a validação da escala aberta e atualiza erros, avisos, estrutura 5×2, cobertura e métricas nos painéis abaixo da grade.");
            SetScheduleActionHelp(_publishSchedule, "Publica a escala aberta somente se passar pelas regras obrigatórias. A publicação fica imutável e é exibida na página pública.");
            SetScheduleActionHelp(_proposalSchedule, "Verifica os erros da escala aberta e, se houver conflitos, cria uma proposta separada que preserva edições manuais e bloqueios, recalculando o restante segundo as regras e o 5×2. Mostra os conflitos e as diferenças antes de abrir a proposta. Nunca altera nem publica a origem.");
        }
    }

    private void SetScheduleActionHelp(Button button, string description)
    {
        button.AccessibleDescription = description;
        _scheduleToolTip.SetToolTip(button, description);
    }

    private async Task RunGuardedAsync(Func<Task> action)
    {
        if (_busy)
        {
            _footer.Text = "Aguarde a conclusão da operação atual para continuar.";
            return;
        }
        SetBusy(true, "Processando…");
        try { await action(); }
        catch (ApiException exception) { ShowError(exception.Message); }
        catch (HttpRequestException exception) { ShowError("Não foi possível comunicar com o servidor local. " + exception.Message); }
        catch (TaskCanceledException) { ShowError("A solicitação expirou. Verifique se o servidor local continua ativo."); }
        catch (Exception exception)
        {
            var diagnosticPath = TryWriteDiagnostic(exception);
            var diagnosticHint = diagnosticPath is null
                ? string.Empty
                : $"{Environment.NewLine}{Environment.NewLine}Detalhes técnicos registrados em: {diagnosticPath}";
            ShowError(exception.Message + diagnosticHint);
        }
        finally { SetBusy(false); }
    }

    private void SetBusy(bool busy, string? status = null)
    {
        _busy = busy;
        UseWaitCursor = busy;
        if (status is not null)
        {
            _footer.Text = status;
            _footer.ForeColor = Color.FromArgb(70, 88, 110);
        }
    }

    private void ShowError(string message)
    {
        _footer.Text = "Falha: " + message;
        _footer.ForeColor = Color.FromArgb(176, 36, 43);
        MessageBox.Show(this, message, "MultiScala", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private static string? TryWriteDiagnostic(Exception exception)
    {
        try
        {
            var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MultiScala", "logs");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "desktop-errors.log");
            File.AppendAllText(path,
                $"[{DateTimeOffset.Now:O}] {exception}{Environment.NewLine}{new string('-', 72)}{Environment.NewLine}",
                System.Text.Encoding.UTF8);
            return path;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (Exception) { return null; }
    }

    private void CopyPublicAddress()
    {
        if (!string.IsNullOrWhiteSpace(_publicAddress.Text))
        {
            Clipboard.SetText(_publicAddress.Text);
            _footer.Text = "Endereço de consulta pública copiado.";
        }
    }

    private void OpenPublicPage()
    {
        if (!Uri.TryCreate(_publicAddress.Text, UriKind.Absolute, out var address)) return;
        try { Process.Start(new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true }); }
        catch (Exception exception) { ShowError("Não foi possível abrir o navegador. Copie o endereço público e abra-o manualmente. " + exception.Message); }
    }

    private async Task ApplyPublicAddressAsync(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var address))
        {
            _publicAddress.Text = address.AbsoluteUri;
            if (_addressPanel is not null) _addressPanel.Visible = true;
            _copyPublicAddress.Enabled = true;
            _openPublicPage.Enabled = true;
            SetHeaderQrCode(address.AbsoluteUri);
            return;
        }

        ClearPublicAddressAndQr();
        await Task.CompletedTask;
    }

    private AdminApiClient RequiredApi() => _api ?? throw new InvalidOperationException("O servidor local ainda não está conectado.");

    private void StopServer()
    {
        StopHeaderServerMonitoring();
        ClearPublicAddressAndQr();
        _api?.Dispose();
        _api = null;
        if (_server is not null)
        {
            _ = _server.DisposeAsync();
            _server = null;
        }
        var logo = Controls.OfType<Panel>().SelectMany(panel => panel.Controls.OfType<PictureBox>()).FirstOrDefault();
        logo?.Image?.Dispose();
    }

    private static DataGridView CreateGrid() => new()
    {
        Dock = DockStyle.Fill,
        BackgroundColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle,
        ReadOnly = true,
        MultiSelect = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        RowHeadersVisible = false,
        ColumnHeadersHeight = 38,
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
        DefaultCellStyle = new DataGridViewCellStyle { Font = new Font("Segoe UI", 9f), BackColor = Color.White, ForeColor = Navy, SelectionBackColor = Color.FromArgb(207, 228, 250), SelectionForeColor = Navy, Padding = new Padding(5, 3, 5, 3) },
        EnableHeadersVisualStyles = false,
        ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(233, 240, 248), ForeColor = Navy, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Alignment = DataGridViewContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 4, 0) },
        GridColor = Line,
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells
    };

    private static TableLayoutPanel CenteredPage(int width, int height)
    {
        var card = new TableLayoutPanel { ColumnCount = 1, RowCount = 4, Width = width, Height = height, BackColor = Color.White, Padding = new Padding(32), Anchor = AnchorStyles.None, Margin = Padding.Empty };
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, height > 500 ? 70 : 112));
        card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        return card;
    }

    private void CenterCurrentPage()
    {
        if (_content.Controls.Count != 1 || _content.Controls[0] is not TableLayoutPanel page) return;
        page.Location = new Point(
            Math.Max(0, (_content.ClientSize.Width - page.Width) / 2),
            Math.Max(0, (_content.ClientSize.Height - page.Height) / 2));
    }

    private static Label TitleLabel(string text) => new() { Text = text, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 17, FontStyle.Bold), ForeColor = Navy, TextAlign = ContentAlignment.MiddleLeft };
    private static Label BodyLabel(string text) => new() { Text = text, Dock = DockStyle.Fill, ForeColor = Color.FromArgb(70, 88, 110), AutoSize = false, TextAlign = ContentAlignment.TopLeft };
    private static Button PrimaryButton(string text) => new() { Text = text, AutoSize = true, BackColor = Blue, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Padding = new Padding(10, 4, 10, 4), Margin = new Padding(6), Cursor = Cursors.Hand };
    private static Button SecondaryButton(string text) => new() { Text = text, AutoSize = true, BackColor = Color.White, ForeColor = Navy, FlatStyle = FlatStyle.Flat, Padding = new Padding(8, 4, 8, 4), Margin = new Padding(5), Cursor = Cursors.Hand };

    private static void AddField(TableLayoutPanel table, int row, string label, Control control)
    {
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        table.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Navy }, 0, row);
        control.Margin = new Padding(4, 7, 4, 7);
        table.Controls.Add(control, 1, row);
    }

    private static TextBox FindTextBox(Control parent, string name) => parent.Controls.Find(name, true).OfType<TextBox>().FirstOrDefault()
        ?? throw new InvalidOperationException("Campo não encontrado: " + name);

    private sealed record DepartmentChoice(string? Id, string Name)
    {
        public override string ToString() => Name;
    }

    private sealed record GroupChoice(string? Id, string Name)
    {
        public override string ToString() => Name;
    }

    private sealed record SubgroupChoice(string? Id, string Name, string? GroupId = null)
    {
        public override string ToString() => Name;
    }

    private sealed record ScheduleChoice(ScheduleSummaryDto Schedule)
    {
        public string Label => $"{Schedule.Year:D4}-{Schedule.Month:D2} · {Schedule.DepartmentName ?? "Todos"} · {Schedule.Status switch { "draft" => "Rascunho", "published" => "Publicada", _ => "Encerrada" }}";
        public override string ToString() => Label;
    }
}


