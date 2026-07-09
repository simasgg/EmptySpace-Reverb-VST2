namespace EmptySpace.TestHarness;

internal static class SignalGen
{
    /// <summary>
    /// A short dry test signal that makes a reverb tail easy to hear and measure: three impulses
    /// (clicks) plus a decaying 440 Hz tone burst over ~2 seconds, identical on both channels.
    /// </summary>
    public static WavFile TestSignal(int sampleRate, double seconds = 2.0)
    {
        var n = (int)(sampleRate * seconds);
        var l = new float[n];
        var r = new float[n];

        foreach (var t in new[] { 0.10, 0.55, 1.05 })
        {
            var idx = (int)(t * sampleRate);
            if (idx < n)
            {
                l[idx] = 0.8f;
                r[idx] = 0.8f;
            }
        }

        var start = (int)(1.35 * sampleRate);
        var burst = (int)(0.20 * sampleRate);
        for (var i = 0; i < burst && start + i < n; i++)
        {
            var env = MathF.Exp(-3f * i / burst);
            var s = 0.6f * env * MathF.Sin(2f * MathF.PI * 440f * i / sampleRate);
            l[start + i] += s;
            r[start + i] += s;
        }

        return new WavFile
        {
            SampleRate = sampleRate,
            Left = l,
            Right = r
        };
    }
}
