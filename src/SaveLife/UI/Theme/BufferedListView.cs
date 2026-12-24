using System.Runtime.InteropServices;

namespace SaveLife.UI.Theme;

/// <summary>
/// 开启 LVS_EX_DOUBLEBUFFER 的 ListView：消除 owner-draw 列表在滚动/重绘时的闪烁，
/// 并规避 WinForms owner-draw 列表首次显示不刷新子项文字的问题。
/// </summary>
internal sealed class BufferedListView : ListView
{
    private const int LVM_FIRST = 0x1000;
    private const int LVM_SETEXTENDEDLISTVIEWSTYLE = LVM_FIRST + 54;
    private const int LVS_EX_DOUBLEBUFFER = 0x00010000;

    public BufferedListView()
    {
        DoubleBuffered = true;
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // 原生 ListView 不响应 ControlStyles.OptimizedDoubleBuffer，需显式开启扩展样式。
        _ = SendMessage(Handle, LVM_SETEXTENDEDLISTVIEWSTYLE, (nint)LVS_EX_DOUBLEBUFFER, (nint)LVS_EX_DOUBLEBUFFER);
    }
}
