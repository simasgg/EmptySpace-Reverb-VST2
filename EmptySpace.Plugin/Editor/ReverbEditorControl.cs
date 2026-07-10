using System.Drawing.Drawing2D;
using System.Drawing.Text;
using EmptySpace.Plugin.Parameters;

namespace EmptySpace.Plugin.Editor;

/// <summary>
/// The plugin's custom editor surface: a dark panel of owner-drawn knobs (Mix, Size, Damping, Width,
/// Pre-Delay) plus a Freeze latch, bound to the plugin's parameters. A timer polls the parameters so
/// host automation is reflected live; user gestures write straight back to the host. This runs on the
/// UI thread only — it never touches the audio path, so there are no real-time constraints here.
/// </summary>
internal sealed class ReverbEditorControl : UserControl
{
    public const int EditorWidth = 500;
    public const int EditorHeight = 300;
    private const float SideMargin = 18f;
    private const float DividerY = 50f;
    private const float Row1Y = 58f;
    private const float Row2Y = 170f;
    private const float CellWidth = 106f;
    private const float CellHeight = 104f;
    private const float KnobRadius = 30f;

    // Mix vertical slider: far-left column, full height.
    private const float MixSliderWidth = 80f;
    private const float MixSliderBottom = 270f;

    // Middle 2x2 of knobs/toggle, evenly spaced between the Mix slider and the DAMPING box.
    private const float MidCol0 = 114f;   // Size (top) / Pre-Delay (bottom)
    private const float MidCol1 = 236f;   // Width (top) / Freeze (bottom)

    // DAMPING group box: right column, same top/bottom as the Mix slider so the two framing elements
    // match height. Holds HIGH (the existing Damping param) + BASS (new), stacked under the title.
    private const float DampingBoxWidth = 124f;
    private const float DampingBoxRight = EditorWidth - SideMargin;
    private const float DampingBoxLeft = DampingBoxRight - DampingBoxWidth;
    private const float DampingTitleHeight = 22f;
    private const float DampingKnobRadius = 26f;
    private const float DampingKnobCellHeight = (MixSliderBottom - Row1Y - DampingTitleHeight) / 2f;

    private readonly EditorTheme theme = new();
    private readonly List<Widget> widgets = [];
    private readonly System.Windows.Forms.Timer syncTimer;

    private Widget? active;
    private float dragStartY;
    private bool initialized;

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

    public void InitializeParameters(PluginParameters parameters)
    {
        if (initialized)
            return;

        initialized = true;

        var p = parameters.ReverbParameters;

        widgets.Add(new VerticalSliderWidget("Mix", p.MixManager, 0f, 1f, 0.30f, new RectangleF(SideMargin, Row1Y, MixSliderWidth, MixSliderBottom - Row1Y), FormatPercent));

        widgets.Add(new KnobWidget("Size", p.SizeManager, 0f, 1f, 0.50f, Cell(MidCol0, Row1Y), KnobRadius, FormatPercent));
        widgets.Add(new KnobWidget("Width", p.WidthManager, 0f, 1f, 1.00f, Cell(MidCol1, Row1Y), KnobRadius, FormatPercent));
        widgets.Add(new KnobWidget("Pre-Delay", p.PreDelayManager, 0f, 200f, 10f, Cell(MidCol0, Row2Y), KnobRadius, FormatMs));
        widgets.Add(new ToggleWidget("Freeze", p.FreezeManager, new RectangleF(MidCol1, Row2Y + 22f, CellWidth, 60f)));

        const float dampingKnobTop = Row1Y + DampingTitleHeight;
        widgets.Add(new KnobWidget("High", p.DampingManager, 0f, 1f, 0.50f, new RectangleF(DampingBoxLeft, dampingKnobTop, DampingBoxWidth, DampingKnobCellHeight), DampingKnobRadius, FormatPercent));
        widgets.Add(new KnobWidget("Bass", p.BassManager, 0f, 1f, 0.50f, new RectangleF(DampingBoxLeft, dampingKnobTop + DampingKnobCellHeight, DampingBoxWidth, DampingKnobCellHeight), DampingKnobRadius, FormatBass));

        widgets.Add(new ModeWidget("Mode", p.ModeManager, new RectangleF(DampingBoxRight - 108f, 13f, 108f, 26f), ["PLATE", "FREEVERB"]));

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

        DrawDampingGroup(g);

        foreach (var widget in widgets)
            widget.Paint(g, theme);
    }

    private void DrawDampingGroup(Graphics g)
    {
        var box = new RectangleF(DampingBoxLeft, Row1Y, DampingBoxWidth, MixSliderBottom - Row1Y);
        using (var path = EditorDraw.RoundedRectangle(box, 10f))
        {
            using (var fill = new SolidBrush(Color.FromArgb(38, 0, 0, 0)))
                g.FillPath(fill, path);

            using var border = new Pen(theme.KnobEdge, 1.4f);
            g.DrawPath(border, path);
        }

        using var accent = new SolidBrush(theme.Accent);
        EditorDraw.DrawCentered(g, "DAMPING", theme.LabelFont, accent, new RectangleF(box.Left, box.Top + 6f, box.Width, 16f));
    }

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
            if (widgets[i].HitTest(p))
                return widgets[i];

        return null;
    }

    private static RectangleF Cell(float x, float y) => new(x, y, CellWidth, CellHeight);

    private static string FormatPercent(float raw) => $"{(int)MathF.Round(raw * 100f)}%";

    private static string FormatMs(float raw) => $"{(int)MathF.Round(raw)} ms";

    private static string FormatBass(float raw) => $"{MathF.Pow(4f, 2f * raw - 1f):0.00}x";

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
