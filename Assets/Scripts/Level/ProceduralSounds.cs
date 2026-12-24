using UnityEngine;

// Sounds made by code (no audio files, no packages). Each one is built the first time it is asked for and kept.
//   Scare()      the loud shriek of the capture             Click()    a dull knock for the buttons
//   Footstep(n)  a heavy wet step of the monster (3 kinds)  Breath()   its slow raspy breathing (loop)
//   Growl()      a low growl                                Heartbeat() "lub-dub" of the player's fear
//   Rain(), Drone()  the ambience of the night (loops)      Creak(), Thump()  noises of the old house
// PlayAt() plays a sound in the 3D world at a position.
public static class ProceduralSounds
{
    private static AudioClip scare, click, breath, growl, heartbeat, rain, drone, creak, thump;
    private static AudioClip helicopter, radioStatic, beep, fire;
    private static readonly AudioClip[] steps = new AudioClip[3];
    private static readonly AudioClip[] playerSteps = new AudioClip[2];

    // ================================================================ loud and short

    public static AudioClip Scare()
    {
        if (scare != null) return scare;

        const int rate = 44100;
        int count = (int)(rate * 1.2f);
        float[] data = new float[count];
        System.Random rng = new System.Random(3);
        float phaseA = 0f, phaseB = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;

            // The shriek: two detuned tones and a saw, with vibrato, falling from 950 Hz to 430 Hz.
            float freq = 950f - 520f * Mathf.Clamp01(t / 0.9f) + 60f * Mathf.Sin(2f * Mathf.PI * 9f * t);
            phaseA += 2f * Mathf.PI * freq / rate;
            phaseB += 2f * Mathf.PI * freq * 1.51f / rate;
            float saw = 2f * Mathf.Repeat(phaseA / (2f * Mathf.PI), 1f) - 1f;
            float shriek = Mathf.Sin(phaseA) + 0.6f * Mathf.Sin(phaseB) + 0.35f * saw;
            shriek = (float)System.Math.Tanh(shriek * 1.8f);
            float shriekEnv = Mathf.Min(1f, t / 0.015f) * Mathf.Exp(-t * 2.4f);

            // The hit: noise burst and a deep thump.
            float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 7f) * Mathf.Min(1f, t / 0.004f);
            float thumpPart = Mathf.Sin(2f * Mathf.PI * 52f * t * (1f - t * 0.5f)) * Mathf.Exp(-t * 8f);

            float mix = 0.55f * shriek * shriekEnv + 0.5f * noise + 0.9f * thumpPart;
            data[i] = (float)System.Math.Tanh(mix * 1.4f) * 0.9f;
        }

        scare = Make("Scare", data, rate);
        return scare;
    }

    public static AudioClip Click()
    {
        if (click != null) return click;

        const int rate = 44100;
        int count = (int)(rate * 0.14f);
        float[] data = new float[count];
        System.Random rng = new System.Random(8);

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;
            float tick = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 90f);
            float thud = Mathf.Sin(2f * Mathf.PI * 95f * t) * Mathf.Exp(-t * 28f);
            data[i] = (float)System.Math.Tanh((0.6f * tick + 0.9f * thud) * 1.2f) * 0.8f;
        }

        click = Make("Click", data, rate);
        return click;
    }

    // ================================================================ the monster

    // A heavy, wet step: a low thud, a slap of noise and a faint drag. Three kinds so it never repeats exactly.
    public static AudioClip Footstep(int kind)
    {
        kind = Mathf.Abs(kind) % steps.Length;
        if (steps[kind] != null) return steps[kind];

        const int rate = 22050;
        int count = (int)(rate * 0.4f);
        float[] data = new float[count];
        System.Random rng = new System.Random(40 + kind);
        float low = 0f, drag = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;
            float noise = (float)rng.NextDouble() * 2f - 1f;

            low += (noise - low) * 0.12f;                        // slap: noise through a low-pass
            drag += (noise - drag) * 0.35f;
            float scrape = (noise - drag) * Bump(t, 0.1f, 0.3f) * 0.16f;   // drag: only the high part of the noise

            float thud = Mathf.Sin(2f * Mathf.PI * (52f + kind * 7f) * t) * Mathf.Exp(-t * 16f);
            float slap = low * Mathf.Exp(-t * 22f) * 1.1f;

            data[i] = (float)System.Math.Tanh((0.95f * thud + slap + scrape) * 1.3f) * 0.85f;
        }

        steps[kind] = Make("Footstep" + kind, data, rate);
        return steps[kind];
    }

    // The player's step on an old wooden floor: a soft thud and a dry tick (two kinds).
    public static AudioClip PlayerStep(int kind)
    {
        kind = Mathf.Abs(kind) % playerSteps.Length;
        if (playerSteps[kind] != null) return playerSteps[kind];

        const int rate = 22050;
        int count = (int)(rate * 0.22f);
        float[] data = new float[count];
        System.Random rng = new System.Random(60 + kind);
        float low = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;
            float noise = (float)rng.NextDouble() * 2f - 1f;
            low += (noise - low) * 0.25f;

            float thud = Mathf.Sin(2f * Mathf.PI * (95f + kind * 14f) * t) * Mathf.Exp(-t * 26f);
            float tick = (noise - low) * Mathf.Exp(-t * 80f) * 0.45f;
            float wood = low * Mathf.Exp(-t * 35f) * 0.5f;

            data[i] = (float)System.Math.Tanh((0.9f * thud + tick + wood) * 1.2f) * 0.8f;
        }

        playerSteps[kind] = Make("PlayerStep" + kind, data, rate);
        return playerSteps[kind];
    }

    // Slow, deep breathing: in, a short pause, out. Soft breathy noise shaped by a resonance that moves like a
    // mouth ("haa"), a low body of air and a slow swell, with no hiss and no harsh buzz. It starts and ends in
    // silence, so it loops without a click, and it is normalized so that it never distorts.
    public static AudioClip Breath()
    {
        if (breath != null) return breath;

        const int rate = 22050;
        const float duration = 3.6f;
        int count = (int)(rate * duration);
        float[] data = new float[count];
        System.Random rng = new System.Random(12);

        float low = 0f, band = 0f, body = 0f, soft = 0f;
        const float damping = 0.55f; // lower = more resonant

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;

            // In (a little weaker, rising) and out (longer, falling), each a smooth swell.
            float inT = Mathf.Clamp01(t / 1.4f);
            float outT = Mathf.Clamp01((t - 1.9f) / 1.5f);
            float inhale = t < 1.4f ? Mathf.Pow(Mathf.Sin(Mathf.PI * inT), 2f) * 0.6f : 0f;
            float exhale = (t > 1.9f && t < 3.4f) ? Mathf.Pow(Mathf.Sin(Mathf.PI * outT), 2f) : 0f;
            float env = inhale + exhale;

            // The resonance of the mouth: rises while breathing in, falls while breathing out.
            float center = t < 1.7f ? Mathf.Lerp(520f, 820f, inT) : Mathf.Lerp(700f, 430f, outT);
            float f = 2f * Mathf.Sin(Mathf.PI * center / rate);

            float white = (float)rng.NextDouble() * 2f - 1f;
            soft += (white - soft) * 0.35f;                 // softened noise (no hiss)

            low += f * band;                                // state-variable filter, band-pass output
            float high = soft - low - damping * band;
            band += f * high;

            body += (white - body) * 0.015f;                // a low breath of air under it

            data[i] = (band * 0.9f + body * 6f) * env;
        }

        // Normalize: the loudest point is 0.7, so there is no clipping at all.
        float peak = 0.0001f;
        for (int i = 0; i < count; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
        for (int i = 0; i < count; i++) data[i] = data[i] / peak * 0.7f;

        breath = Make("Breath", data, rate);
        return breath;
    }

    // A low growl: a rough buzz that drops in pitch, with a slow tremble, noise and a faint throat tone.
    public static AudioClip Growl()
    {
        if (growl != null) return growl;

        const int rate = 22050;
        const float duration = 1.7f;
        int count = (int)(rate * duration);
        float[] data = new float[count];
        System.Random rng = new System.Random(5);
        float phase = 0f, noiseState = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;
            float freq = 62f - 18f * (t / duration);
            phase += 2f * Mathf.PI * freq / rate;

            float buzz = Mathf.Sin(phase) + 0.5f * Mathf.Sin(2f * phase) + 0.3f * Mathf.Sin(3f * phase);
            buzz = (float)System.Math.Tanh(buzz * 3f) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 26f * t));

            noiseState += (((float)rng.NextDouble() * 2f - 1f) - noiseState) * 0.05f;
            float throat = Mathf.Sin(2f * Mathf.PI * (170f + 30f * Mathf.Sin(2f * Mathf.PI * 3f * t)) * t) * 0.12f;

            float env = Mathf.Min(1f, t / 0.12f) * (t < 1.1f ? 1f : Mathf.Exp(-(t - 1.1f) * 5f));
            data[i] = (float)System.Math.Tanh((buzz * 0.8f + noiseState * 2.2f + throat) * env * 1.2f) * 0.9f;
        }

        growl = Make("Growl", data, rate);
        return growl;
    }

    // ================================================================ the player's fear

    // "lub-dub". It is played once per beat, faster and louder as the monster gets closer.
    public static AudioClip Heartbeat()
    {
        if (heartbeat != null) return heartbeat;

        const int rate = 22050;
        int count = (int)(rate * 0.6f);
        float[] data = new float[count];

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;
            float first = Mathf.Sin(2f * Mathf.PI * 58f * t) * Mathf.Exp(-t * 22f);
            float t2 = t - 0.2f;
            float second = t2 > 0f ? Mathf.Sin(2f * Mathf.PI * 52f * t2) * Mathf.Exp(-t2 * 24f) * 0.7f : 0f;
            data[i] = (float)System.Math.Tanh((first + second) * 1.6f) * 0.9f;
        }

        heartbeat = Make("Heartbeat", data, rate);
        return heartbeat;
    }

    // ================================================================ the house at night

    // Rain on a roof, soft. A loop (the end blends into the start).
    public static AudioClip Rain()
    {
        if (rain != null) return rain;

        const int rate = 22050;
        const float duration = 8f;
        int count = (int)(rate * duration);
        int fade = (int)(rate * 0.5f);
        float[] raw = new float[count + fade];
        System.Random rng = new System.Random(77);
        float low = 0f, mid = 0f;

        for (int i = 0; i < raw.Length; i++)
        {
            float noise = (float)rng.NextDouble() * 2f - 1f;
            low += (noise - low) * 0.18f;
            mid += (noise - mid) * 0.5f;
            float swell = 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 0.31f * i / rate) + 0.1f * Mathf.Sin(2f * Mathf.PI * 0.83f * i / rate);
            raw[i] = (low * 0.8f + (mid - low) * 0.5f) * swell * 0.6f;
        }

        rain = Make("Rain", CrossfadeLoop(raw, count, fade), rate);
        return rain;
    }

    // A deep hum of the old house. Whole cycles in 8 seconds, so it loops perfectly.
    public static AudioClip Drone()
    {
        if (drone != null) return drone;

        const int rate = 22050;
        const float duration = 8f;
        int count = (int)(rate * duration);
        float[] data = new float[count];

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;
            float tremolo = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 0.25f * t);
            float tone = Mathf.Sin(2f * Mathf.PI * 55f * t)
                         + 0.6f * Mathf.Sin(2f * Mathf.PI * 82.5f * t)
                         + 0.35f * Mathf.Sin(2f * Mathf.PI * 110f * t + 1f)
                         + 0.15f * Mathf.Sin(2f * Mathf.PI * 165f * t);
            data[i] = tone * tremolo * 0.28f;
        }

        drone = Make("Drone", data, rate);
        return drone;
    }

    // Old wood that gives: a groaning, wobbling saw.
    public static AudioClip Creak()
    {
        if (creak != null) return creak;

        const int rate = 22050;
        const float duration = 1f;
        int count = (int)(rate * duration);
        float[] data = new float[count];
        System.Random rng = new System.Random(19);
        float phase = 0f, state = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;
            float freq = 110f + 70f * Mathf.Sin(2f * Mathf.PI * 2.3f * t) + 40f * Mathf.Sin(2f * Mathf.PI * 7.1f * t);
            phase += freq / rate;
            float saw = 2f * Mathf.Repeat(phase, 1f) - 1f;

            float noise = ((float)rng.NextDouble() * 2f - 1f) * 0.3f;
            state += ((saw + noise) - state) * 0.28f;

            float env = Mathf.Pow(Mathf.Sin(Mathf.PI * t / duration), 1.5f) * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 19f * t));
            data[i] = state * env * 0.7f;
        }

        creak = Make("Creak", data, rate);
        return creak;
    }

    // A dull thud somewhere in the house.
    public static AudioClip Thump()
    {
        if (thump != null) return thump;

        const int rate = 22050;
        int count = (int)(rate * 0.7f);
        float[] data = new float[count];
        System.Random rng = new System.Random(23);
        float low = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;
            low += (((float)rng.NextDouble() * 2f - 1f) - low) * 0.06f;
            float body = Mathf.Sin(2f * Mathf.PI * 42f * t * (1f - t * 0.6f)) * Mathf.Exp(-t * 6f);
            data[i] = (float)System.Math.Tanh((body + low * Mathf.Exp(-t * 14f) * 1.4f) * 1.4f) * 0.85f;
        }

        thump = Make("Thump", data, rate);
        return thump;
    }

    // ================================================================ the rescue (level 2)

    // The rotor of the helicopter: a low blade slap over the engine. 4 seconds, whole cycles, so it loops.
    public static AudioClip Helicopter()
    {
        if (helicopter != null) return helicopter;

        const int rate = 22050;
        const float duration = 4f;
        int count = (int)(rate * duration);
        float[] data = new float[count];
        System.Random rng = new System.Random(91);
        float low = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;

            // 11 Hz and 12 Hz: whole numbers of cycles in four seconds.
            float blade = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 11f * t)), 6f);
            float noise = (float)rng.NextDouble() * 2f - 1f;
            low += (noise - low) * 0.05f;

            float engine = Mathf.Sin(2f * Mathf.PI * 48f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 73f * t);
            float slap = low * blade * 2.4f;

            data[i] = (float)System.Math.Tanh((0.22f * engine + slap) * 1.2f) * 0.7f;
        }

        helicopter = Make("Helicopter", data, rate);
        return helicopter;
    }

    // The crackle of a campfire: soft hiss, random pops and a gentle swell. Loops perfectly.
    public static AudioClip Fire()
    {
        if (fire != null) return fire;

        const int rate = 22050;
        const float duration = 2f;
        int count = (int)(rate * duration);
        int fade = (int)(rate * 0.2f);
        // CrossfadeLoop needs count + fade samples: the last 'fade' are a copy of the start
        // so the end blends into the beginning without a click.
        float[] data = new float[count + fade];
        System.Random rng = new System.Random(101);
        float low = 0f, mid = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;
            float noise = (float)rng.NextDouble() * 2f - 1f;
            low += (noise - low) * 0.2f;
            mid += (noise - mid) * 0.7f;

            // Occasional pops (embers cracking).
            float pop = rng.NextDouble() < 0.02f ? (float)rng.NextDouble() * 0.4f : 0f;

            // Soft swell like breathing flames.
            float swell = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 0.8f * t + 1f);

            float sample = (0.5f * low + 0.3f * (mid - low) + pop) * swell * 0.06f;
            data[i] = (float)System.Math.Tanh(sample * 1.5f);
        }

        // Copy the start to the end for the loop crossfade.
        for (int i = 0; i < fade; i++)
            data[count + i] = data[i];

        // Crossfade loop so it loops without a click.
        fire = Make("Fire", CrossfadeLoop(data, count, fade), rate);
        return fire;
    }

    // Interference of an old radio: filtered noise and a few crackles.
    public static AudioClip RadioStatic()
    {
        if (radioStatic != null) return radioStatic;

        const int rate = 22050;
        int count = (int)(rate * 1.5f);
        float[] data = new float[count];
        System.Random rng = new System.Random(57);
        float low = 0f, mid = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;
            float noise = (float)rng.NextDouble() * 2f - 1f;
            low += (noise - low) * 0.3f;
            mid += (noise - mid) * 0.8f;

            float crackle = rng.NextDouble() < 0.004 ? (float)rng.NextDouble() * 1.6f : 0f;
            float env = Mathf.Min(1f, t / 0.05f) * Mathf.Min(1f, (1.5f - t) / 0.1f);
            data[i] = (float)System.Math.Tanh((0.4f * low + 0.5f * (mid - low) + crackle) * env) * 0.7f;
        }

        radioStatic = Make("RadioStatic", data, rate);
        return radioStatic;
    }

    // A short clean tone of the radio (the "voice" of the ranger).
    public static AudioClip Beep()
    {
        if (beep != null) return beep;

        const int rate = 22050;
        int count = (int)(rate * 0.16f);
        float[] data = new float[count];

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Min(1f, t / 0.01f) * Mathf.Min(1f, (0.16f - t) / 0.03f);
            data[i] = Mathf.Sin(2f * Mathf.PI * 760f * t) * env * 0.5f;
        }

        beep = Make("Beep", data, rate);
        return beep;
    }

    // ================================================================ playing

    // Plays a sound in the 3D world (it gets quieter with distance) and removes itself.
    public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f, float maxDistance = 45f)
    {
        GameObject go = new GameObject("Sound_" + clip.name);
        go.transform.position = position;

        AudioSource source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = volume;
        source.spatialBlend = 1f;
        source.minDistance = 4f;
        source.maxDistance = maxDistance;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.Play();

        Object.Destroy(go, clip.length + 0.3f);
    }

    // ================================================================ helpers

    static AudioClip Make(string name, float[] data, int rate)
    {
        AudioClip clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // 0 outside [from, to], a smooth bump inside.
    static float Bump(float t, float from, float to)
    {
        if (t < from || t > to) return 0f;
        return Mathf.Sin(Mathf.PI * (t - from) / (to - from));
    }

    // Makes a loop without a click: the last 'fade' samples are blended into the first ones.
    static float[] CrossfadeLoop(float[] raw, int count, int fade)
    {
        float[] data = new float[count];
        for (int i = 0; i < count; i++) data[i] = raw[i];

        for (int i = 0; i < fade; i++)
        {
            float w = i / (float)fade;
            data[i] = raw[i] * w + raw[count + i] * (1f - w);
        }

        return data;
    }
}
