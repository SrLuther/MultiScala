using System.Net;
using System.Net.Sockets;

namespace MultiScala.Desktop;

internal sealed partial class MainForm
{
    private void RefreshNetworkInterfaceChoices(ComboBox picker)
    {
        var previous = (picker.SelectedItem as NetworkAddressChoice)?.Address ?? _server?.PublicBindAddress;
        var choices = NetworkPreferences.GetAddressChoices().ToList();
        if (!string.IsNullOrWhiteSpace(previous) && choices.All(choice => choice.Address != previous))
            choices.Add(new($"Indisponível ({previous})", previous));
        picker.DataSource = choices;
        picker.DisplayMember = nameof(NetworkAddressChoice.Label);
        picker.SelectedItem = choices.FirstOrDefault(choice => choice.Address == previous) ?? choices[0];
    }

    private void ShowNetworkConfigurationRecovery(string reason)
    {
        NetworkPreferences preferences;
        try { preferences = NetworkPreferences.Load(); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            preferences = new(true, null, null);
            reason += $"\r\nAs preferências locais não puderam ser lidas. Elas só serão substituídas se você salvar a correção: {exception.Message}";
        }
        var choices = NetworkPreferences.GetAddressChoices().ToList();
        var page = CenteredPage(760, 520);
        page.Controls.Add(TitleLabel("Configurar o servidor local"), 0, 0);
        page.Controls.Add(BodyLabel($"O servidor não iniciou. Diagnóstico: {reason}\r\n\r\nConfira se a interface selecionada ainda está ativa e se a porta pública está livre. Esta configuração vale apenas para o MultiScala neste computador; nenhuma regra do Firewall será alterada."), 0, 1);
        var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, AutoSize = true, Margin = new Padding(0, 12, 0, 12) };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var networkInterface = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, DataSource = choices, DisplayMember = nameof(NetworkAddressChoice.Label), AccessibleName = "Interface pública" };
        networkInterface.SelectedItem = choices.FirstOrDefault(choice => choice.Address is null) ?? choices[0];
        var port = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = preferences.PublicPort ?? 53070, Width = 130 };
        var autoStart = new CheckBox { Text = "Iniciar automaticamente ao abrir o MultiScala", AutoSize = true, Checked = preferences.AutoStart };
        fields.Controls.Add(new Label { Text = "Interface pública", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        fields.Controls.Add(networkInterface, 1, 0);
        fields.Controls.Add(new Label { Text = "Porta pública", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        fields.Controls.Add(port, 1, 1);
        fields.Controls.Add(autoStart, 1, 2);
        page.Controls.Add(fields, 0, 2);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, AutoSize = true };
        var saveStart = PrimaryButton("Salvar e iniciar servidor");
        saveStart.Click += async (_, _) => await RunGuardedAsync(async () =>
        {
            var choice = networkInterface.SelectedItem as NetworkAddressChoice ?? throw new InvalidOperationException("Escolha uma interface de rede.");
            if (choice.Address is { } address && !NetworkPreferences.IsLocalAddress(address))
                throw new InvalidOperationException("A interface escolhida não está ativa. Atualize a lista de interfaces e escolha outra.");
            var portNumber = decimal.ToInt32(port.Value);
            if (!NetworkPreferences.IsPortAvailable(portNumber, choice.Address))
                throw new InvalidOperationException($"A porta pública {portNumber} está ocupada. Escolha uma porta livre.");
            NetworkPreferences.Save(new(autoStart.Checked, portNumber, choice.Address));
            await StartAsync(forceStart: true);
        });
        var retry = SecondaryButton("Voltar ao diagnóstico");
        retry.Click += (_, _) => ShowStartupError(new InvalidOperationException(reason));
        actions.Controls.Add(saveStart);
        actions.Controls.Add(retry);
        page.Controls.Add(actions, 0, 3);
        _content.Controls.Clear();
        _content.Controls.Add(page);
        CenterCurrentPage();
    }

    private void VerifyConfiguredPublicPort(NumericUpDown portInput, ComboBox interfacePicker)
    {
        var port = decimal.ToInt32(portInput.Value);
        var choice = interfacePicker.SelectedItem as NetworkAddressChoice;
        if (choice?.Address is { } address && !NetworkPreferences.IsLocalAddress(address))
        {
            MessageBox.Show(this, "O endereço selecionado não pertence a uma interface IPv4 ativa. Atualize as interfaces e escolha outra.", "Interface indisponível", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var inUseByCurrentServer = _server?.PublicPort == port;
        var available = NetworkPreferences.IsPortAvailable(port, choice?.Address);
        var message = inUseByCurrentServer
            ? $"A porta {port} está em uso pela instância atual do MultiScala. Ela será liberada durante a reinicialização controlada e verificada novamente antes da nova inicialização."
            : available
                ? $"A porta TCP {port} está disponível no endereço selecionado. A disponibilidade será verificada novamente ao iniciar o servidor."
                : $"A porta TCP {port} já está em uso ou não pode ser reservada no endereço selecionado. Escolha outra porta ou encerre o serviço que a utiliza.";
        MessageBox.Show(this, message, "Diagnóstico da porta pública", MessageBoxButtons.OK,
            inUseByCurrentServer || available ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }

    private async Task ApplyNetworkSettingsAsync(NumericUpDown portInput, ComboBox interfacePicker, CheckBox autoStart)
    {
        var choice = interfacePicker.SelectedItem as NetworkAddressChoice
            ?? throw new InvalidOperationException("Escolha uma interface de rede.");
        if (choice.Address is { } address && !NetworkPreferences.IsLocalAddress(address))
            throw new InvalidOperationException("A interface escolhida não está disponível. Atualize a lista de interfaces e tente novamente.");

        var updated = new NetworkPreferences(autoStart.Checked, decimal.ToInt32(portInput.Value), choice.Address);
        if (_server is null)
        {
            NetworkPreferences.Save(updated);
            if (autoStart.Checked) await StartManagedServerAsync();
            else _footer.Text = "Configuração de rede salva. O servidor permanecerá parado até ser iniciado manualmente.";
            return;
        }

        var changed = _server.PublicPort != updated.PublicPort || _server.PublicBindAddress != updated.PublicBindAddress;
        if (!changed)
        {
            NetworkPreferences.Save(updated);
            _footer.Text = "Configuração salva. As alterações de início automático valerão na próxima abertura do MultiScala.";
            return;
        }

        if (_server.PublicPort != updated.PublicPort && !NetworkPreferences.IsPortAvailable(updated.PublicPort!.Value, updated.PublicBindAddress))
            throw new InvalidOperationException($"A porta pública {updated.PublicPort} já está em uso. A configuração anterior foi preservada.");

        var confirm = MessageBox.Show(this,
            $"Aplicar a interface e a porta pública escolhidas reiniciará o servidor. A sessão administrativa será encerrada e será necessário entrar novamente. A escala pública ficará indisponível durante a reinicialização.\r\n\r\nInterface: {choice.Label}\r\nPorta: {updated.PublicPort}\r\nIniciar automaticamente: {(updated.AutoStart ? "Sim" : "Não")}\r\n\r\nContinuar?",
            "Confirmar reinicialização do servidor", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes)
        {
            _footer.Text = "Reinicialização cancelada. As configurações não foram aplicadas.";
            return;
        }

        NetworkPreferences.Save(updated);
        await RestartManagedServerAsync();
    }

    private async Task RestartManagedServerAsync()
    {
        await StopManagedServerCoreAsync();
        await StartAsync(forceStart: true);
    }

    private async Task StopManagedServerAsync()
    {
        if (_server is null)
        {
            ShowManagedServerStopped();
            return;
        }
        var confirm = MessageBox.Show(this,
            "Parar o servidor encerrará a sessão administrativa e deixará a página pública indisponível. Os dados gravados serão preservados. Será possível iniciá-lo novamente nesta janela.\r\n\r\nDeseja parar o servidor?",
            "Confirmar parada do servidor local", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;
        await StopManagedServerCoreAsync();
        ShowManagedServerStopped();
    }

    private async Task StopManagedServerCoreAsync()
    {
        PauseHeaderServerMonitoring();
        ClearPublicAddressAndQr();
        _api?.Dispose();
        _api = null;
        _user = null;
        var server = _server;
        _server = null;
        if (server is not null) await server.DisposeAsync();
        _connectionStatus.Text = "Servidor local parado";
        _connectionStatus.ForeColor = Color.FromArgb(255, 190, 160);
    }

    private void ShowManagedServerStopped()
    {
        ClearPublicAddressAndQr();
        _connectionStatus.Text = "Servidor local parado";
        _connectionStatus.ForeColor = Color.FromArgb(255, 190, 160);
        _content.Controls.Clear();
        var page = CenteredPage(700, 350);
        page.Controls.Add(TitleLabel("Servidor local parado"), 0, 0);
        page.Controls.Add(BodyLabel("A administração e a consulta pública estão indisponíveis enquanto o servidor está parado. Os dados locais permanecem preservados."), 0, 1);
        var start = PrimaryButton("Iniciar servidor local");
        start.Click += async (_, _) => await RunGuardedAsync(StartManagedServerAsync);
        page.Controls.Add(start, 0, 2);
        _content.Controls.Add(page);
        CenterCurrentPage();
        _footer.Text = "O servidor está parado. Inicie-o nesta janela para voltar à administração.";
    }

    private async Task StartManagedServerAsync()
    {
        if (_server is not null && _server.IsRunning)
        {
            _footer.Text = "O servidor local já está em execução.";
            return;
        }
        await StartAsync(forceStart: true);
    }
}
