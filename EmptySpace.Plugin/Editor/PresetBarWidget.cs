using System.Drawing.Drawing2D;
using EmptySpace.Dsp.Shared;
using EmptySpace.Plugin.Parameters;
using Jacobi.Vst.Plugin.Framework;

namespace EmptySpace.Plugin.Editor;

/// <summary>
/// The PRESETS item in the editor's top strip, VVV-style: a white "PRESETS:" caption, the current
/// preset name in the accent colour, and ◀ ▶ step arrows at the item's right edge. Clicking the name
/// opens an owner-drawn list of the factory voicings (<see cref="ReverbPresets.All"/>) that falls
/// below the strip, or rises above it wherever the strip has room overhead; the arrows
/// step prev/next with wrap. Selecting a row is a UI macro over the existing parameters — every
/// value is written through <c>ActiveParameter.Value</c>, the same path as a knob gesture, so the
/// host is notified, automation records the moves, and the engines' glide/crossfade machinery keeps
/// the jump click-free. There is no host-facing preset state: the shown name is <b>derived</b> each
/// sync tick by matching the live values against the table (ε 0.005 in normalized space, Pre-Delay
/// compared /200 — a VST2 normalize round-trip is not bit-exact), so a hand-tweak honestly reads
/// Custom and a reloaded project re-labels itself for free. The overlay is painted last and
/// hit-tested first; it closes on selection or any outside click (the click is swallowed). Unlike
/// the MOD widgets it never dims — presets are engine-agnostic (selecting one may itself flip Mode).
///
/// The bar owns whole click gestures rather than single presses: WinForms delivers Down(1), Up,
/// Down(2), DoubleClick for a double-click, so once a press here has acted, the rest of that gesture
/// must not reach the panel underneath — otherwise double-clicking a list row resets whichever knob
/// the overlay was covering, corrupting the preset just applied.
/// </summary>
internal sealed class PresetBarWidget
{
    private const float MatchEpsilon = 0.005f;
    private const float CaptionWidth = 100f;
    private const float ArrowWidth = 22f;
    private const float ArrowGap = 6f;
    private const float RowHeight = 22f;
    private const float RowIndent = 12f;
    private const float OverlayPadding = 4f;
    private const float OverlayWidth = 210f;
    private const float OverlayGap = 2f;
    private const float OverlayRadius = 10f;
    private const float OverlayRuleHeight = 2f;

    private readonly (VstParameterManager Manager, Func<ReverbPreset, float> Target, float Scale)[] bindings;
    private readonly RectangleF openRect;
    private readonly RectangleF leftArrowRect;
    private readonly RectangleF rightArrowRect;
    private readonly RectangleF nameRect;
    private readonly RectangleF overlayRect;

    private int current;
    private int lastSelected;
    private int hoverRow = -1;
    private bool gestureOwned;

    public PresetBarWidget(ReverbParameters parameters, RectangleF strip)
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

        rightArrowRect = new RectangleF(strip.Right - ArrowWidth, strip.Top, ArrowWidth, strip.Height);
        leftArrowRect = new RectangleF(strip.Right - 2f * ArrowWidth - ArrowGap, strip.Top, ArrowWidth, strip.Height);
        nameRect = new RectangleF(strip.Left + CaptionWidth, strip.Top, leftArrowRect.Left - 8f - strip.Left - CaptionWidth, strip.Height);
        openRect = new RectangleF(strip.Left, strip.Top, leftArrowRect.Left - 8f - strip.Left, strip.Height);

        var overlayHeight = ReverbPresets.All.Count * RowHeight + 2f * OverlayPadding;
        var overlayTop = strip.Top - OverlayGap - overlayHeight;
        if (overlayTop < 0f)
            overlayTop = strip.Bottom + OverlayGap;

        var overlayLeft = MathF.Min(openRect.Left, strip.Right - OverlayWidth);
        overlayRect = new RectangleF(overlayLeft, overlayTop, OverlayWidth, overlayHeight);

        current = Derive();
        lastSelected = Math.Max(0, current);
    }

    public bool OverlayOpen
    {
        get;
        private set;
    }

    public RectangleF NameBounds => nameRect;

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

    public bool OnPress(PointF point, int clicks)
    {
        if (clicks <= 1)
            gestureOwned = false;

        if (OverlayOpen)
        {
            var row = RowAt(point);
            if (row >= 0)
                Apply(row);

            OverlayOpen = false;
            hoverRow = -1;
            gestureOwned = true;

            return true;
        }

        if (gestureOwned && overlayRect.Contains(point))
            return true;

        if (leftArrowRect.Contains(point))
        {
            Step(-1);
            gestureOwned = true;

            return true;
        }

        if (rightArrowRect.Contains(point))
        {
            Step(1);
            gestureOwned = true;

            return true;
        }

        if (openRect.Contains(point))
        {
            OverlayOpen = true;
            hoverRow = -1;
            gestureOwned = true;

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

    public bool OnDoublePress() => gestureOwned;

    public void Paint(Graphics g, EditorTheme theme)
    {
        g.DrawString("PRESET", theme.LabelFont, theme.TextDimBrush, new RectangleF(openRect.Left, openRect.Top, CaptionWidth, openRect.Height), theme.BarFormat);

        using (var field = EditorDraw.RoundedRectangle(nameRect, nameRect.Height / 2f))
            g.DrawPath(theme.PillPen, field);

        g.DrawString(CurrentLabel, theme.BarFont, current >= 0 ? theme.ValueBrush : theme.TextDimBrush, nameRect, theme.CenteredFormat);

        DrawArrow(g, theme, leftArrowRect, -1f);
        DrawArrow(g, theme, rightArrowRect, 1f);
    }

    public void PaintOverlay(Graphics g, EditorTheme theme)
    {
        if (!OverlayOpen)
            return;

        using var path = EditorDraw.RoundedRectangle(overlayRect, OverlayRadius);
        g.FillPath(theme.CardBrush, path);

        var clip = g.ClipBounds;
        g.SetClip(path, CombineMode.Intersect);
        g.FillRectangle(theme.ValueBrush, overlayRect.Left, overlayRect.Top, overlayRect.Width, OverlayRuleHeight);

        for (var i = 0; i < ReverbPresets.All.Count; i++)
        {
            var row = RowRect(i);
            if (i == hoverRow)
            {
                using var hover = new SolidBrush(Color.FromArgb(0x30, theme.ValueBrush.Color));
                g.FillRectangle(hover, row);
            }

            var brush = i == current ? theme.ValueBrush : theme.TextBrightBrush;
            g.DrawString(ReverbPresets.All[i].Name, theme.ValueFont, brush, new RectangleF(row.Left + RowIndent, row.Top, row.Width - RowIndent, row.Height), theme.RowFormat);
        }

        g.SetClip(clip);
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

        var row = (int)MathF.Floor((point.Y - overlayRect.Top - OverlayPadding) / RowHeight);

        return row >= 0 && row < ReverbPresets.All.Count ? row : -1;
    }

    private RectangleF RowRect(int index) => new(overlayRect.Left + OverlayPadding, overlayRect.Top + OverlayPadding + index * RowHeight, overlayRect.Width - 2f * OverlayPadding, RowHeight);

    private static void DrawArrow(Graphics g, EditorTheme theme, RectangleF zone, float direction)
    {
        float cx = zone.Left + zone.Width / 2f, cy = zone.Top + zone.Height / 2f;
        PointF[] triangle =
        [
            new(cx - direction * 4f, cy - 6f),
            new(cx - direction * 4f, cy + 6f),
            new(cx + direction * 5f, cy),
        ];

        g.FillPolygon(theme.ValueBrush, triangle);
    }
}
