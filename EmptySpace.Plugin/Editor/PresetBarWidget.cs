using EmptySpace.Dsp.Shared;
using EmptySpace.Plugin.Parameters;
using Jacobi.Vst.Plugin.Framework;

namespace EmptySpace.Plugin.Editor;

/// <summary>
/// The PRESET bar in the editor's bottom strip: a ◀ | name | ▶ field whose name click opens an
/// owner-drawn list of the factory voicings (<see cref="ReverbPresets.All"/>), with the arrows
/// stepping prev/next with wrap. Selecting a row is a UI macro over the existing parameters — every
/// value is written through <c>ActiveParameter.Value</c>, the same path as a knob gesture, so the
/// host is notified, automation records the moves, and the engines' glide/crossfade machinery keeps
/// the jump click-free. There is no host-facing preset state: the shown name is <b>derived</b> each
/// sync tick by matching the live values against the table (ε 0.005 in normalized space, Pre-Delay
/// compared /200 — a VST2 normalize round-trip is not bit-exact), so a hand-tweak honestly reads
/// Custom and a reloaded project re-labels itself for free. The overlay is painted last and
/// hit-tested first; it closes on selection or any outside click (the click is swallowed). Unlike
/// the MOD widgets it never dims — presets are engine-agnostic (selecting one may itself flip Mode).
/// </summary>
internal sealed class PresetBarWidget
{
    private const float MatchEpsilon = 0.005f;
    private const float ArrowWidth = 24f;
    private const float RowHeight = 22f;
    private const float OverlayPadding = 4f;

    private readonly (VstParameterManager Manager, Func<ReverbPreset, float> Target, float Scale)[] bindings;
    private readonly RectangleF fieldRect;
    private readonly RectangleF leftArrowRect;
    private readonly RectangleF rightArrowRect;
    private readonly RectangleF nameRect;
    private readonly RectangleF overlayRect;

    private int current;
    private int lastSelected;
    private int hoverRow = -1;

    public PresetBarWidget(ReverbParameters parameters, RectangleF field)
    {
        bindings =
        [
            (parameters.MixManager, p => p.Mix, 1f),
            (parameters.SizeManager, p => p.Size, 1f),
            (parameters.DampingManager, p => p.Damping, 1f),
            (parameters.WidthManager, p => p.Width, 1f),
            (parameters.PreDelayManager, p => p.PreDelayMs, 200f),
            (parameters.FreezeManager, p => p.Freeze ? 1f : 0f, 1f),
            (parameters.ModeManager, p => (float)p.Mode, 1f),
            (parameters.BassManager, p => p.Bass, 1f),
            (parameters.ModDepthManager, p => p.ModDepth, 1f),
            (parameters.ModRateManager, p => p.ModRate, 1f),
            (parameters.HighCutManager, p => p.HighCut, 1f),
            (parameters.LowCutManager, p => p.LowCut, 1f),
            (parameters.DiffusionManager, p => p.Diffusion, 1f),
            (parameters.ModShapeManager, p => p.ModDrift ? 1f : 0f, 1f),
        ];

        fieldRect = field;
        leftArrowRect = new RectangleF(field.Left, field.Top, ArrowWidth, field.Height);
        rightArrowRect = new RectangleF(field.Right - ArrowWidth, field.Top, ArrowWidth, field.Height);
        nameRect = new RectangleF(field.Left + ArrowWidth, field.Top, field.Width - 2f * ArrowWidth, field.Height);

        var overlayHeight = ReverbPresets.All.Count * RowHeight + 2f * OverlayPadding;
        overlayRect = new RectangleF(field.Left, field.Top - 2f - overlayHeight, field.Width, overlayHeight);

        current = Derive();
        lastSelected = Math.Max(0, current);
    }

    public bool OverlayOpen
    {
        get;
        private set;
    }

    private string CurrentLabel => current >= 0 ? ReverbPresets.All[current].Name : "Custom";

    public bool Sync()
    {
        var derived = Derive();
        if (derived == current)
            return false;

        current = derived;
        if (derived >= 0)
            lastSelected = derived;

        return true;
    }

    public bool OnPress(PointF point)
    {
        if (OverlayOpen)
        {
            var row = RowAt(point);
            if (row >= 0)
                Apply(row);

            OverlayOpen = false;
            hoverRow = -1;

            return true;
        }

        if (leftArrowRect.Contains(point))
        {
            Step(-1);
            return true;
        }

        if (rightArrowRect.Contains(point))
        {
            Step(1);
            return true;
        }

        if (fieldRect.Contains(point))
        {
            OverlayOpen = true;
            hoverRow = -1;
            return true;
        }

        return false;
    }

    public bool OnMove(PointF point)
    {
        if (!OverlayOpen)
            return false;

        var row = RowAt(point);
        if (row == hoverRow)
            return false;

        hoverRow = row;

        return true;
    }

    public bool OnDoublePress(PointF point)
    {
        if (OverlayOpen || leftArrowRect.Contains(point) || rightArrowRect.Contains(point))
            return OnPress(point);

        return fieldRect.Contains(point);
    }

    public void Paint(Graphics g, EditorTheme theme)
    {
        using (var path = EditorDraw.RoundedRectangle(fieldRect, 6f))
        {
            using (var fill = new SolidBrush(theme.KnobFaceTop))
                g.FillPath(fill, path);

            using var border = new Pen(theme.KnobEdge, 1.4f);
            g.DrawPath(border, path);
        }

        using (var separator = new Pen(theme.KnobEdge, 1f))
        {
            g.DrawLine(separator, nameRect.Left, fieldRect.Top + 4f, nameRect.Left, fieldRect.Bottom - 4f);
            g.DrawLine(separator, nameRect.Right, fieldRect.Top + 4f, nameRect.Right, fieldRect.Bottom - 4f);
        }

        DrawArrow(g, theme, leftArrowRect, -1f);
        DrawArrow(g, theme, rightArrowRect, 1f);

        EditorDraw.DrawCentered(g, CurrentLabel, theme.ValueFont, current >= 0 ? theme.TextBrightBrush : theme.TextDimBrush, nameRect);
    }

    public void PaintOverlay(Graphics g, EditorTheme theme)
    {
        if (!OverlayOpen)
            return;

        using (var path = EditorDraw.RoundedRectangle(overlayRect, 8f))
        {
            using (var fill = new SolidBrush(Color.FromArgb(0xF2, theme.BackgroundBottom)))
                g.FillPath(fill, path);

            using var border = new Pen(theme.KnobEdge, 1.4f);
            g.DrawPath(border, path);
        }

        using var format = new StringFormat();
        
        format.Alignment = StringAlignment.Near;
        format.LineAlignment = StringAlignment.Center;

        for (var i = 0; i < ReverbPresets.All.Count; i++)
        {
            var row = RowRect(i);
            if (i == hoverRow)
            {
                using var hover = new SolidBrush(Color.FromArgb(0x28, theme.Accent));
                g.FillRectangle(hover, row);
            }

            var brush = i == current ? theme.AccentBrush : theme.TextBrightBrush;
            g.DrawString(ReverbPresets.All[i].Name, theme.ValueFont, brush, new RectangleF(row.Left + 12f, row.Top, row.Width - 12f, row.Height), format);
        }
    }

    private void Apply(int index)
    {
        var preset = ReverbPresets.All[index];
        foreach (var (manager, target, _) in bindings)
        {
            var parameter = manager.ActiveParameter;
            parameter?.Value = target(preset);
        }

        lastSelected = index;
        current = Derive();
    }

    private void Step(int direction)
    {
        var count = ReverbPresets.All.Count;
        var anchor = current >= 0 ? current : lastSelected;

        Apply(((anchor + direction) % count + count) % count);
    }

    private int Derive()
    {
        for (var i = 0; i < ReverbPresets.All.Count; i++)
            if (Matches(ReverbPresets.All[i]))
                return i;

        return -1;
    }

    private bool Matches(ReverbPreset preset)
    {
        foreach (var (manager, target, scale) in bindings)
            if (MathF.Abs(manager.CurrentValue - target(preset)) / scale > MatchEpsilon)
                return false;

        return true;
    }

    private int RowAt(PointF point)
    {
        if (!overlayRect.Contains(point))
            return -1;

        var row = (int)((point.Y - overlayRect.Top - OverlayPadding) / RowHeight);

        return row >= 0 && row < ReverbPresets.All.Count ? row : -1;
    }

    private RectangleF RowRect(int index) => new(overlayRect.Left + OverlayPadding, overlayRect.Top + OverlayPadding + index * RowHeight, overlayRect.Width - 2f * OverlayPadding, RowHeight);

    private static void DrawArrow(Graphics g, EditorTheme theme, RectangleF zone, float direction)
    {
        float cx = zone.Left + zone.Width / 2f, cy = zone.Top + zone.Height / 2f;
        PointF[] triangle =
        [
            new(cx - direction * 3f, cy - 4.5f),
            new(cx - direction * 3f, cy + 4.5f),
            new(cx + direction * 4f, cy),
        ];

        g.FillPolygon(theme.TextDimBrush, triangle);
    }
}
