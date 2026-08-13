using Jacobi.Vst.Plugin.Framework;

namespace EmptySpace.Plugin.Editor;

/// <summary>
/// The DECAY centrepiece: the same ring gauge as every other knob, scaled up and given a graduated
/// tick scale inside the ring, with the value reading large in the middle of the dial instead of
/// under it. Same drag/wheel/double-click gestures as the small rotaries; all resources come off the
/// theme, so the frame costs no GDI+ handles.
/// </summary>
internal sealed class DecayKnobWidget(string name, VstParameterManager manager, float min, float max, float defaultValue, RectangleF bounds, float outerRadius, Func<float, string> format) : RotaryWidget(name, manager, min, max, defaultValue, bounds)
{
    private const float TextBand = 20f;
    private const float MarkerRadius = 6f;
    private const float MarkerRadiusHeld = 8f;
    private const int TickCount = 10;
    private const float TickInset = 11f;
    private const float TickLength = 7f;
    private const float DegreesToRadians = MathF.PI / 180f;

    protected override void OnPaint(Graphics g, EditorTheme theme)
    {
        var labelRect = new RectangleF(Bounds.Left, Bounds.Top, Bounds.Width, TextBand);
        EditorDraw.DrawCentered(g, theme, Name, theme.SectionFont, theme.TextDimBrush, labelRect);

        var center = new PointF(Bounds.Left + Bounds.Width / 2f, (labelRect.Bottom + Bounds.Bottom) / 2f);
        for (var i = 0; i <= TickCount; i++)
        {
            var tick = (StartAngle + SweepAngle * i / TickCount) * DegreesToRadians;
            float cos = MathF.Cos(tick), sin = MathF.Sin(tick);
            var inner = outerRadius - TickInset - TickLength;
            var outer = outerRadius - TickInset;
            g.DrawLine(theme.TickPen, center.X + cos * inner, center.Y + sin * inner, center.X + cos * outer, center.Y + sin * outer);
        }

        float x = center.X - outerRadius, y = center.Y - outerRadius, d = outerRadius * 2f;
        g.DrawArc(Pressed ? theme.DecayTrackHeldPen : theme.DecayTrackPen, x, y, d, d, StartAngle, SweepAngle);

        var sweep = SweepAngle * Position;
        if (sweep > 0.5f)
            g.DrawArc(Pressed ? theme.DecayArcHeldPen : theme.DecayArcPen, x, y, d, d, StartAngle, sweep);

        var marker = Pressed ? MarkerRadiusHeld : MarkerRadius;
        var angle = IndicatorAngle;
        float mx = center.X + MathF.Cos(angle) * outerRadius, my = center.Y + MathF.Sin(angle) * outerRadius;
        g.FillEllipse(theme.DecayMarkerBrush, mx - marker, my - marker, marker * 2f, marker * 2f);

        var readout = new RectangleF(center.X - outerRadius, center.Y - TextBand, outerRadius * 2f, TextBand * 2f);
        EditorDraw.DrawCentered(g, theme, format(RawValue), theme.BigValueFont, theme.TextBrightBrush, readout);
    }
}
