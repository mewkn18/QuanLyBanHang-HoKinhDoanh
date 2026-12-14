namespace ClientManager;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        QLBH.Ui.UiTheme.Install();   // giao diện dùng chung (src/Shared/UiTheme.cs)
        using var loginForm = new FrmLogin();
        if (loginForm.ShowDialog() == DialogResult.OK)
        {
            Application.Run(new MainForm());
        }
       
    }
}
