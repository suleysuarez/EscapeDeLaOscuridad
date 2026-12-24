using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Brightness of the final image, not of the lights or the materials.
// URP is already the render pipeline of this project, so a global Volume with a ColorAdjustments
// override is the compatible way to do it. 50% means "no change at all" (postExposure = 0), so the
// default look of the house is preserved. The value lives in PlayerPrefs and survives restarts.
public class BrightnessController : MonoBehaviour
{
    public const string PrefKey = "EscapeDeLaOscuridad.Brightness";
    public const int DefaultPercent = 50;

    // Limited on purpose: a very dark or a completely white picture would destroy the horror mood.
    const float MinExposure = -1f;
    const float MaxExposure = 1.5f;

    static BrightnessController instance;

    int percent = DefaultPercent;
    Volume volume;
    VolumeProfile profile;
    ColorAdjustments colorAdjustments;

    public static int CurrentPercent
    {
        get { return instance != null ? instance.percent : PlayerPrefs.GetInt(PrefKey, DefaultPercent); }
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        percent = Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, DefaultPercent), 0, 100);
        Apply(percent);
    }

    void Start()
    {
        // Camera.main is guaranteed to exist by Start, even if this object was baked into the scene.
        Apply(percent);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        if (profile != null) Destroy(profile);
    }

    public void SetPercent(int value)
    {
        percent = Mathf.Clamp(value, 0, 100);
        PlayerPrefs.SetInt(PrefKey, percent);
        PlayerPrefs.Save();
        Apply(percent);
    }

    public static void RestoreDefault()
    {
        if (instance != null)
        {
            instance.SetPercent(DefaultPercent);
            return;
        }

        PlayerPrefs.SetInt(PrefKey, DefaultPercent);
        PlayerPrefs.Save();
    }

    void Apply(int value)
    {
        EnsureVolume();

        if (colorAdjustments != null)
        {
            colorAdjustments.active = true;
            colorAdjustments.postExposure.Override(ExposureFor(value));
        }
    }

    void EnsureVolume()
    {
        if (volume == null)
        {
            GameObject holder = new GameObject("Brightness Volume");
            volume = holder.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1000f;

            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.profile = profile;
            colorAdjustments = profile.Add<ColorAdjustments>(true);
            colorAdjustments.active = true;
        }

        Camera cam = Camera.main;
        if (cam == null) return;

        // Post processing is off in the scene. Turn it on only at runtime so the brightness slider
        // can actually reach the final image; no scene or pipeline asset setting is overwritten.
        UniversalAdditionalCameraData data = cam.GetComponent<UniversalAdditionalCameraData>();
        if (data == null) data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
    }

    static float ExposureFor(int value)
    {
        float p = Mathf.Clamp01(value / 100f);
        return p <= 0.5f
            ? Mathf.Lerp(MinExposure, 0f, p / 0.5f)
            : Mathf.Lerp(0f, MaxExposure, (p - 0.5f) / 0.5f);
    }
}
