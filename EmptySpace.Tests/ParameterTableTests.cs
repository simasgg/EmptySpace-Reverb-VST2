using EmptySpace.Dsp.Parameters;
using EmptySpace.Dsp.Shared;

namespace EmptySpace.Tests;

/// <summary>
/// The parameter table both plugin formats and the editor read. Its layout is the identity of every
/// saved project and automation lane (append-only), the VST2 names are frozen and fit VST2's
/// 8-character cap, the defaults are the Default preset row, values map linearly onto a host's 0..1,
/// and the readouts are exactly the strings the 1.1 editor drew — and read back.
/// </summary>
public class ParameterTableTests
{
    private static ParamInfo Get(ParamId id) => ParameterTable.Get(id);

    [Fact]
    public void Layout_Is_Pinned()
    {
        string[] expected = ["Mix", "Size", "Damping", "Width", "PreDelay", "Freeze", "Mode", "Bass", "ModDepth", "ModRate", "HighCut", "LowCut", "Diffusion", "ModShape"];

        Assert.Equal(expected, Enum.GetNames<ParamId>());
        Assert.Equal(expected.Length, ParameterTable.Count);
        for (var i = 0; i < ParameterTable.Count; i++)
            Assert.Equal((ParamId)i, ParameterTable.All[i].Id);
    }

    [Fact]
    public void Vst2_Host_Names_Are_Frozen_And_Fit_Eight_Characters()
    {
        string[] names = ["Mix", "Size", "Damping", "Width", "PreDelay", "Freeze", "Mode", "Bass", "ModDepth", "ModRate", "HighCut", "LowCut", "Diffuse", "ModShape"];

        Assert.Equal(names, ParameterTable.All.Select(info => info.HostName));
        Assert.All(ParameterTable.All, info => Assert.InRange(info.HostName.Length, 1, 8));
        Assert.All(ParameterTable.All, info => Assert.InRange(info.HostLabel.Length, 1, 8));
        Assert.Equal(ParameterTable.Count, ParameterTable.All.Select(info => info.Title).Distinct().Count());
    }

    [Fact]
    public void Defaults_Are_The_Default_Preset_Row()
    {
        var factoryReset = ReverbPresets.All[0];

        foreach (var info in ParameterTable.All)
            Assert.Equal(factoryReset.ValueOf(info.Id), info.Default);
    }

    [Fact]
    public void Switches_Are_Two_Named_Steps()
    {
        Assert.Equal(["Off", "On"], Get(ParamId.Freeze).Items);
        Assert.Equal(["Plate", "Freeverb"], Get(ParamId.Mode).Items);
        Assert.Equal(["Sine", "Drift"], Get(ParamId.ModShape).Items);
        Assert.All(ParameterTable.All, info => Assert.Equal(info.Kind == ParamKind.Continuous ? 0 : 1, info.StepCount));
        Assert.True(ParameterTable.SwitchOn(0.5f));
        Assert.False(ParameterTable.SwitchOn(0.49f));
        Assert.Equal(1, ParameterTable.SwitchIndex(0.6f, 2));
    }

    [Fact]
    public void Values_Map_Linearly_Onto_The_Hosts_Normalized_Range()
    {
        var preDelay = Get(ParamId.PreDelay);

        Assert.Equal(0.05f, preDelay.ToNormalized(10f), 6);
        Assert.Equal(10f, preDelay.FromNormalized(0.05f), 4);
        Assert.Equal(1f, preDelay.ToNormalized(500f));
        Assert.Equal(0f, preDelay.FromNormalized(-1f));

        foreach (var info in ParameterTable.All)
        {
            for (var n = 0f; n <= 1f; n += 0.125f)
                Assert.Equal(n, info.ToNormalized(info.FromNormalized(n)), 5);
        }
    }

    [Fact]
    public void Readouts_Are_The_1_1_Editor_Strings()
    {
        Assert.Equal("30.0 %", Get(ParamId.Mix).Format(0.30f));
        Assert.Equal("10 ms", Get(ParamId.PreDelay).Format(10f));
        Assert.Equal("1.00 X", Get(ParamId.Bass).Format(0.5f));
        Assert.Equal("0.40 ms", Get(ParamId.ModDepth).Format(0.2f));
        Assert.Equal("1.00 Hz", Get(ParamId.ModRate).Format(0.5f));
        Assert.Equal("Off", Get(ParamId.HighCut).Format(1f));
        Assert.Equal("4472 Hz", Get(ParamId.HighCut).Format(0.5f));
        Assert.Equal("Off", Get(ParamId.LowCut).Format(0f));
        Assert.Equal("141 Hz", Get(ParamId.LowCut).Format(0.5f));
        Assert.Equal("75.0 %", Get(ParamId.Diffusion).Format(0.75f));
        Assert.Equal("On", Get(ParamId.Freeze).Format(1f));
        Assert.Equal("Freeverb", Get(ParamId.Mode).Format(1f));
        Assert.Equal("Sine", Get(ParamId.ModShape).Format(0.2f));
    }

    [Fact]
    public void Every_Readout_Reads_Back_To_Itself()
    {
        foreach (var info in ParameterTable.All)
        {
            for (var n = 0f; n <= 1f; n += 0.05f)
            {
                var text = info.Format(info.FromNormalized(n));

                Assert.True(info.TryParse(text, out var value), $"{info.Id}: '{text}' did not parse");
                Assert.Equal(text, info.Format(value));
            }
        }
    }

    [Fact]
    public void Typed_Text_Is_Read_In_Display_Units()
    {
        Assert.True(Get(ParamId.Mix).TryParse("45 %", out var mix));
        Assert.Equal(0.45f, mix, 5);
        Assert.True(Get(ParamId.PreDelay).TryParse("-5 ms", out var clamped));
        Assert.Equal(0f, clamped);
        Assert.True(Get(ParamId.HighCut).TryParse("4.5 kHz", out var highCut));
        Assert.Equal("4500 Hz", Get(ParamId.HighCut).Format(highCut));
        Assert.True(Get(ParamId.HighCut).TryParse("off", out var off));
        Assert.Equal(1f, off);
        Assert.True(Get(ParamId.LowCut).TryParse("OFF", out var lowOff));
        Assert.Equal(0f, lowOff);
        Assert.True(Get(ParamId.Bass).TryParse("2x", out var bass));
        Assert.Equal("2.00 X", Get(ParamId.Bass).Format(bass));
        Assert.True(Get(ParamId.Mode).TryParse("freeverb", out var mode));
        Assert.Equal(1f, mode);
        Assert.True(Get(ParamId.Freeze).TryParse("true", out var freeze));
        Assert.Equal(1f, freeze);
        Assert.True(Get(ParamId.ModShape).TryParse("1", out var shape));
        Assert.Equal(1f, shape);

        Assert.False(Get(ParamId.Freeze).TryParse("sideways", out _));
        Assert.False(Get(ParamId.Mix).TryParse("", out _));
        Assert.False(Get(ParamId.Mix).TryParse("loud", out _));
        Assert.False(Get(ParamId.Bass).TryParse("0 X", out _));
    }
}
