using EmptySpace.Dsp.Parameters;
using EmptySpace.Dsp.Shared;

namespace EmptySpace.Vst3.Processing;

/// <summary>
/// The audio thread's work for one host block, kept apart from NPlug's types so it can be driven
/// directly. The processor hands over every parameter point of the block with its sample offset; the
/// renderer orders them (stably), cuts the block at each offset and applies the change there, so
/// automation lands on the sample the host placed it — the core is block-size-invariant, so a cut
/// without a change renders bit-identically to no cut. Input is copied before anything is rendered,
/// so in-place host buffers are fine. Everything is preallocated in <see cref="Prepare"/> and steady
/// state allocates nothing; a block larger than announced grows the buffers once.
/// </summary>
internal sealed class BlockRenderer
{
    public const int MaxEvents = 1024;

    private const int MinimumFrames = 1024;
    private const int BypassEvent = -1;
    private const double DefaultSampleRate = 44100.0;
    private const float SilenceThreshold = 0.000132184039f;

    private readonly ReverbCore core = new();
    private readonly HostEvent[] events = new HostEvent[MaxEvents];
    private float[] inputLeft = new float[MinimumFrames];
    private float[] inputRight = new float[MinimumFrames];
    private float[] outputLeft = new float[MinimumFrames];
    private float[] outputRight = new float[MinimumFrames];
    private int eventCount;

    public BlockRenderer()
    {
        core.EnsureCapacity(MinimumFrames);
        core.Prepare((float)DefaultSampleRate);
    }

    /// <summary>A parameter point in the block: a table parameter (id = ParamId) or the bypass, normalized.</summary>
    private readonly record struct HostEvent(int Offset, int Id, double Value);

    public double SampleRate { get; private set; } = DefaultSampleRate;

    public bool Frozen => core.Frozen;

    public int PendingEventCount => eventCount;

    /// <summary>VST3's setupProcessing: processing is stopped, so this may allocate.</summary>
    public void Prepare(double sampleRate, int maxFrames)
    {
        SampleRate = sampleRate > 0 ? sampleRate : DefaultSampleRate;
        var frames = Math.Max(maxFrames, MinimumFrames);
        EnsureCapacity(frames);
        core.EnsureCapacity(frames);
        core.Prepare((float)SampleRate);
    }

    /// <summary>A value at the start of the block (the host's latest, or a restored state).</summary>
    public void Set(ParamId id, double normalized) => core.Set(id, ParameterTable.Get(id).FromNormalized((float)normalized));

    public void SetBypass(bool bypass) => core.Bypass = bypass;

    public void AddParameter(int offset, int vst3Id, double normalized)
    {
        if (PluginIdentity.TryGetParamId(vst3Id, out var id))
            Add(new HostEvent(offset, (int)id, normalized));
        else if (vst3Id == PluginIdentity.BypassId)
            Add(new HostEvent(offset, BypassEvent, normalized));
    }

    /// <summary>A block without audio (VST3's parameter flush, or no output bus): every point is applied at once.</summary>
    public void Flush()
    {
        Sort();
        for (var e = 0; e < eventCount; e++)
            Apply(events[e]);

        eventCount = 0;
    }

    /// <summary>
    /// Renders <paramref name="count"/> frames. An empty input renders silence in; an empty right
    /// input reuses the left (a mono bus); an empty right output renders the left only.
    /// </summary>
    public void Render(ReadOnlySpan<float> inLeft, ReadOnlySpan<float> inRight, Span<float> outLeft, Span<float> outRight, int count)
    {
        EnsureCapacity(count);
        CopyInput(inLeft, inRight, count);
        Sort();

        var rendered = 0;
        for (var e = 0; e < eventCount; e++)
        {
            var at = Math.Clamp(events[e].Offset, 0, count);
            if (at > rendered)
            {
                RenderSpan(rendered, at - rendered);
                rendered = at;
            }

            Apply(events[e]);
        }

        eventCount = 0;
        if (rendered < count)
            RenderSpan(rendered, count - rendered);

        outputLeft.AsSpan(0, count).CopyTo(outLeft);
        if (!outRight.IsEmpty)
            outputRight.AsSpan(0, count).CopyTo(outRight);
    }

    /// <summary>Whether a rendered channel is below the VST3 SDK's silence threshold, for the bus's silence flags.</summary>
    public static bool IsSilent(ReadOnlySpan<float> channel)
    {
        foreach (var sample in channel)
        {
            if (MathF.Abs(sample) > SilenceThreshold)
                return false;
        }

        return true;
    }

    private void Add(in HostEvent e)
    {
        if (eventCount < MaxEvents)
            events[eventCount++] = e;
        else
            Apply(e);
    }

    /// <summary>Insertion sort by offset: stable, allocation-free, and the points arrive nearly ordered.</summary>
    private void Sort()
    {
        for (var i = 1; i < eventCount; i++)
        {
            var e = events[i];
            var j = i - 1;
            while (j >= 0 && events[j].Offset > e.Offset)
            {
                events[j + 1] = events[j];
                j--;
            }

            events[j + 1] = e;
        }
    }

    private void Apply(in HostEvent e)
    {
        if (e.Id == BypassEvent)
            core.Bypass = e.Value >= 0.5;
        else
            Set((ParamId)e.Id, e.Value);
    }

    private void RenderSpan(int offset, int length) => core.Process(inputLeft.AsSpan(offset, length), inputRight.AsSpan(offset, length), outputLeft.AsSpan(offset, length), outputRight.AsSpan(offset, length));

    private void CopyInput(ReadOnlySpan<float> left, ReadOnlySpan<float> right, int count)
    {
        if (left.Length < count)
        {
            Array.Clear(inputLeft, 0, count);
            Array.Clear(inputRight, 0, count);
            return;
        }

        left[..count].CopyTo(inputLeft);
        (right.Length >= count ? right : left)[..count].CopyTo(inputRight);
    }

    private void EnsureCapacity(int frames)
    {
        if (outputLeft.Length >= frames)
            return;

        inputLeft = new float[frames];
        inputRight = new float[frames];
        outputLeft = new float[frames];
        outputRight = new float[frames];
    }
}
