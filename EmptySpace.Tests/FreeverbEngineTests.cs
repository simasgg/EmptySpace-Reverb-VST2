using EmptySpace.Dsp.Freeverb;

namespace EmptySpace.Tests;

/// <summary>
/// The original single-engine (Freeverb) suite from Phase 2. The two-engine invariants now live in
/// <see cref="EngineInvariantTests"/>; this file keeps the first-principles guards plus the checks
/// that only run here (decay consistency across sample rates, width-change smoothing).
/// </summary>
public class FreeverbEngineTests
{
    private const int SampleRate = 44100;

    private static FreeverbEngine MakeReverb(float mix = 0.5f, float size = 0.7f, float damping = 0.4f, float width = 1f)
    {
        var r = new FreeverbEngine();
        r.Prepare(SampleRate, 512);
        r.Size = size;
        r.Damping = damping;
        r.Width = width;
        r.Mix = mix;
        r.PreDelayMs = 0f;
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
    public void Output_Is_Finite_For_Impulse()
    {
        var rev = MakeReverb();
        var (l, r) = Impulse(SampleRate * 2);
        rev.Process(l, r, l.Length);
        for (var i = 0; i < l.Length; i++)
        {
            Assert.True(float.IsFinite(l[i]), $"L[{i}] not finite");
            Assert.True(float.IsFinite(r[i]), $"R[{i}] not finite");
        }
    }

    [Fact]
    public void Tail_Decays_Toward_Silence()
    {
        var rev = MakeReverb(mix: 1f);
        var (l, r) = Impulse(SampleRate * 4);
        rev.Process(l, r, l.Length);

        var early = WindowRms(l, r, SampleRate / 2, SampleRate);
        var late = WindowRms(l, r, SampleRate * 3, SampleRate * 4);

        Assert.True(early > 0, "reverb produced no tail");
        Assert.True(late < early * 0.5, $"tail did not decay (early={early}, late={late})");
    }

    [Fact]
    public void Silence_In_Produces_Silence_Out()
    {
        var rev = MakeReverb(mix: 1f);
        var l = new float[SampleRate];
        var r = new float[SampleRate];
        rev.Process(l, r, l.Length);
        for (var i = 0; i < l.Length; i++)
        {
            Assert.Equal(0f, l[i]);
            Assert.Equal(0f, r[i]);
        }
    }

    [Fact]
    public void Mix_Zero_Is_Dry_Passthrough()
    {
        var rev = MakeReverb(mix: 0f);
        var (l, r) = Impulse(128);
        var original = (float[])l.Clone();
        rev.Process(l, r, l.Length);
        for (var i = 0; i < l.Length; i++)
            Assert.True(MathF.Abs(original[i] - l[i]) < 1e-6f, $"dry passthrough altered sample {i}");
    }

    [Fact]
    public void Larger_Size_Gives_Longer_Tail()
    {
        var small = MakeReverb(mix: 1f, size: 0.2f);
        var big = MakeReverb(mix: 1f, size: 0.95f);
        var (sl, sr) = Impulse(SampleRate * 3);
        var (bl, br) = Impulse(SampleRate * 3);
        small.Process(sl, sr, sl.Length);
        big.Process(bl, br, bl.Length);

        var lateSmall = WindowRms(sl, sr, SampleRate * 2, SampleRate * 3);
        var lateBig = WindowRms(bl, br, SampleRate * 2, SampleRate * 3);

        Assert.True(lateBig > lateSmall, $"bigger size should sustain longer (small={lateSmall}, big={lateBig})");
    }

    [Fact]
    public void Stereo_Output_Is_Decorrelated()
    {
        var rev = MakeReverb(mix: 1f, width: 1f);
        var (l, r) = Impulse(SampleRate);
        rev.Process(l, r, l.Length);
        var differing = 0;
        for (var i = 0; i < l.Length; i++)
            if (MathF.Abs(l[i] - r[i]) > 1e-6f)
                differing++;

        Assert.True(differing > l.Length / 100, "L and R should differ (stereo spread)");
    }

    [Fact]
    public void Process_Does_Not_Allocate()
    {
        var rev = MakeReverb();
        var l = new float[512];
        var r = new float[512];
        for (var i = 0; i < l.Length; i++)
        {
            l[i] = 0.01f * i;
            r[i] = -0.01f * i;
        }

        for (var k = 0; k < 50; k++)
            rev.Process(l, r, l.Length);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var k = 0; k < 1000; k++)
            rev.Process(l, r, l.Length);

        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
    }

    [Fact]
    public void Mix_Change_Is_Smoothed_NoClick()
    {
        var rev = MakeReverb(mix: 0.5f, size: 0.5f, damping: 0.5f);

        var l = new float[SampleRate];
        var r = new float[SampleRate];
        for (var i = 0; i < SampleRate; i++)
        {
            l[i] = 0.3f;
            r[i] = 0.3f;
        }

        rev.Process(l, r, 0, SampleRate / 2);
        rev.Mix = 0.0f;
        rev.Process(l, r, SampleRate / 2, SampleRate / 2);

        var maxDelta = 0f;
        for (var i = SampleRate / 2; i < SampleRate; i++)
        {
            var d = MathF.Abs(l[i] - l[i - 1]);
            if (d > maxDelta) maxDelta = d;
        }

        Assert.True(maxDelta < 0.02f, $"mix change caused a click (maxDelta={maxDelta})");
    }

    [Fact]
    public void SampleRate_Change_Stays_Finite()
    {
        var rev = MakeReverb(mix: 1f);
        var (l1, r1) = Impulse(1000);
        rev.Process(l1, r1, l1.Length);

        rev.Prepare(48000, 512);
        var (l2, r2) = Impulse(2000);
        rev.Process(l2, r2, l2.Length);

        for (var i = 0; i < l2.Length; i++)
        {
            Assert.True(float.IsFinite(l2[i]), $"L[{i}] not finite after SR change");
            Assert.True(float.IsFinite(r2[i]), $"R[{i}] not finite after SR change");
        }
    }

    [Fact]
    public void Render_Is_BlockSize_Invariant()
    {
        const int n = SampleRate * 2;

        var refL = new float[n];
        var refR = new float[n];
        for (var i = 0; i < n; i++)
        {
            refL[i] = 0.5f * MathF.Sin(i * 0.031f) + 0.3f * MathF.Sin(i * 0.117f);
            refR[i] = 0.4f * MathF.Sin(i * 0.043f) - 0.25f * MathF.Sin(i * 0.091f);
        }

        var oneL = (float[])refL.Clone();
        var oneR = (float[])refR.Clone();
        MakeReverb().Process(oneL, oneR, n);

        var blkL = (float[])refL.Clone();
        var blkR = (float[])refR.Clone();
        var rev = MakeReverb();
        int[] blocks = [1, 32, 512, 7, 333, 1024, 17];
        int pos = 0, bi = 0;
        while (pos < n)
        {
            var len = Math.Min(blocks[bi++ % blocks.Length], n - pos);
            rev.Process(blkL, blkR, pos, len);
            pos += len;
        }

        for (var i = 0; i < n; i++)
        {
            Assert.True(oneL[i] == blkL[i], $"L differs at {i}: one-shot={oneL[i]} blocked={blkL[i]}");
            Assert.True(oneR[i] == blkR[i], $"R differs at {i}: one-shot={oneR[i]} blocked={blkR[i]}");
        }
    }

    [Fact]
    public void Decay_Is_Consistent_Across_SampleRates()
    {
        int[] rates = [44100, 48000, 96000];
        var ratios = new double[rates.Length];

        for (var k = 0; k < rates.Length; k++)
        {
            var sr = rates[k];
            var rev = new FreeverbEngine();
            rev.Prepare(sr, 512);
            rev.Size = 0.7f;
            rev.Damping = 0.4f;
            rev.Width = 1f;
            rev.Mix = 1f;
            rev.PreDelayMs = 0f;
            rev.Reset();

            var n = sr * 2;
            var (l, r) = Impulse(n);
            rev.Process(l, r, n);

            for (var i = 0; i < n; i++)
                Assert.True(float.IsFinite(l[i]) && float.IsFinite(r[i]), $"non-finite at {sr} Hz, sample {i}");

            var early = WindowRms(l, r, (int)(0.10 * sr), (int)(0.25 * sr));
            var late = WindowRms(l, r, (int)(0.50 * sr), (int)(0.75 * sr));

            Assert.True(early > 0, $"no tail at {sr} Hz");
            Assert.True(late < early, $"tail not decaying at {sr} Hz (early={early}, late={late})");
            ratios[k] = late / early;
        }

        double min = ratios[0], max = ratios[0];
        foreach (var x in ratios)
        {
            if (x < min)
                min = x;

            if (x > max)
                max = x;
        }

        Assert.True(max <= min * 2.0,
            $"decay differs across sample rates: [{ratios[0]:F4}, {ratios[1]:F4}, {ratios[2]:F4}]");
    }

    [Fact]
    public void Width_Change_Is_Smoothed_NoClick()
    {
        var rev = MakeReverb(mix: 1f, size: 0.6f, damping: 0.4f, width: 1f);

        var l = new float[SampleRate];
        var r = new float[SampleRate];
        for (var i = 0; i < SampleRate; i++)
        {
            l[i] = 0.3f;
            r[i] = 0.3f;
        }

        rev.Process(l, r, 0, SampleRate / 2);
        rev.Width = 0f;
        rev.Process(l, r, SampleRate / 2, SampleRate / 2);

        var maxDelta = 0f;
        for (var i = SampleRate / 2 + 1; i < SampleRate; i++)
        {
            var d = MathF.Abs(l[i] - l[i - 1]);
            if (d > maxDelta) maxDelta = d;
        }

        Assert.True(maxDelta < 0.02f, $"width change caused a click (maxDelta={maxDelta})");
    }
}
