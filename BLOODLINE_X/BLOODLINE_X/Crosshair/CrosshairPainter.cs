using System.Windows;
using System.Windows.Media;
using BLOODLINE_X.Models;

namespace BLOODLINE_X.Crosshair;

public static class CrosshairPainter
{
    public static void Draw(DrawingContext dc, CrosshairProfile profile, Point center, double scale = 1)
    {
        Color color;
        try { color = (Color)new ColorConverter().ConvertFromString(profile.Color)!; }
        catch { color = Color.FromRgb(182, 255, 53); }
        color.A = (byte)Math.Clamp(profile.Opacity * 255 / 100, 0, 255);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        var thickness = Math.Max(1, profile.Thickness * scale);
        var gap = Math.Max(0, profile.Gap * scale);
        var horizontal = Math.Max(1, profile.HorizontalLength * scale);
        var vertical = Math.Max(1, profile.VerticalLength * scale);
        var outlinePen = profile.Outline ? new Pen(new SolidColorBrush(Color.FromArgb(color.A, 0, 0, 0)), thickness + 2 * scale) : null;
        var pen = new Pen(brush, thickness);
        pen.StartLineCap = PenLineCap.Square;
        pen.EndLineCap = PenLineCap.Square;
        outlinePen?.Freeze();
        pen.Freeze();

        void Line(Point a, Point b)
        {
            if (outlinePen is not null) dc.DrawLine(outlinePen, a, b);
            dc.DrawLine(pen, a, b);
        }

        if (profile.Shape is "Cross" or "Cross + Dot")
        {
            Line(new Point(center.X - gap - horizontal, center.Y), new Point(center.X - gap, center.Y));
            Line(new Point(center.X + gap, center.Y), new Point(center.X + gap + horizontal, center.Y));
            Line(new Point(center.X, center.Y - gap - vertical), new Point(center.X, center.Y - gap));
            Line(new Point(center.X, center.Y + gap), new Point(center.X, center.Y + gap + vertical));
        }
        else if (profile.Shape == "Circle")
        {
            var radius = Math.Max(3, (horizontal + vertical) / 2);
            if (outlinePen is not null) dc.DrawEllipse(null, outlinePen, center, radius, radius);
            dc.DrawEllipse(null, pen, center, radius, radius);
        }
        else if (profile.Shape == "Dot")
        {
            var radius = Math.Max(1.5, thickness * 1.2);
            dc.DrawEllipse(brush, outlinePen, center, radius, radius);
        }

        if (profile.CenterDot && profile.Shape != "Dot")
        {
            var radius = Math.Max(1.2, thickness * 0.9);
            dc.DrawEllipse(brush, outlinePen, center, radius, radius);
        }
    }
}

public sealed class CrosshairPreview : FrameworkElement
{
    public CrosshairProfile Profile { get; set; } = new();

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(12, 19, 14)), null, new Rect(0, 0, ActualWidth, ActualHeight));
        var center = new Point(ActualWidth / 2 + Profile.X, ActualHeight / 2 + Profile.Y);
        CrosshairPainter.Draw(dc, Profile, center, 1);
    }
}
