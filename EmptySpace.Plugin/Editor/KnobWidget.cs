using System.Drawing.Drawing2D;
using Jacobi.Vst.Plugin.Framework;

namespace EmptySpace.Plugin.Editor;

/// <summary>
/// A rotary knob: a vertical drag turns it, double-click resets to default, the wheel nudges it.
/// The arc sweeps 270° clockwise from the 7:30 position, with the filled portion showing the value.
/// </summary>
internal sealed class KnobWidget(string name, VstParameterManager manager, float min, float max, float defaultValue, RectangleF bounds, float radius, Func<float, string> format) : Widget(name, manager, min, max, defaultValue, bounds)
{
    private const float StartAngle = 135f;   // 7:30 o'clock
    private const float SweepAngle = 270f;   // clockwise to 4:30 o'clock
    private const float DragRange = 200f;    // pixels of travel for a full 0..1 sweep

    private readonly PointF center = new(bounds.Left + bounds.Width / 2f, bounds.Top + 22f + radius);
    private float dragStart;

    public override void OnPress(PointF point) => dragStart = Position;

    public override void OnDrag(float deltaY, bool fine)
    {
        var sensitivity = 1f / DragRange * (fine ? 0.25f : 1f);

        SetPosition(dragStart + -deltaY * sensitivity);
    }

    public override void OnWheel(int detents, bool fine) => SetPosition(Position + detents * (fine ? 0.005f : 0.02f));

    public override void Paint(Graphics g, EditorTheme theme)
    {
        DrawCentered(g, Name.ToUpperInvariant(), theme.LabelFont, theme.TextDimBrush, new RectangleF(Bounds.Left, Bounds.Top, Bounds.Width, 16f));

        float x = center.X - radius, y = center.Y - radius, d = radius * 2f;
        var sweep = SweepAngle * Position;

        g.DrawArc(theme.TrackPen, x, y, d, d, StartAngle, SweepAngle);
        if (sweep > 0.5f)
            g.DrawArc(theme.AccentPen, x, y, d, d, StartAngle, sweep);

        var faceRadius = radius - 7f;
        var faceRect = new RectangleF(center.X - faceRadius, center.Y - faceRadius, faceRadius * 2f, faceRadius * 2f);
        using (var facePath = new GraphicsPath())
        {
            facePath.AddEllipse(faceRect);
            using var faceBrush = new PathGradientBrush(facePath);
            faceBrush.CenterColor = theme.KnobFaceTop;
            faceBrush.SurroundColors = [theme.KnobFaceBottom];

            g.FillPath(faceBrush, facePath);
        }
        g.DrawEllipse(theme.EdgePen, faceRect);

        var angle = (StartAngle + sweep) * (float)(Math.PI / 180.0);
        float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
        var from = new PointF(center.X + cos * faceRadius * 0.35f, center.Y + sin * faceRadius * 0.35f);
        var to = new PointF(center.X + cos * (faceRadius - 3f), center.Y + sin * (faceRadius - 3f));
        g.DrawLine(theme.IndicatorPen, from, to);

        DrawCentered(g, format(RawValue), theme.ValueFont, theme.TextBrightBrush, new RectangleF(Bounds.Left, center.Y + radius + 2f, Bounds.Width, 16f));
    }

    private static void DrawCentered(Graphics g, string text, Font font, Brush brush, RectangleF rect)
    {
        using var format = new StringFormat();
        format.Alignment = StringAlignment.Center;
        format.LineAlignment = StringAlignment.Center;

        g.DrawString(text, font, brush, rect, format);
    }
}
