namespace BLOODLINE_X.Models;

public sealed class AppSettings
{
    public bool MacroEnabled { get; set; } = true;
    public int MacroHoldMs { get; set; } = 30;
    public string ToggleHotkey { get; set; } = "Delete";
    public long TotalCombos { get; set; }
    public bool CrosshairEnabled { get; set; }
    public int CrosshairX { get; set; }
    public int CrosshairY { get; set; }
    public int HorizontalLength { get; set; } = 12;
    public int VerticalLength { get; set; } = 12;
    public int CrosshairGap { get; set; } = 4;
    public int CrosshairThickness { get; set; } = 2;
    public int CrosshairOpacity { get; set; } = 100;
    public int CrosshairSize { get; set; } = 12;
    public bool CenterDot { get; set; } = true;
    public bool CrosshairOutline { get; set; } = true;
    public string CrosshairColor { get; set; } = "#B6FF35";
    public string CrosshairShape { get; set; } = "Cross";
    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; }
    public bool MinimizeToTray { get; set; }
    public bool AnimationsEnabled { get; set; } = true;
    public bool NotificationsEnabled { get; set; } = true;
    public string DefaultCrosshairProfile { get; set; } = "Default";
    public List<CrosshairProfile> CrosshairProfiles { get; set; } = [new CrosshairProfile { Name = "Default" }];
}

public sealed class CrosshairProfile
{
    public string Name { get; set; } = "Default";
    public int X { get; set; }
    public int Y { get; set; }
    public int HorizontalLength { get; set; } = 12;
    public int VerticalLength { get; set; } = 12;
    public int Gap { get; set; } = 4;
    public int Thickness { get; set; } = 2;
    public int Opacity { get; set; } = 100;
    public bool CenterDot { get; set; } = true;
    public bool Outline { get; set; } = true;
    public string Color { get; set; } = "#B6FF35";
    public string Shape { get; set; } = "Cross";
}
