using System.Reflection;
using EmptySpace.Plugin;
using Jacobi.Vst.Plugin.Framework;

namespace EmptySpace.EditorPreview;

/// <summary>
/// Runs the plugin's custom editor in a plain window for GUI iteration in the IDE (no DAW). It boots
/// the plugin exactly as a host does (via the public <see cref="PluginCommandStub"/>), activates the
/// default program so the parameters carry their defaults, then hosts the editor. Set breakpoints in
/// the <c>Editor</c> classes and Run/Debug this project.
/// </summary>
internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.SystemAware);

        var plugin = CreatePlugin();
        ActivateDefaultProgram(plugin);

        var editor = plugin.GetInstance<IVstPluginEditor>();
        if (editor is null)
        {
            MessageBox.Show("No IVstPluginEditor is registered — a host would draw generic knobs.", "EmptySpace editor preview");
            return;
        }

        var autoCloseMs = Array.IndexOf(args, "--smoke") >= 0 ? 2500 : 0;
        using var window = new PreviewForm(editor, autoCloseMs);
        Application.Run(window);
    }

    private static IVstPlugin CreatePlugin()
    {
        var stub = new PluginCommandStub();
        var factory = stub.GetType().GetMethod("CreatePluginInstance", BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new InvalidOperationException("StdPluginCommandStub.CreatePluginInstance not found.");

        return (IVstPlugin)factory.Invoke(stub, null)!;
    }

    private static void ActivateDefaultProgram(IVstPlugin plugin)
    {
        var programs = plugin.GetInstance<IVstPluginPrograms>();
        if (programs is not null && programs.Programs.Count > 0)
            programs.ActiveProgram = programs.Programs[0];
    }
}
