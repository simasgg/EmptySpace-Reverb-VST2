using EmptySpace.Plugin.Parameters;
using Jacobi.Vst.Core;
using Jacobi.Vst.Plugin.Framework;
using Jacobi.Vst.Plugin.Framework.Common;

namespace EmptySpace.Plugin.Editor;

/// <summary>
/// The plugin's custom editor. VST.NET resolves this from the DI container (registered via
/// <c>AddSingletonAll</c>) to discover that the plugin has a UI, then drives it through
/// <see cref="IVstPluginEditor"/>. It hosts a WinForms <see cref="ReverbEditorControl"/> inside the
/// host-provided parent window via <see cref="WinFormsControlWrapper{T}"/> (which reparents the
/// control onto the host's window handle).
/// </summary>
internal sealed class PluginEditor(ReverbParameters parameters) : IVstPluginEditor
{
    private readonly WinFormsControlWrapper<ReverbEditorControl> wrapper = new();
    private readonly ReverbParameters parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));

    /// <summary>Fixed editor size; the host reads this to size the plugin window before opening.</summary>
    public Rectangle Bounds => new(0, 0, ReverbEditorControl.EditorWidth, ReverbEditorControl.EditorHeight);

    public VstKnobMode KnobMode { get; set; } = VstKnobMode.LinearMode;

    public void Open(IntPtr hWnd)
    {
        var view = wrapper.SafeInstance;
        view.InitializeParameters(parameters);
        wrapper.Open(hWnd);
    }

    public void ProcessIdle() { }

    public void Close() => wrapper.Close();

    public bool KeyDown(byte ascii, VstVirtualKey virtualKey, VstModifierKeys modifiers) => false;

    public bool KeyUp(byte ascii, VstVirtualKey virtualKey, VstModifierKeys modifiers) => false;
}
