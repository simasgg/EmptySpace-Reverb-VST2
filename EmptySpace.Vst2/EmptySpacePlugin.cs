using Jacobi.Vst.Core;
using Jacobi.Vst.Plugin.Framework;
using Jacobi.Vst.Plugin.Framework.Plugin;
using Microsoft.Extensions.DependencyInjection;
using System.Runtime;
using EmptySpace.Vst2.Editor;
using EmptySpace.Vst2.Parameters;

namespace EmptySpace.Vst2;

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
    private const VstPluginCategory DefaultCategory = VstPluginCategory.RoomFx;

    /// <summary>
    /// The assembly's version (set in Directory.Build.props) in VST.NET's thousands notation —
    /// 1.2.0 is 1200; minor, build and revision get one digit each, held at 9 rather than spilling
    /// into the next digit.
    /// </summary>
    private static readonly int PluginVersion = ToVstVersion(typeof(EmptySpacePlugin).Assembly.GetName().Version);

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

    internal static int ToVstVersion(Version? version) => version is null ? 0 : version.Major * 1000 + Digit(version.Minor) * 100 + Digit(version.Build) * 10 + Digit(version.Revision);

    private static int Digit(int component) => Math.Clamp(component, 0, 9);
}
