using Jacobi.Vst.Plugin.Framework;
using Jacobi.Vst.Plugin.Framework.Plugin;

namespace EmptySpace.Plugin.Parameters;

/// <summary>
/// Central registry of the plugin's parameters and their categories. Owns the
/// <see cref="ReverbParameters"/> component and, once the plugin is opened, hooks each parameter
/// up to the host's automation so value changes can be reported back.
/// </summary>
internal sealed class PluginParameters
{
    public PluginParameters(IVstPluginEvents pluginEvents)
    {
        ReverbParameters = new ReverbParameters(this);
        pluginEvents.Opened += OnOpened;
    }

    public ReverbParameters ReverbParameters { get; }
    public VstParameterCategoryCollection Categories { get; } = [];
    public VstParameterInfoCollection ParameterInfos { get; } = [];

    public VstParameterCategory GetParameterCategory(string categoryName)
    {
        if (Categories.Contains(categoryName))
            return Categories[categoryName];

        var category = new VstParameterCategory { Name = categoryName };
        Categories.Add(category);
        return category;
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        var plugin = sender as VstPlugin;
        var automation = plugin?.Host?.GetInstance<IVstHostAutomation>();
        foreach (var manager in ParameterInfos.Select(p => p.ParameterManager))
            manager?.HostAutomation = automation;
    }
}
