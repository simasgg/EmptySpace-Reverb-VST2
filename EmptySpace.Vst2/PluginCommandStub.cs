using Jacobi.Vst.Plugin.Framework;
using Jacobi.Vst.Plugin.Framework.Plugin;

namespace EmptySpace.Vst2;

public sealed class PluginCommandStub : StdPluginCommandStub
{
    protected override IVstPlugin CreatePluginInstance() => new EmptySpacePlugin();
}
