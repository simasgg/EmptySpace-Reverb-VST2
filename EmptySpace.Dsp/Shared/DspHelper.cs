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

    /// <summary>
    /// Maps the normalized HighCut control (0..1) to the wet-EQ low-pass cutoff in Hz, log
    /// 1 kHz..20 kHz. The top endpoint (x = 1, the default) means <b>Off</b> — the engines bypass the
    /// filter exactly instead of running a 20 kHz pole — so the default cannot colour the sound by
    /// construction.
    /// </summary>
    public static float HighCutHz(float highCut) => 1000f * MathF.Pow(20f, highCut);

    /// <summary>
    /// Maps the normalized LowCut control (0..1) to the wet-EQ high-pass cutoff in Hz, log
    /// 20 Hz..1 kHz. The bottom endpoint (x = 0, the default) means <b>Off</b> — the engines bypass
    /// the filter exactly — so the default cannot colour the sound by construction.
    /// </summary>
    public static float LowCutHz(float lowCut) => 20f * MathF.Pow(50f, lowCut);

    /// <summary>
    /// The Diffusion knob position whose scale is exactly 1× — the legacy hard-wired diffusion amount
    /// (and the parameter's default), so the stock sound sits at 75 % with headroom above it.
    /// </summary>
    public const float LegacyDiffusion = 0.75f;

    /// <summary>
    /// Maps the normalized Diffusion control (0..1) to a scale applied to each engine's hard-wired
    /// diffusion gains (the plate's input diffusers, Freeverb's all-pass feedback): 0 → 0 (discrete
    /// echoes), <see cref="LegacyDiffusion"/> → exactly 1× (x / x == 1, so default gains are
    /// bit-exact), 1 → 1.33× (engines clamp for all-pass stability).
    /// </summary>
    public static float DiffusionScale(float diffusion) => diffusion / LegacyDiffusion;
}
