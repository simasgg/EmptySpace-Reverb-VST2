using EmptySpace.Dsp.Parameters;

namespace EmptySpace.Ui;

/// <summary>
/// The editor's only view of the plugin: plain parameter values by <see cref="ParamId"/>, in
/// <see cref="ParameterTable"/> units. Each format implements it over its own parameter model — the
/// VST2 plugin over VST.NET's parameter managers, the VST3 module over its controller's parameters —
/// so the panel knows neither. A press-to-release gesture is one edit (<see cref="BeginEdit"/> …
/// <see cref="EndEdit"/>), which a host records as one touch; a <see cref="Set"/> outside an edit is
/// a one-off change the implementation reports on its own. UI thread only.
/// </summary>
internal interface IEditorParameters
{
    float Get(ParamId id);

    void BeginEdit(ParamId id);

    void Set(ParamId id, float value);

    void EndEdit(ParamId id);
}
