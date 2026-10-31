using System.Runtime.CompilerServices;
using EmptySpace.Vst3.Processing;
using NPlug;

namespace EmptySpace.Vst3;

/// <summary>
/// The module's plugin factory: one processor class, category Fx|Reverb (an effect must be an Fx, or
/// FL Studio routes no audio into it), and its controller. NPlug's native proxy asks the assembly for
/// the factory through the export its build adds, which returns
/// <see cref="AudioPluginFactoryExporter.Instance"/>; the module initializer sets that the moment the
/// runtime loads this assembly.
/// </summary>
internal static class EmptySpaceFactory
{
    public static AudioPluginFactory Create()
    {
        var factory = new AudioPluginFactory(new AudioPluginFactoryInfo(PluginIdentity.Vendor, PluginIdentity.Url, PluginIdentity.Email));
        factory.RegisterPlugin<EmptySpaceProcessor>(new AudioProcessorClassInfo(PluginIdentity.ProcessorClassId, PluginIdentity.Name, AudioProcessorCategory.EffectReverb) { Vendor = PluginIdentity.Vendor, Version = PluginIdentity.Version });
        factory.RegisterPlugin<EmptySpaceController>(new AudioControllerClassInfo(PluginIdentity.ControllerClassId, PluginIdentity.ControllerName) { Vendor = PluginIdentity.Vendor, Version = PluginIdentity.Version });

        return factory;
    }

    [ModuleInitializer]
    internal static void Export() => AudioPluginFactoryExporter.Instance = Create();
}
