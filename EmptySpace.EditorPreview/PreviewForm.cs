using EmptySpace.Ui.Hosting;

namespace EmptySpace.EditorPreview;

/// <summary>
/// A borderless-ish host window sized to the editor. On show it hands its window handle to the editor
/// (<see cref="PluginEditorHost.Open"/>), which reparents the panel into it — the same call a DAW's
/// plugin wrapper makes. Closing the window closes the editor.
/// </summary>
internal sealed class PreviewForm : Form
{
    private readonly PluginEditorHost editor;
    private readonly int autoCloseMs;
    private bool opened;

    public PreviewForm(PluginEditorHost editor, int autoCloseMs = 0)
    {
        this.editor = editor;
        this.autoCloseMs = autoCloseMs;

        Text = "EmptySpace";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = PluginEditorHost.PanelSize;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (opened)
            return;

        opened = true;

        editor.Open(Handle);

        if (autoCloseMs > 0)
        {
            var timer = new System.Windows.Forms.Timer { Interval = autoCloseMs };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                timer.Dispose();
                Close();
            };
            timer.Start();
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        editor.Close();
        base.OnFormClosed(e);
    }
}
