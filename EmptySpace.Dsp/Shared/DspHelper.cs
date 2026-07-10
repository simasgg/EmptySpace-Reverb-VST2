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

    /// <summary>
    /// Widest tank-LFO excursion the ModDepth control can request, in milliseconds. The plate sizes
    /// its modulated all-pass headroom from this in <c>Prepare</c>, so runtime depth changes never
    /// have to resize a buffer.
    /// </summary>
    public const float MaxModDepthMs = 2f;

    /// <summary>
    /// Maps the normalized ModDepth control (0..1) to the tank-LFO excursion in milliseconds, linear
    /// 0..<see cref="MaxModDepthMs"/>. The default 0.2 yields exactly 0.40 ms (0.2f · 2f == 0.4f) —
    /// the excursion that used to be hard-wired — so default renders match the legacy plate bit for bit.
    /// </summary>
    public static float ModDepthMs(float depth) => depth * MaxModDepthMs;

    /// <summary>
    /// Maps the normalized ModRate control (0..1) to the tank-LFO rate in Hz, log-symmetric about the
    /// centre: 0 → 0.1 Hz, 0.5 → 1 Hz, 1 → 10 Hz. The centre yields exactly 1.00 Hz (10^0 == 1) — the
    /// rate that used to be hard-wired — so the default cannot colour the stock plate.
    /// </summary>
    public static float ModRateHz(float rate) => MathF.Pow(10f, 2f * rate - 1f);
}
