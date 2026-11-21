using UnityEngine;

// Sounds made by code (no audio files, no packages). Each one is built once and kept.
//   Scare()  loud and short: a deep thump, a burst of noise and a shriek whose pitch falls
//   Click()  a short dull knock for the buttons
public static class ProceduralSounds
{
    const int Rate = 44100;

    private static AudioClip scare;
    private static AudioClip click;

    public static AudioClip Scare()
    {
        if (scare != null) return scare;

        float duration = 1.2f;
        int count = (int)(Rate * duration);
        float[] data = new float[count];
        System.Random rng = new System.Random(3);
        float phaseA = 0f, phaseB = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)Rate;

            // The shriek: two detuned tones and a saw, with vibrato, falling from 950 Hz to 430 Hz.
            float freq = 950f - 520f * Mathf.Clamp01(t / 0.9f) + 60f * Mathf.Sin(2f * Mathf.PI * 9f * t);
            phaseA += 2f * Mathf.PI * freq / Rate;
            phaseB += 2f * Mathf.PI * freq * 1.51f / Rate;
            float saw = 2f * Mathf.Repeat(phaseA / (2f * Mathf.PI), 1f) - 1f;
            float shriek = Mathf.Sin(phaseA) + 0.6f * Mathf.Sin(phaseB) + 0.35f * saw;
            shriek = (float)System.Math.Tanh(shriek * 1.8f);
            float shriekEnv = Mathf.Min(1f, t / 0.015f) * Mathf.Exp(-t * 2.4f);

            // The hit: noise burst and a deep thump.
            float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 7f) * Mathf.Min(1f, t / 0.004f);
            float thump = Mathf.Sin(2f * Mathf.PI * 52f * t * (1f - t * 0.5f)) * Mathf.Exp(-t * 8f);

            float mix = 0.55f * shriek * shriekEnv + 0.5f * noise + 0.9f * thump;
            data[i] = (float)System.Math.Tanh(mix * 1.4f) * 0.9f;
        }

        scare = AudioClip.Create("Scare", count, 1, Rate, false);
        scare.SetData(data, 0);
        return scare;
    }

    public static AudioClip Click()
    {
        if (click != null) return click;

        int count = (int)(Rate * 0.14f);
        float[] data = new float[count];
        System.Random rng = new System.Random(8);

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)Rate;
            float tick = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 90f);
            float thud = Mathf.Sin(2f * Mathf.PI * 95f * t) * Mathf.Exp(-t * 28f);
            data[i] = (float)System.Math.Tanh((0.6f * tick + 0.9f * thud) * 1.2f) * 0.8f;
        }

        click = AudioClip.Create("Click", count, 1, Rate, false);
        click.SetData(data, 0);
        return click;
    }
}
