using EmptySpace.Dsp.Freeverb;
using EmptySpace.Dsp.Plate;
using EmptySpace.Dsp.Shared;

namespace EmptySpace.Tests;

/// <summary>
/// Guards for the wet-output EQ (HIGH CUT + LOW CUT). The normalized→Hz mappings span the promised
/// log ranges; the default endpoints are exact bypasses — the low-pass at coeff 1 and the high-pass
/// at Off are bit-exact pass-throughs, and the high-pass fades (not freezes) its state on the way to
/// Off — so the defaults cannot colour the stock sound; each cut trims its band of the tail on both
/// engines; and the EQ shapes the wet path only, leaving the dry signal untouched.
/// </summary>
public class EqControlTests
{
    private const int SampleRate = 44100;

    private static IReverbEngine Make(ReverbMode mode, float mix = 1f, float highCut = 1f, float lowCut = 0f, int sampleRate = SampleRate)
    {
        IReverbEngine r = mode == ReverbMode.Freeverb ? new FreeverbEngine() : new PlateReverbEngine();
        r.Prepare(sampleRate, 512);
        r.Size = 0.7f;
        r.Damping = 0.4f;
        r.Mix = mix;
        r.PreDelayMs = 0f;
        r.HighCut = highCut;
        r.LowCut = lowCut;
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

    private static double LowBandRms(float[] l, float[] r, int start, int end)
    {
        var a = 1f - MathF.Exp(-2f * MathF.PI * 500f / SampleRate);
        float sl = 0f, sr = 0f;
        var sum = 0.0;
        var count = 0;
        for (var i = 0; i < end && i < l.Length; i++)
        {
            sl += a * (l[i] - sl);
            sr += a * (r[i] - sr);
            if (i >= start)
            {
                sum += (double)sl * sl + (double)sr * sr;
                count += 2;
            }
        }

        return count > 0 ? Math.Sqrt(sum / count) : 0;
    }

    private static double HighBandRms(float[] l, float[] r, int start, int end)
    {
        var a = 1f - MathF.Exp(-2f * MathF.PI * 2000f / SampleRate);
        float sl = 0f, sr = 0f;
        var sum = 0.0;
        var count = 0;
        for (var i = 0; i < end && i < l.Length; i++)
        {
            sl += a * (l[i] - sl);
            sr += a * (r[i] - sr);
            var hl = l[i] - sl;
            var hr = r[i] - sr;
            if (i >= start)
            {
                sum += (double)hl * hl + (double)hr * hr;
                count += 2;
            }
        }

        return count > 0 ? Math.Sqrt(sum / count) : 0;
    }

    [Fact]
    public void HighCutHz_Range_Is_Log_1k_To_20k()
    {
        Assert.Equal(1000f, DspHelper.HighCutHz(0f));
        Assert.True(MathF.Abs(DspHelper.HighCutHz(1f) - 20000f) < 1f, "highCut=1 should map to 20 kHz");
        Assert.True(MathF.Abs(DspHelper.HighCutHz(0.5f) - 1000f * MathF.Sqrt(20f)) < 1f, "mapping should be log (geometric midpoint at 0.5)");
        Assert.True(DspHelper.HighCutHz(0.3f) < DspHelper.HighCutHz(0.7f), "mapping should be monotone");
    }

    [Fact]
    public void LowCutHz_Range_Is_Log_20_To_1k()
    {
        Assert.Equal(20f, DspHelper.LowCutHz(0f));
        Assert.True(MathF.Abs(DspHelper.LowCutHz(1f) - 1000f) < 0.1f, "lowCut=1 should map to 1 kHz");
        Assert.True(MathF.Abs(DspHelper.LowCutHz(0.5f) - 20f * MathF.Sqrt(50f)) < 0.1f, "mapping should be log (geometric midpoint at 0.5)");
        Assert.True(DspHelper.LowCutHz(0.3f) < DspHelper.LowCutHz(0.7f), "mapping should be monotone");
    }

    [Fact]
    public void OnePoleLowpass_Open_Is_Exact_Passthrough()
    {
        var lp = new OnePoleLowpass { Coeff = 1f };

        var rng = new Random(4321);
        for (var i = 0; i < 10000; i++)
        {
            var x = (float)(rng.NextDouble() * 2.0 - 1.0);
            Assert.Equal(x, lp.Process(x));
        }
    }

    [Fact]
    public void OnePoleHighpass_Off_Is_Exact_Passthrough()
    {
        var hp = new OnePoleHighpass { Coeff = 0f };

        var rng = new Random(9876);
        for (var i = 0; i < 10000; i++)
        {
            var x = (float)(rng.NextDouble() * 2.0 - 1.0);
            Assert.Equal(x, hp.Process(x));
        }
    }

    [Fact]
    public void OnePoleHighpass_Swept_To_Off_Converges_BitExact_Without_Click()
    {
        var hp = new OnePoleHighpass { Coeff = 1f - MathF.Exp(-2f * MathF.PI * 500f / SampleRate) };
        static float Sig(int i) => 0.5f + 0.3f * MathF.Sin(2f * MathF.PI * 30f * i / SampleRate);

        var last = 0f;
        for (var i = 0; i < SampleRate; i++)
            last = hp.Process(Sig(i));

        hp.Coeff = 0f;

        var first = hp.Process(Sig(SampleRate));
        Assert.True(MathF.Abs(first - last) < 0.02f, $"switching to Off clicked (step={MathF.Abs(first - last)})");

        for (var i = SampleRate + 1; i < SampleRate * 3; i++)
            hp.Process(Sig(i));

        for (var i = 0; i < 1000; i++)
        {
            var x = Sig(i);
            Assert.Equal(x, hp.Process(x));
        }
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void HighCut_Trims_High_Band_Of_Tail(ReverbMode mode)
    {
        var open = Make(mode);
        var cut = Make(mode, highCut: 0.15f);
        var (openL, openR) = Impulse(SampleRate * 2);
        var (cutL, cutR) = Impulse(SampleRate * 2);
        open.Process(openL, openR, openL.Length);
        cut.Process(cutL, cutR, cutL.Length);

        var highOpen = HighBandRms(openL, openR, SampleRate / 2, SampleRate * 3 / 2);
        var highCut = HighBandRms(cutL, cutR, SampleRate / 2, SampleRate * 3 / 2);
        Assert.True(highOpen > 0, "open render has no high-band tail to compare");
        Assert.True(highCut < highOpen * 0.75, $"high cut should trim the high band (open={highOpen}, cut={highCut})");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void LowCut_Trims_Low_Band_Of_Tail(ReverbMode mode)
    {
        var open = Make(mode);
        var cut = Make(mode, lowCut: 1f);
        var (openL, openR) = Impulse(SampleRate * 2);
        var (cutL, cutR) = Impulse(SampleRate * 2);
        open.Process(openL, openR, openL.Length);
        cut.Process(cutL, cutR, cutL.Length);

        var lowOpen = LowBandRms(openL, openR, SampleRate / 2, SampleRate * 3 / 2);
        var lowCut = LowBandRms(cutL, cutR, SampleRate / 2, SampleRate * 3 / 2);
        Assert.True(lowOpen > 0, "open render has no low-band tail to compare");
        Assert.True(lowCut < lowOpen * 0.5, $"low cut should trim the low band (open={lowOpen}, cut={lowCut})");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Extreme_Eq_Leaves_Dry_Untouched_At_Mix_Zero(ReverbMode mode)
    {
        var rev = Make(mode, mix: 0f, highCut: 0f, lowCut: 1f);
        var (l, r) = Impulse(128);
        var original = (float[])l.Clone();
        rev.Process(l, r, l.Length);
        for (var i = 0; i < l.Length; i++)
            Assert.True(MathF.Abs(original[i] - l[i]) < 1e-6f, $"EQ leaked onto the dry path at sample {i}");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Extreme_Eq_At_96k_Stays_Finite(ReverbMode mode)
    {
        var rev = Make(mode, highCut: 0f, lowCut: 1f, sampleRate: 96000);
        var (l, r) = Impulse(96000 * 2);
        rev.Process(l, r, l.Length);
        for (var i = 0; i < l.Length; i++)
            Assert.True(float.IsFinite(l[i]) && float.IsFinite(r[i]), $"non-finite at {i} with extreme EQ @96 kHz");
    }
}
