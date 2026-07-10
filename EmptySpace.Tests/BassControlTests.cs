using EmptySpace.Dsp.Plate;
using EmptySpace.Dsp.Shared;

namespace EmptySpace.Tests;

/// <summary>
/// White-box guards for the Bass control's building blocks: the normalized→multiplier mapping is centred
/// (0.5 → 1×), ranged and log-symmetric, and the low-shelf is a bit-exact pass-through at unity gain — the
/// property that lets the neutral Bass setting leave the stock sound completely unchanged.
/// </summary>
public class BassControlTests
{
    [Fact]
    public void BassMultiplier_Center_Is_Unity() => Assert.Equal(1f, DspHelper.BassMultiplier(0.5f));

    [Fact]
    public void BassMultiplier_Range_And_Symmetry()
    {
        Assert.True(MathF.Abs(DspHelper.BassMultiplier(0f) - 0.25f) < 1e-4f, "bass=0 should map to 0.25x");
        Assert.True(MathF.Abs(DspHelper.BassMultiplier(1f) - 4f) < 1e-3f, "bass=1 should map to 4x");
        Assert.True(MathF.Abs(DspHelper.BassMultiplier(0.3f) * DspHelper.BassMultiplier(0.7f) - 1f) < 1e-4f, "mapping should be log-symmetric about 0.5");
    }

    [Fact]
    public void LowShelf_Unity_Gain_Is_Exact_Passthrough()
    {
        var shelf = new LowShelf
        {
            Cutoff = 0.07f,
            Gain = 1f
        };

        var rng = new Random(1234);
        for (var i = 0; i < 10000; i++)
        {
            var x = (float)(rng.NextDouble() * 2.0 - 1.0);
            Assert.Equal(x, shelf.Process(x));
        }
    }

    [Fact]
    public void LowShelf_Boost_Raises_Low_But_Not_High()
    {
        var low = new LowShelf { Cutoff = 0.07f, Gain = 2f };
        var lowOut = 0f;
        for (var i = 0; i < 4000; i++)
            lowOut = low.Process(1f);

        Assert.True(lowOut > 1.7f, $"low-frequency gain should approach 2x, got {lowOut}");

        var high = new LowShelf
        {
            Cutoff = 0.07f,
            Gain = 2f
        };

        var maxDev = 0f;
        for (var i = 0; i < 4000; i++)
        {
            var x = i % 2 == 0 ? 1f : -1f;
            maxDev = MathF.Max(maxDev, MathF.Abs(high.Process(x) - x));
        }

        Assert.True(maxDev < 0.3f, $"high-frequency content should pass ~unchanged, maxDev={maxDev}");
    }
}
