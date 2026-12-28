using SaveLife.Tray;

namespace SaveLife;

public partial class App : System.Windows.Application
{
    // 单实例守护：命名互斥量，重复启动时静默退出。
    private const string SingleInstanceMutexName = @"Local\SaveLife.SingleInstance";

    private Mutex? _mutex;
    private TrayController? _controller;

    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        _mutex = new Mutex(initiallyOwned: true, name: SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            // 已有实例在运行，不弹出任何 UI，直接退出。
            Shutdown();
            return;
        }

        base.OnStartup(e);
        _controller = new TrayController();
        _controller.ExitRequested += (_, _) =>
        {
            _controller.Dispose();
            _controller = null;
            Shutdown();
        };
    }

    protected override void OnExit(System.Windows.ExitEventArgs e)
    {
        _controller?.Dispose();
        _controller = null;
        _mutex?.Dispose();
        _mutex = null;
        base.OnExit(e);
    }
}
