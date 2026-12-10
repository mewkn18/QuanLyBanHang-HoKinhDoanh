namespace ClientManager;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var loginForm = new FrmLogin();
        if (loginForm.ShowDialog() == DialogResult.OK)
        {
            Application.Run(new MainForm());
        }
       
    }
}
