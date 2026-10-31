namespace EmptySpace.EditorPreview;

/// <summary>
/// Runs the shared editor in a plain window for GUI iteration in the IDE — no DAW, no plugin. The
/// panel is bound to <see cref="PreviewParameters"/>, an in-memory store seeded with every
/// parameter's default, and embedded through the same <c>PluginEditorHost</c> path both plugins use.
/// Set breakpoints in <c>EmptySpace.Ui</c> and Run/Debug this project; <c>--smoke</c> closes the
/// window after 2.5 s.
/// </summary>
internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.SystemAware);

        var autoCloseMs = Array.IndexOf(args, "--smoke") >= 0 ? 2500 : 0;
        using var window = new PreviewForm(new PreviewEditor(new PreviewParameters()), autoCloseMs);
        Application.Run(window);
    }
}
