using Jacobi.Vst.Plugin.Framework;

namespace EmptySpace.Plugin.Parameters;

/// <summary>
/// Declares the reverb's VST parameters and exposes a <see cref="VstParameterManager"/> for each,
/// so the audio processor can read live (host-automatable) values. Values are surfaced to the
/// host normalized to 0..1 via <c>Normalize()</c>; the manager's CurrentValue stays in the
/// parameter's own range (0..1, or milliseconds for pre-delay).
/// </summary>
internal sealed class ReverbParameters
{
    private const string CategoryName = "Reverb";

    public ReverbParameters(PluginParameters parameters)
    {
        var infos = parameters.ParameterInfos;
        var category = parameters.GetParameterCategory(CategoryName);

        MixManager = AddNormalized(infos, category, "Mix", "Dry/Wet", "mix", 0.30f);
        SizeManager = AddNormalized(infos, category, "Size", "Size", "size", 0.50f);
        DampingManager = AddNormalized(infos, category, "Damping", "Damp", "damp", 0.50f);
        WidthManager = AddNormalized(infos, category, "Width", "Width", "wid", 1.00f);
        PreDelayManager = AddRanged(infos, category, "PreDelay", "MilSecs", "ms", min: 0, max: 200, def: 10f);
        FreezeManager = AddSwitch(infos, category, "Freeze", "On/Off", "frz");
        // Engine selector: 0 = Dattorro Plate (default), 1 = Freeverb. Added last so existing indices are stable.
        ModeManager = AddSwitch(infos, category, "Mode", "Plate/FV", "mode");
        BassManager = AddNormalized(infos, category, "Bass", "BassMul", "bass", 0.50f);
        ModDepthManager = AddNormalized(infos, category, "ModDepth", "Depth", "mdep", 0.20f);
        ModRateManager = AddNormalized(infos, category, "ModRate", "Rate", "mrat", 0.50f);
        HighCutManager = AddNormalized(infos, category, "HighCut", "HiCut", "hcut", 1.00f);
        LowCutManager = AddNormalized(infos, category, "LowCut", "LoCut", "lcut", 0.00f);
        DiffusionManager = AddNormalized(infos, category, "Diffuse", "Amount", "diff", 0.75f);
        ModShapeManager = AddSwitch(infos, category, "ModShape", "Sin/Drft", "lfo");
    }

    public VstParameterManager MixManager { get; }
    public VstParameterManager SizeManager { get; }
    public VstParameterManager DampingManager { get; }
    public VstParameterManager WidthManager { get; }
    public VstParameterManager PreDelayManager { get; }
    public VstParameterManager FreezeManager { get; }
    public VstParameterManager ModeManager { get; }
    public VstParameterManager BassManager { get; }
    public VstParameterManager ModDepthManager { get; }
    public VstParameterManager ModRateManager { get; }
    public VstParameterManager HighCutManager { get; }
    public VstParameterManager LowCutManager { get; }
    public VstParameterManager DiffusionManager { get; }
    public VstParameterManager ModShapeManager { get; }

    public static bool SwitchOn(float raw) => raw >= 0.5f;

    public static int SwitchIndex(float raw, int count) => Math.Clamp((int)MathF.Floor(raw + 0.5f), 0, count - 1);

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
