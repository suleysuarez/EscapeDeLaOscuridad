using UnityEngine;

// Short interface sounds of the menus. They are 2D (they do not come from a point in the world),
// respect the "Efectos y ambiente" volume saved in Options and reuse ProceduralSounds.Click()
// for the confirmations, so the whole game sounds the same. Nothing has to be configured in the
// scene: the MainMenuController binds an AudioSource the first time it builds its UI.
public static class MenuSounds
{
    static AudioSource source;
    static AudioClip hover;

    public static void Bind(AudioSource audioSource)
    {
        source = audioSource;
    }

    // Soft tick when the pointer enters a button.
    public static void Hover()
    {
        AudioSource target = Source();
        if (target == null) return;
        target.PlayOneShot(HoverClip(), 0.28f * AudioSettingsController.SfxScale);
    }

    // Confirmation of any button.
    public static void Click()
    {
        AudioSource target = Source();
        if (target == null) return;
        target.PlayOneShot(ProceduralSounds.Click(), 0.55f * AudioSettingsController.SfxScale);
    }

    // Going back (closing a panel, Escape).
    public static void Back()
    {
        AudioSource target = Source();
        if (target == null) return;
        target.PlayOneShot(ProceduralSounds.Click(), 0.40f * AudioSettingsController.SfxScale);
    }

    static AudioSource Source()
    {
        if (source != null) return source;

        GameObject go = new GameObject("MenuSfx");
        source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 1f;
        return source;
    }

    // A very short, very quiet sine blip (about 60 ms) built by code, with no audio files.
    static AudioClip HoverClip()
    {
        if (hover != null) return hover;

        const int rate = 44100;
        int count = (int)(rate * 0.06f);
        float[] data = new float[count];
        float phase = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;
            float frequency = 1500f - 500f * (t / 0.06f);
            phase += 2f * Mathf.PI * frequency / rate;
            float envelope = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * 55f);
            data[i] = Mathf.Sin(phase) * envelope * 0.5f;
        }

        hover = AudioClip.Create("MenuHover", count, 1, rate, false);
        hover.SetData(data, 0);
        return hover;
    }
}
