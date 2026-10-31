using System.Runtime;
using EmptySpace.Dsp.Parameters;
using EmptySpace.Vst3.Parameters;
using NPlug;
using NPlug.IO;

namespace EmptySpace.Vst3.Processing;

/// <summary>
/// The VST3 component of one plugin instance: what the host processes and asks for state. Each block
/// first hands the renderer every value the model holds (the host's latest, or a restored state),
/// then every parameter point of the block with its sample offset — the renderer cuts the block at
/// those offsets — and keeps the model on each queue's last point, which is what the next block and
/// <see cref="SaveState"/> read. A block without audio (the host flushing parameters) applies them at
/// once. <see cref="Process"/> is overridden whole, so NPlug's built-in parameter and bypass handling
/// never run: bypass is the core's soft bypass, with the engines still running. The output bus's
/// silence flags follow what was actually rendered.
///
/// The tail is 4 s at the current rate, and infinite while Freeze holds it — answered live by
/// re-implementing the one interface member NPlug fixes at construction. State is
/// <see cref="PluginState"/>.
/// </summary>
internal sealed class EmptySpaceProcessor : AudioProcessor<EmptySpaceModel>, IAudioProcessor
{
    private const double TailSeconds = 4.0;
    private const uint InfiniteTail = uint.MaxValue;

    public EmptySpaceProcessor()
        : base(AudioSampleSizeSupport.Float32)
    {
        GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency;
    }

    public BlockRenderer Renderer { get; } = new();

    public override Guid ControllerClassId => PluginIdentity.ControllerClassId;

    uint IAudioProcessor.TailSamples => Renderer.Frozen ? InfiniteTail : (uint)Math.Ceiling(TailSeconds * Renderer.SampleRate);

    protected override bool Initialize(AudioHostApplication host)
    {
        AddAudioInput("Input", SpeakerArrangement.SpeakerStereo);
        AddAudioOutput("Output", SpeakerArrangement.SpeakerStereo);

        return true;
    }

    protected override void OnSetupProcessing(in AudioProcessSetupData processSetupData) => Renderer.Prepare(processSetupData.SampleRate, processSetupData.MaxSamplesPerBlock);

    protected override void SaveState(PortableBinaryWriter writer) => writer.Stream.Write(PluginState.Save(Model));

    protected override void RestoreState(PortableBinaryReader reader) => PluginState.Load(reader.Stream, Model);

    protected override void Process(in AudioProcessData data)
    {
        var renderer = Renderer;
        var model = Model;
        var parameters = model.TableParameters;
        for (var i = 0; i < parameters.Count; i++)
            renderer.Set((ParamId)i, parameters[i].NormalizedValue);

        renderer.SetBypass(model.Bypass.Value);

        var changes = data.Input.ParameterChanges;
        var changeCount = changes.Count;
        for (var i = 0; i < changeCount; i++)
        {
            var queue = changes.GetParameterData(i);
            var points = queue.PointCount;
            if (points <= 0)
                continue;

            var id = queue.ParameterId;
            var last = 0.0;
            for (var p = 0; p < points; p++)
            {
                last = queue.GetPoint(p, out var offset);
                renderer.AddParameter(offset, id.Value, last);
            }

            if (model.TryGetParameterById(id, out var parameter))
                parameter.NormalizedValue = last;
        }

        var frames = data.SampleCount;
        if (frames <= 0 || data.Output.BusCount == 0 || data.Output[0].ChannelCount == 0)
        {
            renderer.Flush();
            return;
        }

        ref readonly var setup = ref ProcessSetupData;
        ref var output = ref data.Output[0];
        var left = output.GetChannelSpanAsFloat32(setup, data, 0);
        var right = output.ChannelCount > 1 ? output.GetChannelSpanAsFloat32(setup, data, 1) : Span<float>.Empty;
        scoped ReadOnlySpan<float> inLeft = default;
        scoped ReadOnlySpan<float> inRight = default;
        if (data.Input.BusCount > 0 && data.Input[0].ChannelCount > 0)
        {
            ref var input = ref data.Input[0];
            inLeft = input.GetChannelSpanAsFloat32(setup, data, 0);
            inRight = input.ChannelCount > 1 ? input.GetChannelSpanAsFloat32(setup, data, 1) : inLeft;
        }

        renderer.Render(inLeft, inRight, left, right, frames);
        output.SilenceFlags = 0;
        output.SetChannelSilence(0, BlockRenderer.IsSilent(left));
        if (output.ChannelCount > 1)
            output.SetChannelSilence(1, BlockRenderer.IsSilent(right));
    }
}
