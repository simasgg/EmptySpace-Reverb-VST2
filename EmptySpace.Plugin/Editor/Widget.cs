using Jacobi.Vst.Plugin.Framework;

namespace EmptySpace.Plugin.Editor;

/// <summary>
/// Base class for an editor control bound to one <see cref="VstParameterManager"/>. It reads the
/// live value from <see cref="VstParameterManager.CurrentValue"/> (in the parameter's raw units) and
/// writes user edits back through <see cref="VstParameterManager.ActiveParameter"/>, which updates
/// the value and notifies the host (so automation records and the generic panel stays in sync).
/// </summary>
internal abstract class Widget(string name, VstParameterManager manager, float min, float max, float defaultValue, RectangleF bounds)
{
    protected string Name { get; } = name;
    private VstParameterManager Manager { get; } = manager;
    protected RectangleF Bounds { get; } = bounds;

    private float Min { get; } = min;
    private float Max { get; } = max;
    private float DefaultValue { get; } = defaultValue;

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

    public bool HitTest(PointF point) => Bounds.Contains(point);

    public abstract void Paint(Graphics g, EditorTheme theme);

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
