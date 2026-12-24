using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// One-time (and safe to repeat) setup of the real flashlight and the night atmosphere in the
// current level. It only adds components and adjusts the existing Spot Light, so the movement,
// the monster AI and every gameplay script stay untouched.
public static class SetupFlashlightAtmosphere
{
    const string MenuPath = "Tools/Escape/Setup Flashlight And Night Atmosphere";

    [MenuItem(MenuPath)]
    public static void Setup()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Setup Flashlight: sal del Play Mode antes de ejecutarlo.");
            return;
        }

        FlashlightController controller =
            Object.FindFirstObjectByType<FlashlightController>(FindObjectsInactive.Include);

        if (controller == null)
        {
            Debug.LogError("Setup Flashlight: no se encontró FlashlightController. Abre Level1_House.");
            return;
        }

        Light spot = controller.GetComponent<Light>();
        if (spot == null) spot = controller.GetComponentInChildren<Light>(true);

        if (spot == null)
        {
            Debug.LogError("Setup Flashlight: el objeto " + controller.name + " no tiene una Light.");
            return;
        }

        Undo.RecordObject(spot, "Setup flashlight light");
        spot.type = LightType.Spot;
        spot.color = new Color(1f, 0.89f, 0.74f, 1f);
        spot.spotAngle = 100f;
        spot.innerSpotAngle = 42f;
        spot.range = Mathf.Max(spot.range, 22f);
        spot.intensity = Mathf.Max(spot.intensity, 4.5f);
        spot.shadows = LightShadows.Hard;
        EditorUtility.SetDirty(spot);

        FlashlightBeam beam = spot.GetComponent<FlashlightBeam>();
        if (beam == null)
        {
            beam = Undo.AddComponent<FlashlightBeam>(spot.gameObject);
            beam.applyWarmColor = true;
            beam.beamAlpha = 0.10f;
            beam.dustRate = 16;
            Debug.Log("Setup Flashlight: FlashlightBeam añadido a " + spot.gameObject.name + ".");
        }
        else
        {
            Debug.Log("Setup Flashlight: FlashlightBeam ya existía, se conservan sus valores.");
        }

        NightAtmosphere atmosphere = Object.FindFirstObjectByType<NightAtmosphere>(FindObjectsInactive.Include);
        if (atmosphere == null)
        {
            GameObject atmosphereObject = new GameObject("NightAtmosphere");
            atmosphere = atmosphereObject.AddComponent<NightAtmosphere>();
            Undo.RegisterCreatedObjectUndo(atmosphereObject, "Create NightAtmosphere");
            Debug.Log("Setup Flashlight: objeto NightAtmosphere creado con niebla suave.");
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        Debug.Log("Setup Flashlight listo. Guarda la escena (Ctrl+S) y prueba en Play Mode: " +
                  "linterna con F, haz visible y polvo. Ajusta intensidad y velocidad en el " +
                  "Inspector de FlashlightBeam y de NightAtmosphere.");
    }
}
