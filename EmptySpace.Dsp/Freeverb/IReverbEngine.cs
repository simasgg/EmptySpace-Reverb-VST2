namespace EmptySpace.Dsp.Freeverb;

/// <summary>
/// The common surface every reverb algorithm exposes, so the plugin can swap engines (Freeverb ↔
/// plate) behind one API. The nine sound parameters mean the same thing for every engine; only the
/// character of the tail differs. Exception: <see cref="ModDepth"/>/<see cref="ModRate"/> drive the
/// plate's tank LFO — Freeverb has no modulation path, so it accepts and stores them without effect.
/// <see cref="Process(float[],float[],int,int)"/> is the audio-thread hot path and must be
/// allocation-free — size all buffers in <see cref="Prepare"/>.
/// </summary>
public interface IReverbEngine
{
    float Size { get; set; }
    float Damping { get; set; }
    float Bass { get; set; }
    float Width { get; set; }
    float Mix { get; set; }
    float PreDelayMs { get; set; }
    bool Freeze { get; set; }
    float ModDepth { get; set; }
    float ModRate { get; set; }

    void Prepare(double sampleRate, int maxBlockSize);
    void Reset();
    void Process(float[] left, float[] right, int count);
    void Process(float[] left, float[] right, int offset, int count);
}
