using EmptySpace.Dsp.Parameters;
using EmptySpace.Dsp.Shared;
using EmptySpace.Vst3.Processing;

namespace EmptySpace.Vst3.Tests;

/// <summary>
/// The block renderer the processor drives: a parameter point lands on the sample the host placed
/// it (the same render as the core with the change applied exactly there), a block cut without a
/// change renders bit-identically to an uncut one, the bypass point drives the core's soft bypass,
/// and a flush applies everything at once.
/// </summary>
public class RendererTests
{
    private const int SampleRate = 48000;
    private const int Block = 512;

    private static BlockRenderer Prepared()
    {
        var renderer = new BlockRenderer();
        renderer.Prepare(SampleRate, Block);

        return renderer;
    }

    private static ReverbCore PreparedCore()
    {
        var core = new ReverbCore();
        core.EnsureCapacity(1024);
        core.Prepare(SampleRate);

        return core;
    }

    private static (float[] Left, float[] Right) Signal(int length, int start)
    {
        var left = new float[length];
        var right = new float[length];
        for (var i = 0; i < length; i++)
        {
            var t = start + i;
            left[i] = 0.5f * MathF.Sin(t * 0.031f) + 0.3f * MathF.Sin(t * 0.117f);
            right[i] = 0.4f * MathF.Sin(t * 0.043f) - 0.25f * MathF.Sin(t * 0.091f);
        }

        return (left, right);
    }

    [Fact]
    public void A_Point_Lands_On_The_Sample_The_Host_Placed_It()
    {
        const int offset = 300;
        var renderer = Prepared();
        var core = PreparedCore();
        var outLeft = new float[Block];
        var outRight = new float[Block];
        var expectedLeft = new float[Block];
        var expectedRight = new float[Block];

        for (var block = 0; block < 20; block++)
        {
            var (left, right) = Signal(Block, block * Block);
            if (block == 10)
            {
                renderer.AddParameter(offset, PluginIdentity.ToVst3Id(ParamId.Mode), 1.0);
                renderer.AddParameter(offset, PluginIdentity.ToVst3Id(ParamId.Size), 0.9);
                renderer.Render(left, right, outLeft, outRight, Block);

                core.Process(left.AsSpan(0, offset), right.AsSpan(0, offset), expectedLeft.AsSpan(0, offset), expectedRight.AsSpan(0, offset));
                core.Set(ParamId.Mode, 1f);
                core.Set(ParamId.Size, 0.9f);
                core.Process(left.AsSpan(offset), right.AsSpan(offset), expectedLeft.AsSpan(offset), expectedRight.AsSpan(offset));
            }
            else
            {
                renderer.Render(left, right, outLeft, outRight, Block);
                core.Process(left, right, expectedLeft, expectedRight);
            }

            Assert.Equal(expectedLeft, outLeft);
            Assert.Equal(expectedRight, outRight);
        }
    }

    [Fact]
    public void A_Cut_Without_A_Change_Renders_As_If_Uncut()
    {
        var cut = Prepared();
        var whole = Prepared();
        var cutLeft = new float[Block];
        var cutRight = new float[Block];
        var wholeLeft = new float[Block];
        var wholeRight = new float[Block];

        for (var block = 0; block < 20; block++)
        {
            var (left, right) = Signal(Block, block * Block);
            cut.AddParameter(17, PluginIdentity.ToVst3Id(ParamId.Mix), ParameterTable.Get(ParamId.Mix).ToNormalized(0.30f));
            cut.AddParameter(401, PluginIdentity.ToVst3Id(ParamId.Width), 1.0);
            cut.Render(left, right, cutLeft, cutRight, Block);
            whole.Render(left, right, wholeLeft, wholeRight, Block);

            Assert.Equal(wholeLeft, cutLeft);
            Assert.Equal(wholeRight, cutRight);
        }
    }

    [Fact]
    public void The_Bypass_Point_Glides_To_The_Dry_Input()
    {
        var renderer = Prepared();
        var outLeft = new float[Block];
        var outRight = new float[Block];
        var (left, right) = Signal(Block, 0);

        renderer.AddParameter(0, PluginIdentity.BypassId, 1.0);
        for (var block = 0; block < 200; block++)
            renderer.Render(left, right, outLeft, outRight, Block);

        Assert.Equal(left, outLeft);
        Assert.Equal(right, outRight);
    }

    [Fact]
    public void A_Flush_Applies_Every_Point_At_Once_And_Unknown_Ids_Are_Ignored()
    {
        var renderer = Prepared();
        renderer.AddParameter(0, PluginIdentity.ToVst3Id(ParamId.Freeze), 1.0);
        renderer.AddParameter(0, 77777, 0.5);
        Assert.Equal(1, renderer.PendingEventCount);

        renderer.Flush();

        Assert.Equal(0, renderer.PendingEventCount);
        Assert.True(renderer.Frozen);
    }

    [Fact]
    public void An_Empty_Input_Renders_Silence_In()
    {
        var renderer = Prepared();
        var outLeft = new float[Block];
        var outRight = new float[Block];

        renderer.Render(ReadOnlySpan<float>.Empty, ReadOnlySpan<float>.Empty, outLeft, outRight, Block);

        Assert.True(BlockRenderer.IsSilent(outLeft));
        Assert.True(BlockRenderer.IsSilent(outRight));
    }
}
