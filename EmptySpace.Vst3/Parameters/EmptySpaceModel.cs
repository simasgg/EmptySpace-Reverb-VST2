using EmptySpace.Dsp.Parameters;
using NPlug;

namespace EmptySpace.Vst3.Parameters;

/// <summary>
/// The parameter list both the processor and the controller build (NPlug gives each its own copy):
/// every <see cref="ParameterTable"/> row under its permanent ID, grouped into one unit per panel
/// section so a host's generic editor and automation menus read like the panel, then the Bypass
/// parameter hosts drive their own bypass button through.
/// </summary>
internal sealed class EmptySpaceModel : AudioProcessorModel
{
    public EmptySpaceModel()
        : base("EmptySpace")
    {
        var units = new Dictionary<ParamGroup, AudioUnit>();
        var parameters = new EmptySpaceParameter[ParameterTable.Count];
        foreach (var info in ParameterTable.All)
        {
            if (!units.TryGetValue(info.Group, out var unit))
            {
                unit = AddUnit(new AudioUnit(ParameterTable.GroupName(info.Group)));
                units.Add(info.Group, unit);
            }

            parameters[info.Index] = unit.AddParameter(new EmptySpaceParameter(info));
        }

        TableParameters = parameters;
        Bypass = AddParameter(new AudioBoolParameter("Bypass", id: PluginIdentity.BypassId, flags: AudioParameterFlags.CanAutomate | AudioParameterFlags.IsBypass));
    }

    /// <summary>Indexed by <see cref="ParamId"/>.</summary>
    public IReadOnlyList<EmptySpaceParameter> TableParameters { get; }

    public AudioBoolParameter Bypass { get; }
}
