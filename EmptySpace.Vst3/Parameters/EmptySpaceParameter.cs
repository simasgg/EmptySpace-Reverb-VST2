using EmptySpace.Dsp.Parameters;
using NPlug;

namespace EmptySpace.Vst3.Parameters;

/// <summary>
/// One table parameter as a VST3 host sees it. The host speaks normalized 0–1; every conversion goes
/// through the <see cref="ParamInfo"/> row, so a choice is a list the host can show as a menu, and
/// the text a host displays for any value (an automation lane's tooltip as well as the current
/// value) is the panel's own readout with the unit inside it — which is why the separate unit string
/// stays empty. Typed text comes back through <see cref="ParamInfo.TryParse"/>; text it cannot read
/// is refused as an invalid argument.
/// </summary>
internal sealed class EmptySpaceParameter(ParamInfo info)
    : AudioParameter(info.Title, units: "", id: PluginIdentity.ToVst3Id(info.Id), shortTitle: info.ShortTitle, stepCount: info.StepCount, defaultNormalizedValue: info.ToNormalized(info.Default), flags: FlagsOf(info))
{
    public ParamInfo Info { get; } = info;

    public override string ToString(double valueNormalized) => Info.Format(Info.FromNormalized((float)valueNormalized));

    public override double FromString(string plainValueAsString) =>
        Info.TryParse(plainValueAsString, out var value) ? Info.ToNormalized(value) : throw new ArgumentException($"'{plainValueAsString}' is not a value of {Info.Title}.", nameof(plainValueAsString));

    public override double ToPlain(double normalizedValue) => Info.FromNormalized((float)normalizedValue);

    public override double ToNormalized(double plainValue) => Info.ToNormalized((float)plainValue);

    private static AudioParameterFlags FlagsOf(ParamInfo info) => info.Kind == ParamKind.Choice ? AudioParameterFlags.CanAutomate | AudioParameterFlags.IsList : AudioParameterFlags.CanAutomate;
}
