using EmptySpace.Dsp.Parameters;
using EmptySpace.Dsp.Shared;
using EmptySpace.Vst3.Parameters;
using EmptySpace.Vst3.Processing;
using NPlug;

namespace EmptySpace.Vst3.Tests;

/// <summary>
/// The module as a host scans and drives it: one factory with the Fx|Reverb processor and its
/// controller, the parameter list under permanent IDs with titles, units and text both ways, the
/// tail (live, and infinite while frozen), state that round-trips and tolerates what it does not
/// know, and a process call through native bus buffers that renders exactly what the shared core
/// renders, flags silence honestly and allocates nothing.
/// </summary>
public class PluginTests
{
    private const int SampleRate = 48000;
    private const int Block = 512;

    private static AudioProcessData Data(in AudioBusData inputs, in AudioBusData outputs, int frames = Block) => new(IntPtr.Zero, AudioProcessMode.Realtime, AudioSampleSize.Float32, frames, in inputs, in outputs);

    private static void Fill(NativeBus bus, int block)
    {
        var left = bus.Channel(0);
        var right = bus.Channel(1);
        for (var i = 0; i < left.Length; i++)
        {
            var t = block * left.Length + i;
            left[i] = 0.5f * MathF.Sin(t * 0.031f) + 0.3f * MathF.Sin(t * 0.117f);
            right[i] = 0.4f * MathF.Sin(t * 0.043f) - 0.25f * MathF.Sin(t * 0.091f);
        }
    }

    [Fact]
    public void The_Factory_Exports_One_Reverb_Processor_And_Its_Controller()
    {
        var factory = EmptySpaceFactory.Create();
        var infos = factory.PluginClassInfos;
        Assert.Equal(2, infos.Count);

        var processor = Assert.IsType<AudioProcessorClassInfo>(infos[0]);
        Assert.Equal(PluginIdentity.ProcessorClassId, processor.ClassId);
        Assert.Equal("EmptySpace", processor.Name);
        Assert.Equal(AudioProcessorCategory.EffectReverb, processor.Category);
        Assert.Equal(PluginIdentity.ControllerClassId, Assert.IsType<AudioControllerClassInfo>(infos[1]).ClassId);
        Assert.All(infos, info => Assert.Equal(PluginIdentity.Vendor, info.Vendor));
        Assert.All(infos, info => Assert.Equal(new Version(1, 2, 0), info.Version));

        var created = Assert.IsType<EmptySpaceProcessor>(factory.CreateInstance(PluginIdentity.ProcessorClassId));
        Assert.Equal(PluginIdentity.ControllerClassId, created.ControllerClassId);
        Assert.IsType<EmptySpaceController>(factory.CreateInstance(PluginIdentity.ControllerClassId));
        Assert.NotNull(AudioPluginFactoryExporter.Instance);
    }

    [Fact]
    public void Every_Table_Parameter_Is_Listed_Under_Its_Permanent_Id_And_Starts_At_Its_Default()
    {
        var model = new EmptySpaceModel();
        model.Initialize();
        Assert.Equal(ParameterTable.Count + 1, model.ParameterCount);

        foreach (var info in ParameterTable.All)
        {
            var parameter = model.GetParameterById(info.Index + 1);
            Assert.Same(model.TableParameters[info.Index], parameter);
            Assert.Equal(info.Title, parameter.Title);
            Assert.Equal(info.ShortTitle, parameter.ShortTitle);
            Assert.Equal(info.StepCount, parameter.StepCount);
            Assert.Equal(info.ToNormalized(info.Default), parameter.DefaultNormalizedValue, 6);
            Assert.Equal(parameter.DefaultNormalizedValue, parameter.NormalizedValue, 6);
            Assert.Equal(ParameterTable.GroupName(info.Group), parameter.Unit!.Name);
            Assert.Equal(info.Kind == ParamKind.Choice, (parameter.Flags & AudioParameterFlags.IsList) != 0);
            Assert.True((parameter.Flags & AudioParameterFlags.CanAutomate) != 0);
        }

        var bypass = model.GetParameterById(PluginIdentity.BypassId);
        Assert.Same(model.Bypass, bypass);
        Assert.True((bypass.Flags & AudioParameterFlags.IsBypass) != 0);
        Assert.False(model.Bypass.Value);
    }

    [Fact]
    public void Parameter_Text_Is_The_Panels_Readout_Both_Ways()
    {
        var model = new EmptySpaceModel();
        model.Initialize();
        var mix = model.TableParameters[(int)ParamId.Mix];
        var preDelay = model.TableParameters[(int)ParamId.PreDelay];
        var highCut = model.TableParameters[(int)ParamId.HighCut];
        var mode = model.TableParameters[(int)ParamId.Mode];

        Assert.Equal("30.0 %", mix.ToString(0.3));
        Assert.Equal("10 ms", preDelay.ToString(0.05));
        Assert.Equal(10.0, preDelay.ToPlain(0.05), 4);
        Assert.Equal(0.05, preDelay.ToNormalized(10.0), 6);
        Assert.Equal("Off", highCut.ToString(1.0));
        Assert.Equal(1.0, highCut.FromString("off"));
        Assert.Equal("Freeverb", mode.ToString(1.0));
        Assert.Equal(1.0, mode.FromString("Freeverb"));
        Assert.Equal(0.45, mix.FromString("45 %"), 5);
        Assert.Throws<ArgumentException>(() => mode.FromString("sideways"));
    }

    [Fact]
    public void The_Tail_Is_Four_Seconds_At_The_Rate_And_Infinite_While_Frozen()
    {
        var processor = new EmptySpaceProcessor();
        IAudioProcessor host = processor;
        host.SetupProcessing(new AudioProcessSetupData(AudioProcessMode.Realtime, AudioSampleSize.Float32, Block, SampleRate));

        Assert.Equal(4u * SampleRate, host.TailSamples);
        Assert.True(host.CanProcessSampleSize(AudioSampleSize.Float32));
        Assert.False(host.CanProcessSampleSize(AudioSampleSize.Float64));

        processor.Renderer.Set(ParamId.Freeze, 1.0);

        Assert.Equal(uint.MaxValue, host.TailSamples);
    }

    [Fact]
    public void State_Round_Trips_And_Tolerates_What_It_Does_Not_Know()
    {
        var source = new EmptySpaceProcessor();
        source.Model.TableParameters[(int)ParamId.Size].NormalizedValue = 0.9;
        source.Model.TableParameters[(int)ParamId.PreDelay].NormalizedValue = 0.25;
        source.Model.TableParameters[(int)ParamId.Mode].NormalizedValue = 1.0;
        source.Model.Bypass.Value = true;
        using var stream = new MemoryStream();
        ((IAudioProcessor)source).GetState(stream);
        Assert.Equal((byte)'{', stream.ToArray()[0]);

        var target = new EmptySpaceProcessor();
        stream.Position = 0;
        ((IAudioProcessor)target).SetState(stream);
        Assert.Equal(0.9, target.Model.TableParameters[(int)ParamId.Size].NormalizedValue, 6);
        Assert.Equal(0.25, target.Model.TableParameters[(int)ParamId.PreDelay].NormalizedValue, 6);
        Assert.Equal(1.0, target.Model.TableParameters[(int)ParamId.Mode].NormalizedValue);
        Assert.True(target.Model.Bypass.Value);

        // An older state without a parameter, and a key from a newer one: the missing one defaults, the unknown one is ignored.
        var older = """{"format":"EmptySpace","version":1,"parameters":{"Mix":0.5,"FutureKnob":3}}"""u8.ToArray();
        ((IAudioProcessor)target).SetState(new MemoryStream(older));
        Assert.Equal(0.5, target.Model.TableParameters[(int)ParamId.Mix].NormalizedValue, 6);
        Assert.Equal(ParameterTable.Get(ParamId.Size).ToNormalized(0.5f), target.Model.TableParameters[(int)ParamId.Size].NormalizedValue, 6);
        Assert.False(target.Model.Bypass.Value);

        // Garbage changes nothing.
        ((IAudioProcessor)target).SetState(new MemoryStream("nonsense"u8.ToArray()));
        Assert.Equal(0.5, target.Model.TableParameters[(int)ParamId.Mix].NormalizedValue, 6);
    }

    [Fact]
    public unsafe void Process_Renders_Exactly_What_The_Shared_Core_Renders()
    {
        var processor = new EmptySpaceProcessor();
        IAudioProcessor host = processor;
        host.SetupProcessing(new AudioProcessSetupData(AudioProcessMode.Realtime, AudioSampleSize.Float32, Block, SampleRate));
        using var input = new NativeBus(2, Block);
        using var output = new NativeBus(2, Block);
        var inputs = new AudioBusData(1, input.Buffers, default, default);
        var outputs = new AudioBusData(1, output.Buffers, default, default);

        var core = new ReverbCore();
        core.EnsureCapacity(1024);
        core.Prepare(SampleRate);
        var expectedLeft = new float[Block];
        var expectedRight = new float[Block];

        for (var block = 0; block < 40; block++)
        {
            Fill(input, block);
            host.Process(Data(inputs, outputs));
            core.Process(input.Channel(0), input.Channel(1), expectedLeft, expectedRight);

            Assert.Equal(expectedLeft, output.Channel(0).ToArray());
            Assert.Equal(expectedRight, output.Channel(1).ToArray());
        }

        Assert.Equal(0UL, output.SilenceFlags);
    }

    [Fact]
    public unsafe void Silence_Is_Flagged_Once_The_Tail_Has_Gone_And_A_Flush_Needs_No_Buffers()
    {
        var processor = new EmptySpaceProcessor();
        IAudioProcessor host = processor;
        host.SetupProcessing(new AudioProcessSetupData(AudioProcessMode.Realtime, AudioSampleSize.Float32, Block, SampleRate));
        using var input = new NativeBus(2, Block);
        using var output = new NativeBus(2, Block);
        var inputs = new AudioBusData(1, input.Buffers, default, default);
        var outputs = new AudioBusData(1, output.Buffers, default, default);

        for (var block = 0; block < 1000; block++)
            host.Process(Data(inputs, outputs));

        Assert.Equal(3UL, output.SilenceFlags);

        var none = new AudioBusData(0, null, default, default);
        host.Process(Data(none, none, 0));
    }

    [Fact]
    public unsafe void Process_Does_Not_Allocate_In_Steady_State()
    {
        var processor = new EmptySpaceProcessor();
        IAudioProcessor host = processor;
        host.SetupProcessing(new AudioProcessSetupData(AudioProcessMode.Realtime, AudioSampleSize.Float32, Block, SampleRate));
        using var input = new NativeBus(2, Block);
        using var output = new NativeBus(2, Block);
        var inputs = new AudioBusData(1, input.Buffers, default, default);
        var outputs = new AudioBusData(1, output.Buffers, default, default);
        Fill(input, 0);

        var before = 0L;
        for (var i = 0; i < 120; i++)
        {
            if (i == 20)
                before = GC.GetAllocatedBytesForCurrentThread();

            processor.Model.TableParameters[(int)ParamId.Mode].NormalizedValue = (i & 8) != 0 ? 1.0 : 0.0;
            processor.Model.Bypass.Value = (i & 16) != 0;
            host.Process(Data(inputs, outputs));
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
