using EmptySpace.Dsp.Parameters;
using EmptySpace.Dsp.Shared;

namespace EmptySpace.Tests;

/// <summary>
/// <see cref="ReverbCore"/>, the audio path both plugin formats run: allocation-free with Mode and
/// bypass toggled every block, block-size-invariant through a Mode crossfade and a bypass ramp (so the
/// VST3 module may cut blocks at parameter offsets), click-free in both glides, and exact at rest —
/// fully bypassed it passes the input bit for bit, and once un-bypassed it is bit-identical to a core
/// that was never bypassed (the engines keep running underneath).
/// </summary>
public class ReverbCoreTests
{
    private const int SampleRate = 44100;

    private static ReverbCore Make(float mix = 0.5f)
    {
        var core = new ReverbCore();
        core.EnsureCapacity(512);
        core.Prepare(SampleRate);
        core.Set(ParamId.Mix, mix);
        core.Set(ParamId.Size, 0.7f);

        return core;
    }

    private static (float[] Left, float[] Right) Signal(int length)
    {
        var left = new float[length];
        var right = new float[length];
        for (var i = 0; i < length; i++)
        {
            left[i] = 0.5f * MathF.Sin(i * 0.031f) + 0.3f * MathF.Sin(i * 0.117f);
            right[i] = 0.4f * MathF.Sin(i * 0.043f) - 0.25f * MathF.Sin(i * 0.091f);
        }

        return (left, right);
    }

    /// <summary>Renders the signal in blocks of <paramref name="block"/>, cutting a block wherever an event falls, and firing each event at its sample.</summary>
    private static (float[] Left, float[] Right) Render(ReverbCore core, (float[] Left, float[] Right) input, int block, params (int At, Action<ReverbCore> Change)[] events)
    {
        var length = input.Left.Length;
        var left = new float[length];
        var right = new float[length];
        var next = 0;
        var position = 0;
        while (position < length)
        {
            while (next < events.Length && events[next].At <= position)
                events[next++].Change(core);

            var end = Math.Min(length, position + block);
            if (next < events.Length)
                end = Math.Min(end, events[next].At);

            var count = end - position;
            core.Process(input.Left.AsSpan(position, count), input.Right.AsSpan(position, count), left.AsSpan(position, count), right.AsSpan(position, count));
            position = end;
        }

        return (left, right);
    }

    private static float MaxStep(float[] samples, int from, int to)
    {
        var max = 0f;
        for (var i = Math.Max(1, from); i < to; i++)
            max = MathF.Max(max, MathF.Abs(samples[i] - samples[i - 1]));

        return max;
    }

    [Fact]
    public void Process_Allocates_Nothing_With_Mode_And_Bypass_Toggled_Every_Block()
    {
        var core = Make();
        var (left, right) = Signal(512);
        var outLeft = new float[512];
        var outRight = new float[512];
        for (var k = 0; k < 8; k++)
            core.Process(left, right, outLeft, outRight);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var k = 0; k < 1000; k++)
        {
            core.Set(ParamId.Mode, k & 1);
            core.Bypass = (k & 2) != 0;
            core.Set(ParamId.Diffusion, (k & 4) != 0 ? 0.3f : 0.8f);
            core.Process(left, right, outLeft, outRight);
        }

        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
    }

    [Fact]
    public void Render_Is_BlockSize_Invariant_Through_A_Mode_Flip_And_A_Bypass_Ramp()
    {
        var input = Signal(SampleRate * 2);
        (int, Action<ReverbCore>)[] events =
        [
            (20000, core => core.Set(ParamId.Mode, 1f)),
            (37000, core => core.Bypass = true),
            (52000, core => core.Set(ParamId.Mode, 0f)),
            (61000, core => core.Bypass = false),
            (70000, core => core.Set(ParamId.ModShape, 1f)),
        ];

        var whole = Render(Make(), input, 512, events);
        var ragged = Render(Make(), input, 61, events);

        Assert.Equal(whole.Left, ragged.Left);
        Assert.Equal(whole.Right, ragged.Right);
    }

    [Fact]
    public void Bypass_Glides_In_And_Out_Without_A_Click()
    {
        var input = Signal(SampleRate * 2);
        const int on = SampleRate / 2;
        const int off = SampleRate;
        const int window = SampleRate / 10;

        var (left, _) = Render(Make(mix: 1f), input, 512, (on, core => core.Bypass = true), (off, core => core.Bypass = false));

        var steady = MathF.Max(MaxStep(left, on - window, on), MaxStep(input.Left, on - window, on));
        Assert.True(MaxStep(left, on, on + window) <= steady * 2f, "bypass on clicked");
        Assert.True(MaxStep(left, off, off + window) <= steady * 2f, "bypass off clicked");
    }

    [Fact]
    public void A_Full_Bypass_Passes_The_Input_Exactly()
    {
        var input = Signal(SampleRate * 2);

        var (left, right) = Render(Make(), input, 512, (SampleRate / 2, core => core.Bypass = true));

        for (var i = SampleRate; i < input.Left.Length; i++)
        {
            Assert.Equal(input.Left[i], left[i]);
            Assert.Equal(input.Right[i], right[i]);
        }
    }

    [Fact]
    public void After_A_Bypass_The_Render_Is_Exactly_The_Never_Bypassed_One()
    {
        var input = Signal(SampleRate * 3);

        var plain = Render(Make(), input, 512);
        var bypassed = Render(Make(), input, 512, (SampleRate / 2, core => core.Bypass = true), (SampleRate, core => core.Bypass = false));

        for (var i = 2 * SampleRate; i < input.Left.Length; i++)
        {
            Assert.Equal(plain.Left[i], bypassed.Left[i]);
            Assert.Equal(plain.Right[i], bypassed.Right[i]);
        }
    }

    [Fact]
    public void The_Engine_Crossfade_Is_Click_Free()
    {
        var input = Signal(SampleRate * 2);
        const int flip = SampleRate;
        const int window = SampleRate / 10;

        var (left, _) = Render(Make(mix: 1f), input, 512, (flip, core => core.Set(ParamId.Mode, 1f)));

        Assert.True(MaxStep(left, flip, flip + window) <= MaxStep(left, flip - window, flip) * 2f);
    }

    [Fact]
    public void Freeze_Is_Reported_For_The_Tail()
    {
        var core = Make();
        Assert.False(core.Frozen);

        core.Set(ParamId.Freeze, 1f);

        Assert.True(core.Frozen);
    }
}
