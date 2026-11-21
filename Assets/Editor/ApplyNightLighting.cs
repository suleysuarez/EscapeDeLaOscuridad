using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Sets up the dark night look of level 1 (scene-level settings only):
// no skybox, almost black ambient light, a very faint moon, a flashlight that
// casts shadows (so walls block its light) and a small dim halo around the player.
// Run it from the menu: Tools > Escape > Apply Night Lighting.
// It is safe to run more than once.
public static class ApplyNightLighting
{
    const string SceneName = "Level1_House";

    // Tunable values.
    static readonly Color AmbientColor = new Color(0.035f, 0.045f, 0.075f); // lifted a little, see ImproveVisualQuality
    static readonly Color MoonColor = new Color(0.45f, 0.55f, 0.85f);
    const float MoonIntensity = 0.02f;

    static readonly Color HaloColor = new Color(1f, 0.8f, 0.55f);
    const float HaloIntensity = 2.2f;
    const float HaloRange = 7f;

    // Flashlight cone: wide, and tilted down enough to light the floor close to the player.
    const float FlashlightOuterAngle = 95f;
    const float FlashlightInnerAngle = 45f;
    const float FlashlightPitch = 22f;

    // 0 = low (256), 1 = medium (512), 2 = high (1024) shadow map for the flashlight.
    const int FlashlightShadowTier = 1;

    [MenuItem("Tools/Escape/Apply Night Lighting")]
    public static void Apply()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de aplicar la iluminación.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Abre la escena " + SceneName + " antes de aplicar la iluminación.", "OK");
            return;
        }

        // Environment: no skybox, flat, almost black ambient light, no fog.
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = AmbientColor;
        RenderSettings.fog = false;

        // Camera: solid black background.
        GameObject cameraObject = GameObject.Find("Main Camera");
        if (cameraObject != null)
        {
            Camera cam = cameraObject.GetComponent<Camera>();
            Undo.RecordObject(cam, "Night camera");
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
        }

        // Moon: faint, bluish, no shadows.
        GameObject moonObject = GameObject.Find("Directional Light");
        if (moonObject != null)
        {
            Light moon = moonObject.GetComponent<Light>();
            Undo.RecordObject(moon, "Night moon");
            moon.color = MoonColor;
            moon.intensity = MoonIntensity;
            moon.shadows = LightShadows.None;
        }

        // Flashlight: hard shadows with a medium shadow map.
        GameObject flashlightObject = GameObject.Find("Flashlight");
        if (flashlightObject != null)
        {
            Light flashlight = flashlightObject.GetComponent<Light>();
            Undo.RecordObject(flashlight, "Night flashlight");
            flashlight.shadows = LightShadows.Hard;
            flashlight.spotAngle = FlashlightOuterAngle;
            flashlight.innerSpotAngle = FlashlightInnerAngle;
            SetShadowTier(flashlight, FlashlightShadowTier);

            Undo.RecordObject(flashlight.transform, "Night flashlight pitch");
            flashlight.transform.localRotation = Quaternion.Euler(FlashlightPitch, 0f, 0f);
        }

        // Halo: small warm point light that follows the player (no shadows).
        GameObject playerObject = GameObject.Find("Player");
        if (playerObject != null)
        {
            Transform halo = playerObject.transform.Find("Halo");
            if (halo == null)
            {
                GameObject haloObject = new GameObject("Halo");
                Undo.RegisterCreatedObjectUndo(haloObject, "Create halo");
                haloObject.transform.SetParent(playerObject.transform, false);
                haloObject.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                halo = haloObject.transform;
            }

            Light haloLight = halo.GetComponent<Light>();
            if (haloLight == null)
            {
                haloLight = Undo.AddComponent<Light>(halo.gameObject);
            }

            haloLight.type = LightType.Point;
            haloLight.color = HaloColor;
            haloLight.intensity = HaloIntensity;
            haloLight.range = HaloRange;
            haloLight.shadows = LightShadows.None;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Night lighting applied. Save the scene with Ctrl+S.");
    }

    // Sets the per-light shadow map size tier used by URP. It does not change any global setting.
    static void SetShadowTier(Light light, int tier)
    {
        foreach (Component component in light.GetComponents<Component>())
        {
            if (component != null && component.GetType().Name == "UniversalAdditionalLightData")
            {
                SerializedObject data = new SerializedObject(component);
                SerializedProperty property = data.FindProperty("m_AdditionalLightsShadowResolutionTier");

                if (property != null)
                {
                    property.intValue = tier;
                    data.ApplyModifiedProperties();
                }
            }
        }
    }
}
