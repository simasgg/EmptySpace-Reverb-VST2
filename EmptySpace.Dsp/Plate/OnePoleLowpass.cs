using System.Runtime.CompilerServices;
using EmptySpace.Dsp.Shared;

namespace EmptySpace.Dsp.Plate;

/// <summary>
/// A one-pole low-pass used for the plate's input bandwidth limit and its in-tank HF damping.
/// <see cref="Coeff"/> is the pole "openness": 1 passes the signal through unchanged (bright), while
/// smaller values roll more high frequency off (darker). The state is denormal-flushed because it
/// sits in the recirculating tank.
/// </summary>
internal sealed class OnePoleLowpass
{
    private float state;

    public float Coeff = 1f;

    public void Clear() => state = 0f;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float Process(float input)
    {
        state = DspHelper.Undenormalize(state + Coeff * (input - state));

        return state;
    }
}
