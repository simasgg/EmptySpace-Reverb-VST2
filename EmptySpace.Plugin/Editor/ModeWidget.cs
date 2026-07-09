using Jacobi.Vst.Plugin.Framework;

namespace EmptySpace.Plugin.Editor;

/// <summary>
/// The engine selector shown as a pill in the title bar. Clicking cycles through the engine names
/// (Plate ↔ Freeverb); the bound parameter switches which algorithm the audio processor crossfades to.
/// </summary>
internal sealed class ModeWidget(string name, VstParameterManager manager, RectangleF bounds, string[] names) : Widget(name, manager, 0f, names.Length - 1, 0f, bounds)
{
    private int Index
    {
        get
        {
            var i = (int)MathF.Round(RawValue);
            return i < 0 ? 0 : (i >= names.Length ? names.Length - 1 : i);
        }
    }

    public override void OnPress(PointF point) => SetRaw((Index + 1) % names.Length);

    public override void OnReset() => SetRaw(0f);

    public override void Paint(Graphics g, EditorTheme theme)
    {
        using var pill = EditorDraw.RoundedRectangle(Bounds, Bounds.Height / 2f);

        using (var fill = new SolidBrush(Color.FromArgb(0x30, theme.Accent)))
            g.FillPath(fill, pill);

        using (var border = new Pen(theme.Accent, 1.4f))
            g.DrawPath(border, pill);

        using var format = new StringFormat();
        format.Alignment = StringAlignment.Center;
        format.LineAlignment = StringAlignment.Center;

        using var accent = new SolidBrush(theme.Accent);
        g.DrawString(names[Index], theme.LabelFont, accent, Bounds, format);
    }
}
