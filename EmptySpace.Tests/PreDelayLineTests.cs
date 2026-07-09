using EmptySpace.Dsp.Shared;

namespace EmptySpace.Tests;

public class PreDelayLineTests
{
    private const int SampleRate = 44100;
    private const float MaxDelayMs = 250f;
    private const float SmoothTime = 0.02f;

    private static PreDelayLine Make()
    {
        var d = new PreDelayLine();
        d.SetSampleRate(SampleRate, MaxDelayMs, SmoothTime);

        return d;
    }

    [Fact]
    public void ZeroDelay_Is_Passthrough()
    {
        var d = Make();
        d.SetDelaySamples(0f);
        d.Clear();
        for (var i = 0; i < 1000; i++)
        {
            var x = MathF.Sin(i * 0.05f);
            Assert.True(MathF.Abs(x - d.Process(x)) < 1e-6f, $"zero-delay altered sample {i}");
        }
    }

    [Fact]
    public void Static_Delay_Delays_Impulse()
    {
        var d = Make();
        d.SetDelaySamples(100f);
        d.Clear();

        var hit = -1;
        for (var i = 0; i < 300; i++)
        {
            var y = d.Process(i == 0 ? 1f : 0f);
            if (y > 0.5f)
            {
                hit = i;
                break;
            }
        }

        Assert.Equal(100, hit);
    }

    [Fact]
    public void Delay_Sweep_Is_Click_Free()
    {
        const float freq = 441f;
        const float amp = 0.5f;
        var d = Make();
        d.SetDelaySamples(1000f);
        d.Clear();

        var prev = 0f;
        var baseline = 0f;
        for (var i = 0; i < 4000; i++)
        {
            var y = d.Process(amp * MathF.Sin(2f * MathF.PI * freq * i / SampleRate));
            if (i >= 1000)
                baseline = MathF.Max(baseline, MathF.Abs(y - prev));

            prev = y;
        }

        d.SetDelaySamples(1250f);
        var sweepMax = 0f;
        for (var i = 4000; i < 8000; i++)
        {
            var y = d.Process(amp * MathF.Sin(2f * MathF.PI * freq * i / SampleRate));
            sweepMax = MathF.Max(sweepMax, MathF.Abs(y - prev));
            prev = y;
        }

        Assert.True(baseline > 0.02f, $"test setup: expected a lively baseline slew, got {baseline}");
        Assert.True(sweepMax < baseline * 3f, $"delay sweep clicked: sweepMax={sweepMax} vs baseline={baseline} (a jump would be ~{2 * amp})");
    }
}
