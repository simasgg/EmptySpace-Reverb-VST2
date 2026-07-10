using System.Drawing.Drawing2D;
using System.Drawing.Text;
using EmptySpace.Plugin.Parameters;
using Jacobi.Vst.Plugin.Framework;

namespace EmptySpace.Plugin.Editor;

/// <summary>
/// The plugin's custom editor surface: a MIX / DECAY / PRE-DELAY slider cluster, owner-drawn knobs
/// (Width plus the DAMPING and MOD groups) and a Freeze latch, bound to the plugin's parameters. A
/// timer polls the parameters so host automation is reflected live; user gestures write straight back
/// to the host. This runs on the UI thread only — it never touches the audio path, so there are no
/// real-time constraints here.
/// </summary>
internal sealed class ReverbEditorControl : UserControl
{
    public const int EditorWidth = 700;
    public const int EditorHeight = 300;
    private const float SideMargin = 18f;
    private const float DividerY = 50f;
    private const float Row1Y = 58f;
    private const float Row2Y = 170f;
    private const float CellWidth = 106f;
    private const float CellHeight = 104f;
    private const float KnobRadius = 30f;
    private const float SliderWidth = 72f;
    private const float SliderGap = 2f;
    private const float SliderBottom = 270f;
    private const float SliderCol0 = SideMargin;
    private const float SliderCol1 = SliderCol0 + SliderWidth + SliderGap;
    private const float SliderCol2 = SliderCol1 + SliderWidth + SliderGap;

    // Middle column between the slider cluster and the group boxes: Width (top) / Freeze (bottom).
    private const float MidCol = 278f;

    // DAMPING + MOD group boxes: right of the middle column, same top/bottom as the sliders so the
    // framing elements match height. Each stacks two knobs under an accent title — DAMPING holds
    // HIGH + BASS, MOD holds DEPTH + RATE (the plate tank-LFO; dimmed while Freeverb is active).
    private const float GroupBoxWidth = 124f;
    private const float GroupBoxGap = 12f;
    private const float GroupTitleHeight = 22f;
    private const float GroupKnobRadius = 26f;
    private const float GroupKnobCellHeight = (SliderBottom - Row1Y - GroupTitleHeight) / 2f;
    private const float ModBoxRight = EditorWidth - SideMargin;
    private const float ModBoxLeft = ModBoxRight - GroupBoxWidth;
    private const float DampingBoxRight = ModBoxLeft - GroupBoxGap;
    private const float DampingBoxLeft = DampingBoxRight - GroupBoxWidth;

    private readonly EditorTheme theme = new();
    private readonly List<Widget> widgets = [];
    private readonly System.Windows.Forms.Timer syncTimer;

    private VstParameterManager? modeManager;
    private KnobWidget? modDepthKnob;
    private KnobWidget? modRateKnob;
    private Widget? active;
    private float dragStartY;
    private bool initialized;

    private bool FreeverbActive => modeManager?.CurrentValue >= 0.5f;

    private bool IsInteractive(Widget widget) => !FreeverbActive || (widget != modDepthKnob && widget != modRateKnob);

    public ReverbEditorControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.None;
        Size = new Size(EditorWidth, EditorHeight);
        BackColor = theme.BackgroundBottom;
        syncTimer = new System.Windows.Forms.Timer { Interval = 33 };
        syncTimer.Tick += OnSyncTick;
    }

    public void InitializeParameters(ReverbParameters parameters)
    {
        if (initialized)
            return;

        initialized = true;

        widgets.Add(new VerticalSliderWidget("Mix", parameters.MixManager, 0f, 1f, 0.30f, SliderCell(SliderCol0), FormatPercent));
        widgets.Add(new VerticalSliderWidget("Decay", parameters.SizeManager, 0f, 1f, 0.50f, SliderCell(SliderCol1), FormatPercent));
        widgets.Add(new VerticalSliderWidget("Pre-Delay", parameters.PreDelayManager, 0f, 200f, 10f, SliderCell(SliderCol2), FormatMs));

        widgets.Add(new KnobWidget("Width", parameters.WidthManager, 0f, 1f, 1.00f, Cell(MidCol, Row1Y), KnobRadius, FormatPercent));
        widgets.Add(new ToggleWidget("Freeze", parameters.FreezeManager, new RectangleF(MidCol, Row2Y + 22f, CellWidth, 60f)));

        const float groupKnobTop = Row1Y + GroupTitleHeight;
        widgets.Add(new KnobWidget("High", parameters.DampingManager, 0f, 1f, 0.50f, new RectangleF(DampingBoxLeft, groupKnobTop, GroupBoxWidth, GroupKnobCellHeight), GroupKnobRadius, FormatPercent));
        widgets.Add(new KnobWidget("Bass", parameters.BassManager, 0f, 1f, 0.50f, new RectangleF(DampingBoxLeft, groupKnobTop + GroupKnobCellHeight, GroupBoxWidth, GroupKnobCellHeight), GroupKnobRadius, FormatBass));

        modDepthKnob = new KnobWidget("Depth", parameters.ModDepthManager, 0f, 1f, 0.20f, new RectangleF(ModBoxLeft, groupKnobTop, GroupBoxWidth, GroupKnobCellHeight), GroupKnobRadius, FormatModDepth);
        modRateKnob = new KnobWidget("Rate", parameters.ModRateManager, 0f, 1f, 0.50f, new RectangleF(ModBoxLeft, groupKnobTop + GroupKnobCellHeight, GroupBoxWidth, GroupKnobCellHeight), GroupKnobRadius, FormatModRate);
        widgets.Add(modDepthKnob);
        widgets.Add(modRateKnob);

        modeManager = parameters.ModeManager;
        widgets.Add(new ModeWidget("Mode", parameters.ModeManager, new RectangleF(ModBoxRight - 108f, 13f, 108f, 26f), ["PLATE", "FREEVERB"]));

        syncTimer.Start();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        using (var background = new LinearGradientBrush(ClientRectangle, theme.BackgroundTop, theme.BackgroundBottom, 90f))
            g.FillRectangle(background, ClientRectangle);

        g.DrawString("EMPTYSPACE", theme.TitleFont, theme.TextBrightBrush, new PointF(SideMargin - 2f, 12f));
        var titleSize = g.MeasureString("EMPTYSPACE", theme.TitleFont);
        g.DrawString("reverb", theme.SubtitleFont, theme.TextDimBrush, new PointF(SideMargin - 4f + titleSize.Width, 19f));

        using (var divider = new Pen(theme.Divider, 1f))
            g.DrawLine(divider, SideMargin, DividerY, EditorWidth - SideMargin, DividerY);

        DrawGroupBox(g, "DAMPING", DampingBoxLeft);
        DrawGroupBox(g, "MOD", ModBoxLeft);

        foreach (var widget in widgets)
            widget.Paint(g, theme);

        if (FreeverbActive)
            DimModGroup(g);
    }

    private void DrawGroupBox(Graphics g, string title, float left)
    {
        var box = GroupBox(left);
        using (var path = EditorDraw.RoundedRectangle(box, 10f))
        {
            using (var fill = new SolidBrush(Color.FromArgb(38, 0, 0, 0)))
                g.FillPath(fill, path);

            using var border = new Pen(theme.KnobEdge, 1.4f);
            g.DrawPath(border, path);
        }

        EditorDraw.DrawCentered(g, title, theme.LabelFont, theme.AccentBrush, new RectangleF(box.Left, box.Top + 6f, box.Width, 16f));
    }

    private void DimModGroup(Graphics g)
    {
        using var path = EditorDraw.RoundedRectangle(GroupBox(ModBoxLeft), 10f);
        using var scrim = new SolidBrush(Color.FromArgb(150, theme.BackgroundBottom));
        g.FillPath(scrim, path);
    }

    private static RectangleF GroupBox(float left) => new(left, Row1Y, GroupBoxWidth, SliderBottom - Row1Y);

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;

        active = Find(e.Location);
        if (active == null)
            return;

        dragStartY = e.Y;
        active.OnPress(e.Location);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (active == null || e.Button != MouseButtons.Left)
            return;

        if (!IsInteractive(active))
        {
            active = null;
            return;
        }

        active.OnDrag(e.Y - dragStartY, (ModifierKeys & Keys.Shift) == Keys.Shift);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        active = null;
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        var widget = Find(e.Location);
        if (widget == null)
            return;

        widget.OnReset();
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        var widget = Find(e.Location);
        if (widget == null)
            return;

        widget.OnWheel(e.Delta / 120, (ModifierKeys & Keys.Shift) == Keys.Shift);
        Invalidate();
    }

    private void OnSyncTick(object? sender, EventArgs e)
    {
        var changed = false;
        foreach (var widget in widgets)
            if (widget != active)
                changed |= widget.Sync();

        if (changed)
            Invalidate();
    }

    private Widget? Find(Point point)
    {
        PointF p = point;
        for (var i = 0; i < widgets.Count; i++)
            if (IsInteractive(widgets[i]) && widgets[i].HitTest(p))
                return widgets[i];

        return null;
    }

    private static RectangleF Cell(float x, float y) => new(x, y, CellWidth, CellHeight);

    private static RectangleF SliderCell(float x) => new(x, Row1Y, SliderWidth, SliderBottom - Row1Y);

    private static string FormatPercent(float raw) => $"{(int)MathF.Round(raw * 100f)}%";

    private static string FormatMs(float raw) => $"{(int)MathF.Round(raw)} ms";

    private static string FormatBass(float raw) => $"{MathF.Pow(4f, 2f * raw - 1f):0.00}x";

    private static string FormatModDepth(float raw) => $"{raw * 2f:0.00} ms";

    private static string FormatModRate(float raw) => $"{MathF.Pow(10f, 2f * raw - 1f):0.00} Hz";

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            syncTimer.Stop();
            syncTimer.Dispose();
            theme.Dispose();
        }

        base.Dispose(disposing);
    }
}
