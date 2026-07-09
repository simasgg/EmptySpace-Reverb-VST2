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
    public const int EditorWidth = 460;
    public const int EditorHeight = 300;
    private const float SideMargin = 18f;
    private const float DividerY = 50f;
    private const float Row1Y = 58f;
    private const float Row2Y = 170f;
    private const float CellWidth = 106f;
    private const float CellHeight = 104f;
    private const float KnobRadius = 30f;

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
        float[] columns = { SideMargin, SideMargin + CellWidth, SideMargin + CellWidth * 2f, SideMargin + CellWidth * 3f };

        widgets.Add(new KnobWidget("Mix", p.MixManager, 0f, 1f, 0.30f, Cell(columns[0], Row1Y), KnobRadius, FormatPercent));
        widgets.Add(new KnobWidget("Size", p.SizeManager, 0f, 1f, 0.50f, Cell(columns[1], Row1Y), KnobRadius, FormatPercent));
        widgets.Add(new KnobWidget("Damping", p.DampingManager, 0f, 1f, 0.50f, Cell(columns[2], Row1Y), KnobRadius, FormatPercent));
        widgets.Add(new KnobWidget("Width", p.WidthManager, 0f, 1f, 1.00f, Cell(columns[3], Row1Y), KnobRadius, FormatPercent));
        widgets.Add(new KnobWidget("Pre-Delay", p.PreDelayManager, 0f, 200f, 10f, Cell(100f, Row2Y), KnobRadius, FormatMs));
        widgets.Add(new ToggleWidget("Freeze", p.FreezeManager, new RectangleF(250f, Row2Y + 12f, 150f, 60f)));
        widgets.Add(new ModeWidget("Mode", p.ModeManager, new RectangleF(334f, 13f, 108f, 26f), ["PLATE", "FREEVERB"]));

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

        foreach (var widget in widgets)
            widget.Paint(g, theme);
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
