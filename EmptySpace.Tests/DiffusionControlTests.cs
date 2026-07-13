using EmptySpace.Dsp.Freeverb;
using EmptySpace.Dsp.Plate;
using EmptySpace.Dsp.Shared;

namespace EmptySpace.Tests;

/// <summary>
/// Guards for the single DIFFUSION control. The normalized→scale mapping is exactly 1× at the 0.75
/// default (so the legacy hard-wired gains — the plate's Dattorro input diffusers, Freeverb's 0.5
/// all-pass feedback — are reproduced bit for bit); turning it changes the render audibly on both
/// engines; a knob step glides instead of clicking (an all-pass gain has a feed-forward term); and
/// the stability clamps hold at the knob's top on both engines and at 96 kHz.
/// </summary>
public class DiffusionControlTests
{
    private const int SampleRate = 44100;

    private static IReverbEngine Make(ReverbMode mode, float diffusion = 0.75f, float mix = 1f, int sampleRate = SampleRate)
    {
        IReverbEngine r = mode == ReverbMode.Freeverb ? new FreeverbEngine() : new PlateReverbEngine();
        r.Prepare(sampleRate, 512);
        r.Size = 0.7f;
        r.Damping = 0.4f;
        r.Mix = mix;
        r.PreDelayMs = 0f;
        r.Diffusion = diffusion;
        r.Reset();

        return r;
    }

    private static (float[] left, float[] right) Impulse(int length)
    {
        var l = new float[length];
        var r = new float[length];
        l[0] = 1f;
        r[0] = 1f;

        return (l, r);
    }

    private static double WindowRms(float[] l, float[] r, int start, int end)
    {
        var sum = 0.0;
        var count = 0;
        for (var i = start; i < end && i < l.Length; i++)
        {
            sum += (double)l[i] * l[i] + (double)r[i] * r[i];
            count += 2;
        }

        return count > 0 ? Math.Sqrt(sum / count) : 0;
    }

    [Fact]
    public void DiffusionScale_Default_Is_Exactly_Unity() => Assert.Equal(1f, DspHelper.DiffusionScale(DspHelper.LegacyDiffusion));

    [Fact]
    public void DiffusionScale_Range_And_Monotone()
    {
        Assert.Equal(0f, DspHelper.DiffusionScale(0f));
        Assert.True(MathF.Abs(DspHelper.DiffusionScale(1f) - 4f / 3f) < 1e-5f, "diffusion=1 should map to 1.33x");
        Assert.True(DspHelper.DiffusionScale(0.3f) < DspHelper.DiffusionScale(0.7f), "mapping should be monotone");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Default_Diffusion_Renders_Bit_Identical(ReverbMode mode)
    {
        var untouched = Make(mode);
        var explicitDefault = Make(mode);
        explicitDefault.Diffusion = DspHelper.LegacyDiffusion;
        explicitDefault.Reset();

        var (ul, ur) = Impulse(SampleRate);
        var (el, er) = Impulse(SampleRate);
        untouched.Process(ul, ur, ul.Length);
        explicitDefault.Process(el, er, el.Length);

        for (var i = 0; i < ul.Length; i++)
        {
            Assert.True(ul[i] == el[i], $"L differs at {i}: the default must be the legacy sound bit-exact");
            Assert.True(ur[i] == er[i], $"R differs at {i}: the default must be the legacy sound bit-exact");
        }
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Zero_Diffusion_Changes_The_Render(ReverbMode mode)
    {
        var smooth = Make(mode);
        var grainy = Make(mode, diffusion: 0f);
        var (sl, sr) = Impulse(SampleRate);
        var (gl, gr) = Impulse(SampleRate);
        smooth.Process(sl, sr, sl.Length);
        grainy.Process(gl, gr, gl.Length);

        var differing = 0;
        for (var i = 0; i < sl.Length; i++)
            if (MathF.Abs(sl[i] - gl[i]) > 1e-4f) differing++;

        Assert.True(differing > sl.Length / 100, $"diffusion 0 should audibly change the render ({differing} samples differ)");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Diffusion_Step_Is_Smoothed_NoClick(ReverbMode mode)
    {
        var rev = Make(mode, mix: 0.5f);

        const int n = SampleRate;
        var l = new float[n];
        var r = new float[n];
        for (var i = 0; i < n; i++)
        {
            l[i] = 0.3f * MathF.Sin(i * 0.15f);
            r[i] = 0.3f * MathF.Sin(i * 0.15f);
        }

        rev.Process(l, r, 0, n / 2);
        var maxBefore = 0f;
        for (var i = n / 4; i < n / 2; i++)
            maxBefore = MathF.Max(maxBefore, MathF.Abs(l[i] - l[i - 1]));

        rev.Diffusion = 0f;
        rev.Process(l, r, n / 2, n / 2);
        var maxAfter = 0f;
        for (var i = n / 2 + 1; i < n; i++)
            maxAfter = MathF.Max(maxAfter, MathF.Abs(l[i] - l[i - 1]));

        Assert.True(maxAfter < maxBefore * 4f + 0.02f, $"diffusion jump clicked (before={maxBefore}, after={maxAfter})");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Max_Diffusion_Stays_Finite_And_Decays(ReverbMode mode)
    {
        var rev = Make(mode, diffusion: 1f);
        var (l, r) = Impulse(SampleRate * 5);
        rev.Process(l, r, l.Length);

        for (var i = 0; i < l.Length; i++)
            Assert.True(float.IsFinite(l[i]) && float.IsFinite(r[i]), $"non-finite at {i} with max diffusion");

        var early = WindowRms(l, r, SampleRate / 2, SampleRate);
        var late = WindowRms(l, r, SampleRate * 4, SampleRate * 5);
        Assert.True(early > 0, "max diffusion produced no tail");
        Assert.True(late < early * 0.7, $"tail must still decay at max diffusion — the stability clamps must hold (early={early}, late={late})");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Extreme_Diffusion_At_96k_Stays_Finite(ReverbMode mode)
    {
        var max = Make(mode, diffusion: 1f, sampleRate: 96000);
        var (ml, mr) = Impulse(96000 * 2);
        max.Process(ml, mr, ml.Length);
        for (var i = 0; i < ml.Length; i++)
            Assert.True(float.IsFinite(ml[i]) && float.IsFinite(mr[i]), $"non-finite at {i} with max diffusion @96 kHz");

        var none = Make(mode, diffusion: 0f, sampleRate: 96000);
        var (nl, nr) = Impulse(96000 * 2);
        none.Process(nl, nr, nl.Length);
        for (var i = 0; i < nl.Length; i++)
            Assert.True(float.IsFinite(nl[i]) && float.IsFinite(nr[i]), $"non-finite at {i} with zero diffusion @96 kHz");
    }
}
