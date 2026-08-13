using Jacobi.Vst.Core;
using Jacobi.Vst.Plugin.Framework;
using Jacobi.Vst.Plugin.Framework.Plugin;
using EmptySpace.Dsp.Freeverb;
using EmptySpace.Dsp.Plate;
using EmptySpace.Plugin.Parameters;

namespace EmptySpace.Plugin;

/// <summary>
/// Bridges the host's audio callback to the reverb engines. The host calls <see cref="Process"/> on
/// the audio thread, so the steady-state path is allocation-free: scratch buffers are (re)sized only
/// when the sample rate or block size changes (both delivered off the audio thread), and engine
/// coefficients are recomputed only when a parameter changes.
///
/// Both engines (Freeverb and the Dattorro plate) run every block and their outputs are crossfaded by
/// <c>modeMix</c>, which glides ~40 ms when the Mode parameter switches — so A/B-ing the engines in the
/// host is click-free and both keep a live tail. (This trades a little CPU for an instant, seamless
/// switch.)
/// </summary>
internal sealed class AudioProcessor(ReverbParameters parameters) : VstPluginAudioProcessor(AudioInputCount, AudioOutputCount, (int)(TailSeconds * 44100), noSoundInStop: false), IVstPluginBypass
{
    private const int AudioInputCount = 2;
    private const int AudioOutputCount = 2;
    private const double TailSeconds = 4.0;
    private const float ModeSmoothTimeSeconds = 0.04f;

    private readonly ReverbParameters parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
    private readonly FreeverbEngine freeverb = new();
    private readonly PlateReverbEngine plate = new();

    private float[] fvL = new float[512], fvR = new float[512];
    private float[] plL = new float[512], plR = new float[512];

    // Engine crossfade: 0 = Freeverb, 1 = Plate. Glides toward the target on a Mode switch.
    private float modeMix = 1f;
    private float modeMixTarget = 1f;
    private float modeSmoothCoeff = 0.001f;

    private float lastMix = -1f, lastSize = -1f, lastDamping = -1f, lastBass = -1f, lastWidth = -1f, lastPreDelay = -1f;
    private float lastModDepth = -1f, lastModRate = -1f;
    private float lastHighCut = -1f, lastLowCut = -1f;
    private float lastDiffusion = -1f;
    private bool lastFreeze;
    private bool lastModDrift;

    public bool Bypass { get; set; }

    public override float SampleRate
    {
        get => base.SampleRate;
        set
        {
            base.SampleRate = value;
            if (value > 0f)
            {
                freeverb.Prepare(value, fvL.Length);
                plate.Prepare(value, plL.Length);
                TailSize = (int)(TailSeconds * value);
                modeSmoothCoeff = 1f - MathF.Exp(-1f / (ModeSmoothTimeSeconds * value));
                lastMix = -1f;
            }
        }
    }

    public override int BlockSize
    {
        get => base.BlockSize;
        set
        {
            base.BlockSize = value;
            EnsureCapacity(value);
        }
    }

    public override void Process(VstAudioBuffer[] inChannels, VstAudioBuffer[] outChannels)
    {
        if (Bypass)
        {
            base.Process(inChannels, outChannels);
            return;
        }

        VstAudioBuffer inL = inChannels[0], inR = inChannels[1];
        VstAudioBuffer outL = outChannels[0], outR = outChannels[1];
        var count = outL.SampleCount;
        EnsureCapacity(count);

        for (var i = 0; i < count; i++)
        {
            float xl = inL[i], xr = inR[i];
            fvL[i] = xl;
            fvR[i] = xr;
            plL[i] = xl;
            plR[i] = xr;
        }

        ApplyParameters();
        freeverb.Process(fvL, fvR, count);
        plate.Process(plL, plR, count);

        for (var i = 0; i < count; i++)
        {
            modeMix += (modeMixTarget - modeMix) * modeSmoothCoeff;
            outL[i] = fvL[i] + (plL[i] - fvL[i]) * modeMix;
            outR[i] = fvR[i] + (plR[i] - fvR[i]) * modeMix;
        }
    }

    private void ApplyParameters()
    {
        var mix = parameters.MixManager.CurrentValue;
        var size = parameters.SizeManager.CurrentValue;
        var damping = parameters.DampingManager.CurrentValue;
        var bass = parameters.BassManager.CurrentValue;
        var width = parameters.WidthManager.CurrentValue;
        var preDelay = parameters.PreDelayManager.CurrentValue;
        var freeze = ReverbParameters.SwitchOn(parameters.FreezeManager.CurrentValue);
        var modDepth = parameters.ModDepthManager.CurrentValue;
        var modRate = parameters.ModRateManager.CurrentValue;
        var highCut = parameters.HighCutManager.CurrentValue;
        var lowCut = parameters.LowCutManager.CurrentValue;
        var diffusion = parameters.DiffusionManager.CurrentValue;
        var modDrift = ReverbParameters.SwitchOn(parameters.ModShapeManager.CurrentValue);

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
        modeMixTarget = ReverbParameters.SwitchOn(parameters.ModeManager.CurrentValue) ? 0f : 1f;
    }

    private void EnsureCapacity(int count)
    {
        if (fvL.Length < count)
        {
            fvL = new float[count]; fvR = new float[count];
            plL = new float[count]; plR = new float[count];
        }
    }
}
