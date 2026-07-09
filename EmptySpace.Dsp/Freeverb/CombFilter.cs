using System.Runtime.CompilerServices;
using EmptySpace.Dsp.Shared;

namespace EmptySpace.Dsp.Freeverb;

/// <summary>
/// Lowpass-feedback comb filter - the resonant "tank" element of Freeverb. The one-pole lowpass
/// in the feedback path is the damping control: more damping = faster high-frequency decay.
/// </summary>
internal sealed class CombFilter
{
    private float[] buffer = Array.Empty<float>();
    private int index;
    private float filterStore;

    public float Feedback;
    public float Damp1;
    public float Damp2;

    public void SetSize(int size)
    {
        if (buffer.Length != size)
            buffer = new float[size];

        index = 0;
    }

    public void Clear()
    {
        Array.Clear(buffer);
        filterStore = 0f;
        index = 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float Process(float input)
    {
        var output = DspUtil.Undenormalize(buffer[index]);
        filterStore = DspUtil.Undenormalize(output * Damp2 + filterStore * Damp1);
        buffer[index] = input + filterStore * Feedback;
        if (++index >= buffer.Length)
            index = 0;

        return output;
    }
}
