using UnityEngine;

// Adds the "real flashlight" feel on top of the existing Spot Light of the player:
//   * a warm colour and a very subtle breathing of the intensity (no strobing),
//   * a soft hand sway, so the beam never looks frozen,
//   * a translucent cone that makes the beam visible in the air,
//   * floating dust motes that only exist while the light is on.
//
// It does not create a second Light: the Spot Light used by MonsterSenses and FlashlightController
// keeps working exactly as before. Everything is generated at runtime, so no extra assets are
// needed, and every value can be tuned in the Inspector.
[RequireComponent(typeof(Light))]
public class FlashlightBeam : MonoBehaviour
{
    [Header("Light")]
    [Tooltip("Tint the Spot Light with a warm torch colour.")]
    public bool applyWarmColor = true;
    public Color warmColor = new Color(1f, 0.89f, 0.74f, 1f);
    [Tooltip("How much the intensity breathes. Keep it small (0.03 - 0.08).")]
    [Range(0f, 0.4f)] public float intensityBreathing = 0.055f;
    public float breathingSpeed = 0.55f;

    [Header("Hand sway")]
    public bool sway = true;
    [Tooltip("Maximum angle of the hand movement, in degrees.")]
    [Range(0f, 3f)] public float swayAngle = 0.85f;
    public float swaySpeed = 0.38f;

    [Header("Visible beam")]
    public bool showBeam = true;
    [Tooltip("Opacity of the cone. 0.06 - 0.14 looks like night air.")]
    [Range(0f, 0.4f)] public float beamAlpha = 0.10f;
    [Tooltip("Length of the visible cone in metres.")]
    public float beamLength = 5.5f;
    [Tooltip("Cone width relative to the Spot Light angle (1 = same width).")]
    [Range(0.3f, 1f)] public float beamWidth = 0.95f;
    [Tooltip("Higher values fade the far end of the beam faster.")]
    public float beamFadePower = 1.7f;

    [Header("Dust in the beam")]
    public bool showDust = true;
    [Tooltip("Particles per second while the light is on.")]
    public int dustRate = 16;
    public float dustLifetime = 5f;
    public float dustSize = 0.035f;
    [Range(0f, 1f)] public float dustAlpha = 0.55f;

    [Header("First person")]
    [Tooltip("Hide the visible cone when the first person camera is active: seen from inside, " +
             "the cone would cover the whole screen. The real Spot Light keeps working.")]
    public bool hideBeamInFirstPerson = true;

    Light spot;
    float baseIntensity;
    Quaternion baseRotation;

    Renderer beamRenderer;
    Material beamMaterial;
    Texture2D beamTexture;

    ParticleSystem dust;
    ParticleSystemRenderer dustRenderer;
    Transform dustTransform;
    Material dustMaterial;
    Texture2D dustTexture;

    CameraViewSwitch viewSwitch;
    float nextViewSearch;
    bool built;

    // ================================================================ UNITY

    void Awake()
    {
        spot = GetComponent<Light>();
        if (spot == null) spot = GetComponentInChildren<Light>();

        if (spot == null || spot.type != LightType.Spot)
        {
            enabled = false;
            return;
        }

        baseIntensity = spot.intensity;
        baseRotation = transform.localRotation;

        if (applyWarmColor)
        {
            spot.color = warmColor;
        }

        BuildBeam();
        BuildDust();
        built = true;

        if (beamRenderer != null) beamRenderer.enabled = false;
    }

    void Update()
    {
        if (!built) return;

        bool on = spot != null && spot.enabled;
        bool firstPerson = hideBeamInFirstPerson && InFirstPerson();

        bool showCone = on && showBeam && !firstPerson;
        if (beamRenderer != null && beamRenderer.enabled != showCone)
        {
            beamRenderer.enabled = showCone;
        }

        if (dust != null)
        {
            ParticleSystem.EmissionModule emission = dust.emission;
            emission.enabled = on && showDust;
        }

        if (!on) return;

        float time = Time.time;

        // Very slow intensity breathing, plus a tiny faster wobble. No random flicker.
        float breathe = Mathf.PerlinNoise(time * breathingSpeed, 0.37f) - 0.5f;
        float wobble = Mathf.PerlinNoise(time * (breathingSpeed * 3.1f), 4.71f) - 0.5f;
        spot.intensity = baseIntensity * (1f + breathe * 2f * intensityBreathing +
                                         wobble * intensityBreathing * 0.6f);

        if (sway)
        {
            float yaw = (Mathf.PerlinNoise(time * swaySpeed, 0.13f) - 0.5f) * 2f * swayAngle;
            float pitch = (Mathf.PerlinNoise(0.71f, time * swaySpeed) - 0.5f) * 2f * swayAngle * 0.6f;
            transform.localRotation = baseRotation * Quaternion.Euler(pitch, yaw, 0f);
        }

        if (beamRenderer != null && beamMaterial != null)
        {
            float pulse = 0.92f + 0.08f * Mathf.PerlinNoise(time * 0.7f, 9.13f);
            Color tint = warmColor;
            tint.a = beamAlpha * pulse;
            beamMaterial.SetColor("_Color", tint);
        }
    }

    void OnDestroy()
    {
        if (beamMaterial != null) Destroy(beamMaterial);
        if (beamTexture != null) Destroy(beamTexture);
        if (dustMaterial != null) Destroy(dustMaterial);
        if (dustTexture != null) Destroy(dustTexture);
        if (dust != null) Destroy(dust.gameObject);
    }

    // The dust lives at the scene root so the first person view (which hides every renderer of the
    // player) still shows the motes crossing the beam.
    void LateUpdate()
    {
        if (dustTransform == null || spot == null) return;
        dustTransform.SetPositionAndRotation(spot.transform.position, spot.transform.rotation);
    }

    // The camera script is added to Main Camera after the scene loads, so it is searched for a
    // short while instead of only once in Awake.
    bool InFirstPerson()
    {
        if (viewSwitch == null)
        {
            if (Time.time < nextViewSearch) return false;
            nextViewSearch = Time.time + 0.5f;
            viewSwitch = FindFirstObjectByType<CameraViewSwitch>();
            if (viewSwitch == null) return false;
        }

        return viewSwitch.IsFirstPerson;
    }

    // ================================================================ BEAM

    void BuildBeam()
    {
        if (!showBeam) return;

        Shader shader = BeamShader();
        if (shader == null) return;

        beamTexture = BeamGradient(beamFadePower);
        beamMaterial = new Material(shader);
        beamMaterial.name = "FlashlightBeam (runtime)";
        beamMaterial.SetTexture("_MainTex", beamTexture);
        beamMaterial.SetColor("_Color", new Color(warmColor.r, warmColor.g, warmColor.b, 0f));

        GameObject coneObject = new GameObject("BeamCone");
        coneObject.transform.SetParent(transform, false);
        coneObject.transform.localPosition = Vector3.zero;
        coneObject.transform.localRotation = Quaternion.identity;

        MeshFilter filter = coneObject.AddComponent<MeshFilter>();
        filter.sharedMesh = BuildConeMesh(beamLength,
            Mathf.Tan(spot.spotAngle * 0.5f * Mathf.Deg2Rad) * beamLength * beamWidth);

        MeshRenderer renderer = coneObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = beamMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

        beamRenderer = renderer;
    }

    static Mesh BuildConeMesh(float length, float radius)
    {
        const int segments = 22;
        const float start = 0.18f;

        Vector3[] vertices = new Vector3[segments + 1];
        Vector2[] uvs = new Vector2[vertices.Length];
        Color32[] colors = new Color32[vertices.Length];
        int[] triangles = new int[segments * 3];

        vertices[0] = new Vector3(0f, 0f, start);
        uvs[0] = new Vector2(0.5f, 0f);
        colors[0] = new Color32(255, 255, 255, 255);

        for (int i = 0; i < segments; i++)
        {
            float angle = i / (float)segments * Mathf.PI * 2f;
            vertices[i + 1] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, length);
            uvs[i + 1] = new Vector2(0.5f + Mathf.Cos(angle) * 0.5f, 1f);
            colors[i + 1] = new Color32(255, 255, 255, 255);

            int next = (i + 1) % segments + 1;
            int index = i * 3;
            triangles[index] = 0;
            triangles[index + 1] = next;
            triangles[index + 2] = i + 1;
        }

        Mesh mesh = new Mesh();
        mesh.name = "FlashlightBeamCone";
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.colors32 = colors;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    // White texture that fades from the lens to the far end.
    static Texture2D BeamGradient(float fadePower)
    {
        const int height = 128;
        Texture2D texture = new Texture2D(4, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        texture.name = "FlashlightBeamGradient";

        Color32[] pixels = new Color32[4 * height];
        for (int y = 0; y < height; y++)
        {
            float t = y / (float)(height - 1);
            float alpha = Mathf.Pow(1f - t, Mathf.Max(0.2f, fadePower));
            for (int x = 0; x < 4; x++)
            {
                pixels[y * 4 + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    // ================================================================ DUST

    void BuildDust()
    {
        if (!showDust) return;

        Shader shader = BeamShader();
        if (shader == null) return;

        dustTexture = SoftCircle(64);
        dustMaterial = new Material(shader);
        dustMaterial.name = "FlashlightDust (runtime)";
        dustMaterial.SetTexture("_MainTex", dustTexture);

        GameObject dustObject = new GameObject("FlashlightBeamDust");
        dustObject.transform.SetPositionAndRotation(transform.position, transform.rotation);
        dustTransform = dustObject.transform;

        dust = dustObject.AddComponent<ParticleSystem>();
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = dust.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(dustLifetime * 0.7f, dustLifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
        main.startSize = new ParticleSystem.MinMaxCurve(dustSize * 0.5f, dustSize * 1.5f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(warmColor.r, warmColor.g, warmColor.b, dustAlpha));
        main.maxParticles = 220;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.gravityModifier = 0f;

        ParticleSystem.EmissionModule emission = dust.emission;
        emission.rateOverTime = dustRate;
        emission.enabled = false;

        ParticleSystem.ShapeModule shape = dust.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = spot.spotAngle * 0.45f;
        shape.radius = 0.05f;
        shape.length = 0.05f;
        shape.rotation = Vector3.zero;

        ParticleSystem.ColorOverLifetimeModule fade = dust.colorOverLifetime;
        fade.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.22f),
                new GradientAlphaKey(1f, 0.7f),
                new GradientAlphaKey(0f, 1f)
            });
        fade.color = new ParticleSystem.MinMaxGradient(gradient);

        dust.Play();

        ParticleSystemRenderer renderer = dustObject.GetComponent<ParticleSystemRenderer>();
        if (renderer != null)
        {
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.material = dustMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortMode = ParticleSystemSortMode.None;
            dustRenderer = renderer;
        }
    }

    static Texture2D SoftCircle(int size)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        texture.name = "FlashlightDustCircle";

        Color32[] pixels = new Color32[size * size];
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - distance), 2.2f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    static Shader BeamShader()
    {
        // The shader lives in Assets/Shaders/Resources, so Resources.Load also keeps it in the
        // build; the Shader.Find fallback covers the Editor.
        Shader shader = Resources.Load<Shader>("FlashlightBeam");
        if (shader == null) shader = Shader.Find("Escape/FlashlightBeam");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        return shader;
    }
}
