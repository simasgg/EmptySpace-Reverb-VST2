using EmptySpace.Ui.Hosting;
using NPlug;

namespace EmptySpace.Vst3.Editor;

/// <summary>
/// The VST3 editor view the controller creates each time the host opens the editor:
/// <see cref="PluginEditorHost"/> embeds the shared panel in the host's window, and this answers the
/// plug-view calls. The size is fixed (954×430 — the panel does not scale), so a host's resize
/// request is pinned back to it and a content scale factor is declined; keys and the wheel go to the
/// panel through its own window, not through the host.
/// </summary>
internal sealed class EmptySpaceView(EmptySpaceController controller) : PluginEditorHost(new EditorParameters(controller), FormatLabel), IAudioPluginView
{
    private const string FormatLabel = "EmptySpace VST3";

    public ViewRectangle Size => new(0, 0, PanelSize.Width, PanelSize.Height);

    public bool IsPlatformTypeSupported(AudioPluginViewPlatform platform) => platform == AudioPluginViewPlatform.Hwnd;

    public void Attached(nint parent, AudioPluginViewPlatform type) => Open(parent);

    public void Removed() => Close();

    public bool OnWheel(float distance) => false;

    public bool OnKeyDown(ushort key, short keyCode, short modifiers) => false;

    public bool OnKeyUp(ushort key, short keyCode, short modifiers) => false;

    public void OnSize(ViewRectangle newSize) { }

    public void OnFocus(bool state) { }

    public void SetFrame(IAudioPluginFrame? frame) { }

    public bool CanResize() => false;

    public bool CheckSizeConstraint(ref ViewRectangle rect)
    {
        rect = new ViewRectangle(rect.Left, rect.Top, rect.Left + PanelSize.Width, rect.Top + PanelSize.Height);

        return true;
    }

    public bool SetContentScaleFactor(float factor) => false;

    public bool TryFindParameter(int xPos, int yPos, out AudioParameterId parameterId)
    {
        parameterId = default;

        return false;
    }
}
