using EmptySpace.Dsp.Parameters;

namespace EmptySpace.Dsp.Shared;

/// <summary>
/// One factory voicing: a named row over the thirteen sound parameters plus the engine
/// <see cref="ReverbMode"/>. Presets are pure data — a UI macro applied through the same parameter
/// flow as any knob gesture — so the engines stay preset-unaware and every real-time invariant holds
/// by construction. Values are stored in each parameter's raw units (normalized 0..1, pre-delay in
/// milliseconds), matching <see cref="IReverbEngine"/>'s setters and <see cref="ParameterTable"/>'s
/// plain values.
/// </summary>
public sealed record ReverbPreset(string Name, float Mix, float Size, float Damping, float Width, float PreDelayMs, float Bass, float ModDepth, float ModRate, float HighCut, float LowCut, float Diffusion, bool ModDrift, bool Freeze, ReverbMode Mode)
{
    /// <summary>This row's plain value for one parameter — the switches as 0/1, Mode as its index.</summary>
    public float ValueOf(ParamId id) => id switch
    {
        ParamId.Mix => Mix,
        ParamId.Size => Size,
        ParamId.Damping => Damping,
        ParamId.Width => Width,
        ParamId.PreDelay => PreDelayMs,
        ParamId.Freeze => Freeze ? 1f : 0f,
        ParamId.Mode => (float)Mode,
        ParamId.Bass => Bass,
        ParamId.ModDepth => ModDepth,
        ParamId.ModRate => ModRate,
        ParamId.HighCut => HighCut,
        ParamId.LowCut => LowCut,
        ParamId.Diffusion => Diffusion,
        ParamId.ModShape => ModDrift ? 1f : 0f,
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
    };

    public void Apply(IReverbEngine engine)
    {
        engine.Mix = Mix;
        engine.Size = Size;
        engine.Damping = Damping;
        engine.Width = Width;
        engine.PreDelayMs = PreDelayMs;
        engine.Bass = Bass;
        engine.ModDepth = ModDepth;
        engine.ModRate = ModRate;
        engine.HighCut = HighCut;
        engine.LowCut = LowCut;
        engine.Diffusion = Diffusion;
        engine.ModDrift = ModDrift;
        engine.Freeze = Freeze;
    }
}

/// <summary>
/// The factory preset table — six voicings after the ValhallaRoom "Dark" family, shared by the
/// editor's PRESET bar, the TestHarness and the unit tests (one source of truth). The dark tone
/// rule: every non-Default row pins the wet HIGH CUT low (≤ 0.55 → ≈ 3.3–5.2 kHz) and keeps the
/// in-loop Damping ≥ 0.55, so the tail sits behind the dry signal instead of glittering over it.
/// <c>Default</c> is the parameter defaults for all fourteen values — selecting it is a factory
/// reset — and must stay in row 0 (the editor derives its label by matching live values against
/// this table, Default first).
/// </summary>
public static class ReverbPresets
{
    public static readonly IReadOnlyList<ReverbPreset> All =
    [
        //   name               mix    size   damp   width  pre-dly bass   mdep   mrate  hicut  locut  diff   drift  freeze mode
        new("Default",          0.30f, 0.50f, 0.50f, 1.00f, 10f,    0.50f, 0.20f, 0.50f, 1.00f, 0.00f, 0.75f, false, false, ReverbMode.Plate),
        new("Cathedral",        0.35f, 0.95f, 0.60f, 1.00f, 45f,    0.65f, 0.30f, 0.35f, 0.40f, 0.25f, 0.85f, true,  false, ReverbMode.Plate),
        new("Hall",             0.30f, 0.80f, 0.55f, 1.00f, 25f,    0.60f, 0.25f, 0.45f, 0.50f, 0.20f, 0.80f, false, false, ReverbMode.Plate),
        new("Long chamber",     0.28f, 0.70f, 0.65f, 0.90f, 15f,    0.55f, 0.20f, 0.50f, 0.45f, 0.30f, 0.90f, true,  false, ReverbMode.Plate),
        new("Rich chamber",     0.30f, 0.60f, 0.55f, 1.00f, 12f,    0.70f, 0.35f, 0.40f, 0.55f, 0.20f, 1.00f, false, false, ReverbMode.Plate),
        new("Short ambience",   0.22f, 0.25f, 0.60f, 1.00f, 5f,     0.40f, 0.15f, 0.55f, 0.55f, 0.35f, 0.85f, true,  false, ReverbMode.Plate),
    ];

    public static ReverbPreset? Find(string name) => All.FirstOrDefault(preset => string.Equals(preset.Name, name, StringComparison.OrdinalIgnoreCase));
}
