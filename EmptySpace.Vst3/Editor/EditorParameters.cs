using EmptySpace.Dsp.Parameters;
using EmptySpace.Ui;

namespace EmptySpace.Vst3.Editor;

/// <summary>
/// The shared panel's view of the VST3 controller. A value reads from the controller's parameter
/// (normalized, through the table to plain); an edit sets it inside NPlug's begin/end-edit bracket,
/// whose value change the controller sends to the host as a perform. A <see cref="Set"/> outside a
/// gesture is bracketed on its own, so every change reaches the host as a complete edit. Without a
/// component handler (no host connected yet) the value still updates, unannounced.
/// </summary>
internal sealed class EditorParameters(EmptySpaceController controller) : IEditorParameters
{
    public float Get(ParamId id)
    {
        var parameter = controller.Parameter(id);

        return parameter.Info.FromNormalized((float)parameter.NormalizedValue);
    }

    public void BeginEdit(ParamId id)
    {
        var parameter = controller.Parameter(id);
        if (controller.HasHandler && !controller.IsEditingParameter(parameter))
            controller.BeginEditParameter(parameter);
    }

    public void Set(ParamId id, float value)
    {
        var parameter = controller.Parameter(id);
        var oneOff = controller.HasHandler && !controller.IsEditingParameter(parameter);
        if (oneOff)
            controller.BeginEditParameter(parameter);

        parameter.NormalizedValue = parameter.Info.ToNormalized(value);
        if (oneOff)
            controller.EndEditParameter(parameter);
    }

    public void EndEdit(ParamId id)
    {
        var parameter = controller.Parameter(id);
        if (controller.HasHandler && controller.IsEditingParameter(parameter))
            controller.EndEditParameter(parameter);
    }
}
