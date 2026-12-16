namespace MultiScala.Planner;

/// <summary>Executa chamadas ao motor/validador fora da tela e converte falhas em mensagem amigável.</summary>
internal static class Background
{
    public sealed record Outcome<T>(T? Value, string? Error, bool Cancelled = false)
    {
        public bool Ok => Error is null && !Cancelled;
    }

    public static async Task<Outcome<T>> RunAsync<T>(Func<CancellationToken, T> work, CancellationToken ct = default)
    {
        try
        {
            var value = await Task.Run(() => work(ct), ct).ConfigureAwait(true);
            return new Outcome<T>(value, null);
        }
        catch (OperationCanceledException) { return new Outcome<T>(default, null, true); }
        catch (NotImplementedException)
        {
            return new Outcome<T>(default, "Esta parte do motor de escalas ainda não está disponível nesta versão. Nada foi alterado.");
        }
        catch (Exception ex)
        {
            var file = Program.LogException(ex);
            return new Outcome<T>(default, "Falha interna: ocorreu um erro inesperado no cálculo. Nenhum rascunho foi salvo e nada foi alterado.\nDetalhes técnicos: " + file);
        }
    }
}

internal static class Dialogs
{
    /// <summary>Janela com texto longo somente leitura. Retorna true se o usuário clicou no botão de ação (quando houver).</summary>
    public static bool Text(IWin32Window? owner, string title, string text, string? actionText = null, string closeText = "Fechar")
    {
        using var dlg = new Form
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(640, 440),
            MinimizeBox = false,
            ShowInTaskbar = false,
            Font = Ui.Normal
        };
        var box = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Text = text.Replace("\n", "\r\n"), BackColor = Color.White };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 44, Padding = new Padding(8) };
        var close = new Button { Text = closeText, DialogResult = DialogResult.Cancel, AutoSize = true };
        buttons.Controls.Add(close);
        if (actionText is not null) buttons.Controls.Add(new Button { Text = actionText, DialogResult = DialogResult.OK, AutoSize = true });
        dlg.Controls.Add(box);
        dlg.Controls.Add(buttons);
        dlg.CancelButton = close;
        box.Select(0, 0);
        return dlg.ShowDialog(owner) == DialogResult.OK;
    }
}
