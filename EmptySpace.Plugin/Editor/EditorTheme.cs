using System.Drawing.Drawing2D;

namespace EmptySpace.Plugin.Editor;

/// <summary>
/// Owns the fonts, brushes and pens used to render the editor. Created once per control and disposed
/// with it, so painting stays light on GDI+ handle churn (colors are the palette; pens/brushes for
/// the resources reused every frame).
/// </summary>
internal sealed class EditorTheme : IDisposable
{
    // Palette: a dark "space" panel with a teal accent; amber signals the Freeze latch.
    public Color BackgroundTop { get; } = Color.FromArgb(0x24, 0x28, 0x33);
    public Color BackgroundBottom { get; } = Color.FromArgb(0x0D, 0x0F, 0x14);
    public Color Divider { get; } = Color.FromArgb(0x33, 0x3A, 0x48);
    public Color KnobFaceTop { get; } = Color.FromArgb(0x33, 0x3A, 0x47);
    public Color KnobFaceBottom { get; } = Color.FromArgb(0x1A, 0x1E, 0x26);
    public Color KnobEdge { get; } = Color.FromArgb(0x47, 0x50, 0x62);
    public Color Accent { get; } = Color.FromArgb(0x4F, 0xD1, 0xC5);
    public Color FreezeOn { get; } = Color.FromArgb(0xFF, 0xB4, 0x54);

    public Font TitleFont { get; } = new Font("Segoe UI", 15f, FontStyle.Bold);
    public Font SubtitleFont { get; } = new Font("Segoe UI", 9.5f, FontStyle.Italic);
    public Font LabelFont { get; } = new Font("Segoe UI", 8.25f, FontStyle.Bold);
    public Font ValueFont { get; } = new Font("Segoe UI", 9f, FontStyle.Regular);

    public SolidBrush TextBrightBrush { get; }
    public SolidBrush TextDimBrush { get; }
    public SolidBrush SliderTrackBrush { get; }
    public SolidBrush AccentBrush { get; }
    public Pen TrackPen { get; }
    public Pen AccentPen { get; }
    public Pen IndicatorPen { get; }
    public Pen EdgePen { get; }

    private Color Track { get; } = Color.FromArgb(0x37, 0x3E, 0x4C);
    private Color SliderTrack { get; } = Color.FromArgb(0x26, 0x2B, 0x35);
    private Color TextBright { get; } = Color.FromArgb(0xDA, 0xE1, 0xEC);
    private Color TextDim { get; } = Color.FromArgb(0x84, 0x8D, 0x9E);

    public EditorTheme()
    {
        TextBrightBrush = new SolidBrush(TextBright);
        TextDimBrush = new SolidBrush(TextDim);
        SliderTrackBrush = new SolidBrush(SliderTrack);
        AccentBrush = new SolidBrush(Accent);
        EdgePen = new Pen(KnobEdge, 1.5f);
        TrackPen = new Pen(Track, 5f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };

        AccentPen = new Pen(Accent, 5f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };

        IndicatorPen = new Pen(TextBright, 2.5f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
    }

    public void Dispose()
    {
        TitleFont.Dispose();
        SubtitleFont.Dispose();
        LabelFont.Dispose();
        ValueFont.Dispose();
        TextBrightBrush.Dispose();
        TextDimBrush.Dispose();
        SliderTrackBrush.Dispose();
        AccentBrush.Dispose();
        TrackPen.Dispose();
        AccentPen.Dispose();
        IndicatorPen.Dispose();
        EdgePen.Dispose();
    }
}
