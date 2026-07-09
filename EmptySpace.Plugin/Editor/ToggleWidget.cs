using Jacobi.Vst.Plugin.Framework;

namespace EmptySpace.Plugin.Editor;

/// <summary>A latching on/off button (used for Freeze). A click flips it; it lights when on.</summary>
internal sealed class ToggleWidget(string name, VstParameterManager manager, RectangleF bounds) : Widget(name, manager, 0f, 1f, 0f, bounds)
{
    private bool IsOn => RawValue >= 0.5f;

    public override void OnPress(PointF point) => SetRaw(IsOn ? 0f : 1f);

    public override void OnReset() => SetRaw(0f);

    public override void Paint(Graphics g, EditorTheme theme)
    {
        var on = IsOn;
        using var path = EditorDraw.RoundedRectangle(Bounds, 8f);

        using (var fill = new SolidBrush(on ? Color.FromArgb(0x40, theme.FreezeOn) : theme.KnobFaceTop))
            g.FillPath(fill, path);

        using (var border = new Pen(on ? theme.FreezeOn : theme.KnobEdge, on ? 2f : 1.5f))
            g.DrawPath(border, path);

        using var format = new StringFormat();
        format.Alignment = StringAlignment.Center;
        format.LineAlignment = StringAlignment.Center;

        using var accent = new SolidBrush(theme.FreezeOn);
        var nameRect = new RectangleF(Bounds.Left, Bounds.Top + 9f, Bounds.Width, 18f);
        var stateRect = new RectangleF(Bounds.Left, Bounds.Bottom - 27f, Bounds.Width, 18f);

        g.DrawString(Name.ToUpperInvariant(), theme.LabelFont, on ? accent : theme.TextDimBrush, nameRect, format);
        g.DrawString(on ? "ON" : "OFF", theme.ValueFont, on ? accent : theme.TextDimBrush, stateRect, format);
    }
}
