using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;

namespace SpinoraNative;

/// <summary>
/// Manages Pure Ambient Fullscreen / Windows Screensaver (.scr) integration:
/// - Named Pipe IPC (`\\.\pipe\SpinoraAmbientLock`) for instant zero-audio-cut handoff from `SpinoraSaver.scr`
/// - System idle detection (`GetLastInputInfo`)
/// - Display keep-awake (`SetThreadExecutionState`) and Topmost Fullscreen toggling
/// </summary>
internal static class AmbientScreensaverManager
{
    public const string PipeName = "SpinoraAmbientLock";

    private const uint ES_CONTINUOUS = 0x80000000;
    private const uint ES_DISPLAY_REQUIRED = 0x00000002;

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private static readonly IntPtr HWND_NOTOPMOST = new(-2);
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOACTIVATE = 0x0010;

    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

    [DllImport("kernel32.dll")]
    private static extern uint GetTickCount();

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint esFlags);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

    private const uint SPI_SETSCREENSAVEACTIVE = 0x0011;
    private const uint SPI_SETSCREENSAVETIMEOUT = 0x000F;
    private const uint SPIF_UPDATEINIFILE = 0x01;
    private const uint SPIF_SENDCHANGE = 0x02;

    public static string GetBundledScreensaverPath() =>
        Path.Combine(AppContext.BaseDirectory, "AuraDiscSaver.scr");

    public static bool IsRegisteredAsWindowsScreensaver()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", false);
            string? cur = key?.GetValue("SCRNSAVE.EXE") as string;
            string expected = GetBundledScreensaverPath();
            return !string.IsNullOrWhiteSpace(cur) &&
                   string.Equals(Path.GetFullPath(cur.Trim('"')), Path.GetFullPath(expected), StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static (bool Ok, string Message) RegisterAsWindowsScreensaver(int timeoutMinutes)
    {
        try
        {
            string scrPath = GetBundledScreensaverPath();
            if (!File.Exists(scrPath))
                return (false, "未找到 AuraDiscSaver.scr 组件");

            int timeoutSec = Math.Clamp(timeoutMinutes, 1, 60) * 60;
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", writable: true);
            if (key == null)
                return (false, "无法访问当前用户屏保注册表");

            key.SetValue("SCRNSAVE.EXE", scrPath, Microsoft.Win32.RegistryValueKind.String);
            key.SetValue("ScreenSaveActive", "1", Microsoft.Win32.RegistryValueKind.String);
            key.SetValue("ScreenSaveTimeOut", timeoutSec.ToString(), Microsoft.Win32.RegistryValueKind.String);
            SystemParametersInfo(SPI_SETSCREENSAVEACTIVE, 1, IntPtr.Zero, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
            SystemParametersInfo(SPI_SETSCREENSAVETIMEOUT, (uint)timeoutSec, IntPtr.Zero, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
            return (true, $"已设为系统屏保 ({timeoutMinutes} 分钟)");
        }
        catch (Exception ex)
        {
            return (false, $"屏保注册失败：{ex.Message}");
        }
    }

    public static double GetSystemIdleSeconds()
    {
        var lii = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        if (!GetLastInputInfo(ref lii)) return 0.0;
        uint elapsedMs = unchecked(GetTickCount() - lii.dwTime);
        return elapsedMs / 1000.0;
    }

    public static void SetDisplayKeepAwake(bool keepAwake)
    {
        SetThreadExecutionState(keepAwake ? (ES_CONTINUOUS | ES_DISPLAY_REQUIRED) : ES_CONTINUOUS);
    }

    public static void SetWindowTopMost(IntPtr hwnd, bool topMost)
    {
        if (hwnd == IntPtr.Zero) return;
        SetWindowPos(hwnd, topMost ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    public static void StartPipeServer(CancellationToken ct, Action<bool> onAmbientCommand)
    {
        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    using var server = new NamedPipeServerStream(
                        PipeName,
                        PipeDirection.In,
                        1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous);

                    await server.WaitForConnectionAsync(ct).ConfigureAwait(false);
                    using var reader = new StreamReader(server, Encoding.UTF8, leaveOpen: false);
                    string? line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        string cmd = line.Trim().ToUpperInvariant();
                        if (cmd == "ENTER_AMBIENT") onAmbientCommand(true);
                        else if (cmd == "EXIT_AMBIENT") onAmbientCommand(false);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    await Task.Delay(300, ct).ConfigureAwait(false);
                }
            }
        }, ct);
    }
}
