using EmptySpace.Plugin.Parameters;
using Jacobi.Vst.Plugin.Framework;
using Jacobi.Vst.Plugin.Framework.Plugin;

namespace EmptySpace.Plugin;

/// <summary>
/// Supplies the plugin's programs (presets). The framework serves the active program as the
/// host-facing <c>IVstPluginParameters</c>, so at least one program must exist for the host to
/// see any parameters. A single "Default" program is enough for v1.
/// </summary>
internal sealed class PluginPrograms(PluginParameters parameters) : VstPluginPrograms
{
    private readonly PluginParameters parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));

    protected override VstProgramCollection CreateProgramCollection() => [CreateProgram("Default")];

    private VstProgram CreateProgram(string name)
    {
        var program = new VstProgram(parameters.Categories)
        {
            Name = name
        };

        foreach (var info in parameters.ParameterInfos)
            program.Parameters.Add(new VstParameter(info));

        return program;
    }
}
