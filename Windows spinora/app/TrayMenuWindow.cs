using System;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.System;
using Windows.UI;
using WinRT.Interop;

namespace SpinoraNative;

/// <summary>
/// Native WinUI 3 Liquid Glass system tray context menu window.
/// - Per-pixel alpha DWM transparency (`TransparentWindowBackdrop.EnableDwmTransparency`) -> ZERO black outer border!
/// - `WCA_EXCLUDED_FROM_DDA = 24` (`spinora_glass_set_capture_exclusion`) -> ZERO self-capture feedback flicker!
/// - Immediately pauses `IsHostVisible` on hide -> ZERO background DXGI Desktop Duplication when closed!
/// </summary>
internal sealed class TrayMenuWindow : Window
{
    private readonly IntPtr _hwnd;
    private readonly Microsoft.UI.WindowId _windowId;
    private readonly AppWindow _appWindow;
    private readonly TransparentWindowBackdrop _transparentBackdrop = new();
    private readonly LiquidGlassControl _glassCard;
    private readonly Action _onShow;
    private readonly Action<string> _onMediaCmd;
    private readonly Action _onExit;

    private const double CardDipW = 192.0;
    private const double CardDipH = 224.0;
    private const double PadDip = 14.0;
    private const double WinDipW = CardDipW + PadDip * 2.0;
    private const double WinDipH = CardDipH + PadDip * 2.0;

    private const int GWL_STYLE = -16;
    private const int GWL_EXSTYLE = -20;
    private const uint WS_POPUP = 0x80000000;
    private const uint WS_CAPTION = 0x00C00000;
    private const uint WS_THICKFRAME = 0x00040000;
    private const uint WS_SYSMENU = 0x00080000;
    private const uint WS_MINIMIZEBOX = 0x00020000;
    private const uint WS_MAXIMIZEBOX = 0x00010000;
    private const uint WS_EX_TOPMOST = 0x00000008;
    private const uint WS_EX_TOOLWINDOW = 0x00000080;

    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWA_BORDER_COLOR = 34;
    private const uint DWMWCP_DONOTROUND = 1;
    private const uint DWMWA_COLOR_NONE = 0xFFFFFFFE;

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref uint attrValue, int attrSize);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);

    public TrayMenuWindow(Action onShow, Action<string> onMediaCmd, Action onExit)
    {
        _onShow = onShow;
        _onMediaCmd = onMediaCmd;
        _onExit = onExit;

        Title = "AuraDisc Tray Menu";

        var menuList = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Spacing = 2,
            Padding = new Thickness(8, 8, 8, 8),
        };

        menuList.Children.Add(CreateMenuButton("\uE768", "播放 / 暂停", () => _onMediaCmd("toggle")));
        menuList.Children.Add(CreateMenuButton("\uE892", "上一首", () => _onMediaCmd("prev")));
        menuList.Children.Add(CreateMenuButton("\uE893", "下一首", () => _onMediaCmd("next")));
        menuList.Children.Add(new Border
        {
            Height = 1,
            Margin = new Thickness(8, 4, 8, 4),
            Background = new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)),
        });
        menuList.Children.Add(CreateMenuButton("\uE8A7", "显示主界面", () => _onShow()));
        menuList.Children.Add(CreateMenuButton("\uE7E8", "退出 AuraDisc", () => _onExit(), isDanger: true));

        _glassCard = new LiquidGlassControl
        {
            Preset = AtriumGlassPreset.DesktopIsland,
            BackdropKindOverride = 2,
            InsetDipOverride = PadDip,
            GlassCornerRadius = 18.0,
            TintOpacity = 0.22,
            TintColor = Color.FromArgb(255, 22, 26, 36),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsHostVisible = false,
            Visibility = Visibility.Collapsed,
        };
        _glassCard.Children.Add(menuList);

        var root = new Grid
        {
            Background = new SolidColorBrush(Colors.Transparent),
            Padding = new Thickness(PadDip),
        };
        root.Children.Add(_glassCard);
        root.KeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Escape)
            {
                HideMenu();
                e.Handled = true;
            }
        };
        Content = root;

        _hwnd = WindowNative.GetWindowHandle(this);
        _windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(_hwnd);
        _appWindow = AppWindow.GetFromWindowId(_windowId);

        if (_appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = true;
            presenter.IsResizable = false;
            presenter.IsMinimizable = false;
            presenter.IsMaximizable = false;
            presenter.SetBorderAndTitleBar(false, false);
        }

        ConfigureFramelessTransparentStyle();

        // Bind per-pixel transparent backdrop & DWM alpha composition (eliminates outer black rectangle!)
        SystemBackdrop = _transparentBackdrop;
        TransparentWindowBackdrop.EnableDwmTransparency(_hwnd);
        // Exclude this HWND from DXGI Desktop Duplication (WCA_EXCLUDED_FROM_DDA = 24) to eliminate self-capture flicker!
        _ = NativeCore.spinora_glass_set_capture_exclusion(_hwnd, 1);

        Activated += (_, args) =>
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated)
            {
                HideMenu();
            }
        };
    }

    private void ConfigureFramelessTransparentStyle()
    {
        long style = GetWindowLongPtr(_hwnd, GWL_STYLE).ToInt64();
        style &= ~(long)(WS_CAPTION | WS_THICKFRAME | WS_SYSMENU | WS_MINIMIZEBOX | WS_MAXIMIZEBOX);
        style |= WS_POPUP;
        SetWindowLongPtr(_hwnd, GWL_STYLE, new IntPtr(style));

        long exStyle = GetWindowLongPtr(_hwnd, GWL_EXSTYLE).ToInt64();
        exStyle |= WS_EX_TOPMOST | WS_EX_TOOLWINDOW;
        SetWindowLongPtr(_hwnd, GWL_EXSTYLE, new IntPtr(exStyle));

        uint corner = DWMWCP_DONOTROUND;
        DwmSetWindowAttribute(_hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(uint));
        uint noBorder = DWMWA_COLOR_NONE;
        DwmSetWindowAttribute(_hwnd, DWMWA_BORDER_COLOR, ref noBorder, sizeof(uint));
        _ = SetWindowRgn(_hwnd, IntPtr.Zero, true);
    }

    public void UpdatePalette(AlbumColorPalette pal)
    {
        byte r = (byte)Math.Clamp((int)(pal.Primary.R * 0.28 + 18), 14, 72);
        byte g = (byte)Math.Clamp((int)(pal.Primary.G * 0.28 + 20), 16, 76);
        byte b = (byte)Math.Clamp((int)(pal.Primary.B * 0.28 + 28), 22, 88);
        _glassCard.TintColor = Color.FromArgb(255, r, g, b);
    }

    public void ShowAtCursor(int cursorPhysicalX, int cursorPhysicalY)
    {
        double scale = Math.Max(1.0, GetDpiForWindow(_hwnd) / 96.0);
        int physW = (int)Math.Round(WinDipW * scale);
        int physH = (int)Math.Round(WinDipH * scale);

        var display = DisplayArea.GetFromPoint(new PointInt32(cursorPhysicalX, cursorPhysicalY), DisplayAreaFallback.Primary);
        var wa = display.WorkArea;

        int x = cursorPhysicalX - physW / 2;
        int y = cursorPhysicalY - physH - (int)Math.Round(4.0 * scale);
        if (y < wa.Y)
        {
            y = cursorPhysicalY + (int)Math.Round(4.0 * scale);
        }
        x = Math.Clamp(x, wa.X + 4, Math.Max(wa.X + 4, wa.X + wa.Width - physW - 4));
        y = Math.Clamp(y, wa.Y + 4, Math.Max(wa.Y + 4, wa.Y + wa.Height - physH - 4));

        // Re-assert DWM alpha transparency & DDA self-exclusion before every show
        TransparentWindowBackdrop.EnableDwmTransparency(_hwnd);
        _ = NativeCore.spinora_glass_set_capture_exclusion(_hwnd, 1);

        _glassCard.DesktopScreenOriginOverride = (x, y);
        _glassCard.Visibility = Visibility.Visible;
        _glassCard.IsHostVisible = true;

        _appWindow.MoveAndResize(new RectInt32(x, y, physW, physH));
        _appWindow.Show(true);
        TransparentWindowBackdrop.EnableDwmTransparency(_hwnd);
        _ = NativeCore.spinora_glass_set_capture_exclusion(_hwnd, 1);
        Activate();
        SetForegroundWindow(_hwnd);
    }

    public void HideMenu()
    {
        try
        {
            // Immediately halt DXGI Desktop Duplication & LiquidGlass GPU commits while hidden!
            _glassCard.IsHostVisible = false;
            _glassCard.Visibility = Visibility.Collapsed;
            _appWindow.Hide();
        }
        catch { }
    }

    private Button CreateMenuButton(string glyph, string label, Action onClick, bool isDanger = false)
    {
        var row = new Grid
        {
            ColumnSpacing = 10,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var fg = isDanger
            ? new SolidColorBrush(Color.FromArgb(255, 255, 148, 148))
            : new SolidColorBrush(Color.FromArgb(245, 255, 255, 255));

        var icon = new FontIcon
        {
            Glyph = glyph,
            FontFamily = new FontFamily("Segoe Fluent Icons"),
            FontSize = 13.5,
            Foreground = fg,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        var text = new TextBlock
        {
            Text = label,
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.Medium,
            Foreground = fg,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(icon, 0);
        Grid.SetColumn(text, 1);
        row.Children.Add(icon);
        row.Children.Add(text);

        var normalBg = new SolidColorBrush(Colors.Transparent);
        var hoverBg = isDanger
            ? new SolidColorBrush(Color.FromArgb(52, 255, 92, 92))
            : new SolidColorBrush(Color.FromArgb(38, 255, 255, 255));
        var pressBg = isDanger
            ? new SolidColorBrush(Color.FromArgb(78, 255, 92, 92))
            : new SolidColorBrush(Color.FromArgb(62, 255, 255, 255));

        var btn = new Button
        {
            Content = row,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Height = 36,
            Padding = new Thickness(12, 0, 12, 0),
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(0),
            Background = normalBg,
        };
        btn.PointerEntered += (_, _) => btn.Background = hoverBg;
        btn.PointerExited += (_, _) => btn.Background = normalBg;
        btn.PointerPressed += (_, _) => btn.Background = pressBg;
        btn.PointerReleased += (_, _) => btn.Background = hoverBg;
        btn.Click += (_, _) =>
        {
            HideMenu();
            onClick();
        };
        return btn;
    }
}
