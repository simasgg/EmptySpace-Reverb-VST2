using EmptySpace.Dsp.Parameters;
using EmptySpace.Vst3.Editor;
using EmptySpace.Vst3.Parameters;
using NPlug;
using NPlug.IO;

namespace EmptySpace.Vst3;

/// <summary>
/// The VST3 edit controller. It publishes the parameter list (<see cref="EmptySpaceModel"/>), reads
/// the processor's state into the values the host displays, and creates the editor. There is no
/// shared session and no messaging with the processor: EmptySpace's whole state is its parameters,
/// so the panel reads this controller's values (the host keeps them current under automation) and
/// writes standard VST3 edits — begin, perform, end — which the host records as one touch per gesture
/// and forwards to the processor. All of it runs on the host's UI thread.
/// </summary>
internal sealed class EmptySpaceController : AudioController<EmptySpaceModel>
{
    internal bool HasHandler => Handler is not null;

    internal EmptySpaceParameter Parameter(ParamId id) => Model.TableParameters[(int)id];

    protected override IAudioPluginView? CreateView() => new EmptySpaceView(this);

    /// <summary>
    /// A host's change needs no echo; the panel's own change is sent as an edit when one is open. A
    /// restored state (no edit open) changes the displayed values silently — the host reads them back
    /// by itself after a load.
    /// </summary>
    protected override void OnParameterValueChanged(AudioParameter parameter, bool parameterValueChangedFromHost)
    {
        if (!parameterValueChangedFromHost && IsEditingParameter(parameter) && Handler is { } handler)
            handler.PerformEdit(parameter.Id, parameter.NormalizedValue);
    }

    /// <summary>The processor's state: the values the host displays follow it (a parameter it lacks takes its default).</summary>
    protected override void RestoreComponentState(PortableBinaryReader reader) => PluginState.Load(reader.Stream, Model);
}
