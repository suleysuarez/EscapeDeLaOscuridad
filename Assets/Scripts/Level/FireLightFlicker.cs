using UnityEngine;

// Parpadeo suave de una luz puntual para simular fuego. Barato y sin volumetría,
// apto para gráficos Intel UHD.
public class FireLightFlicker : MonoBehaviour
{
    public float minIntensity = 1f;
    public float maxIntensity = 1.8f;
    public float speed = 3f;

    private Light light;
    private float baseIntensity;

    void Start()
    {
        light = GetComponent<Light>();
        if (light != null) baseIntensity = light.intensity;
    }

    void Update()
    {
        if (light == null) return;

        float t = Mathf.PerlinNoise(Time.time * speed, 0f);
        light.intensity = Mathf.Lerp(minIntensity, maxIntensity, t);
    }
}
