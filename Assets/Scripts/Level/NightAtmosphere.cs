using UnityEngine;

// Gentle night fog for the levels. URP supports the fog settings of the scene, so it is enough to
// enable them from here: the density breathes very slowly, which makes the air feel alive without
// adding a single extra draw call or particle.
//
// It is a scene-level effect: the main menu has its own fog (drawn in the UI) and is not affected.
public class NightAtmosphere : MonoBehaviour
{
    [Header("Fog")]
    public bool enableFog = true;
    public Color fogColor = new Color(0.055f, 0.075f, 0.115f, 1f);
    [Tooltip("Base density. 0.012 - 0.022 is a subtle night haze.")]
    [Range(0f, 0.06f)] public float fogDensity = 0.016f;
    [Tooltip("How much the density changes over time (0.1 = 10%).")]
    [Range(0f, 0.6f)] public float densityVariation = 0.14f;
    public float variationSpeed = 0.06f;

    float time;

    void OnEnable()
    {
        Apply();
    }

    void Update()
    {
        if (!enableFog) return;

        time += Time.deltaTime;
        float noise = Mathf.PerlinNoise(time * variationSpeed, 0.6f) - 0.5f;
        RenderSettings.fogDensity = Mathf.Max(0f, fogDensity * (1f + noise * 2f * densityVariation));
    }

    public void Apply()
    {
        RenderSettings.fog = enableFog;
        if (!enableFog) return;

        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogDensity = fogDensity;
    }

    // Restores a clear scene if the level is left from the Editor.
    void OnDisable()
    {
        RenderSettings.fog = false;
    }
}
