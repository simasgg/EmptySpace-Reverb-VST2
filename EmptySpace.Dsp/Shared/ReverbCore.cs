using EmptySpace.Dsp.Freeverb;
using EmptySpace.Dsp.Parameters;
using EmptySpace.Dsp.Plate;

namespace EmptySpace.Dsp.Shared;

/// <summary>
/// The plugin's whole audio path, shared by the VST2 and VST3 wrappers so the two can never drift
/// apart. Both engines (Freeverb and the Dattorro plate) run every block and their outputs are
/// crossfaded by <c>modeMix</c>, which glides ~40 ms when <see cref="ParamId.Mode"/> switches — an
/// engine A/B is click-free and both keep a live tail (a little CPU traded for an instant, seamless
/// switch). Parameters arrive as plain values through <see cref="Set"/> and reach the engines at the
/// start of the next <see cref="Process"/> call, change-detected, so an unchanged value costs nothing.
///
/// <see cref="Bypass"/> is a soft bypass: a ~20 ms glide towards the dry input while the engines keep
/// running, so switching it never clicks and the tail is current when it comes back. At rest it is
/// exact — not bypassed, the processed signal passes untouched; fully bypassed, the input does.
///
/// This was the VST2 <c>AudioProcessor</c> body, moved verbatim, so the 1.1 render is bit-identical.
/// <see cref="Process"/> is allocation-free once <see cref="EnsureCapacity"/> has seen the block size
/// (a larger block than announced grows the scratch once).
/// </summary>
public sealed class ReverbCore
{
    private const float ModeSmoothTimeSeconds = 0.04f;
    private const float BypassSmoothTimeSeconds = 0.02f;
    private const float BypassSnap = 1e-4f;

    private readonly FreeverbEngine freeverb = new();
    private readonly PlateReverbEngine plate = new();
    private readonly float[] values = ParameterTable.CreateDefaults();

    private float[] fvL = new float[512], fvR = new float[512];
    private float[] plL = new float[512], plR = new float[512];
    private float[] dryL = new float[512], dryR = new float[512];

    // Engine crossfade: 0 = Freeverb, 1 = Plate. Glides toward the target on a Mode switch.
    private float modeMix = 1f;
    private float modeMixTarget = 1f;
    private float modeSmoothCoeff = 0.001f;

    // Bypass blend: 0 = processed, 1 = dry. Glides toward the target and snaps onto it once within
    // -80 dB or once the step no longer moves the float (an exponential glide stalls a few ULPs short
    // of its target, further at higher rates), so both ends are reached exactly at any sample rate.
    private float bypassMix;
    private float bypassTarget;
    private float bypassSmoothCoeff = 0.001f;

    private float lastMix = -1f, lastSize = -1f, lastDamping = -1f, lastBass = -1f, lastWidth = -1f, lastPreDelay = -1f;
    private float lastModDepth = -1f, lastModRate = -1f;
    private float lastHighCut = -1f, lastLowCut = -1f;
    private float lastDiffusion = -1f;
    private bool lastFreeze;
    private bool lastModDrift;

    public bool Bypass
    {
        get => bypassTarget > 0f;
        set => bypassTarget = value ? 1f : 0f;
    }

    /// <summary>Whether Freeze is on — the tail is then infinite, which the VST3 module reports to its host.</summary>
    public bool Frozen => ParameterTable.SwitchOn(values[(int)ParamId.Freeze]);

    public float Get(ParamId id) => values[(int)id];

    public void Set(ParamId id, float value) => values[(int)id] = value;

    /// <summary>Prepares both engines for a sample rate (off the audio thread; allocates).</summary>
    public void Prepare(float sampleRate)
    {
        if (sampleRate <= 0f)
            return;

        freeverb.Prepare(sampleRate, fvL.Length);
        plate.Prepare(sampleRate, plL.Length);
        modeSmoothCoeff = 1f - MathF.Exp(-1f / (ModeSmoothTimeSeconds * sampleRate));
        bypassSmoothCoeff = 1f - MathF.Exp(-1f / (BypassSmoothTimeSeconds * sampleRate));
        lastMix = -1f;
    }

    /// <summary>Sizes the scratch buffers for blocks of up to <paramref name="count"/> samples (off the audio thread).</summary>
    public void EnsureCapacity(int count)
    {
        if (fvL.Length >= count)
            return;

        fvL = new float[count];
        fvR = new float[count];
        plL = new float[count];
        plR = new float[count];
        dryL = new float[count];
        dryR = new float[count];
    }

    /// <summary>
    /// Renders <c>outLeft.Length</c> samples. The input is copied before anything is written, so the
    /// output may alias it (in-place host buffers).
    /// </summary>
    public void Process(ReadOnlySpan<float> inLeft, ReadOnlySpan<float> inRight, Span<float> outLeft, Span<float> outRight)
    {
        var count = outLeft.Length;
        EnsureCapacity(count);

        for (var i = 0; i < count; i++)
        {
            float xl = inLeft[i], xr = inRight[i];
            fvL[i] = xl;
            fvR[i] = xr;
            plL[i] = xl;
            plR[i] = xr;
            dryL[i] = xl;
            dryR[i] = xr;
        }

        ApplyParameters();
        freeverb.Process(fvL, fvR, count);
        plate.Process(plL, plR, count);

        for (var i = 0; i < count; i++)
        {
            modeMix += (modeMixTarget - modeMix) * modeSmoothCoeff;
            outLeft[i] = fvL[i] + (plL[i] - fvL[i]) * modeMix;
            outRight[i] = fvR[i] + (plR[i] - fvR[i]) * modeMix;
        }

        if (bypassMix != 0f || bypassTarget != 0f)
            ApplyBypass(outLeft, outRight, count);
    }

    private void ApplyBypass(Span<float> outLeft, Span<float> outRight, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var next = bypassMix + (bypassTarget - bypassMix) * bypassSmoothCoeff;
            bypassMix = next == bypassMix || MathF.Abs(bypassTarget - next) < BypassSnap ? bypassTarget : next;

            if (bypassMix >= 1f)
            {
                outLeft[i] = dryL[i];
                outRight[i] = dryR[i];
                continue;
            }

            outLeft[i] += (dryL[i] - outLeft[i]) * bypassMix;
            outRight[i] += (dryR[i] - outRight[i]) * bypassMix;
        }
    }

    private void ApplyParameters()
    {
        var mix = values[(int)ParamId.Mix];
        var size = values[(int)ParamId.Size];
        var damping = values[(int)ParamId.Damping];
        var bass = values[(int)ParamId.Bass];
        var width = values[(int)ParamId.Width];
        var preDelay = values[(int)ParamId.PreDelay];
        var freeze = ParameterTable.SwitchOn(values[(int)ParamId.Freeze]);
        var modDepth = values[(int)ParamId.ModDepth];
        var modRate = values[(int)ParamId.ModRate];
        var highCut = values[(int)ParamId.HighCut];
        var lowCut = values[(int)ParamId.LowCut];
        var diffusion = values[(int)ParamId.Diffusion];
        var modDrift = ParameterTable.SwitchOn(values[(int)ParamId.ModShape]);

        if (mix != lastMix)
        {
            freeverb.Mix = mix;
            plate.Mix = mix;
            lastMix = mix;
        }

        if (size != lastSize)
        {
            freeverb.Size = size;
            plate.Size = size;
            lastSize = size;
        }

        if (damping != lastDamping)
        {
            freeverb.Damping = damping;
            plate.Damping = damping;
            lastDamping = damping;
        }

        if (bass != lastBass)
        {
            freeverb.Bass = bass;
            plate.Bass = bass;
            lastBass = bass;
        }

        if (width != lastWidth)
        {
            freeverb.Width = width;
            plate.Width = width;
            lastWidth = width;
        }

        if (preDelay != lastPreDelay)
        {
            freeverb.PreDelayMs = preDelay;
            plate.PreDelayMs = preDelay;
            lastPreDelay = preDelay;
        }

        if (freeze != lastFreeze)
        {
            freeverb.Freeze = freeze;
            plate.Freeze = freeze;
            lastFreeze = freeze;
        }

        if (modDepth != lastModDepth)
        {
            freeverb.ModDepth = modDepth;
            plate.ModDepth = modDepth;
            lastModDepth = modDepth;
        }

        if (modRate != lastModRate)
        {
            freeverb.ModRate = modRate;
            plate.ModRate = modRate;
            lastModRate = modRate;
        }

        if (highCut != lastHighCut)
        {
            freeverb.HighCut = highCut;
            plate.HighCut = highCut;
            lastHighCut = highCut;
        }

        if (lowCut != lastLowCut)
        {
            freeverb.LowCut = lowCut;
            plate.LowCut = lowCut;
            lastLowCut = lowCut;
        }

        if (diffusion != lastDiffusion)
        {
            freeverb.Diffusion = diffusion;
            plate.Diffusion = diffusion;
            lastDiffusion = diffusion;
        }

        if (modDrift != lastModDrift)
        {
            freeverb.ModDrift = modDrift;
            plate.ModDrift = modDrift;
            lastModDrift = modDrift;
        }

        // Mode: 0 = Plate -> crossfade to 1, 1 = Freeverb -> crossfade to 0
        modeMixTarget = ParameterTable.SwitchOn(values[(int)ParamId.Mode]) ? 0f : 1f;
    }
}
