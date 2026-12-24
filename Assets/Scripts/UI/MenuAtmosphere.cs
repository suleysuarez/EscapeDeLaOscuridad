using UnityEngine;
using UnityEngine.UI;

// Generates and animates the subtle atmosphere of the main menu: a soft dark gradient on the
// right (behind the buttons, so they stay readable), two slow banks of mist and a vignette.
// Everything is generated at runtime, so the scene does not depend on extra texture assets and
// the baked UI can never keep an old image.
public class MenuAtmosphere : MonoBehaviour
{
    [Header("Layers (filled by MainMenuBuilder)")]
    public RawImage sideShade;
    public RawImage mistNear;
    public RawImage mistFar;
    public RawImage vignette;

    [Header("Mist")]
    [Range(0f, 0.3f)] public float mistAlpha = 0.09f;
    public float mistSpeed = 0.055f;
    public float mistDrift = 95f;
    [Range(0f, 0.6f)] public float shadeStrength = 0.30f;

    Vector2 nearBase;
    Vector2 farBase;
    Color nearColor;
    Color farColor;
    Color shadeColor;
    bool ready;

    Texture2D texNear;
    Texture2D texFar;
    Texture2D texVignette;
    Texture2D texShade;

    // Start (not Awake) so the builder has already assigned the layers when it runs at runtime.
    void Start()
    {
        Build();
    }

    public void Build()
    {
        if (ready) return;
        if (sideShade == null || mistNear == null || mistFar == null || vignette == null) return;

        texNear = NoiseTexture(17, 256, 128);
        texFar = NoiseTexture(91, 320, 160);
        texVignette = VignetteTexture(256);
        texShade = ShadeTexture(256, shadeStrength);

        mistNear.texture = texNear;
        mistFar.texture = texFar;
        vignette.texture = texVignette;
        sideShade.texture = texShade;

        nearColor = new Color(0.60f, 0.68f, 0.82f, mistAlpha);
        farColor = new Color(0.52f, 0.60f, 0.76f, mistAlpha * 0.75f);
        shadeColor = Color.white;
        mistNear.color = nearColor;
        mistFar.color = farColor;
        sideShade.color = shadeColor;

        nearBase = mistNear.rectTransform.anchoredPosition;
        farBase = mistFar.rectTransform.anchoredPosition;
        ready = true;
    }

    void Update()
    {
        if (!ready) return;

        float t = Time.unscaledTime;

        mistNear.rectTransform.anchoredPosition = nearBase + new Vector2(
            Mathf.Sin(t * mistSpeed) * mistDrift,
            Mathf.Sin(t * mistSpeed * 0.63f) * mistDrift * 0.12f);

        mistFar.rectTransform.anchoredPosition = farBase + new Vector2(
            Mathf.Sin(t * mistSpeed * 0.72f + 2.1f) * mistDrift * 0.65f,
            Mathf.Cos(t * mistSpeed * 0.51f + 1.3f) * mistDrift * 0.08f);

        Color nearNow = nearColor;
        nearNow.a = nearColor.a * (0.86f + 0.14f * Mathf.Sin(t * mistSpeed * 1.7f));
        mistNear.color = nearNow;

        Color farNow = farColor;
        farNow.a = farColor.a * (0.88f + 0.12f * Mathf.Sin(t * mistSpeed * 1.3f + 1.7f));
        mistFar.color = farNow;
    }

    void OnDestroy()
    {
        Destroy(texNear);
        Destroy(texFar);
        Destroy(texVignette);
        Destroy(texShade);
    }

    // ---------------------------------------------------------------- textures

    static Texture2D NoiseTexture(int seed, int width, int height)
    {
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        texture.name = "MenuMist";

        Color32[] pixels = new Color32[width * height];
        float offset = seed * 0.137f;

        for (int y = 0; y < height; y++)
        {
            float fy = y / (float)(height - 1);
            float edgeY = Mathf.SmoothStep(0f, 1f, Mathf.Min(fy, 1f - fy) * 4f);

            for (int x = 0; x < width; x++)
            {
                float fx = x / (float)(width - 1);
                float edgeX = Mathf.SmoothStep(0f, 1f, Mathf.Min(fx, 1f - fx) * 3.2f);

                float n = Mathf.PerlinNoise(offset + fx * 4.5f, offset + fy * 2.6f);
                n = Mathf.Clamp01((n - 0.38f) * 2.1f);
                float alpha = n * edgeX * edgeY;

                pixels[y * width + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    static Texture2D VignetteTexture(int size)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        texture.name = "MenuVignette";

        Color32[] pixels = new Color32[size * size];
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 1.15f, distance)) * 0.80f;
                pixels[y * size + x] = new Color32(0, 0, 0, (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    // Black, transparent on the left and darker on the right.
    static Texture2D ShadeTexture(int width, float strength)
    {
        Texture2D texture = new Texture2D(width, 1, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        texture.name = "MenuSideShade";

        Color32[] pixels = new Color32[width];
        for (int x = 0; x < width; x++)
        {
            float t = x / (float)(width - 1);
            float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.92f, t)) * strength;
            pixels[x] = new Color32(0, 0, 0, (byte)(alpha * 255f));
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
