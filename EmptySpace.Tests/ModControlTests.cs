using EmptySpace.Dsp.Freeverb;
using EmptySpace.Dsp.Plate;
using EmptySpace.Dsp.Shared;

namespace EmptySpace.Tests;

/// <summary>
/// Guards for the MOD controls (the plate tank-LFO's depth + rate). The normalized→unit mappings hit
/// the legacy hard-wired tuning exactly at the parameter defaults (0.2 → 0.40 ms, 0.5 → 1.00 Hz) so
/// the defaults cannot colour the stock plate; depth 0 fully gates the LFO; depth changes glide
/// instead of clicking; the excursion headroom holds at max settings and high sample rates; and
/// Freeverb — which has no modulation path — is provably inert.
/// </summary>
public class ModControlTests
{
    private const int SampleRate = 44100;

    private static PlateReverbEngine MakePlate(float modDepth, float modRate, int sampleRate = SampleRate)
    {
        var r = new PlateReverbEngine();
        r.Prepare(sampleRate, 512);
        r.Size = 0.7f;
        r.Damping = 0.4f;
        r.Mix = 1f;
        r.PreDelayMs = 0f;
        r.ModDepth = modDepth;
        r.ModRate = modRate;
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

    [Fact]
    public void ModDepthMs_Default_Is_Legacy_Excursion() => Assert.Equal(0.4f, DspHelper.ModDepthMs(0.2f));

    [Fact]
    public void ModRateHz_Center_Is_Legacy_Rate() => Assert.Equal(1f, DspHelper.ModRateHz(0.5f));

    [Fact]
    public void ModDepthMs_Is_Linear_To_Max()
    {
        Assert.Equal(0f, DspHelper.ModDepthMs(0f));
        Assert.Equal(DspHelper.MaxModDepthMs, DspHelper.ModDepthMs(1f));
    }

    [Fact]
    public void ModRateHz_Range_And_Log_Symmetry()
    {
        Assert.True(MathF.Abs(DspHelper.ModRateHz(0f) - 0.1f) < 1e-4f, "rate=0 should map to 0.1 Hz");
        Assert.True(MathF.Abs(DspHelper.ModRateHz(1f) - 10f) < 1e-3f, "rate=1 should map to 10 Hz");
        Assert.True(MathF.Abs(DspHelper.ModRateHz(0.3f) * DspHelper.ModRateHz(0.7f) - 1f) < 1e-4f, "mapping should be log-symmetric about 0.5");
    }

    [Fact]
    public void Plate_Depth_Zero_Gates_The_LFO()
    {
        var slow = MakePlate(modDepth: 0f, modRate: 0f);
        var fast = MakePlate(modDepth: 0f, modRate: 1f);
        var (sl, sr) = Impulse(SampleRate * 2);
        var (fl, fr) = Impulse(SampleRate * 2);
        slow.Process(sl, sr, sl.Length);
        fast.Process(fl, fr, fl.Length);

        for (var i = 0; i < sl.Length; i++)
        {
            Assert.True(sl[i] == fl[i], $"L differs at {i}: rate must be inert at depth 0");
            Assert.True(sr[i] == fr[i], $"R differs at {i}: rate must be inert at depth 0");
        }
    }

    [Fact]
    public void Plate_Depth_Changes_The_Tail()
    {
        var still = MakePlate(modDepth: 0f, modRate: 0.5f);
        var deep = MakePlate(modDepth: 1f, modRate: 0.5f);
        var (sl, sr) = Impulse(SampleRate * 2);
        var (dl, dr) = Impulse(SampleRate * 2);
        still.Process(sl, sr, sl.Length);
        deep.Process(dl, dr, dl.Length);

        var differing = 0;
        for (var i = 0; i < sl.Length; i++)
            if (MathF.Abs(sl[i] - dl[i]) > 1e-4f) differing++;

        Assert.True(differing > sl.Length / 100, $"max depth should audibly move the tail ({differing} samples differ)");
    }

    [Fact]
    public void Plate_Rate_Changes_The_Tail_When_Depth_Nonzero()
    {
        var slow = MakePlate(modDepth: 0.8f, modRate: 0.2f);
        var fast = MakePlate(modDepth: 0.8f, modRate: 0.9f);
        var (sl, sr) = Impulse(SampleRate * 2);
        var (fl, fr) = Impulse(SampleRate * 2);
        slow.Process(sl, sr, sl.Length);
        fast.Process(fl, fr, fl.Length);

        var differing = 0;
        for (var i = 0; i < sl.Length; i++)
            if (MathF.Abs(sl[i] - fl[i]) > 1e-4f) differing++;

        Assert.True(differing > sl.Length / 100, $"rate should reshape the tail when depth is up ({differing} samples differ)");
    }

    [Fact]
    public void Plate_Depth_Change_Is_Smoothed_NoClick()
    {
        var rev = MakePlate(modDepth: 0f, modRate: 0.8f);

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

        rev.ModDepth = 1f;
        rev.Process(l, r, n / 2, n / 2);
        var maxAfter = 0f;
        for (var i = n / 2 + 1; i < n; i++)
            maxAfter = MathF.Max(maxAfter, MathF.Abs(l[i] - l[i - 1]));

        Assert.True(maxAfter < maxBefore * 4f + 0.02f, $"depth jump clicked (before={maxBefore}, after={maxAfter})");
    }

    [Fact]
    public void Plate_Max_Mod_At_96k_Stays_Finite()
    {
        var rev = MakePlate(modDepth: 1f, modRate: 1f, sampleRate: 96000);
        var (l, r) = Impulse(96000 * 2);
        rev.Process(l, r, l.Length);
        for (var i = 0; i < l.Length; i++)
            Assert.True(float.IsFinite(l[i]) && float.IsFinite(r[i]), $"non-finite at {i} with max mod @96 kHz");
    }

    [Fact]
    public void Freeverb_Mod_Params_Are_Inert()
    {
        var plain = MakeFreeverb(modDepth: 0f, modRate: 0f);
        var modded = MakeFreeverb(modDepth: 1f, modRate: 1f);
        var (pl, pr) = Impulse(SampleRate);
        var (ml, mr) = Impulse(SampleRate);
        plain.Process(pl, pr, pl.Length);
        modded.Process(ml, mr, ml.Length);

        for (var i = 0; i < pl.Length; i++)
        {
            Assert.True(pl[i] == ml[i], $"L differs at {i}: Freeverb must ignore the mod params");
            Assert.True(pr[i] == mr[i], $"R differs at {i}: Freeverb must ignore the mod params");
        }
    }

    private static FreeverbEngine MakeFreeverb(float modDepth, float modRate)
    {
        var r = new FreeverbEngine();
        r.Prepare(SampleRate, 512);
        r.Size = 0.7f;
        r.Damping = 0.4f;
        r.Mix = 1f;
        r.PreDelayMs = 0f;
        r.ModDepth = modDepth;
        r.ModRate = modRate;
        r.Reset();

        return r;
    }
}
