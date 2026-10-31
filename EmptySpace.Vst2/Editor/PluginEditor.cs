using EmptySpace.Ui.Hosting;
using EmptySpace.Vst2.Parameters;
using Jacobi.Vst.Core;
using Jacobi.Vst.Plugin.Framework;

namespace EmptySpace.Vst2.Editor;

/// <summary>
/// The plugin's custom editor. VST.NET resolves this from the DI container (registered via
/// <c>AddSingletonAll</c>) to discover that the plugin has a UI, then drives it through
/// <see cref="IVstPluginEditor"/>. <see cref="PluginEditorHost"/> embeds the shared panel
/// (<c>EmptySpace.Ui</c>) in the host-provided parent window; the panel reaches the parameters
/// through <see cref="EditorParameters"/>.
/// </summary>
internal sealed class PluginEditor(ReverbParameters parameters) : PluginEditorHost(new EditorParameters(parameters), FormatLabel), IVstPluginEditor
{
    private const string FormatLabel = "EmptySpace VST2";

    public Rectangle Bounds => new(Point.Empty, PanelSize);

    public VstKnobMode KnobMode { get; set; } = VstKnobMode.LinearMode;

    public void ProcessIdle() { }

    public bool KeyDown(byte ascii, VstVirtualKey virtualKey, VstModifierKeys modifiers) => false;

    public bool KeyUp(byte ascii, VstVirtualKey virtualKey, VstModifierKeys modifiers) => false;
}
