using MultiScala.Data;

namespace MultiScala.Planner;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ReportProblem(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ReportProblem(e.ExceptionObject as Exception ?? new Exception(e.ExceptionObject?.ToString()));
        TaskScheduler.UnobservedTaskException += (_, e) => { LogException(e.Exception); e.SetObserved(); };

        if (args.Length >= 2 && args[0] == "--autoteste")
        {
            Environment.ExitCode = SelfTest.Run(args[1]);
            return;
        }

        // Caminho do banco: argumento --banco <arquivo> (útil para testes) ou o padrão do usuário.
        string? dbPath = null;
        var demo = args.Contains("--demo");
        var startTab = -1;
        string? adjustCapture = null; // --captura-ajuste <arquivo.png>: desenha a janela de ajuste inicial e fecha
        string? holidayCapture = null; // --captura-feriado <arquivo.png>: desenha a janela de feriado e fecha
        string? capture = null; // --captura <arquivo.png>: desenha a janela num PNG e fecha (conferência visual automatizada)
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--banco") dbPath = args[i + 1];
            if (args[i] == "--aba" && int.TryParse(args[i + 1], out var tab)) startTab = tab;
            if (args[i] == "--captura") capture = args[i + 1];
            if (args[i] == "--captura-feriado") holidayCapture = args[i + 1];
            if (args[i] == "--captura-ajuste") adjustCapture = args[i + 1];
        }

        MultiScalaStore store;
        try { store = MultiScalaStore.Open(dbPath); }
        catch (Exception ex)
        {
            LogException(ex);
            MessageBox.Show("Não foi possível abrir o banco de dados do MultiScala.\n\n" + ex.Message + "\n\nNenhum dado foi alterado.",
                "MultiScala", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        using (store)
        {
            var state = new AppState(store);
            if (demo) DemoData.Seed(store, state.Year, state.Month);
            if (holidayCapture is not null)
            {
                Application.EnableVisualStyles();
                Pages.HolidayDialog.CaptureToPng(new Pages.HolidayView(new DateOnly(2027, 1, 1), "Confraternização Universal", true, []), store.ListSectors(), holidayCapture);
                return;
            }
            if (adjustCapture is not null)
            {
                Application.EnableVisualStyles();
                InitialAdjustDialog.CaptureToPng(state, adjustCapture);
                return;
            }
            var form = new MainForm(state, startTab);
            if (capture is not null)
            {
                form.ShowInTaskbar = false;
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-20000, -20000); // fora da tela: não aparece para o usuário
                form.Size = new Size(1600, 900);
                var timer = new System.Windows.Forms.Timer { Interval = 2500 };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    using var bmp = new Bitmap(form.Width, form.Height);
                    form.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                    bmp.Save(capture, System.Drawing.Imaging.ImageFormat.Png);
                    form.Close();
                };
                form.Shown += (_, _) => timer.Start();
            }
            Application.Run(form);
        }
    }

    internal static string LogException(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(DatabasePaths.LogDirectory);
            var file = Path.Combine(DatabasePaths.LogDirectory, $"{DateTime.Now:yyyyMMdd}.log");
            File.AppendAllText(file, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}{Environment.NewLine}{Environment.NewLine}");
            return file;
        }
        catch { return DatabasePaths.LogDirectory; }
    }

    internal static void ReportProblem(Exception ex)
    {
        var file = LogException(ex);
        try
        {
            MessageBox.Show("Ocorreu um problema inesperado, mas o programa continua aberto e seus dados foram preservados.\n\n" +
                            "Se o problema se repetir, envie o arquivo de registro:\n" + file,
                "MultiScala", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch { /* nada mais a fazer */ }
    }
}
