using EmptySpace.Dsp.Freeverb;
using EmptySpace.Dsp.Plate;
using EmptySpace.Dsp.Shared;

namespace EmptySpace.Tests;

/// <summary>
/// The invariants every <see cref="IReverbEngine"/> must satisfy, run over both engines (Freeverb and
/// the Dattorro plate) so the Phase 7 upgrade holds the same real-time and correctness guarantees as
/// v1: finite, decaying, silence-safe, dry-exact at mix 0, stereo, allocation-free, and render-exact
/// regardless of block size.
/// </summary>
public class EngineInvariantTests
{
    private const int SampleRate = 44100;

    private static IReverbEngine Create(ReverbMode mode) => mode == ReverbMode.Freeverb ? new FreeverbEngine() : new PlateReverbEngine();

    private static IReverbEngine Make(ReverbMode mode, float mix = 0.5f, float size = 0.7f, float damping = 0.4f, float bass = 0.5f, float width = 1f, float modDepth = 0.2f, float modRate = 0.5f, bool modDrift = false, float highCut = 1f, float lowCut = 0f, float diffusion = 0.75f, int sampleRate = SampleRate)
    {
        var r = Create(mode);
        r.Prepare(sampleRate, 512);
        r.Size = size;
        r.Damping = damping;
        r.Bass = bass;
        r.Width = width;
        r.Mix = mix;
        r.PreDelayMs = 0f;
        r.ModDepth = modDepth;
        r.ModRate = modRate;
        r.ModDrift = modDrift;
        r.HighCut = highCut;
        r.LowCut = lowCut;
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

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Output_Is_Finite_For_Impulse(ReverbMode mode)
    {
        var rev = Make(mode);
        var (l, r) = Impulse(SampleRate * 2);
        rev.Process(l, r, l.Length);
        for (var i = 0; i < l.Length; i++)
        {
            Assert.True(float.IsFinite(l[i]), $"L[{i}] not finite");
            Assert.True(float.IsFinite(r[i]), $"R[{i}] not finite");
        }
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Tail_Decays_Toward_Silence(ReverbMode mode)
    {
        var rev = Make(mode, mix: 1f);
        var (l, r) = Impulse(SampleRate * 5);
        rev.Process(l, r, l.Length);

        var early = WindowRms(l, r, SampleRate / 2, SampleRate);
        var late = WindowRms(l, r, SampleRate * 4, SampleRate * 5);
        Assert.True(early > 0, "reverb produced no tail");
        Assert.True(late < early * 0.5, $"tail did not decay (early={early}, late={late})");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Silence_In_Produces_Silence_Out(ReverbMode mode)
    {
        var rev = Make(mode, mix: 1f);
        var l = new float[SampleRate];
        var r = new float[SampleRate];
        rev.Process(l, r, l.Length);
        for (var i = 0; i < l.Length; i++)
        {
            Assert.Equal(0f, l[i]);
            Assert.Equal(0f, r[i]);
        }
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Mix_Zero_Is_Dry_Passthrough(ReverbMode mode)
    {
        var rev = Make(mode, mix: 0f);
        var (l, r) = Impulse(128);
        var original = (float[])l.Clone();
        rev.Process(l, r, l.Length);
        for (var i = 0; i < l.Length; i++)
            Assert.True(MathF.Abs(original[i] - l[i]) < 1e-6f, $"dry passthrough altered sample {i}");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Larger_Size_Gives_Longer_Tail(ReverbMode mode)
    {
        var small = Make(mode, mix: 1f, size: 0.2f);
        var big = Make(mode, mix: 1f, size: 0.95f);
        var (sl, sr) = Impulse(SampleRate * 3);
        var (bl, br) = Impulse(SampleRate * 3);
        small.Process(sl, sr, sl.Length);
        big.Process(bl, br, bl.Length);

        var lateSmall = WindowRms(sl, sr, SampleRate * 2, SampleRate * 3);
        var lateBig = WindowRms(bl, br, SampleRate * 2, SampleRate * 3);
        Assert.True(lateBig > lateSmall, $"bigger size should sustain longer (small={lateSmall}, big={lateBig})");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Stereo_Output_Is_Decorrelated(ReverbMode mode)
    {
        var rev = Make(mode, mix: 1f, width: 1f);
        var (l, r) = Impulse(SampleRate);
        rev.Process(l, r, l.Length);
        var differing = 0;
        for (var i = 0; i < l.Length; i++)
            if (MathF.Abs(l[i] - r[i]) > 1e-6f) differing++;
        Assert.True(differing > l.Length / 100, "L and R should differ (stereo spread)");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Process_Does_Not_Allocate(ReverbMode mode)
    {
        var rev = Make(mode);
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

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Render_Is_BlockSize_Invariant(ReverbMode mode)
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
        Make(mode).Process(oneL, oneR, n);

        var blkL = (float[])refL.Clone();
        var blkR = (float[])refR.Clone();
        var rev = Make(mode);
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

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void SampleRate_Change_Stays_Finite(ReverbMode mode)
    {
        var rev = Make(mode, mix: 1f);
        var (l1, r1) = Impulse(1000);
        rev.Process(l1, r1, l1.Length);

        rev.Prepare(48000, 512);
        var (l2, r2) = Impulse(2000);
        rev.Process(l2, r2, l2.Length);

        for (int i = 0; i < l2.Length; i++)
        {
            Assert.True(float.IsFinite(l2[i]), $"L[{i}] not finite after SR change");
            Assert.True(float.IsFinite(r2[i]), $"R[{i}] not finite after SR change");
        }
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Mix_Change_Is_Smoothed_NoClick(ReverbMode mode)
    {
        var rev = Make(mode, mix: 0.5f, size: 0.5f, damping: 0.5f);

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
        for (var i = SampleRate / 2 + 1; i < SampleRate; i++)
        {
            var d = MathF.Abs(l[i] - l[i - 1]);
            if (d > maxDelta) maxDelta = d;
        }
        Assert.True(maxDelta < 0.02f, $"mix change caused a click (maxDelta={maxDelta})");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Freeze_Sustains_Bounded_And_Finite(ReverbMode mode)
    {
        var rev = Make(mode, mix: 1f, size: 0.6f, damping: 0.5f);

        const int warm = SampleRate / 2;
        var wl = new float[warm];
        var wr = new float[warm];
        for (var i = 0; i < warm; i++)
        {
            wl[i] = 0.5f * MathF.Sin(i * 0.05f);
            wr[i] = 0.5f * MathF.Sin(i * 0.045f);
        }

        rev.Process(wl, wr, warm);
        var preFreeze = WindowRms(wl, wr, warm - SampleRate / 4, warm);

        rev.Freeze = true;

        const int n = SampleRate * 4;
        var l = new float[n];
        var r = new float[n];
        rev.Process(l, r, n);

        var early = WindowRms(l, r, 0, SampleRate / 4);
        var late = WindowRms(l, r, n - SampleRate / 4, n);
        for (var i = 0; i < n; i++)
            Assert.True(float.IsFinite(l[i]) && float.IsFinite(r[i]), $"frozen output non-finite at {i}");

        Assert.True(preFreeze > 0, "no tail before freeze");
        Assert.True(early > 0, "freeze produced no sustain");
        Assert.True(late <= early * 1.5, $"frozen tail is growing (early={early}, late={late})");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Bass_Above_Neutral_Lengthens_Low_Tail(ReverbMode mode)
    {
        var neutral = Make(mode, mix: 1f, bass: 0.5f);
        var boosted = Make(mode, mix: 1f, bass: 1.0f);
        var (nl, nr) = Impulse(SampleRate * 3);
        var (bl, br) = Impulse(SampleRate * 3);
        neutral.Process(nl, nr, nl.Length);
        boosted.Process(bl, br, bl.Length);

        var lateNeutral = LowBandRms(nl, nr, SampleRate * 2, SampleRate * 3);
        var lateBoosted = LowBandRms(bl, br, SampleRate * 2, SampleRate * 3);
        Assert.True(lateBoosted > lateNeutral * 1.1, $"bass boost should lengthen the low tail (neutral={lateNeutral}, boosted={lateBoosted})");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Bass_Below_Neutral_Shortens_Low_Tail(ReverbMode mode)
    {
        var neutral = Make(mode, mix: 1f, bass: 0.5f);
        var shortened = Make(mode, mix: 1f, bass: 0.0f);
        var (nl, nr) = Impulse(SampleRate * 3);
        var (sl, sr) = Impulse(SampleRate * 3);
        neutral.Process(nl, nr, nl.Length);
        shortened.Process(sl, sr, sl.Length);

        var lateNeutral = LowBandRms(nl, nr, SampleRate * 2, SampleRate * 3);
        var lateShort = LowBandRms(sl, sr, SampleRate * 2, SampleRate * 3);
        Assert.True(lateShort < lateNeutral * 0.9, $"bass cut should shorten the low tail (neutral={lateNeutral}, short={lateShort})");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Freeze_Stays_Bounded_With_Bass_Boost(ReverbMode mode)
    {
        var rev = Make(mode, mix: 1f, size: 0.6f, damping: 0.5f, bass: 1.0f);

        const int warm = SampleRate / 2;
        var wl = new float[warm];
        var wr = new float[warm];
        for (var i = 0; i < warm; i++)
        {
            wl[i] = 0.5f * MathF.Sin(i * 0.05f);
            wr[i] = 0.5f * MathF.Sin(i * 0.045f);
        }

        rev.Process(wl, wr, warm);
        rev.Freeze = true;

        const int n = SampleRate * 4;
        var l = new float[n];
        var r = new float[n];
        rev.Process(l, r, n);

        for (var i = 0; i < n; i++)
            Assert.True(float.IsFinite(l[i]) && float.IsFinite(r[i]), $"frozen output non-finite at {i}");

        var early = WindowRms(l, r, 0, SampleRate / 4);
        var late = WindowRms(l, r, n - SampleRate / 4, n);
        Assert.True(early > 0, "freeze produced no sustain");
        Assert.True(late <= early * 1.5, $"frozen tail grew with a bass boost (early={early}, late={late})");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Freeze_Stays_Bounded_With_Max_Mod(ReverbMode mode)
    {
        var rev = Make(mode, mix: 1f, size: 0.6f, damping: 0.5f, modDepth: 1f, modRate: 1f);

        const int warm = SampleRate / 2;
        var wl = new float[warm];
        var wr = new float[warm];
        for (var i = 0; i < warm; i++)
        {
            wl[i] = 0.5f * MathF.Sin(i * 0.05f);
            wr[i] = 0.5f * MathF.Sin(i * 0.045f);
        }

        rev.Process(wl, wr, warm);
        rev.Freeze = true;

        const int n = SampleRate * 4;
        var l = new float[n];
        var r = new float[n];
        rev.Process(l, r, n);

        for (var i = 0; i < n; i++)
            Assert.True(float.IsFinite(l[i]) && float.IsFinite(r[i]), $"frozen output non-finite at {i}");

        var early = WindowRms(l, r, 0, SampleRate / 4);
        var late = WindowRms(l, r, n - SampleRate / 4, n);
        Assert.True(early > 0, "freeze produced no sustain");
        Assert.True(late <= early * 1.5, $"frozen tail grew under max modulation (early={early}, late={late})");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Render_Is_BlockSize_Invariant_With_Mod(ReverbMode mode)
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
        Make(mode, modDepth: 0.85f, modRate: 0.8f).Process(oneL, oneR, n);

        var blkL = (float[])refL.Clone();
        var blkR = (float[])refR.Clone();
        var rev = Make(mode, modDepth: 0.85f, modRate: 0.8f);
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

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Process_Does_Not_Allocate_With_Mod_Changes(ReverbMode mode)
    {
        var rev = Make(mode, modDepth: 0.6f, modRate: 0.7f);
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
        {
            rev.ModDepth = (k & 1) == 0 ? 0.3f : 0.8f;
            rev.ModRate = (k & 1) == 0 ? 0.4f : 0.9f;
            rev.Process(l, r, l.Length);
        }

        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Freeze_Stays_Bounded_With_Drift_Max_Mod(ReverbMode mode)
    {
        var rev = Make(mode, mix: 1f, size: 0.6f, damping: 0.5f, modDepth: 1f, modRate: 1f, modDrift: true);

        const int warm = SampleRate / 2;
        var wl = new float[warm];
        var wr = new float[warm];
        for (var i = 0; i < warm; i++)
        {
            wl[i] = 0.5f * MathF.Sin(i * 0.05f);
            wr[i] = 0.5f * MathF.Sin(i * 0.045f);
        }

        rev.Process(wl, wr, warm);
        rev.Freeze = true;

        const int n = SampleRate * 4;
        var l = new float[n];
        var r = new float[n];
        rev.Process(l, r, n);

        for (var i = 0; i < n; i++)
            Assert.True(float.IsFinite(l[i]) && float.IsFinite(r[i]), $"frozen output non-finite at {i}");

        var early = WindowRms(l, r, 0, SampleRate / 4);
        var late = WindowRms(l, r, n - SampleRate / 4, n);
        Assert.True(early > 0, "freeze produced no sustain");
        Assert.True(late <= early * 1.5, $"frozen tail grew under max DRIFT modulation (early={early}, late={late})");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Render_Is_BlockSize_Invariant_With_Drift(ReverbMode mode)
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
        Make(mode, modDepth: 0.85f, modRate: 0.8f, modDrift: true).Process(oneL, oneR, n);

        var blkL = (float[])refL.Clone();
        var blkR = (float[])refR.Clone();
        var rev = Make(mode, modDepth: 0.85f, modRate: 0.8f, modDrift: true);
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

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Process_Does_Not_Allocate_With_Shape_Changes(ReverbMode mode)
    {
        var rev = Make(mode, modDepth: 0.6f, modRate: 0.7f);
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
        {
            rev.ModDrift = (k & 1) == 0;
            rev.Process(l, r, l.Length);
        }

        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Render_Is_BlockSize_Invariant_With_Bass(ReverbMode mode)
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
        Make(mode, bass: 0.85f).Process(oneL, oneR, n);

        var blkL = (float[])refL.Clone();
        var blkR = (float[])refR.Clone();
        var rev = Make(mode, bass: 0.85f);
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

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Render_Is_BlockSize_Invariant_With_Eq(ReverbMode mode)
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
        Make(mode, highCut: 0.6f, lowCut: 0.4f).Process(oneL, oneR, n);

        var blkL = (float[])refL.Clone();
        var blkR = (float[])refR.Clone();
        var rev = Make(mode, highCut: 0.6f, lowCut: 0.4f);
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

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Process_Does_Not_Allocate_With_Eq_Changes(ReverbMode mode)
    {
        var rev = Make(mode, highCut: 0.7f, lowCut: 0.3f);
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
        {
            rev.HighCut = (k & 1) == 0 ? 0.4f : 1f;
            rev.LowCut = (k & 1) == 0 ? 0.6f : 0f;
            rev.Process(l, r, l.Length);
        }

        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Render_Is_BlockSize_Invariant_With_Diffusion(ReverbMode mode)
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
        Make(mode, diffusion: 0.3f).Process(oneL, oneR, n);

        var blkL = (float[])refL.Clone();
        var blkR = (float[])refR.Clone();
        var rev = Make(mode, diffusion: 0.3f);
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

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Process_Does_Not_Allocate_With_Diffusion_Changes(ReverbMode mode)
    {
        var rev = Make(mode, diffusion: 0.6f);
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
        {
            rev.Diffusion = (k & 1) == 0 ? 0.4f : 0.9f;
            rev.Process(l, r, l.Length);
        }

        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
    }

    [Theory]
    [InlineData(ReverbMode.Plate, 0f)]
    [InlineData(ReverbMode.Plate, 1f)]
    [InlineData(ReverbMode.Freeverb, 0f)]
    [InlineData(ReverbMode.Freeverb, 1f)]
    public void Freeze_Stays_Bounded_With_Diffusion_Extremes(ReverbMode mode, float diffusion)
    {
        var rev = Make(mode, mix: 1f, size: 0.6f, damping: 0.5f, diffusion: diffusion);

        const int warm = SampleRate / 2;
        var wl = new float[warm];
        var wr = new float[warm];
        for (var i = 0; i < warm; i++)
        {
            wl[i] = 0.5f * MathF.Sin(i * 0.05f);
            wr[i] = 0.5f * MathF.Sin(i * 0.045f);
        }

        rev.Process(wl, wr, warm);
        rev.Freeze = true;

        const int n = SampleRate * 4;
        var l = new float[n];
        var r = new float[n];
        rev.Process(l, r, n);

        for (var i = 0; i < n; i++)
            Assert.True(float.IsFinite(l[i]) && float.IsFinite(r[i]), $"frozen output non-finite at {i}");

        var early = WindowRms(l, r, 0, SampleRate / 4);
        var late = WindowRms(l, r, n - SampleRate / 4, n);
        Assert.True(early > 0, "freeze produced no sustain");
        Assert.True(late <= early * 1.5, $"frozen tail grew at diffusion {diffusion} (early={early}, late={late})");
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Freeze_Stays_Bounded_With_Extreme_Eq(ReverbMode mode)
    {
        var rev = Make(mode, mix: 1f, size: 0.6f, damping: 0.5f, highCut: 0.2f, lowCut: 0.8f);

        const int warm = SampleRate / 2;
        var wl = new float[warm];
        var wr = new float[warm];
        for (var i = 0; i < warm; i++)
        {
            wl[i] = 0.5f * MathF.Sin(i * 0.05f);
            wr[i] = 0.5f * MathF.Sin(i * 0.045f);
        }

        rev.Process(wl, wr, warm);
        rev.Freeze = true;

        const int n = SampleRate * 4;
        var l = new float[n];
        var r = new float[n];
        rev.Process(l, r, n);

        for (var i = 0; i < n; i++)
            Assert.True(float.IsFinite(l[i]) && float.IsFinite(r[i]), $"frozen output non-finite at {i}");

        var early = WindowRms(l, r, 0, SampleRate / 4);
        var late = WindowRms(l, r, n - SampleRate / 4, n);
        Assert.True(early > 0, "freeze produced no sustain");
        Assert.True(late <= early * 1.5, $"frozen tail grew with extreme EQ (early={early}, late={late})");
    }
}
