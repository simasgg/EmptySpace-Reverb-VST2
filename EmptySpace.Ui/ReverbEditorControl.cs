using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;
using EmptySpace.Dsp.Parameters;

namespace EmptySpace.Ui;

/// <summary>
/// The plugin's custom editor surface, styled after ValhallaVintageVerb: a two-tone wordmark over a
/// near-black forest panel, the big ringed DECAY knob leading, a MIX / PREDELAY knob column beside
/// it, then the DAMPING / SHAPE / EQ / MOD boxes — four equal columns of two stacked flat green
/// knobs, each outlined in its section hue and shading darker toward the right — a bottom text bar
/// of MODE / LFO / FREEZE selectors, and a two-line description strip explaining the current mode +
/// LFO shape. The PRESETS ◀ name ▶ item rides the top strip between the wordmark and the info block,
/// and its factory-voicing list drops below it. Everything is bound to the plugin's parameters
/// through <see cref="IEditorParameters"/> (so the same panel serves the VST2 and the VST3 plugin): a
/// timer polls them so host automation is reflected live; user gestures write straight back to the
/// host, a press-to-release being one edit — a single touch to the host. This runs on the UI thread
/// only — it never touches the audio path, so there are no real-time constraints here.
///
/// Widgets the Freeverb engine ignores carry <see cref="Widget.PlateOnly"/>, which alone drives both
/// the scrim and the gate — this control holds no list of them. Repaints are clipped to the widget
/// whose value moved, except when Mode or the LFO shape changes, since those also redraw the
/// description strip and the scrims.
/// </summary>
internal sealed class ReverbEditorControl : UserControl
{
    public const int EditorWidth = 954;
    public const int EditorHeight = 430;

    private const float SideMargin = 24f;
    private const float TitleX = 22f;
    private const float TitleY = 12f;
    private const float MarkWidth = 5f;
    private const float MarkHeight = 30f;
    private const float TitleTextX = TitleX + MarkWidth + 12f;
    private const float InfoTop = 14f;
    private const float InfoLineHeight = 15f;
    private const float AccentRuleHeight = 3f;
    private const float CardRadius = 10f;
    private const float PresetStripTop = 16f;
    private const float PresetStripWidth = 330f;
    private const float PresetStripHeight = 26f;
    private const float ContentTop = 88f;
    private const float ContentBottom = 318f;
    private const float NarrowBoxWidth = 124f;
    private const float BoxGap = 26f;
    private const float BoxColumns = 4f;
    private const float BoxStride = NarrowBoxWidth + BoxGap;
    private const float DampingBoxLeft = EditorWidth - SideMargin - BoxColumns * NarrowBoxWidth - (BoxColumns - 1f) * BoxGap;
    private const float ShapeBoxLeft = DampingBoxLeft + BoxStride;
    private const float EqBoxLeft = ShapeBoxLeft + BoxStride;
    private const float ModBoxLeft = EqBoxLeft + BoxStride;
    private const float DecayCellLeft = 14f;
    private const float DecayCellWidth = 176f;
    private const float DecayOuterRadius = 74f;
    private const float LeftCellLeft = DecayCellLeft + DecayCellWidth + BoxGap;
    private const float LeftCellWidth = 100f;
    private const float LeftCellHeight = 106f;
    private const float MixCellTop = 92f;
    private const float PreDelayCellTop = ContentBottom - LeftCellHeight;
    private const float SmallKnobRadius = 25f;
    private const float BoxTitleHeight = 26f;
    private const float BoxInnerPadding = 10f;
    private const float GroupRowGap = 14f;
    private const float GroupKnobRadius = 21f;
    private const float GroupKnobTop = ContentTop + BoxTitleHeight;
    private const float GroupCellHeight = (ContentBottom - GroupKnobTop - BoxInnerPadding - GroupRowGap) / 2f;
    private const float GroupRow2Top = GroupKnobTop + GroupCellHeight + GroupRowGap;
    private const float BarY = 332f;
    private const float BarHeight = 26f;
    private const float LfoItemLeft = 300f;
    private const float FreezeItemLeft = 470f;
    private const float DescriptionLine1Y = 372f;
    private const float DescriptionLine2Y = 394f;

    private const string PlateDescription = "Plate: fast-building Dattorro tank, dense chorused tail, dark lush tone";
    private const string FreeverbDescription = "Freeverb: classic Schroeder comb bank, looser grain, airier vintage tone";
    private const string SineDescription = "Sine: cyclic dual-sine tank modulation, the classic chorused plate movement";
    private const string DriftDescription = "Drift: seeded random wander modulation, non-cyclic and less pitchy";

    private static readonly string VersionLine = $"Version {ReadVersion()}";

    private readonly EditorTheme theme = new();
    private readonly List<Widget> widgets = [];
    private readonly System.Windows.Forms.Timer syncTimer;
    private readonly LinearGradientBrush background;
    private readonly (string Title, RectangleF Bounds, GraphicsPath Path, KnobPalette Palette)[] sectionCards;

    private IEditorParameters? parameters;
    private string formatLabel = "";
    private PresetBarWidget? presetBar;
    private Widget? active;
    private float dragStartY;
    private float titleSplitX = -1f;
    private bool lastFreeverbActive;
    private bool lastDriftActive;
    private bool initialized;

    private bool FreeverbActive => parameters != null && ParameterTable.SwitchOn(parameters.Get(ParamId.Mode));

    private bool DriftActive => parameters != null && ParameterTable.SwitchOn(parameters.Get(ParamId.ModShape));

    public ReverbEditorControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.None;
        Size = new Size(EditorWidth, EditorHeight);
        BackColor = theme.BackgroundBottom;
        background = new LinearGradientBrush(new RectangleF(0f, 0f, EditorWidth, EditorHeight), theme.BackgroundTop, theme.BackgroundBottom, 90f);
        sectionCards =
        [
            Card("DAMPING", DampingBoxLeft, theme.DampingPalette),
            Card("SHAPE", ShapeBoxLeft, theme.ShapePalette),
            Card("EQ", EqBoxLeft, theme.EqPalette),
            Card("MOD", ModBoxLeft, theme.ModPalette),
        ];

        syncTimer = new System.Windows.Forms.Timer { Interval = 33 };
        syncTimer.Tick += OnSyncTick;
    }

    /// <summary>Binds the panel to <paramref name="parameters"/>; <paramref name="label"/> is the info block's format line.</summary>
    public void Initialize(IEditorParameters parameters, string label)
    {
        if (initialized)
            return;

        initialized = true;
        this.parameters = parameters;
        formatLabel = label;

        widgets.Add(new DecayKnobWidget("DECAY", parameters, ParamId.Size, new RectangleF(DecayCellLeft, ContentTop, DecayCellWidth, ContentBottom - ContentTop), DecayOuterRadius));
        widgets.Add(new KnobWidget("MIX", parameters, ParamId.Mix, new RectangleF(LeftCellLeft, MixCellTop, LeftCellWidth, LeftCellHeight), SmallKnobRadius, theme.MixPalette, headline: true));
        widgets.Add(new KnobWidget("PREDELAY", parameters, ParamId.PreDelay, new RectangleF(LeftCellLeft, PreDelayCellTop, LeftCellWidth, LeftCellHeight), SmallKnobRadius, theme.MixPalette, headline: true));

        widgets.Add(new KnobWidget("High", parameters, ParamId.Damping, new RectangleF(DampingBoxLeft, GroupKnobTop, NarrowBoxWidth, GroupCellHeight), GroupKnobRadius, theme.DampingPalette));
        widgets.Add(new KnobWidget("Bass", parameters, ParamId.Bass, new RectangleF(DampingBoxLeft, GroupRow2Top, NarrowBoxWidth, GroupCellHeight), GroupKnobRadius, theme.DampingPalette));

        widgets.Add(new KnobWidget("Diffuse", parameters, ParamId.Diffusion, new RectangleF(ShapeBoxLeft, GroupKnobTop, NarrowBoxWidth, GroupCellHeight), GroupKnobRadius, theme.ShapePalette));
        widgets.Add(new KnobWidget("Width", parameters, ParamId.Width, new RectangleF(ShapeBoxLeft, GroupRow2Top, NarrowBoxWidth, GroupCellHeight), GroupKnobRadius, theme.ShapePalette));

        widgets.Add(new KnobWidget("HighCut", parameters, ParamId.HighCut, new RectangleF(EqBoxLeft, GroupKnobTop, NarrowBoxWidth, GroupCellHeight), GroupKnobRadius, theme.EqPalette));
        widgets.Add(new KnobWidget("LowCut", parameters, ParamId.LowCut, new RectangleF(EqBoxLeft, GroupRow2Top, NarrowBoxWidth, GroupCellHeight), GroupKnobRadius, theme.EqPalette));

        widgets.Add(new KnobWidget("Rate", parameters, ParamId.ModRate, new RectangleF(ModBoxLeft, GroupKnobTop, NarrowBoxWidth, GroupCellHeight), GroupKnobRadius, theme.ModPalette) { PlateOnly = true });
        widgets.Add(new KnobWidget("Depth", parameters, ParamId.ModDepth, new RectangleF(ModBoxLeft, GroupRow2Top, NarrowBoxWidth, GroupCellHeight), GroupKnobRadius, theme.ModPalette) { PlateOnly = true });

        widgets.Add(new BarSelectorWidget("ENGINE", parameters, ParamId.Mode, new RectangleF(SideMargin, BarY, 240f, BarHeight)));
        widgets.Add(new BarSelectorWidget("LFO", parameters, ParamId.ModShape, new RectangleF(LfoItemLeft, BarY, 150f, BarHeight)) { PlateOnly = true });
        widgets.Add(new BarSelectorWidget("FREEZE", parameters, ParamId.Freeze, new RectangleF(FreezeItemLeft, BarY, 150f, BarHeight), emphasizeOn: true));

        presetBar = new PresetBarWidget(parameters, new RectangleF(DampingBoxLeft, PresetStripTop, PresetStripWidth, PresetStripHeight));

        lastFreeverbActive = FreeverbActive;
        lastDriftActive = DriftActive;

        syncTimer.Start();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        g.FillRectangle(background, ClientRectangle);
        g.FillRectangle(theme.TitleBrush, TitleX, TitleY + 2f, MarkWidth, MarkHeight);
        if (titleSplitX < 0f)
            titleSplitX = TitleTextX + g.MeasureString("EMPTY", theme.TitleLightFont, int.MaxValue, theme.TitleFormat).Width;

        g.DrawString("EMPTY", theme.TitleLightFont, theme.TitleDimBrush, new PointF(TitleTextX, TitleY), theme.TitleFormat);
        g.DrawString("SPACE", theme.TitleFont, theme.TitleBrush, new PointF(titleSplitX, TitleY), theme.TitleFormat);

        g.DrawString(VersionLine, theme.InfoFont, theme.InfoBrush, new PointF(EditorWidth - SideMargin + 2f, InfoTop), theme.RightFormat);
        g.DrawString(formatLabel, theme.InfoFont, theme.InfoBrush, new PointF(EditorWidth - SideMargin + 2f, InfoTop + InfoLineHeight), theme.RightFormat);

        var clip = g.ClipBounds;
        foreach (var (title, card, path, palette) in sectionCards)
        {
            g.FillPath(theme.CardBrush, path);

            g.SetClip(path, CombineMode.Intersect);
            g.FillRectangle(palette.Marker, card.Left, card.Top, card.Width, AccentRuleHeight);
            g.SetClip(clip);

            EditorDraw.DrawCentered(g, theme, title, theme.SectionFont, theme.TextBrightBrush, new RectangleF(card.Left, card.Top + AccentRuleHeight, card.Width, BoxTitleHeight - AccentRuleHeight));
        }

        var freeverb = FreeverbActive;
        foreach (var widget in widgets)
            widget.Paint(g, theme, freeverb, widget == active);

        presetBar?.Paint(g, theme);

        g.DrawString(freeverb ? FreeverbDescription : PlateDescription, theme.DescriptionFont, theme.TextBrightBrush, SideMargin, DescriptionLine1Y);
        g.DrawString(DriftActive ? DriftDescription : SineDescription, theme.DescriptionFont, freeverb ? theme.TextDimBrush : theme.TextBrightBrush, SideMargin, DescriptionLine2Y);

        presetBar?.PaintOverlay(g, theme);
    }

    private static (string, RectangleF, GraphicsPath, KnobPalette) Card(string title, float left, KnobPalette palette)
    {
        var bounds = new RectangleF(left, ContentTop, NarrowBoxWidth, ContentBottom - ContentTop);

        return (title, bounds, EditorDraw.RoundedRectangle(bounds, CardRadius), palette);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;

        if (presetBar != null && presetBar.OnPress(e.Location, e.Clicks))
        {
            active = null;
            Invalidate();

            return;
        }

        active = Find(e.Location);
        if (active == null)
            return;

        parameters?.BeginEdit(active.Id);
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

        if (active.IsGated(FreeverbActive))
        {
            EndGesture();
            return;
        }

        active.OnDrag(e.Y - dragStartY, (ModifierKeys & Keys.Shift) == Keys.Shift);
        InvalidateWidget(active.HitBounds);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left)
            return;

        var released = active;
        EndGesture();
        if (released != null)
            InvalidateWidget(released.HitBounds);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button != MouseButtons.Left)
            return;

        if (presetBar != null && presetBar.OnDoublePress())
        {
            Invalidate();
            return;
        }

        var widget = Find(e.Location);
        if (widget == null)
            return;

        // The second press of a double-click already opened an edit on this widget; anything else is a one-off.
        var oneOff = widget != active;
        if (oneOff)
            parameters?.BeginEdit(widget.Id);

        widget.OnReset();
        if (oneOff)
            parameters?.EndEdit(widget.Id);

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

        parameters?.BeginEdit(widget.Id);
        widget.OnWheel(e.Delta / 120, (ModifierKeys & Keys.Shift) == Keys.Shift);
        parameters?.EndEdit(widget.Id);
        InvalidateWidget(widget.HitBounds);
    }

    /// <summary>Closes the edit the current press opened, if any: on release, when a Mode flip gates the widget mid-drag, and on close.</summary>
    private void EndGesture()
    {
        if (active == null)
            return;

        parameters?.EndEdit(active.Id);
        active = null;
    }

    private void OnSyncTick(object? sender, EventArgs e)
    {
        var now = Environment.TickCount64;
        foreach (var widget in widgets)
        {
            var changed = widget != active && widget.Sync();
            if (widget.Animate(now) || changed)
                InvalidateWidget(widget.HitBounds);
        }

        if (presetBar != null && presetBar.Sync())
            InvalidateWidget(presetBar.NameBounds);

        if (FreeverbActive == lastFreeverbActive && DriftActive == lastDriftActive)
            return;

        lastFreeverbActive = FreeverbActive;
        lastDriftActive = DriftActive;
        Invalidate();
    }

    private void InvalidateWidget(RectangleF bounds)
    {
        var region = Rectangle.Ceiling(bounds);
        region.Inflate(2, 2);

        Invalidate(region);
    }

    private Widget? Find(Point point)
    {
        PointF p = point;
        var freeverb = FreeverbActive;
        for (var i = 0; i < widgets.Count; i++)
            if (widgets[i].HitTest(p, freeverb))
                return widgets[i];

        return null;
    }

    /// <summary>
    /// The panel's version comes from the assembly the csproj's &lt;Version&gt; stamps, so the editor
    /// cannot print a number that has drifted from the build it ships in.
    /// </summary>
    private static string ReadVersion()
    {
        var assembly = typeof(ReverbEditorControl).Assembly;
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrEmpty(informational))
            return assembly.GetName().Version?.ToString(3) ?? "0.0.0";

        var plus = informational.IndexOf('+');

        return plus < 0 ? informational : informational[..plus];
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            EndGesture();
            syncTimer.Stop();
            syncTimer.Dispose();
            background.Dispose();
            foreach (var card in sectionCards)
                card.Path.Dispose();

            theme.Dispose();
        }

        base.Dispose(disposing);
    }
}
