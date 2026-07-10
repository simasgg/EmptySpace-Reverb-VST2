using EmptySpace.Dsp.Freeverb;
using Xunit.Abstractions;

namespace EmptySpace.Tests;

public class FreezeBehaviorTests(ITestOutputHelper output)
{
    private const int SampleRate = 44100;

    private static double Rms(float[] l, float[] r, int start, int end)
    {
        var s = 0.0;
        var c = 0;
        for (var i = start; i < end && i < l.Length; i++)
        {
            s += (double)l[i] * l[i] + (double)r[i] * r[i];
            c += 2;
        }

        return c > 0 ? Math.Sqrt(s / c) : 0;
    }

    [Fact]
    public void Freeze_Sustains_Bounded_And_Finite()
    {
        var rev = new FreeverbEngine();
        rev.Prepare(SampleRate, 512);
        rev.Size = 0.6f;
        rev.Damping = 0.5f;
        rev.Width = 1f;
        rev.Mix = 1f;
        rev.PreDelayMs = 0f;
        rev.Reset();

        const int warm = SampleRate / 2;
        var wl = new float[warm];
        var wr = new float[warm];
        for (var i = 0; i < warm; i++)
        {
            wl[i] = 0.5f * MathF.Sin(i * 0.05f);
            wr[i] = 0.5f * MathF.Sin(i * 0.045f);
        }

        rev.Process(wl, wr, warm);
        var preFreeze = Rms(wl, wr, warm - SampleRate / 4, warm);

        rev.Freeze = true;

        const int n = SampleRate * 4;
        var l = new float[n];
        var r = new float[n];
        rev.Process(l, r, n);

        var finite = true;
        var peak = 0f;
        for (var i = 0; i < n; i++)
        {
            if (!float.IsFinite(l[i]) || !float.IsFinite(r[i]))
                finite = false;

            peak = MathF.Max(peak, MathF.Max(MathF.Abs(l[i]), MathF.Abs(r[i])));
        }
        var early = Rms(l, r, 0, SampleRate / 4);
        var mid = Rms(l, r, n / 2 - SampleRate / 8, n / 2 + SampleRate / 8);
        var late = Rms(l, r, n - SampleRate / 4, n);

        output.WriteLine($"FREEZE: preFreeze={preFreeze:F4} early={early:F4} mid={mid:F4} late={late:F4} peak={peak:F4} finite={finite}");

        Assert.True(finite, "frozen output went non-finite");
        Assert.True(early > 0, "freeze produced no sustain");
        Assert.True(late <= early * 1.5, $"frozen tail is growing (early={early}, late={late})");
    }
}
