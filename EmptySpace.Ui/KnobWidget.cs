using EmptySpace.Dsp.Parameters;

namespace EmptySpace.Ui;

/// <summary>
/// A ring-gauge knob: the value is the length of a coloured arc swept over a dark track, tipped by a
/// dot that rides its end — no filled disc, no pointer through the middle. The label sits along the
/// cell's top edge in dim small caps and the value along the bottom in bright bold, so the cell
/// rectangle fully describes the layout. Headline knobs (MIX / PREDELAY) take the section title font
/// for their label. The value reads in the parameter's own format (<see cref="ParamInfo.Format"/>).
/// Every brush and pen comes from the theme's per-section <see cref="KnobPalette"/>, so a repaint
/// creates nothing.
/// </summary>
internal sealed class KnobWidget(string name, IEditorParameters parameters, ParamId id, RectangleF bounds, float radius, KnobPalette palette, bool headline = false) : RotaryWidget(name, parameters, id, bounds)
{
    private const float TextBand = 18f;
    private const float MarkerRadius = 3.4f;
    private const float MarkerRadiusHeld = 4.6f;

    protected override void OnPaint(Graphics g, EditorTheme theme)
    {
        var labelRect = new RectangleF(Bounds.Left, Bounds.Top, Bounds.Width, TextBand);
        var valueRect = new RectangleF(Bounds.Left, Bounds.Bottom - TextBand, Bounds.Width, TextBand);
        EditorDraw.DrawCentered(g, theme, Name.ToUpperInvariant(), headline ? theme.SectionFont : theme.LabelFont, theme.TextDimBrush, labelRect);

        var center = new PointF(Bounds.Left + Bounds.Width / 2f, (labelRect.Bottom + valueRect.Top) / 2f);

        float x = center.X - radius, y = center.Y - radius, d = radius * 2f;
        g.DrawArc(Pressed ? theme.TrackHeldPen : theme.TrackPen, x, y, d, d, StartAngle, SweepAngle);

        var sweep = SweepAngle * Position;
        if (sweep > 0.5f)
            g.DrawArc(Pressed ? palette.ArcHeld : palette.Arc, x, y, d, d, StartAngle, sweep);

        var marker = Pressed ? MarkerRadiusHeld : MarkerRadius;
        var angle = IndicatorAngle;
        float mx = center.X + MathF.Cos(angle) * radius, my = center.Y + MathF.Sin(angle) * radius;
        g.FillEllipse(palette.Marker, mx - marker, my - marker, marker * 2f, marker * 2f);

        EditorDraw.DrawCentered(g, theme, Info.Format(RawValue), theme.ValueFont, theme.TextBrightBrush, valueRect);
    }
}
