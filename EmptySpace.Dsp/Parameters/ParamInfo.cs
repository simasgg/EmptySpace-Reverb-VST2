using System.Globalization;
using EmptySpace.Dsp.Shared;

namespace EmptySpace.Dsp.Parameters;

/// <summary>How a parameter behaves for a host: a continuous range, an on/off toggle, or a list of named choices.</summary>
public enum ParamKind
{
    Continuous,
    Toggle,
    Choice,
}

/// <summary>The panel section a parameter belongs to; the VST3 module groups its parameters into units by it.</summary>
public enum ParamGroup
{
    Main,
    Damping,
    Shape,
    Eq,
    Mod,
}

/// <summary>How a parameter's value reads as text — the editor's readout and the host's display alike.</summary>
public enum ParamDisplay
{
    Percent,
    Milliseconds,
    BassMultiplier,
    ModDepth,
    ModRate,
    HighCut,
    LowCut,
    Items,
}

/// <summary>
/// One row of <see cref="ParameterTable"/>: everything every layer needs to know about a parameter.
/// The VST2 host name, label and short label are frozen — VST2 caps names at 8 characters, and saved
/// projects and automation lanes carry them — while the VST3 title is free, so it is the panel's word
/// spelled out. Values are <b>plain</b>, in the parameter's own units (0..1 for most, milliseconds
/// for Pre-Delay, 0/1 for the switches) — exactly what the engines take — and map linearly onto a
/// host's normalized 0..1, the same mapping VST.NET's <c>Normalize()</c> applies, so a normalized
/// value means the same thing in both formats. <see cref="Format"/> is the text the editor and the
/// hosts show; <see cref="TryParse"/> reads typed text back.
/// </summary>
public sealed class ParamInfo
{
    public required ParamId Id { get; init; }

    public int Index => (int)Id;

    public required string HostName { get; init; }

    public required string HostLabel { get; init; }

    public required string HostShortLabel { get; init; }

    public required string Title { get; init; }

    public required string ShortTitle { get; init; }

    public required ParamGroup Group { get; init; }

    public ParamKind Kind { get; init; } = ParamKind.Continuous;

    public required ParamDisplay Display { get; init; }

    public float Min { get; init; }

    public float Max { get; init; } = 1f;

    public required float Default { get; init; }

    /// <summary>The choice names of a toggle or a list, in value order; empty for a continuous parameter.</summary>
    public IReadOnlyList<string> Items { get; init; } = [];

    public float Range => Max - Min;

    /// <summary>VST3's step count: 0 for a continuous parameter, the number of choices minus one otherwise.</summary>
    public int StepCount => Kind == ParamKind.Continuous ? 0 : Items.Count - 1;

    public float Clamp(float value) => Math.Clamp(value, Min, Max);

    public float ToNormalized(float value) => Math.Clamp((value - Min) / Range, 0f, 1f);

    public float FromNormalized(float normalized) => Min + Math.Clamp(normalized, 0f, 1f) * Range;

    public string Format(float value) => Display switch
    {
        ParamDisplay.Percent => FormattableString.Invariant($"{value * 100f:0.0} %"),
        ParamDisplay.Milliseconds => FormatInteger(value, " ms"),
        ParamDisplay.BassMultiplier => FormattableString.Invariant($"{DspHelper.BassMultiplier(value):0.00} X"),
        ParamDisplay.ModDepth => FormattableString.Invariant($"{DspHelper.ModDepthMs(value):0.00} ms"),
        ParamDisplay.ModRate => FormattableString.Invariant($"{DspHelper.ModRateHz(value):0.00} Hz"),
        ParamDisplay.HighCut => value >= 1f ? "Off" : FormatInteger(DspHelper.HighCutHz(value), " Hz"),
        ParamDisplay.LowCut => value <= 0f ? "Off" : FormatInteger(DspHelper.LowCutHz(value), " Hz"),
        _ => Items[ParameterTable.SwitchIndex(value, Items.Count)],
    };

    /// <summary>
    /// Reads text in the parameter's display units — "45 %", "30 ms", "1.5x", "4.5 kHz", "Off", a
    /// choice name, "on"/"off" — into a plain value, clamped to the range. False for anything else.
    /// </summary>
    public bool TryParse(string text, out float value)
    {
        value = Default;
        var trimmed = text.Trim();
        if (trimmed.Length == 0)
            return false;

        if (Kind != ParamKind.Continuous)
            return TryParseChoice(trimmed, out value);

        if (Display is ParamDisplay.HighCut or ParamDisplay.LowCut && trimmed.Equals("off", StringComparison.OrdinalIgnoreCase))
        {
            value = Display == ParamDisplay.HighCut ? Max : Min;
            return true;
        }

        if (!TryReadNumber(trimmed, out var number, out var unit))
            return false;

        var plain = Display switch
        {
            ParamDisplay.Percent => number / 100f,
            ParamDisplay.Milliseconds => number,
            ParamDisplay.BassMultiplier => number > 0f ? (MathF.Log(number) / MathF.Log(4f) + 1f) / 2f : float.NaN,
            ParamDisplay.ModDepth => number / DspHelper.MaxModDepthMs,
            ParamDisplay.ModRate => number > 0f ? (MathF.Log10(number) + 1f) / 2f : float.NaN,
            ParamDisplay.HighCut => Hertz(number, unit) is var hz && hz > 0f ? MathF.Log(hz / 1000f) / MathF.Log(20f) : float.NaN,
            ParamDisplay.LowCut => Hertz(number, unit) is var hz && hz > 0f ? MathF.Log(hz / 20f) / MathF.Log(50f) : float.NaN,
            _ => float.NaN,
        };
        if (!float.IsFinite(plain))
            return false;

        value = Clamp(plain);

        return true;
    }

    private bool TryParseChoice(string text, out float value)
    {
        value = Default;
        for (var i = 0; i < Items.Count; i++)
        {
            if (!Items[i].Equals(text, StringComparison.OrdinalIgnoreCase))
                continue;

            value = i;
            return true;
        }

        if (Kind == ParamKind.Toggle && (text.Equals("true", StringComparison.OrdinalIgnoreCase) || text.Equals("false", StringComparison.OrdinalIgnoreCase)))
        {
            value = text.Equals("true", StringComparison.OrdinalIgnoreCase) ? 1f : 0f;
            return true;
        }

        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) || index < 0 || index >= Items.Count)
            return false;

        value = index;

        return true;
    }

    private static bool TryReadNumber(string text, out float number, out string unit)
    {
        var end = 0;
        while (end < text.Length && (char.IsDigit(text[end]) || text[end] is '.' or ',' or '-' or '+'))
            end++;

        unit = text[end..].Trim();

        return float.TryParse(text[..end].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out number);
    }

    private static float Hertz(float number, string unit) => unit.StartsWith('k') || unit.StartsWith('K') ? number * 1000f : number;

    private static string FormatInteger(float value, string unit) => FormattableString.Invariant($"{(int)MathF.Round(value)}{unit}");
}
