using Jacobi.Vst.Plugin.Framework;

namespace EmptySpace.Plugin.Editor;

/// <summary>
/// Shared gesture plumbing for rotary controls: a vertical drag turns the knob, double-click resets
/// to default, the wheel nudges it (Shift = fine). The pointer sweeps 270° clockwise from the 7:30
/// position; subclasses only paint.
/// </summary>
internal abstract class RotaryWidget(string name, VstParameterManager manager, float min, float max, float defaultValue, RectangleF bounds) : Widget(name, manager, min, max, defaultValue, bounds)
{
    protected const float StartAngle = 135f;   // 7:30 o'clock
    protected const float SweepAngle = 270f;   // clockwise to 4:30 o'clock
    private const float DragRange = 200f;      // pixels of travel for a full 0..1 sweep

    private float dragStart;

    protected float IndicatorAngle => (StartAngle + SweepAngle * Position) * (float)(Math.PI / 180.0);

    public override void OnPress(PointF point) => dragStart = Position;

    public override void OnDrag(float deltaY, bool fine)
    {
        var sensitivity = 1f / DragRange * (fine ? 0.25f : 1f);

        SetPosition(dragStart + -deltaY * sensitivity);
    }

    public override void OnWheel(int detents, bool fine) => SetPosition(Position + detents * (fine ? 0.005f : 0.02f));
}
