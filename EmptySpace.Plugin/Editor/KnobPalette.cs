using System.Drawing.Drawing2D;

namespace EmptySpace.Plugin.Editor;

/// <summary>
/// One section's accent resources — the arc a knob sweeps, the dot that rides its end, and the rule
/// across the top of the section card. There are only five hues in the layout, so
/// <see cref="EditorTheme"/> builds a palette per hue once and everything paints straight from it.
/// </summary>
internal sealed class KnobPalette : IDisposable
{
    public const float ArcWidth = 3.6f;

    public const float ArcWidthHeld = 5.4f;

    public KnobPalette(Color hue)
    {
        Hue = hue;
        Arc = Stroke(hue, ArcWidth);
        ArcHeld = Stroke(hue, ArcWidthHeld);
        Marker = new SolidBrush(hue);
    }

    public Color Hue { get; }

    public Pen Arc { get; }

    public Pen ArcHeld { get; }

    public SolidBrush Marker { get; }

    public static Pen Stroke(Color color, float width) => new(color, width)
    {
        StartCap = LineCap.Round,
        EndCap = LineCap.Round
    };

    public void Dispose()
    {
        Arc.Dispose();
        ArcHeld.Dispose();
        Marker.Dispose();
    }
}
