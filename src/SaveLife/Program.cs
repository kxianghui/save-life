using SaveLife.Tray;

namespace SaveLife;

internal static class Program
{
    // 单实例守护：命名互斥量，重复启动时静默退出。
    private const string SingleInstanceMutexName = @"Local\SaveLife.SingleInstance";

    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(initiallyOwned: true, name: SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            // 已有实例在运行，不弹出任何 UI，直接退出。
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

        Application.Run(new TrayApplicationContext());
    }
}
