using System.Runtime.CompilerServices;

namespace EmptySpace.Dsp.Shared;

internal static class DspHelper
{
    /// <summary>
    /// Flushes denormal / vanishingly small values to zero. Reverb feedback loops decay through
    /// the denormal range when the input goes silent, and denormal arithmetic can spike CPU by
    /// 10-100x. Anything below ~1e-18 is far under -300 dB, so flushing it is inaudible.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Undenormalize(float value) => value is < 1e-18f and > -1e-18f ? 0f : value;

    /// <summary>
    /// Maps the normalized Bass control (0..1) to a low-frequency decay multiplier, log-symmetric
    /// about the centre: 0 → 0.25×, 0.5 → 1× (neutral), 1 → 4×. Feeding 0.5 yields exactly 1×, so the
    /// low band decays at the mid rate and the bass shelf becomes a pass-through.
    /// </summary>
    public static float BassMultiplier(float bass) => MathF.Pow(4f, 2f * bass - 1f);
}
