namespace ClientPOS;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        QLBH.Ui.UiTheme.Install();   // giao diện dùng chung (src/Shared/UiTheme.cs)
        Application.Run(new LoginForm());
    }
}
