using Jacobi.Vst.Core;
using Jacobi.Vst.Plugin.Framework;
using Jacobi.Vst.Plugin.Framework.Plugin;
using Microsoft.Extensions.DependencyInjection;
using System.Runtime;
using EmptySpace.Plugin.Editor;
using EmptySpace.Plugin.Parameters;

namespace EmptySpace.Plugin;

/// <summary>
/// The plugin root object. VstPluginWithServices wires up a DI container; the framework
/// resolves plugin components (audio processor, parameters, programs, editor) from it.
/// </summary>
internal sealed class EmptySpacePlugin : VstPluginWithServices
{
    private const int UniquePluginId = 0x45735276;
    private const string PluginName = "EmptySpace";
    private const string ProductName = "EmptySpace Reverb";
    private const string VendorName = "EmptySpace";
    private const int PluginVersion = 1000;
    private const VstPluginCategory DefaultCategory = VstPluginCategory.RoomFx;

    public EmptySpacePlugin() : base(PluginName, UniquePluginId, new VstProductInfo(ProductName, VendorName, PluginVersion), DefaultCategory)
    {
        GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency;
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<PluginParameters>();
        services.AddSingleton(provider => provider.GetRequiredService<PluginParameters>().ReverbParameters);
        services.AddSingletonAll<PluginPrograms>();
        services.AddSingletonAll<AudioProcessor>();
        services.AddSingletonAll<PluginEditor>();
    }
}
