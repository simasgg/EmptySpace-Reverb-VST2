using System.Buffers;
using System.Text.Json;
using EmptySpace.Dsp.Parameters;
using EmptySpace.Vst3.Parameters;

namespace EmptySpace.Vst3;

/// <summary>
/// The VST3 state — what a host saves with a project and hands back on load — as a small versioned
/// JSON document keyed by <see cref="ParamId"/> name, with plain values:
/// <c>{ "format": "EmptySpace", "version": 1, "parameters": { "Mix": 0.3, … }, "bypass": false }</c>.
/// Keys rather than positions, because parameters are appended release after release: a key a state
/// lacks takes its default, a key this version does not know is ignored, and unreadable data changes
/// nothing. (NPlug's own default is a raw dump of every value in registration order, read back with
/// <c>ReadExactly</c>, so the first appended parameter would break every older project.) The
/// processor saves and restores it; the controller reads the processor's state into the values it
/// displays.
/// </summary>
internal static class PluginState
{
    public const string Format = "EmptySpace";
    public const int Version = 1;

    public static byte[] Save(EmptySpaceModel model)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteString("format", Format);
            json.WriteNumber("version", Version);
            json.WriteStartObject("parameters");
            foreach (var parameter in model.TableParameters)
                json.WriteNumber(parameter.Info.Id.ToString(), parameter.Info.FromNormalized((float)parameter.NormalizedValue));

            json.WriteEndObject();
            json.WriteBoolean("bypass", model.Bypass.Value);
            json.WriteEndObject();
        }

        return buffer.WrittenSpan.ToArray();
    }

    /// <summary>Applies a saved state to <paramref name="model"/>; false — and nothing changed — when the data is not one.</summary>
    public static bool Load(Stream stream, EmptySpaceModel model)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        if (buffer.Length == 0)
            return false;

        try
        {
            using var document = JsonDocument.Parse(buffer.GetBuffer().AsMemory(0, (int)buffer.Length));
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("parameters", out var parameters) || parameters.ValueKind != JsonValueKind.Object)
                return false;

            foreach (var parameter in model.TableParameters)
            {
                var info = parameter.Info;
                var value = parameters.TryGetProperty(info.Id.ToString(), out var stored) && stored.ValueKind == JsonValueKind.Number && stored.TryGetSingle(out var number) && float.IsFinite(number) ? info.Clamp(number) : info.Default;
                parameter.NormalizedValue = info.ToNormalized(value);
            }

            model.Bypass.Value = root.TryGetProperty("bypass", out var bypass) && bypass.ValueKind == JsonValueKind.True;

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
