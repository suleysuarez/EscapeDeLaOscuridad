using UnityEngine;

// Luz de advertencia roja parpadeante para la torre de comunicaciones.
// Simula una baliza de torre que parpadea para ser visible desde lejos.
public class TowerWarningLight : MonoBehaviour
{
    [Tooltip("Intensidad mínima del parpadeo.")]
    public float minIntensity = 0.5f;

    [Tooltip("Intensidad máxima del parpadeo.")]
    public float maxIntensity = 3f;

    [Tooltip("Velocidad del parpadeo.")]
    public float speed = 2f;

    [Tooltip("Color de la luz.")]
    public Color lightColor = new Color(1f, 0.1f, 0.1f);

    private Light light;
    private float baseIntensity;

    void Start()
    {
        light = GetComponent<Light>();
        if (light != null)
        {
            light.color = lightColor;
            baseIntensity = light.intensity;
        }
    }

    void Update()
    {
        if (light == null) return;

        // Parpadeo sinusoidal suave.
        float t = Mathf.PingPong(Time.time * speed, 1f);
        light.intensity = Mathf.Lerp(minIntensity, maxIntensity, t);
    }
}
