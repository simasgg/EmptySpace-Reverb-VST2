using System.Globalization;
using EmptySpace.Dsp.Freeverb;
using EmptySpace.Dsp.Plate;
using EmptySpace.Dsp.Shared;
using EmptySpace.TestHarness;

// Offline reverb harness.
//   Usage: EmptySpace.TestHarness [input.wav] [output.wav]
// With no input, a built-in test signal is generated and its dry version written next to the output.

// args:  (none) -> generate signal to ./emptyspace_out.wav
//        <path>  -> if it exists, use as input (default output); otherwise use as output path
//        <in> <out> -> process <in>, write <out>
//        --freeverb / --plate -> pick the engine (default: plate). Flag is stripped from the paths.
//        --bass <0..1> -> low-frequency decay (0.5 = neutral; <0.5 tighter, >0.5 bigger). Optional.
//        --moddepth <0..1> / --modrate <0..1> -> plate tank-LFO excursion/speed (defaults 0.2 -> 0.40 ms,
//          0.5 -> 1.00 Hz, i.e. the legacy hard-wired tuning; inert on Freeverb). Optional.
//        --highcut <0..1> / --lowcut <0..1> -> wet-output EQ, both engines (high cut log 1 k..20 kHz,
//          low cut log 20 Hz..1 kHz; defaults 1.0 / 0.0 = Off, an exact bypass). Optional.
//        --diffusion <0..1> -> echo-smear amount, both engines (default 0.75 = the legacy hard-wired
//          gains exactly; 0 = discrete/grainy, 1 = maximum wash). Optional.
//        --modshape <0|1> -> plate tank-LFO shape (0 = Sine, the legacy cyclic default; 1 = Drift, a
//          seeded random wander; inert on Freeverb). Optional.
var mode = ReverbMode.Plate;
float? bass = null, modDepth = null, modRate = null, highCut = null, lowCut = null, diffusion = null, modShape = null;
var positional = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    var a = args[i];
    if (a.Equals("--freeverb", StringComparison.OrdinalIgnoreCase))
        mode = ReverbMode.Freeverb;
    else if (a.Equals("--plate", StringComparison.OrdinalIgnoreCase))
        mode = ReverbMode.Plate;
    else if (a.Equals("--bass", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
        bass = float.Parse(args[++i], CultureInfo.InvariantCulture);
    else if (a.Equals("--moddepth", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
        modDepth = float.Parse(args[++i], CultureInfo.InvariantCulture);
    else if (a.Equals("--modrate", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
        modRate = float.Parse(args[++i], CultureInfo.InvariantCulture);
    else if (a.Equals("--highcut", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
        highCut = float.Parse(args[++i], CultureInfo.InvariantCulture);
    else if (a.Equals("--lowcut", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
        lowCut = float.Parse(args[++i], CultureInfo.InvariantCulture);
    else if (a.Equals("--diffusion", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
        diffusion = float.Parse(args[++i], CultureInfo.InvariantCulture);
    else if (a.Equals("--modshape", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
        modShape = float.Parse(args[++i], CultureInfo.InvariantCulture);
    else
        positional.Add(a);
}
args = positional.ToArray();

string? inputPath = null;
var outputPath = Path.GetFullPath("emptyspace_out.wav");
if (args.Length == 1)
{
    if (File.Exists(args[0])) inputPath = args[0];
    else outputPath = Path.GetFullPath(args[0]);
}
else if (args.Length >= 2)
{
    inputPath = args[0];
    outputPath = Path.GetFullPath(args[1]);
}

WavFile input;
if (inputPath != null)
{
    input = WavFile.Read(inputPath);
    Console.WriteLine($"Input : {inputPath}  ({input.Length} frames @ {input.SampleRate} Hz)");
}
else
{
    input = SignalGen.TestSignal(44100);
    var dryPath = Path.Combine(Path.GetDirectoryName(outputPath)!, "emptyspace_dry.wav");
    input.Write(dryPath);
    Console.WriteLine($"Input : generated test signal ({input.Length} frames @ {input.SampleRate} Hz)");
    Console.WriteLine($"Dry   : {dryPath}");
}

var sampleRate = input.SampleRate;

IReverbEngine reverb = mode == ReverbMode.Freeverb ? new FreeverbEngine() : new PlateReverbEngine();
reverb.Prepare(sampleRate, 512);
reverb.Size = 0.7f;
reverb.Damping = 0.4f;
reverb.Width = 1.0f;
reverb.Mix = 0.35f;
reverb.PreDelayMs = 20f;
if (bass is { } b)
    reverb.Bass = b;
if (modDepth is { } md)
    reverb.ModDepth = md;
if (modRate is { } mr)
    reverb.ModRate = mr;
if (highCut is { } hc)
    reverb.HighCut = hc;
if (lowCut is { } lc)
    reverb.LowCut = lc;
if (diffusion is { } df)
    reverb.Diffusion = df;
if (modShape is { } ms)
    reverb.ModDrift = ms >= 0.5f;

Console.WriteLine($"Engine: {mode}");
Console.WriteLine($"Reverb: Size={reverb.Size} Damping={reverb.Damping} Bass={reverb.Bass} Width={reverb.Width} Mix={reverb.Mix} PreDelay={reverb.PreDelayMs}ms ModDepth={reverb.ModDepth} ModRate={reverb.ModRate} ModShape={(reverb.ModDrift ? "Drift" : "Sine")} HighCut={reverb.HighCut} LowCut={reverb.LowCut} Diffusion={reverb.Diffusion}");

var tail = sampleRate * 3;
var total = input.Length + tail;
var left = new float[total];
var right = new float[total];
Array.Copy(input.Left, left, input.Length);
Array.Copy(input.Right, right, input.Length);

const int block = 512;
for (var pos = 0; pos < total; pos += block)
    reverb.Process(left, right, pos, Math.Min(block, total - pos));

Analyze(left, right, sampleRate);

new WavFile { SampleRate = sampleRate, Left = left, Right = right }.Write(outputPath);
Console.WriteLine($"Output: {outputPath}");
return;

static void Analyze(float[] l, float[] r, int sampleRate)
{
    var peak = 0f;
    double sumSq = 0;
    var finite = true;
    for (var i = 0; i < l.Length; i++)
    {
        float a = MathF.Abs(l[i]), b = MathF.Abs(r[i]);
        if (a > peak)
            peak = a;

        if (b > peak)
            peak = b;

        sumSq += (double)l[i] * l[i] + (double)r[i] * r[i];
        if (!float.IsFinite(l[i]) || !float.IsFinite(r[i]))
            finite = false;
    }
    var rms = Math.Sqrt(sumSq / (2.0 * l.Length));
    Console.WriteLine($"Stats : peak={peak:F4}  rms={rms:F5}  finite={finite}");

    var win = sampleRate / 4;
    Console.Write("Decay : ");
    for (var start = 0; start < l.Length; start += win)
    {
        var end = Math.Min(start + win, l.Length);
        var s = 0.0;
        var c = 0;
        for (var i = start; i < end; i++)
        {
            s += (double)l[i] * l[i] + (double)r[i] * r[i];
            c += 2;
        }
        Console.Write($"{(c > 0 ? Math.Sqrt(s / c) : 0):F4} ");
    }
    Console.WriteLine("(250ms RMS windows)");
}
