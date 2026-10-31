using EmptySpace.Dsp.Parameters;

namespace EmptySpace.Ui;

/// <summary>
/// A segmented pill selector: a dim small-caps caption followed by an outlined pill split into one
/// segment per choice (the parameter's <see cref="ParamInfo.Items"/>), the active one filled and its
/// text knocked out in the panel colour. Clicking a segment selects it outright (rather than cycling),
/// so a two-state control like FREEZE reads as a switch; double-click resets to the first choice.
/// With <paramref name="emphasizeOn"/> the non-zero state fills in the brighter latch colour, so an
/// engaged FREEZE — which mutes the input and holds the tail indefinitely — is unmistakable.
///
/// Only the painted ink is clickable: the caption and every segment label are measured once on the
/// first paint and cached, both to keep blank panel inert and to keep repaints free of text-layout
/// calls.
/// </summary>
internal sealed class BarSelectorWidget(string caption, IEditorParameters parameters, ParamId id, RectangleF bounds, bool emphasizeOn = false) : Widget(caption, parameters, id, bounds)
{
    private const float CaptionGap = 10f;
    private const float SegmentPadding = 11f;
    private const float PillInset = 2f;
    private const float SlideMs = 200f;

    private float captionWidth = -1f;
    private float segmentWidth;
    private RectangleF pillRect;
    private RectangleF itemBounds;

    // Marker slide, in segment units: 0 = first segment, 1 = second, fractional while in flight.
    private float markerPosition;
    private float slideFrom;
    private int slideTarget = -1;
    private long slideStartMs;

    private IReadOnlyList<string> Names => Info.Items;

    private int Index => ParameterTable.SwitchIndex(RawValue, Names.Count);

    public override RectangleF HitBounds => captionWidth < 0f ? Bounds : itemBounds;

    public override void OnPress(PointF point)
    {
        if (captionWidth < 0f || !pillRect.Contains(point))
            return;

        var segment = (int)MathF.Floor((point.X - pillRect.Left) / segmentWidth);

        SetRaw(Math.Clamp(segment, 0, Names.Count - 1));
    }

    public override void OnReset() => SetRaw(0f);

    public override bool Animate(long nowMs)
    {
        SnapIfUnset();

        var target = Index;
        if (target != slideTarget)
        {
            slideFrom = markerPosition;
            slideTarget = target;
            slideStartMs = nowMs;
        }

        if (markerPosition == slideTarget)
            return false;

        var t = (nowMs - slideStartMs) / SlideMs;
        markerPosition = t >= 1f ? slideTarget : slideFrom + (slideTarget - slideFrom) * Ease(t);

        return true;
    }

    protected override void OnPaint(Graphics g, EditorTheme theme)
    {
        Measure(g, theme);
        SnapIfUnset();

        var latched = emphasizeOn && Index > 0;
        g.DrawString(Name, theme.LabelFont, latched ? theme.TextBrightBrush : theme.TextDimBrush, Bounds, theme.BarFormat);

        var fill = latched ? theme.LatchBrush : theme.ValueBrush;
        using (var pill = EditorDraw.RoundedRectangle(pillRect, pillRect.Height / 2f))
            g.DrawPath(theme.PillPen, pill);

        var markerRect = new RectangleF(pillRect.Left + markerPosition * segmentWidth + PillInset, pillRect.Top + PillInset, segmentWidth - 2f * PillInset, pillRect.Height - 2f * PillInset);
        using (var marker = EditorDraw.RoundedRectangle(markerRect, markerRect.Height / 2f))
            g.FillPath(fill, marker);

        for (var i = 0; i < Names.Count; i++)
        {
            var segment = new RectangleF(pillRect.Left + i * segmentWidth, pillRect.Top, segmentWidth, pillRect.Height);

            var covered = MathF.Abs(markerPosition - i) < 0.5f;
            EditorDraw.DrawCentered(g, theme, Names[i], theme.BarFont, covered ? theme.PanelBrush : theme.TextDimBrush, segment);
        }
    }

    private static float Ease(float t) => t * t * (3f - 2f * t);

    private void SnapIfUnset()
    {
        if (slideTarget >= 0)
            return;

        slideTarget = Index;
        markerPosition = slideTarget;
    }

    private void Measure(Graphics g, EditorTheme theme)
    {
        if (captionWidth >= 0f)
            return;

        captionWidth = g.MeasureString(Name, theme.LabelFont, int.MaxValue, theme.BarFormat).Width;

        var widest = 0f;
        foreach (var name in Names)
            widest = MathF.Max(widest, g.MeasureString(name, theme.BarFont, int.MaxValue, theme.BarFormat).Width);

        segmentWidth = widest + 2f * SegmentPadding;
        pillRect = new RectangleF(Bounds.Left + captionWidth + CaptionGap, Bounds.Top, segmentWidth * Names.Count, Bounds.Height);
        itemBounds = new RectangleF(Bounds.Left, Bounds.Top, pillRect.Right - Bounds.Left, Bounds.Height);
    }
}
