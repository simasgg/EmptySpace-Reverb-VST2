namespace EmptySpace.Dsp.Shared;

/// <summary>
/// The common surface every reverb algorithm exposes, so the plugin can swap engines (Freeverb ↔
/// plate) behind one API. The thirteen sound parameters mean the same thing for every engine; only
/// the character of the tail differs. Exception: <see cref="ModDepth"/>/<see cref="ModRate"/>/
/// <see cref="ModDrift"/> drive the plate's tank LFO — Freeverb has no modulation path, so it
/// accepts and stores them without effect.
/// <see cref="HighCut"/>/<see cref="LowCut"/> are honored by both engines: one-pole cuts on the wet
/// output only (the dry signal is untouched), whose default endpoints (1 / 0) mean an exact bypass.
/// <see cref="Diffusion"/> is also honored by both engines — it scales the plate's input diffusers
/// and Freeverb's all-passes; the default 0.75 is exactly the legacy hard-wired amount.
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
    bool ModDrift { get; set; }
    float HighCut { get; set; }
    float LowCut { get; set; }
    float Diffusion { get; set; }

    void Prepare(double sampleRate, int maxBlockSize);
    void Reset();
    void Process(float[] left, float[] right, int count);
    void Process(float[] left, float[] right, int offset, int count);
}
