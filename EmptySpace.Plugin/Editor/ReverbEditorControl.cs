using System.Drawing.Drawing2D;
using System.Drawing.Text;
using EmptySpace.Plugin.Parameters;
using Jacobi.Vst.Plugin.Framework;

namespace EmptySpace.Plugin.Editor;

/// <summary>
/// The plugin's custom editor surface: a MIX / DECAY / PRE-DELAY slider cluster, owner-drawn knobs
/// (a Width + Diffusion middle column plus the DAMPING, MOD and EQ groups), a strip right of EQ
/// stacking the Freeze latch over the MOD SHAPE (SINE/DRIFT) pill, and a PRESET bar along the
/// bottom strip (a ◀ name ▶ field opening the factory-voicing list), bound to the plugin's
/// parameters. A timer polls the parameters so host automation is reflected live; user gestures
/// write straight back to the host. This runs on the UI thread only — it never touches the audio
/// path, so there are no real-time constraints here.
/// </summary>
internal sealed class ReverbEditorControl : UserControl
{
    public const int EditorWidth = 954;
    public const int EditorHeight = 336;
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

    // Middle column between the slider cluster and the group boxes: Width (top) / Diffusion (bottom).
    private const float MidCol = 278f;

    // DAMPING + MOD + EQ group boxes: right of the middle column, same top/bottom as the sliders so
    // the framing elements match height. Each stacks two knobs under an accent title — DAMPING holds
    // HIGH + BASS, MOD holds DEPTH + RATE (the plate tank-LFO; dimmed while Freeverb is active), and
    // EQ holds HIGH CUT + LOW CUT (wet-output cuts honored by both engines, so it never dims).
    // Rightmost, past EQ, the strip splits into two stacked cells: the FREEZE latch centred in the
    // upper cell, and the MOD SHAPE (SINE/DRIFT) pill under its dim caption centred in the lower —
    // the pill is plate-only like the MOD knobs, so it dims + goes inert while FREEZE stays live.
    private const float GroupBoxWidth = 124f;
    private const float GroupBoxGap = 12f;
    private const float GroupTitleHeight = 22f;
    private const float GroupKnobRadius = 26f;
    private const float GroupKnobCellHeight = (SliderBottom - Row1Y - GroupTitleHeight) / 2f;
    private const float FreezeColRight = EditorWidth - SideMargin;
    private const float FreezeColLeft = FreezeColRight - CellWidth;
    private const float FreezeHeight = 60f;
    private const float FreezeCellBottom = (Row1Y + SliderBottom) / 2f;
    private const float FreezeTop = (Row1Y + FreezeCellBottom - FreezeHeight) / 2f;
    private const float ShapeCaptionHeight = 16f;
    private const float ShapePillHeight = 26f;
    private const float ShapeCaptionTop = (FreezeCellBottom + SliderBottom - (ShapeCaptionHeight + 2f + ShapePillHeight)) / 2f;
    private const float ShapePillTop = ShapeCaptionTop + ShapeCaptionHeight + 2f;
    private const float EqBoxRight = FreezeColLeft - GroupBoxGap;
    private const float EqBoxLeft = EqBoxRight - GroupBoxWidth;
    private const float ModBoxRight = EqBoxLeft - GroupBoxGap;
    private const float ModBoxLeft = ModBoxRight - GroupBoxWidth;
    private const float DampingBoxRight = ModBoxLeft - GroupBoxGap;
    private const float DampingBoxLeft = DampingBoxRight - GroupBoxWidth;
    private const float BottomDividerY = 300f;
    private const float PresetFieldWidth = 300f;
    private const float PresetFieldHeight = 24f;
    private const float PresetFieldLeft = (EditorWidth - PresetFieldWidth) / 2f;
    private const float PresetFieldTop = BottomDividerY + (EditorHeight - BottomDividerY - PresetFieldHeight) / 2f;

    private readonly EditorTheme theme = new();
    private readonly List<Widget> widgets = [];
    private readonly System.Windows.Forms.Timer syncTimer;

    private VstParameterManager? modeManager;
    private KnobWidget? modDepthKnob;
    private KnobWidget? modRateKnob;
    private ModeWidget? modShapePill;
    private PresetBarWidget? presetBar;
    private Widget? active;
    private float dragStartY;
    private bool initialized;

    private bool FreeverbActive => modeManager?.CurrentValue >= 0.5f;

    private bool IsInteractive(Widget widget) => !FreeverbActive || (widget != modDepthKnob && widget != modRateKnob && widget != modShapePill);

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
        widgets.Add(new KnobWidget("Diffusion", parameters.DiffusionManager, 0f, 1f, 0.75f, Cell(MidCol, Row2Y), KnobRadius, FormatPercent));
        widgets.Add(new ToggleWidget("Freeze", parameters.FreezeManager, new RectangleF(FreezeColLeft, FreezeTop, CellWidth, FreezeHeight)));

        modShapePill = new ModeWidget("ModShape", parameters.ModShapeManager, new RectangleF(FreezeColLeft, ShapePillTop, CellWidth, ShapePillHeight), ["SINE", "DRIFT"]);
        widgets.Add(modShapePill);

        const float groupKnobTop = Row1Y + GroupTitleHeight;
        widgets.Add(new KnobWidget("High", parameters.DampingManager, 0f, 1f, 0.50f, new RectangleF(DampingBoxLeft, groupKnobTop, GroupBoxWidth, GroupKnobCellHeight), GroupKnobRadius, FormatPercent));
        widgets.Add(new KnobWidget("Bass", parameters.BassManager, 0f, 1f, 0.50f, new RectangleF(DampingBoxLeft, groupKnobTop + GroupKnobCellHeight, GroupBoxWidth, GroupKnobCellHeight), GroupKnobRadius, FormatBass));

        modDepthKnob = new KnobWidget("Depth", parameters.ModDepthManager, 0f, 1f, 0.20f, new RectangleF(ModBoxLeft, groupKnobTop, GroupBoxWidth, GroupKnobCellHeight), GroupKnobRadius, FormatModDepth);
        modRateKnob = new KnobWidget("Rate", parameters.ModRateManager, 0f, 1f, 0.50f, new RectangleF(ModBoxLeft, groupKnobTop + GroupKnobCellHeight, GroupBoxWidth, GroupKnobCellHeight), GroupKnobRadius, FormatModRate);
        widgets.Add(modDepthKnob);
        widgets.Add(modRateKnob);

        widgets.Add(new KnobWidget("High Cut", parameters.HighCutManager, 0f, 1f, 1.00f, new RectangleF(EqBoxLeft, groupKnobTop, GroupBoxWidth, GroupKnobCellHeight), GroupKnobRadius, FormatHighCut));
        widgets.Add(new KnobWidget("Low Cut", parameters.LowCutManager, 0f, 1f, 0.00f, new RectangleF(EqBoxLeft, groupKnobTop + GroupKnobCellHeight, GroupBoxWidth, GroupKnobCellHeight), GroupKnobRadius, FormatLowCut));

        modeManager = parameters.ModeManager;
        widgets.Add(new ModeWidget("Mode", parameters.ModeManager, new RectangleF(FreezeColRight - 108f, 13f, 108f, 26f), ["PLATE", "FREEVERB"]));

        presetBar = new PresetBarWidget(parameters, new RectangleF(PresetFieldLeft, PresetFieldTop, PresetFieldWidth, PresetFieldHeight));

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
        {
            g.DrawLine(divider, SideMargin, DividerY, EditorWidth - SideMargin, DividerY);
            g.DrawLine(divider, SideMargin, BottomDividerY, EditorWidth - SideMargin, BottomDividerY);
        }

        DrawGroupBox(g, "DAMPING", DampingBoxLeft);
        DrawGroupBox(g, "MOD", ModBoxLeft);
        DrawGroupBox(g, "EQ", EqBoxLeft);
        EditorDraw.DrawCentered(g, "MOD SHAPE", theme.LabelFont, theme.TextDimBrush, new RectangleF(FreezeColLeft, ShapeCaptionTop, CellWidth, ShapeCaptionHeight));

        using (var stripFormat = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
            g.DrawString("PRESET", theme.LabelFont, theme.TextDimBrush, new RectangleF(SideMargin, BottomDividerY, PresetFieldLeft - SideMargin, EditorHeight - BottomDividerY), stripFormat);

        foreach (var widget in widgets)
            widget.Paint(g, theme);

        presetBar?.Paint(g, theme);

        if (FreeverbActive)
        {
            DimModGroup(g);
            DimShapePill(g);
        }

        presetBar?.PaintOverlay(g, theme);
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

    private void DimShapePill(Graphics g)
    {
        using var path = EditorDraw.RoundedRectangle(new RectangleF(FreezeColLeft, ShapeCaptionTop, CellWidth, ShapePillTop + ShapePillHeight - ShapeCaptionTop), 10f);
        using var scrim = new SolidBrush(Color.FromArgb(150, theme.BackgroundBottom));
        g.FillPath(scrim, path);
    }

    private static RectangleF GroupBox(float left) => new(left, Row1Y, GroupBoxWidth, SliderBottom - Row1Y);

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;

        if (presetBar != null && presetBar.OnPress(e.Location))
        {
            active = null;
            Invalidate();
            return;
        }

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
        if (presetBar != null && presetBar.OnMove(e.Location))
            Invalidate();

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
        if (presetBar != null && presetBar.OnDoublePress(e.Location))
        {
            Invalidate();
            return;
        }

        var widget = Find(e.Location);
        if (widget == null)
            return;

        widget.OnReset();
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (presetBar?.OverlayOpen == true)
            return;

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

        if (presetBar != null)
            changed |= presetBar.Sync();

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

    private static string FormatHighCut(float raw) => raw >= 1f ? "Off" : FormatHz(1000f * MathF.Pow(20f, raw));

    private static string FormatLowCut(float raw) => raw <= 0f ? "Off" : FormatHz(20f * MathF.Pow(50f, raw));

    private static string FormatHz(float hz) => $"{(int)MathF.Round(hz)} Hz";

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
