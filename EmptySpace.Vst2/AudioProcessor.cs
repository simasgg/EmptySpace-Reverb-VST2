using EmptySpace.Dsp.Parameters;
using EmptySpace.Dsp.Shared;
using EmptySpace.Vst2.Parameters;
using Jacobi.Vst.Core;
using Jacobi.Vst.Plugin.Framework;
using Jacobi.Vst.Plugin.Framework.Plugin;

namespace EmptySpace.Vst2;

/// <summary>
/// Bridges the host's audio callback to <see cref="ReverbCore"/>, the audio path both plugin formats
/// share (both engines, the ~40 ms Mode crossfade, the soft bypass). The host calls
/// <see cref="Process"/> on the audio thread, so the steady-state path is allocation-free: each block
/// hands the core the managers' current values (it applies only what changed) and the host's buffers
/// as spans; the core's scratch is (re)sized only when the sample rate or block size changes, both
/// delivered off the audio thread.
/// </summary>
internal sealed class AudioProcessor(ReverbParameters parameters) : VstPluginAudioProcessor(AudioInputCount, AudioOutputCount, (int)(TailSeconds * 44100), noSoundInStop: false), IVstPluginBypass
{
    private const int AudioInputCount = 2;
    private const int AudioOutputCount = 2;
    private const double TailSeconds = 4.0;

    private readonly ReverbParameters parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
    private readonly ReverbCore core = new();

    public bool Bypass
    {
        get => core.Bypass;
        set => core.Bypass = value;
    }

    public override float SampleRate
    {
        get => base.SampleRate;
        set
        {
            base.SampleRate = value;
            if (value > 0f)
            {
                core.Prepare(value);
                TailSize = (int)(TailSeconds * value);
            }
        }
    }

    public override int BlockSize
    {
        get => base.BlockSize;
        set
        {
            base.BlockSize = value;
            core.EnsureCapacity(value);
        }
    }

    public override void Process(VstAudioBuffer[] inChannels, VstAudioBuffer[] outChannels)
    {
        for (var i = 0; i < parameters.Count; i++)
            core.Set((ParamId)i, parameters[(ParamId)i].CurrentValue);

        VstAudioBuffer outL = outChannels[0], outR = outChannels[1];
        var count = outL.SampleCount;
        core.Process(inChannels[0].AsReadOnlySpan()[..count], inChannels[1].AsReadOnlySpan()[..count], outL.AsSpan(), outR.AsSpan());
    }
}
