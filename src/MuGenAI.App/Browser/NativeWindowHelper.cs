using System.Drawing;
using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace MuGenAI.App.Browser;

// Utilitas Win32 untuk membuat child HWND gelap (#0d1117), memantau WM_SIZE/WM_WINDOWPOSCHANGED
// melalui Window Subclassing agar CoreWebView2Controller selalu sinkron tepat setelah Avalonia mengubah ukuran HWND.
internal static class NativeWindowHelper
{
    private const uint WsChild = 0x40000000;
    private const uint WsVisible = 0x10000000;
    private const uint WsClipChildren = 0x02000000;
    private const uint WsClipSiblings = 0x04000000;

    private const uint WmSize = 0x0005;
    private const uint WmEraseBkgnd = 0x0014;
    private const uint WmWindowPosChanged = 0x0047;
    private const uint WmNcDestroy = 0x0082;

    // COLORREF format 0x00BBGGRR untuk GitHub Dark #0d1117 (R=13, G=17, B=23)
    private const uint DarkBackgroundColorRef = 0x0017110D;
    private static readonly IntPtr DarkBackgroundBrush = CreateSolidBrush(DarkBackgroundColorRef);

    public static Color WebViewDarkBackground { get; } = Color.FromArgb(255, 13, 17, 23);

    public static IntPtr CreateChildHostWindow(IntPtr parentHwnd) =>
        CreateWindowEx(
            0,
            "STATIC",
            string.Empty,
            WsChild | WsVisible | WsClipChildren | WsClipSiblings,
            0,
            0,
            100,
            100,
            parentHwnd,
            IntPtr.Zero,
            IntPtr.Zero,
            IntPtr.Zero);

    public static void SafeDestroyWindow(ref IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
            return;

        DestroyWindow(hwnd);
        hwnd = IntPtr.Zero;
    }

    public static Rectangle GetPhysicalBounds(IntPtr hwnd, Control control)
    {
        // Baca client rect fisik HWND agar layar dengan scaling >100% tidak terpotong.
        if (hwnd != IntPtr.Zero && GetClientRect(hwnd, out var rect) && rect.Right > 0 && rect.Bottom > 0)
            return new Rectangle(0, 0, rect.Right, rect.Bottom);

        var scaling = TopLevel.GetTopLevel(control)?.RenderScaling ?? 1.0;
        var width = Math.Max(1, (int)Math.Round(control.Bounds.Width * scaling));
        var height = Math.Max(1, (int)Math.Round(control.Bounds.Height * scaling));
        return new Rectangle(0, 0, width, height);
    }

    // Subclass ringan untuk menangkap perubahan ukuran/posisi HWND secara real-time dan mencegah background putih.
    public sealed class HostWindowSubclass : IDisposable
    {
        private static readonly UIntPtr SubclassId = new(0x4D475732); // "MGW2"
        private readonly IntPtr _hwnd;
        private readonly Action _onBoundsChanged;
        private readonly SubclassProc _proc;
        private bool _attached;

        public HostWindowSubclass(IntPtr hwnd, Action onBoundsChanged)
        {
            _hwnd = hwnd;
            _onBoundsChanged = onBoundsChanged;
            _proc = WindowProc;

            if (_hwnd != IntPtr.Zero)
                _attached = SetWindowSubclass(_hwnd, _proc, SubclassId, IntPtr.Zero);
        }

        private IntPtr WindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData)
        {
            if (msg == WmEraseBkgnd)
            {
                if (GetClientRect(hWnd, out var rect))
                {
                    FillRect(wParam, ref rect, DarkBackgroundBrush);
                    return new IntPtr(1);
                }
            }

            var result = DefSubclassProc(hWnd, msg, wParam, lParam);

            if (msg == WmNcDestroy)
            {
                Dispose();
                return result;
            }

            if (msg is WmSize or WmWindowPosChanged)
                _onBoundsChanged();

            return result;
        }

        public void Dispose()
        {
            if (!_attached || _hwnd == IntPtr.Zero)
                return;

            _attached = false;
            RemoveWindowSubclass(_hwnd, _proc, SubclassId);
        }
    }

    private delegate IntPtr SubclassProc(
        IntPtr hWnd,
        uint uMsg,
        IntPtr wParam,
        IntPtr lParam,
        UIntPtr uIdSubclass,
        IntPtr dwRefData);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(
        uint exStyle,
        string className,
        string windowName,
        uint style,
        int x,
        int y,
        int width,
        int height,
        IntPtr parent,
        IntPtr menu,
        IntPtr instance,
        IntPtr param);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(IntPtr hwnd, out Rect rect);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int FillRect(IntPtr hdc, ref Rect lprc, IntPtr hbr);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateSolidBrush(uint crColor);

    [DllImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass, IntPtr dwRefData);

    [DllImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);
}
