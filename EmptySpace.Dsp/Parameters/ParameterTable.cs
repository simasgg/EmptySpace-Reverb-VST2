namespace EmptySpace.Dsp.Parameters;

/// <summary>
/// The fourteen parameters, one row per <see cref="ParamId"/> in its order — the single source both
/// plugin formats, the editor and the tests read. The VST2 wrapper builds its host-facing table from
/// the frozen host names here (byte-identical to 1.1), the VST3 module its parameter list from the
/// titles, and the editor its ranges, defaults and readouts.
/// </summary>
public static class ParameterTable
{
    private static readonly string[] SwitchItems = ["Off", "On"];

    public static IReadOnlyList<ParamInfo> All { get; } =
    [
        new() { Id = ParamId.Mix, HostName = "Mix", HostLabel = "Dry/Wet", HostShortLabel = "mix", Title = "Mix", ShortTitle = "Mix", Group = ParamGroup.Main, Display = ParamDisplay.Percent, Default = 0.30f },
        new() { Id = ParamId.Size, HostName = "Size", HostLabel = "Size", HostShortLabel = "size", Title = "Decay", ShortTitle = "Decay", Group = ParamGroup.Main, Display = ParamDisplay.Percent, Default = 0.50f },
        new() { Id = ParamId.Damping, HostName = "Damping", HostLabel = "Damp", HostShortLabel = "damp", Title = "Damping", ShortTitle = "Damping", Group = ParamGroup.Damping, Display = ParamDisplay.Percent, Default = 0.50f },
        new() { Id = ParamId.Width, HostName = "Width", HostLabel = "Width", HostShortLabel = "wid", Title = "Width", ShortTitle = "Width", Group = ParamGroup.Shape, Display = ParamDisplay.Percent, Default = 1.00f },
        new() { Id = ParamId.PreDelay, HostName = "PreDelay", HostLabel = "MilSecs", HostShortLabel = "ms", Title = "Pre-Delay", ShortTitle = "PreDly", Group = ParamGroup.Main, Display = ParamDisplay.Milliseconds, Max = 200f, Default = 10f },
        new() { Id = ParamId.Freeze, HostName = "Freeze", HostLabel = "On/Off", HostShortLabel = "frz", Title = "Freeze", ShortTitle = "Freeze", Group = ParamGroup.Main, Kind = ParamKind.Toggle, Display = ParamDisplay.Items, Default = 0f, Items = SwitchItems },
        new() { Id = ParamId.Mode, HostName = "Mode", HostLabel = "Plate/FV", HostShortLabel = "mode", Title = "Engine", ShortTitle = "Engine", Group = ParamGroup.Main, Kind = ParamKind.Choice, Display = ParamDisplay.Items, Default = 0f, Items = ["Plate", "Freeverb"] },
        new() { Id = ParamId.Bass, HostName = "Bass", HostLabel = "BassMul", HostShortLabel = "bass", Title = "Bass", ShortTitle = "Bass", Group = ParamGroup.Damping, Display = ParamDisplay.BassMultiplier, Default = 0.50f },
        new() { Id = ParamId.ModDepth, HostName = "ModDepth", HostLabel = "Depth", HostShortLabel = "mdep", Title = "Mod Depth", ShortTitle = "Depth", Group = ParamGroup.Mod, Display = ParamDisplay.ModDepth, Default = 0.20f },
        new() { Id = ParamId.ModRate, HostName = "ModRate", HostLabel = "Rate", HostShortLabel = "mrat", Title = "Mod Rate", ShortTitle = "Rate", Group = ParamGroup.Mod, Display = ParamDisplay.ModRate, Default = 0.50f },
        new() { Id = ParamId.HighCut, HostName = "HighCut", HostLabel = "HiCut", HostShortLabel = "hcut", Title = "High Cut", ShortTitle = "HiCut", Group = ParamGroup.Eq, Display = ParamDisplay.HighCut, Default = 1.00f },
        new() { Id = ParamId.LowCut, HostName = "LowCut", HostLabel = "LoCut", HostShortLabel = "lcut", Title = "Low Cut", ShortTitle = "LoCut", Group = ParamGroup.Eq, Display = ParamDisplay.LowCut, Default = 0.00f },
        new() { Id = ParamId.Diffusion, HostName = "Diffuse", HostLabel = "Amount", HostShortLabel = "diff", Title = "Diffusion", ShortTitle = "Diffuse", Group = ParamGroup.Shape, Display = ParamDisplay.Percent, Default = 0.75f },
        new() { Id = ParamId.ModShape, HostName = "ModShape", HostLabel = "Sin/Drft", HostShortLabel = "lfo", Title = "LFO Shape", ShortTitle = "LFO", Group = ParamGroup.Mod, Kind = ParamKind.Choice, Display = ParamDisplay.Items, Default = 0f, Items = ["Sine", "Drift"] },
    ];

    public static int Count => All.Count;

    public static ParamInfo Get(ParamId id) => All[(int)id];

    /// <summary>The row whose <see cref="ParamId"/> name is <paramref name="name"/> (case-insensitive), as a VST3 state keys it.</summary>
    public static ParamInfo? Find(string name)
    {
        foreach (var info in All)
        {
            if (string.Equals(info.Id.ToString(), name, StringComparison.OrdinalIgnoreCase))
                return info;
        }

        return null;
    }

    /// <summary>Every parameter's default plain value, indexed by <see cref="ParamId"/>.</summary>
    public static float[] CreateDefaults()
    {
        var values = new float[All.Count];
        foreach (var info in All)
            values[info.Index] = info.Default;

        return values;
    }

    /// <summary>A switch's plain value as on/off: a host may hand over anything in 0..1, and the upper half is on.</summary>
    public static bool SwitchOn(float value) => value >= 0.5f;

    /// <summary>A switch's plain value as the index of its choice, rounded and clamped.</summary>
    public static int SwitchIndex(float value, int count) => Math.Clamp((int)MathF.Floor(value + 0.5f), 0, count - 1);

    public static string GroupName(ParamGroup group) => group switch
    {
        ParamGroup.Main => "Main",
        ParamGroup.Damping => "Damping",
        ParamGroup.Shape => "Shape",
        ParamGroup.Eq => "EQ",
        _ => "Mod",
    };
}
