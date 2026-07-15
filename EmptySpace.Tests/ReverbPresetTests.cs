using EmptySpace.Dsp.Freeverb;
using EmptySpace.Dsp.Plate;
using EmptySpace.Dsp.Shared;

namespace EmptySpace.Tests;

/// <summary>
/// Sanity guards for the factory preset table. Presets are pure data over the existing parameters —
/// nothing here touches an engine's process path — so these tests lock the table's shape instead:
/// six rows, unique names, Default first and equal to the parameter defaults (selecting it is a
/// factory reset), every value in its parameter's range, the dark tone rule on every non-Default
/// row (wet HIGH CUT pinned ≤ 0.55, in-loop Damping ≥ 0.55), and <c>Apply</c> setting an engine to
/// exactly a row's values on both engines.
/// </summary>
public class ReverbPresetTests
{
    [Fact]
    public void Table_Has_Six_Presets_With_Unique_Names_Default_First()
    {
        Assert.Equal(6, ReverbPresets.All.Count);
        Assert.Equal("Default", ReverbPresets.All[0].Name);

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var preset in ReverbPresets.All)
            Assert.True(names.Add(preset.Name), $"duplicate preset name '{preset.Name}'");
    }

    [Fact]
    public void Default_Row_Is_The_Parameter_Defaults()
    {
        var d = ReverbPresets.All[0];
        Assert.Equal(0.30f, d.Mix);
        Assert.Equal(0.50f, d.Size);
        Assert.Equal(0.50f, d.Damping);
        Assert.Equal(1.00f, d.Width);
        Assert.Equal(10f, d.PreDelayMs);
        Assert.Equal(0.50f, d.Bass);
        Assert.Equal(0.20f, d.ModDepth);
        Assert.Equal(0.50f, d.ModRate);
        Assert.Equal(1.00f, d.HighCut);
        Assert.Equal(0.00f, d.LowCut);
        Assert.Equal(0.75f, d.Diffusion);
        Assert.False(d.ModDrift);
        Assert.False(d.Freeze);
        Assert.Equal(ReverbMode.Plate, d.Mode);
    }

    [Fact]
    public void Every_Value_Is_In_Its_Parameter_Range()
    {
        foreach (var p in ReverbPresets.All)
        {
            Assert.InRange(p.Mix, 0f, 1f);
            Assert.InRange(p.Size, 0f, 1f);
            Assert.InRange(p.Damping, 0f, 1f);
            Assert.InRange(p.Width, 0f, 1f);
            Assert.InRange(p.PreDelayMs, 0f, 200f);
            Assert.InRange(p.Bass, 0f, 1f);
            Assert.InRange(p.ModDepth, 0f, 1f);
            Assert.InRange(p.ModRate, 0f, 1f);
            Assert.InRange(p.HighCut, 0f, 1f);
            Assert.InRange(p.LowCut, 0f, 1f);
            Assert.InRange(p.Diffusion, 0f, 1f);
            Assert.False(p.Freeze, $"'{p.Name}' must not ship frozen");
            Assert.Equal(ReverbMode.Plate, p.Mode);
        }
    }

    [Fact]
    public void NonDefault_Rows_Obey_The_Dark_Tone_Rule()
    {
        for (var i = 1; i < ReverbPresets.All.Count; i++)
        {
            var p = ReverbPresets.All[i];
            Assert.True(p.HighCut <= 0.55f, $"'{p.Name}' HighCut {p.HighCut} breaks the dark rule (must be ≤ 0.55)");
            Assert.True(p.Damping >= 0.55f, $"'{p.Name}' Damping {p.Damping} breaks the dark rule (must be ≥ 0.55)");
        }
    }

    [Theory]
    [InlineData(ReverbMode.Plate)]
    [InlineData(ReverbMode.Freeverb)]
    public void Apply_Sets_An_Engine_To_Exactly_The_Row_Values(ReverbMode engineMode)
    {
        foreach (var p in ReverbPresets.All)
        {
            IReverbEngine engine = engineMode == ReverbMode.Freeverb ? new FreeverbEngine() : new PlateReverbEngine();
            engine.Prepare(44100, 512);
            p.Apply(engine);

            Assert.Equal(p.Mix, engine.Mix);
            Assert.Equal(p.Size, engine.Size);
            Assert.Equal(p.Damping, engine.Damping);
            Assert.Equal(p.Width, engine.Width);
            Assert.Equal(p.PreDelayMs, engine.PreDelayMs);
            Assert.Equal(p.Bass, engine.Bass);
            Assert.Equal(p.ModDepth, engine.ModDepth);
            Assert.Equal(p.ModRate, engine.ModRate);
            Assert.Equal(p.HighCut, engine.HighCut);
            Assert.Equal(p.LowCut, engine.LowCut);
            Assert.Equal(p.Diffusion, engine.Diffusion);
            Assert.Equal(p.ModDrift, engine.ModDrift);
            Assert.Equal(p.Freeze, engine.Freeze);
        }
    }

    [Fact]
    public void Find_Is_Case_Insensitive_And_Null_On_Miss()
    {
        Assert.Equal("Cathedral", ReverbPresets.Find("cathedral")?.Name);
        Assert.Equal("Short ambience", ReverbPresets.Find("SHORT AMBIENCE")?.Name);
        Assert.Null(ReverbPresets.Find("Nonexistent"));
    }
}
