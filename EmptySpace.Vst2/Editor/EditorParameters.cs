using EmptySpace.Dsp.Parameters;
using EmptySpace.Ui;
using EmptySpace.Vst2.Parameters;

namespace EmptySpace.Vst2.Editor;

/// <summary>
/// The shared panel's view of the VST2 parameters. A value reads from the manager's
/// <c>CurrentValue</c> and an edit writes <c>ActiveParameter.Value</c>, which flows through the
/// manager to update the value <i>and</i> notify the host (so automation records). An edit is
/// bracketed by the host automation's begin/end-edit scope (VST2's audioMasterBeginEdit/EndEdit), so a
/// host records a knob gesture as one touch; without a host (no automation) the bracket is a no-op.
/// </summary>
internal sealed class EditorParameters(ReverbParameters parameters) : IEditorParameters
{
    private readonly IDisposable?[] edits = new IDisposable?[ParameterTable.Count];

    public float Get(ParamId id) => parameters[id].CurrentValue;

    public void BeginEdit(ParamId id)
    {
        var manager = parameters[id];
        if (edits[(int)id] != null || manager.ActiveParameter is not { } parameter)
            return;

        edits[(int)id] = manager.HostAutomation?.BeginEditParameter(parameter);
    }

    public void Set(ParamId id, float value)
    {
        var parameter = parameters[id].ActiveParameter;
        parameter?.Value = value;
    }

    public void EndEdit(ParamId id)
    {
        edits[(int)id]?.Dispose();
        edits[(int)id] = null;
    }
}
