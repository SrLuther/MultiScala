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
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--banco") dbPath = args[i + 1];
            if (args[i] == "--aba" && int.TryParse(args[i + 1], out var tab)) startTab = tab;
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
            Application.Run(new MainForm(state, startTab));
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
