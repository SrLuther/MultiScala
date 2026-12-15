namespace MultiScala.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var singleInstance = new Mutex(initiallyOwned: true, name: @"Local\MultiScala.Desktop", createdNew: out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show("O MultiScala já está aberto nesta máquina.", "MultiScala", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Application.Run(new MainForm());
    }
}
