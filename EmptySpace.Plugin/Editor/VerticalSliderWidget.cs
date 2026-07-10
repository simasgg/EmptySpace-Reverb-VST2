using System.Drawing.Drawing2D;
using Jacobi.Vst.Plugin.Framework;

namespace EmptySpace.Plugin.Editor;

/// <summary>
/// A vertical fill-bar slider: a slim recessed track that fills from the bottom
/// with the accent colour up to the current value, its label above in the accent colour and the value
/// below. A vertical drag sets it, double-click resets to default, the wheel nudges it (Shift = fine).
/// </summary>
internal sealed class VerticalSliderWidget(string name, VstParameterManager manager, float min, float max, float defaultValue, RectangleF bounds, Func<float, string> format) : Widget(name, manager, min, max, defaultValue, bounds)
{
    private const float DragRange = 200f;
    private const float TrackWidth = 36f;
    private const float LabelHeight = 16f;
    private const float ValueHeight = 16f;
    private const float CornerRadius = 4f;

    private float dragStart;

    public override void OnPress(PointF point) => dragStart = Position;

    public override void OnDrag(float deltaY, bool fine)
    {
        var sensitivity = 1f / DragRange * (fine ? 0.25f : 1f);

        SetPosition(dragStart + -deltaY * sensitivity);
    }

    public override void OnWheel(int detents, bool fine) => SetPosition(Position + detents * (fine ? 0.005f : 0.02f));

    public override void Paint(Graphics g, EditorTheme theme)
    {
        EditorDraw.DrawCentered(g, Name.ToUpperInvariant(), theme.LabelFont, theme.AccentBrush, new RectangleF(Bounds.Left, Bounds.Top, Bounds.Width, LabelHeight));

        var trackTop = Bounds.Top + LabelHeight + 4f;
        var trackBottom = Bounds.Bottom - ValueHeight - 4f;
        var trackLeft = Bounds.Left + (Bounds.Width - TrackWidth) / 2f;
        var trackRect = new RectangleF(trackLeft, trackTop, TrackWidth, trackBottom - trackTop);

        using (var trackPath = EditorDraw.RoundedRectangle(trackRect, CornerRadius))
        {
            g.FillPath(theme.SliderTrackBrush, trackPath);

            var fillHeight = trackRect.Height * Position;
            if (fillHeight > 0f)
            {
                var fillRect = new RectangleF(trackRect.Left, trackRect.Bottom - fillHeight, trackRect.Width, fillHeight);

                g.SetClip(trackPath, CombineMode.Replace);
                g.FillRectangle(theme.AccentBrush, fillRect);
                g.ResetClip();
            }
        }

        EditorDraw.DrawCentered(g, format(RawValue), theme.ValueFont, theme.TextBrightBrush, new RectangleF(Bounds.Left, Bounds.Bottom - ValueHeight, Bounds.Width, ValueHeight));
    }
}
