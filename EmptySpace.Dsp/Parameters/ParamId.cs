namespace EmptySpace.Dsp.Parameters;

/// <summary>
/// Every parameter the plugin exposes, in a fixed order. The numeric value is the parameter's
/// identity everywhere: the VST2 parameter index, the VST3 parameter ID minus one (NPlug reads ID 0
/// as "assign one for me"), the editor's binding, the key of a VST3 state, and the row of
/// <see cref="ParameterTable"/>. <b>Never reorder or remove a member — only append at the end</b>, or
/// every saved project and automation lane silently shifts; a test pins the layout.
/// </summary>
public enum ParamId
{
    Mix,
    Size,
    Damping,
    Width,
    PreDelay,
    Freeze,
    Mode,
    Bass,
    ModDepth,
    ModRate,
    HighCut,
    LowCut,
    Diffusion,
    ModShape,
}
