using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using BLOODLINE_X.Models;

namespace BLOODLINE_X.Crosshair;

public sealed class CrosshairOverlayWindow : Window
{
    private AppSettings _settings;
    private const int GwlExStyle = -20;
    private const long WsExTransparent = 0x00000020L;
    private const long WsExLayered = 0x00080000L;
    private const long WsExToolWindow = 0x00000080L;
    private const long WsExNoActivate = 0x08000000L;

    public CrosshairOverlayWindow(AppSettings settings)
    {
        _settings = settings;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        IsHitTestVisible = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        UpdateVirtualBounds();
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        Closed += (_, _) => SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
    }

    public void UpdateSettings(AppSettings settings)
    {
        _settings = settings;
        InvalidateVisual();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        var style = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
        style |= WsExTransparent | WsExLayered | WsExToolWindow | WsExNoActivate;
        SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(style));
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (!_settings.CrosshairEnabled) return;
        var profile = SettingsToProfile(_settings);
        var center = new Point(SystemParameters.PrimaryScreenWidth / 2 - SystemParameters.VirtualScreenLeft + _settings.CrosshairX,
                               SystemParameters.PrimaryScreenHeight / 2 - SystemParameters.VirtualScreenTop + _settings.CrosshairY);
        CrosshairPainter.Draw(dc, profile, center);
    }

    private void UpdateVirtualBounds()
    {
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = Math.Max(1, SystemParameters.VirtualScreenWidth);
        Height = Math.Max(1, SystemParameters.VirtualScreenHeight);
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.Invoke(() => { UpdateVirtualBounds(); InvalidateVisual(); });
    }

    public static CrosshairProfile SettingsToProfile(AppSettings s) => new()
    {
        X = s.CrosshairX, Y = s.CrosshairY, HorizontalLength = s.HorizontalLength,
        VerticalLength = s.VerticalLength, Gap = s.CrosshairGap, Thickness = s.CrosshairThickness,
        Opacity = s.CrosshairOpacity, CenterDot = s.CenterDot, Outline = s.CrosshairOutline,
        Color = s.CrosshairColor, Shape = s.CrosshairShape
    };

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
}
