using EmptySpace.Dsp.Parameters;

namespace EmptySpace.Ui;

/// <summary>
/// Base class for an editor control bound to one parameter through <see cref="IEditorParameters"/>.
/// It reads the live plain value (in <see cref="ParameterTable"/> units) and writes user edits back
/// through the same interface, which updates the value and notifies the host (so automation records
/// and the host's own views stay in sync); range, default and readout come from the parameter's
/// table row. Controls the Freeverb engine ignores set <see cref="PlateOnly"/>; the base class then
/// draws the scrim and refuses the hit-test from that one flag, so a widget can never look dimmed
/// while it still drags (or stay lit while inert).
/// </summary>
internal abstract class Widget(string name, IEditorParameters parameters, ParamId id, RectangleF bounds)
{
    private const float ScrimRadius = 8f;

    protected string Name { get; } = name;
    public ParamId Id { get; } = id;
    protected ParamInfo Info { get; } = ParameterTable.Get(id);
    private IEditorParameters Parameters { get; } = parameters;
    protected RectangleF Bounds { get; } = bounds;

    public bool PlateOnly { get; init; }
    public virtual RectangleF HitBounds => Bounds;

    protected float RawValue { get; set; } = parameters.Get(id);

    protected float Position => Clamp01((RawValue - Info.Min) / Info.Range);

    public bool Sync()
    {
        var value = Parameters.Get(Id);
        if (Math.Abs(value - RawValue) <= 1e-6f)
            return false;

        RawValue = value;

        return true;
    }

    public virtual bool Animate(long nowMs) => false;

    public bool HitTest(PointF point, bool freeverbActive) => !IsGated(freeverbActive) && HitBounds.Contains(point);

    public bool IsGated(bool freeverbActive) => PlateOnly && freeverbActive;

    protected bool Pressed { get; private set; }

    public void Paint(Graphics g, EditorTheme theme, bool freeverbActive, bool pressed)
    {
        Pressed = pressed;
        OnPaint(g, theme);
        if (!IsGated(freeverbActive))
            return;

        using var path = EditorDraw.RoundedRectangle(HitBounds, ScrimRadius);
        g.FillPath(theme.ScrimBrush, path);
    }

    protected abstract void OnPaint(Graphics g, EditorTheme theme);

    public virtual void OnPress(PointF point) { }

    public virtual void OnDrag(float deltaY, bool fine) { }

    public virtual void OnReset() => SetRaw(Info.Default);

    public virtual void OnWheel(int detents, bool fine) { }

    protected void SetPosition(float position)
    {
        RawValue = Info.Min + Clamp01(position) * Info.Range;
        Write();
    }

    protected void SetRaw(float raw)
    {
        RawValue = Info.Clamp(raw);
        Write();
    }

    private void Write() => Parameters.Set(Id, RawValue);

    private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
}
