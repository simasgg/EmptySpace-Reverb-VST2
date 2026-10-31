using EmptySpace.Dsp.Parameters;

namespace EmptySpace.Vst3;

/// <summary>
/// The VST3 module's fixed facts. The class IDs are permanent: a host stores them in its projects.
/// Parameter IDs are permanent too. A table parameter's VST3 ID is its <see cref="ParamId"/> plus
/// one — <see cref="ParamId"/> is append-only, and NPlug reads an ID of 0 as "assign one for me" —
/// and Bypass sits at a fixed ID far above the table, because NPlug's own bypass helper would number
/// it count + 1, the slot the next appended parameter needs.
/// </summary>
internal static class PluginIdentity
{
    public const string Vendor = "EmptySpace";
    public const string Url = "https://github.com/simasgg/EmptySpace";
    public const string Email = "";
    public const string Name = "EmptySpace";
    public const string ControllerName = "EmptySpace Controller";

    public const int ParameterIdOffset = 1;
    public const int BypassId = 1000;

    /// <summary>The assembly's version (set in Directory.Build.props) as major.minor.build.</summary>
    public static readonly Version Version = typeof(PluginIdentity).Assembly.GetName().Version is { } version ? new(version.Major, version.Minor, Math.Max(0, version.Build)) : new(1, 0, 0);

    public static readonly Guid ProcessorClassId = new("a7bc3cd6-c021-4275-9c86-abb004c57347");
    public static readonly Guid ControllerClassId = new("58a58d38-4dfd-4719-a3b3-b3277c5a310e");

    public static int ToVst3Id(ParamId id) => (int)id + ParameterIdOffset;

    /// <summary>The table parameter behind a VST3 ID, or false for an ID outside the table (Bypass, an unknown one).</summary>
    public static bool TryGetParamId(int vst3Id, out ParamId id)
    {
        var index = vst3Id - ParameterIdOffset;
        id = (ParamId)index;

        return (uint)index < (uint)ParameterTable.Count;
    }
}
