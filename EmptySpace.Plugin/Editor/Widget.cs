using Jacobi.Vst.Plugin.Framework;

namespace EmptySpace.Plugin.Editor;

/// <summary>
/// Base class for an editor control bound to one <see cref="VstParameterManager"/>. It reads the
/// live value from <see cref="VstParameterManager.CurrentValue"/> (in the parameter's raw units) and
/// writes user edits back through <see cref="VstParameterManager.ActiveParameter"/>, which updates
/// the value and notifies the host (so automation records and the generic panel stays in sync).
/// Controls the Freeverb engine ignores set <see cref="PlateOnly"/>; the base class then draws the
/// scrim and refuses the hit-test from that one flag, so a widget can never look dimmed while it
/// still drags (or stay lit while inert).
/// </summary>
internal abstract class Widget(string name, VstParameterManager manager, float min, float max, float defaultValue, RectangleF bounds)
{
    private const float ScrimRadius = 8f;

    protected string Name { get; } = name;
    private VstParameterManager Manager { get; } = manager;
    protected RectangleF Bounds { get; } = bounds;

    private float Min { get; } = min;
    private float Max { get; } = max;
    private float DefaultValue { get; } = defaultValue;
    public bool PlateOnly { get; init; }
    public virtual RectangleF HitBounds => Bounds;

    protected float RawValue { get; set; } = manager.CurrentValue;

    protected float Position => Clamp01((RawValue - Min) / (Max - Min));

    public bool Sync()
    {
        var value = Manager.CurrentValue;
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

    public virtual void OnReset() => SetRaw(DefaultValue);

    public virtual void OnWheel(int detents, bool fine) { }

    protected void SetPosition(float position)
    {
        RawValue = Min + Clamp01(position) * (Max - Min);
        Write();
    }

    protected void SetRaw(float raw)
    {
        RawValue = Math.Clamp(raw, Min, Max);
        Write();
    }

    private void Write()
    {
        var parameter = Manager.ActiveParameter;
        parameter?.Value = RawValue;
    }

    private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
}
