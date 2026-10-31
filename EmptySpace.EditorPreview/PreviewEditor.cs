using EmptySpace.Dsp.Parameters;
using EmptySpace.Ui;
using EmptySpace.Ui.Hosting;

namespace EmptySpace.EditorPreview;

/// <summary>The preview's editor: the shared host with nothing format-specific on top.</summary>
internal sealed class PreviewEditor(IEditorParameters parameters) : PluginEditorHost(parameters, "EmptySpace Preview");

/// <summary>
/// An in-memory parameter store seeded with every parameter's default — what the panel would see in a
/// fresh plugin instance. Edits land here and nowhere else; there is no host to notify.
/// </summary>
internal sealed class PreviewParameters : IEditorParameters
{
    private readonly float[] values = ParameterTable.CreateDefaults();

    public float Get(ParamId id) => values[(int)id];

    public void BeginEdit(ParamId id) { }

    public void Set(ParamId id, float value) => values[(int)id] = ParameterTable.Get(id).Clamp(value);

    public void EndEdit(ParamId id) { }
}
