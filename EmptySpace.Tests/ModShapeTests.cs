using EmptySpace.Dsp.Freeverb;
using EmptySpace.Dsp.Plate;

namespace EmptySpace.Tests;

/// <summary>
/// Guards for the MOD shape switch (SINE / DRIFT). The SINE default renders bit-identical to an
/// untouched engine (the blend contributes exactly ±0); DRIFT audibly diverges once depth is up but
/// is fully gated by depth 0; the seeded xorshift wander makes DRIFT renders deterministic; a shape
/// flip mid-render glides instead of clicking; the excursion headroom still holds under DRIFT at max
/// settings and 96 kHz; and Freeverb — which has no modulation path — is provably inert.
/// </summary>
public class ModShapeTests
{
    private const int SampleRate = 44100;

    private static PlateReverbEngine MakePlate(float modDepth, float modRate, bool modDrift, int sampleRate = SampleRate)
    {
        var r = new PlateReverbEngine();
        r.Prepare(sampleRate, 512);
        r.Size = 0.7f;
        r.Damping = 0.4f;
        r.Mix = 1f;
        r.PreDelayMs = 0f;
        r.ModDepth = modDepth;
        r.ModRate = modRate;
        r.ModDrift = modDrift;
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
    public void Plate_Default_Shape_Renders_Bit_Identical()
    {
        var untouched = new PlateReverbEngine();
        untouched.Prepare(SampleRate, 512);
        untouched.Size = 0.7f;
        untouched.Damping = 0.4f;
        untouched.Mix = 1f;
        untouched.PreDelayMs = 0f;
        untouched.Reset();

        var explicitSine = MakePlate(modDepth: 0.2f, modRate: 0.5f, modDrift: false);

        var (ul, ur) = Impulse(SampleRate);
        var (el, er) = Impulse(SampleRate);
        untouched.Process(ul, ur, ul.Length);
        explicitSine.Process(el, er, el.Length);

        for (var i = 0; i < ul.Length; i++)
        {
            Assert.True(ul[i] == el[i], $"L differs at {i}: the Sine default must be the legacy sound bit-exact");
            Assert.True(ur[i] == er[i], $"R differs at {i}: the Sine default must be the legacy sound bit-exact");
        }
    }

    [Fact]
    public void Plate_Drift_Differs_From_Sine()
    {
        var sine = MakePlate(modDepth: 0.8f, modRate: 0.5f, modDrift: false);
        var drift = MakePlate(modDepth: 0.8f, modRate: 0.5f, modDrift: true);
        var (sl, sr) = Impulse(SampleRate * 2);
        var (dl, dr) = Impulse(SampleRate * 2);
        sine.Process(sl, sr, sl.Length);
        drift.Process(dl, dr, dl.Length);

        var differing = 0;
        for (var i = 0; i < sl.Length; i++)
            if (MathF.Abs(sl[i] - dl[i]) > 1e-4f) differing++;

        Assert.True(differing > sl.Length / 100, $"DRIFT should audibly diverge from SINE at depth > 0 ({differing} samples differ)");
    }

    [Fact]
    public void Plate_Depth_Zero_Gates_The_Shape()
    {
        var sine = MakePlate(modDepth: 0f, modRate: 0.5f, modDrift: false);
        var drift = MakePlate(modDepth: 0f, modRate: 0.5f, modDrift: true);
        var (sl, sr) = Impulse(SampleRate * 2);
        var (dl, dr) = Impulse(SampleRate * 2);
        sine.Process(sl, sr, sl.Length);
        drift.Process(dl, dr, dl.Length);

        for (var i = 0; i < sl.Length; i++)
        {
            Assert.True(sl[i] == dl[i], $"L differs at {i}: the shape must be inert at depth 0");
            Assert.True(sr[i] == dr[i], $"R differs at {i}: the shape must be inert at depth 0");
        }
    }

    [Fact]
    public void Plate_Drift_Render_Is_Deterministic()
    {
        var first = MakePlate(modDepth: 0.8f, modRate: 0.7f, modDrift: true);
        var second = MakePlate(modDepth: 0.8f, modRate: 0.7f, modDrift: true);
        var (fl, fr) = Impulse(SampleRate * 2);
        var (gl, gr) = Impulse(SampleRate * 2);
        first.Process(fl, fr, fl.Length);
        second.Process(gl, gr, gl.Length);

        for (var i = 0; i < fl.Length; i++)
        {
            Assert.True(fl[i] == gl[i], $"L differs at {i}: DRIFT must be seeded, not wall-clock random");
            Assert.True(fr[i] == gr[i], $"R differs at {i}: DRIFT must be seeded, not wall-clock random");
        }
    }

    [Fact]
    public void Plate_Shape_Flip_Is_Smoothed_NoClick()
    {
        var rev = MakePlate(modDepth: 0.8f, modRate: 0.8f, modDrift: false);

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

        rev.ModDrift = true;
        rev.Process(l, r, n / 2, n / 2);
        var maxAfter = 0f;
        for (var i = n / 2 + 1; i < n; i++)
            maxAfter = MathF.Max(maxAfter, MathF.Abs(l[i] - l[i - 1]));

        Assert.True(maxAfter < maxBefore * 4f + 0.02f, $"shape flip clicked (before={maxBefore}, after={maxAfter})");
    }

    [Fact]
    public void Plate_Steady_Drift_Has_No_Steps()
    {
        // At rate 1.0 (10 Hz) the wander draws a new S&H target every 4410 samples; the ramp must
        // hand off between targets without a step, so the drift render's largest sample-to-sample
        // jump stays in the sine's class at identical depth/rate (measured ~1.2x; a draw that lands
        // one sample off the phase wrap spikes the tap and measures ~3.3x).
        var sine = MakePlate(modDepth: 1f, modRate: 1f, modDrift: false);
        var drift = MakePlate(modDepth: 1f, modRate: 1f, modDrift: true);

        const int n = SampleRate * 2;
        var sl = new float[n];
        var sr = new float[n];
        var dl = new float[n];
        var dr = new float[n];
        for (var i = 0; i < n; i++)
        {
            var x = 0.3f * MathF.Sin(i * 0.15f);
            sl[i] = x;
            sr[i] = x;
            dl[i] = x;
            dr[i] = x;
        }

        sine.Process(sl, sr, n);
        drift.Process(dl, dr, n);

        float maxSine = 0f, maxDrift = 0f;
        for (var i = SampleRate / 4 + 1; i < n; i++)
        {
            maxSine = MathF.Max(maxSine, MathF.Max(MathF.Abs(sl[i] - sl[i - 1]), MathF.Abs(sr[i] - sr[i - 1])));
            maxDrift = MathF.Max(maxDrift, MathF.Max(MathF.Abs(dl[i] - dl[i - 1]), MathF.Abs(dr[i] - dr[i - 1])));
        }

        Assert.True(maxDrift < maxSine * 2f, $"DRIFT stepped at an S&H boundary (sine={maxSine}, drift={maxDrift})");
    }

    [Fact]
    public void Plate_Drift_Max_Mod_At_96k_Stays_Finite()
    {
        var rev = MakePlate(modDepth: 1f, modRate: 1f, modDrift: true, sampleRate: 96000);
        var (l, r) = Impulse(96000 * 2);
        rev.Process(l, r, l.Length);
        for (var i = 0; i < l.Length; i++)
            Assert.True(float.IsFinite(l[i]) && float.IsFinite(r[i]), $"non-finite at {i} with max DRIFT mod @96 kHz");
    }

    [Fact]
    public void Freeverb_Shape_Is_Inert()
    {
        var sine = MakeFreeverb(modDrift: false);
        var drift = MakeFreeverb(modDrift: true);
        var (sl, sr) = Impulse(SampleRate);
        var (dl, dr) = Impulse(SampleRate);
        sine.Process(sl, sr, sl.Length);
        drift.Process(dl, dr, dl.Length);

        for (var i = 0; i < sl.Length; i++)
        {
            Assert.True(sl[i] == dl[i], $"L differs at {i}: Freeverb must ignore the shape switch");
            Assert.True(sr[i] == dr[i], $"R differs at {i}: Freeverb must ignore the shape switch");
        }
    }

    private static FreeverbEngine MakeFreeverb(bool modDrift)
    {
        var r = new FreeverbEngine();
        r.Prepare(SampleRate, 512);
        r.Size = 0.7f;
        r.Damping = 0.4f;
        r.Mix = 1f;
        r.PreDelayMs = 0f;
        r.ModDepth = 1f;
        r.ModRate = 1f;
        r.ModDrift = modDrift;
        r.Reset();

        return r;
    }
}
