using System.Runtime.InteropServices;

namespace EmptySpace.Ui.Hosting;

/// <summary>
/// Hosts the editor inside a window a plugin host provides, for either format: the control is created
/// on the host's UI thread, reparented onto the host's handle with <c>SetParent</c>, shown, and
/// disposed again on close — a host opens and closes the editor many times in a session. It replaces
/// VST.NET's <c>WinFormsControlWrapper</c>, so the VST2 plugin, the VST3 module and the EditorPreview
/// share one embedding path; each format adds only its own editor interface on top.
/// <paramref name="formatLabel"/> is the info block's second line ("EmptySpace VST3").
/// </summary>
internal abstract partial class PluginEditorHost(IEditorParameters parameters, string formatLabel)
{
    private ReverbEditorControl? control;

    /// <summary>The panel's size in pixels; it is fixed — the editor does not scale.</summary>
    public static Size PanelSize => new(ReverbEditorControl.EditorWidth, ReverbEditorControl.EditorHeight);

    /// <summary>The hosted control while the editor is open.</summary>
    internal ReverbEditorControl? Control => control;

    public void Open(nint parent)
    {
        Close();
        var editor = new ReverbEditorControl { Location = Point.Empty };
        editor.Initialize(parameters, formatLabel);
        SetParent(editor.Handle, parent);
        editor.Show();
        control = editor;
    }

    public void Close()
    {
        if (control is null)
            return;

        control.Dispose();
        control = null;
    }

    [LibraryImport("user32.dll")]
    private static partial nint SetParent(nint child, nint parent);
}
