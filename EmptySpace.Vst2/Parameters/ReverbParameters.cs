using EmptySpace.Dsp.Parameters;
using Jacobi.Vst.Plugin.Framework;

namespace EmptySpace.Vst2.Parameters;

/// <summary>
/// Declares the reverb's VST parameters from <see cref="ParameterTable"/> and exposes a
/// <see cref="VstParameterManager"/> for each, indexed by <see cref="ParamId"/>, so the audio
/// processor and the editor can read live (host-automatable) values. The table's frozen host names,
/// labels and defaults make the host-facing list byte-identical to 1.1. Values are surfaced to the
/// host normalized to 0..1 via <c>Normalize()</c>; the manager's CurrentValue stays in the
/// parameter's own range (0..1, or milliseconds for pre-delay) — the table's plain value.
/// </summary>
internal sealed class ReverbParameters
{
    private const string CategoryName = "Reverb";

    private readonly VstParameterManager[] managers;

    public ReverbParameters(PluginParameters parameters)
    {
        var infos = parameters.ParameterInfos;
        var category = parameters.GetParameterCategory(CategoryName);

        managers = new VstParameterManager[ParameterTable.Count];
        foreach (var info in ParameterTable.All)
            managers[info.Index] = Add(infos, category, info);
    }

    public VstParameterManager this[ParamId id] => managers[(int)id];

    public int Count => managers.Length;

    private static VstParameterManager Add(VstParameterInfoCollection infos, VstParameterCategory category, ParamInfo info)
    {
        if (info.Kind != ParamKind.Continuous)
            return AddSwitch(infos, category, info.HostName, info.HostLabel, info.HostShortLabel);

        return info.Min == 0f && info.Max == 1f
            ? AddNormalized(infos, category, info.HostName, info.HostLabel, info.HostShortLabel, info.Default)
            : AddRanged(infos, category, info.HostName, info.HostLabel, info.HostShortLabel, (int)info.Min, (int)info.Max, info.Default);
    }

    private static VstParameterManager AddNormalized(VstParameterInfoCollection infos, VstParameterCategory category, string name, string label, string shortLabel, float defaultValue)
    {
        var info = new VstParameterInfo
        {
            Category = category,
            CanBeAutomated = true,
            Name = name,
            Label = label,
            ShortLabel = shortLabel,
            LargeStepFloat = 0.1f,
            SmallStepFloat = 0.01f,
            StepFloat = 0.05f,
            DefaultValue = defaultValue,
        };

        var manager = info.Normalize().ToManager();
        infos.Add(info);

        return manager;
    }

    private static VstParameterManager AddRanged(VstParameterInfoCollection infos, VstParameterCategory category, string name, string label, string shortLabel, int min, int max, float def)
    {
        var info = new VstParameterInfo
        {
            Category = category,
            CanBeAutomated = true,
            Name = name,
            Label = label,
            ShortLabel = shortLabel,
            MinInteger = min,
            MaxInteger = max,
            LargeStepInteger = 10,
            StepInteger = 1,
            DefaultValue = def,
        };

        var manager = info.Normalize().ToManager();
        infos.Add(info);

        return manager;
    }

    private static VstParameterManager AddSwitch(VstParameterInfoCollection infos, VstParameterCategory category, string name, string label, string shortLabel)
    {
        var info = new VstParameterInfo
        {
            Category = category,
            CanBeAutomated = true,
            Name = name,
            Label = label,
            ShortLabel = shortLabel,
            MinInteger = 0,
            MaxInteger = 1,
            LargeStepInteger = 1,
            StepInteger = 1,
            DefaultValue = 0f,
        };

        var manager = info.Normalize().ToManager();
        infos.Add(info);

        return manager;
    }
}
