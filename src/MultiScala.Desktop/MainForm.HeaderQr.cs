using System.Drawing;
using System.Net;
using System.Text.Json;
using MultiScala.Infrastructure.Network;

namespace MultiScala.Desktop;

internal sealed partial class MainForm
{
    private readonly System.Windows.Forms.Timer _headerQrHealthTimer = new() { Interval = 10000 };
    private readonly ToolTip _headerQrToolTip = new();
    private readonly HttpClient _headerQrProbeClient = new() { Timeout = TimeSpan.FromSeconds(3) };
    private byte[]? _headerQrBytes;
    private string? _headerQrUrl;
    private bool _headerQrHealthCheckRunning;

    private static PictureBox CreateHeaderQrPictureBox() => new()
    {
        Width = 54,
        Height = 54,
        SizeMode = PictureBoxSizeMode.Zoom,
        BackColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle,
        Cursor = Cursors.Hand,
        AccessibleName = "QR Code permanente da página pública",
        AccessibleDescription = "Selecione para ampliar o QR Code",
        Margin = new Padding(0, 10, 6, 0),
        Visible = false
    };

    private void InitializeHeaderQrLifecycle()
    {
        _headerQrToolTip.SetToolTip(_headerQrPicture, "Selecione para ampliar o QR Code da página pública");
        _headerQrHealthTimer.Tick += async (_, _) => await RefreshHeaderServerStatusAsync();
    }

    private void StartHeaderServerMonitoring() => _headerQrHealthTimer.Start();

    private void PauseHeaderServerMonitoring() => _headerQrHealthTimer.Stop();

    private void StopHeaderServerMonitoring()
    {
        _headerQrHealthTimer.Stop();
        _headerQrHealthTimer.Dispose();
        _headerQrProbeClient.Dispose();
        _headerQrToolTip.Dispose();
    }

    private void SetHeaderQrCode(string publicUrl)
    {
        if (_headerQrUrl == publicUrl && _headerQrPicture.Image is not null) return;

        var bytes = QrCodeService.CreatePng(publicUrl);
        var next = CreateBitmap(bytes);
        _headerQrPicture.Image?.Dispose();
        _headerQrPicture.Image = next;
        _headerQrBytes = bytes;
        _headerQrUrl = publicUrl;
        _headerQrPicture.Visible = true;
    }

    private void ClearHeaderQrCode()
    {
        _headerQrPicture.Image?.Dispose();
        _headerQrPicture.Image = null;
        _headerQrPicture.Visible = false;
        _headerQrBytes = null;
        _headerQrUrl = null;
    }

    private void ClearPublicAddressAndQr()
    {
        ClearHeaderQrCode();
        _publicAddress.Clear();
        _copyPublicAddress.Enabled = false;
        _openPublicPage.Enabled = false;
        if (_addressPanel is not null) _addressPanel.Visible = false;
    }

    private void ShowExpandedHeaderQrCode()
    {
        if (_headerQrBytes is null || _headerQrUrl is null || _headerQrPicture.Image is null) return;

        var previewImage = CreateBitmap(_headerQrBytes);
        using var dialog = new Form
        {
            Text = "Acesso à página pública",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(470, 540),
            BackColor = Color.White,
            Font = Font
        };
        var picture = new PictureBox
        {
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.Zoom,
            Padding = new Padding(24),
            BackColor = Color.White,
            Image = previewImage,
            AccessibleName = "QR Code ampliado da página pública"
        };
        var address = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = new Padding(8),
            ForeColor = Color.FromArgb(17, 37, 66),
            Text = _headerQrUrl,
            AccessibleName = "Endereço codificado no QR Code"
        };
        dialog.Controls.Add(picture);
        dialog.Controls.Add(address);
        try { dialog.ShowDialog(this); }
        finally
        {
            picture.Image = null;
            previewImage.Dispose();
        }
    }

    private async Task RefreshHeaderServerStatusAsync()
    {
        if (_headerQrHealthCheckRunning || _server is null || _api is null) return;
        _headerQrHealthCheckRunning = true;
        try
        {
            if (!_server.IsRunning) throw new HttpRequestException("O processo do servidor local foi encerrado.");

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            var status = await _api.GetStatusAsync(timeout.Token);
            var publicUrl = _server.GetCurrentPublicAddress().AbsoluteUri;

            if (_user is not null && string.IsNullOrWhiteSpace(_server.PublicBindAddress))
            {
                try
                {
                    var network = await _api.GetNetworkInfoAsync(timeout.Token);
                    var currentAddress = network?.PublicUrls?.FirstOrDefault();
                    if (!string.IsNullOrWhiteSpace(currentAddress)) publicUrl = currentAddress;
                }
                catch (ApiException)
                {
                    // The live status and public listener remain the source of availability;
                    // an expired admin session must not invalidate a working public URL.
                }
            }

            if (!Uri.TryCreate(publicUrl, UriKind.Absolute, out var publicUri))
                throw new InvalidOperationException("O servidor não retornou um endereço público válido.");

            using var response = await _headerQrProbeClient.GetAsync(publicUri, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"A página pública respondeu HTTP {(int)response.StatusCode}.");

            if (!string.Equals(_publicAddress.Text, publicUri.AbsoluteUri, StringComparison.OrdinalIgnoreCase))
                await ApplyPublicAddressAsync(publicUri.AbsoluteUri);

            _connectionStatus.Text = _user is null
                ? $"Servidor local ativo · {status.Version}"
                : $"Conectado como {_user.Username} · servidor ativo";
            _connectionStatus.ForeColor = Color.LightGreen;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or ApiException or InvalidOperationException or JsonException)
        {
            ClearPublicAddressAndQr();
            _connectionStatus.Text = "Servidor local indisponível";
            _connectionStatus.ForeColor = Color.FromArgb(255, 190, 160);
            _footer.Text = "Servidor local indisponível; endereço e QR Code removidos até a consulta pública voltar a responder.";
        }
        finally { _headerQrHealthCheckRunning = false; }
    }

    private static Bitmap CreateBitmap(byte[] pngBytes)
    {
        using var stream = new MemoryStream(pngBytes);
        using var source = Image.FromStream(stream);
        return new Bitmap(source);
    }
}
