using System.Runtime.CompilerServices;

namespace EmptySpace.Dsp.Shared;

internal static class DspUtil
{
    /// <summary>
    /// Flushes denormal / vanishingly small values to zero. Reverb feedback loops decay through
    /// the denormal range when the input goes silent, and denormal arithmetic can spike CPU by
    /// 10-100x. Anything below ~1e-18 is far under -300 dB, so flushing it is inaudible.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Undenormalize(float value) => value is < 1e-18f and > -1e-18f ? 0f : value;
}
