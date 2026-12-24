using UnityEngine;
using UnityEngine.UI;

// Makes an Image breathe slowly (the red halo behind the JUGAR button). It uses unscaled time so
// it keeps moving even if Time.timeScale is 0.
public class MenuPulse : MonoBehaviour
{
    public float minAlpha = 0.10f;
    public float maxAlpha = 0.26f;
    [Tooltip("Cycles per second. Small values are a slow, calm pulse.")]
    public float speed = 0.35f;

    Image image;

    void Awake()
    {
        image = GetComponent<Image>();
    }

    void Update()
    {
        if (image == null) return;
        float wave = (Mathf.Sin(Time.unscaledTime * speed * Mathf.PI * 2f) + 1f) * 0.5f;
        Color color = image.color;
        color.a = Mathf.Lerp(minAlpha, maxAlpha, wave);
        image.color = color;
    }
}
