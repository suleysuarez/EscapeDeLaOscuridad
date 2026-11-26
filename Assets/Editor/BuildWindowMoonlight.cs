using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Adds cold moonlight coming in through every "Window" of the house: a dim blue spot light
// (no shadows, cheap for the integrated GPU) pointing from the glass into the room and a bit
// downwards, and a clear blue glow on the glass itself so the windows can be seen at night.
// It also adds two windows to the living room (the room where the player starts) by copying an
// existing window.
// Windows face -Z in their own space (the room side), see BuildLevel1Decor.
// Run it from the menu: Tools > Escape > Build Window Moonlight.
// Safe to run more than once: it rebuilds only the "Moonlight" child of each window.
// If you rebuild the decor, run it again afterwards.
public static class BuildWindowMoonlight
{
    const string WindowName = "Window";
    const string LightName = "Moonlight";
    const string GlassMaterial = "Assets/Materials/Mat_DirtyWindow.mat";

    // Extra windows on the north wall of the living room (local position inside the Windows group).
    static readonly Vector3[] ExtraWindows =
    {
        new Vector3(-3.4f, 1.7f, 5.82f),
        new Vector3(-10.6f, 1.7f, 5.82f)
    };

    static readonly Color MoonColor = new Color(0.5f, 0.65f, 1f);
    const float Intensity = 2.5f;
    const float RangeInWorldUnits = 14f; // final units; the house is scaled x2 so rooms are big
    const float SpotAngle = 85f;
    const float TiltDown = 25f;

    [MenuItem("Tools/Escape/Build Window Moonlight")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de crear la luz de luna.", "OK");
            return;
        }

        int count = 0;
        UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();

        int added = AddExtraWindows();

        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
        {
            if (t.name != WindowName) continue;

            Transform old = t.Find(LightName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            GameObject go = new GameObject(LightName);
            go.transform.SetParent(t, false);
            go.transform.localPosition = new Vector3(0f, 0f, -0.35f);        // just inside the room
            go.transform.localRotation = Quaternion.Euler(TiltDown, 180f, 0f); // towards -Z, a bit downwards

            Light light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = MoonColor;
            light.intensity = Intensity;
            light.spotAngle = SpotAngle;
            light.innerSpotAngle = 35f;
            light.shadows = LightShadows.None;

            // Light range is in final world units and ignores the parent's scale.
            light.range = RangeInWorldUnits;

            count++;
        }

        if (count == 0)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "No encontré ventanas ('Window'). ¿Está construida la decoración?", "OK");
            return;
        }

        // A little more glow on the glass so the windows read as lit from outside.
        Material glass = AssetDatabase.LoadAssetAtPath<Material>(GlassMaterial);
        if (glass != null)
        {
            glass.EnableKeyword("_EMISSION");
            glass.SetColor("_EmissionColor", new Color(0.22f, 0.35f, 0.65f));
            EditorUtility.SetDirty(glass);
            AssetDatabase.SaveAssets();
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Moonlight on " + count + " windows (" + added + " new living room windows). Save the scene with Ctrl+S.");
    }

    // Copies an existing window to each ExtraWindows position that has no window yet.
    static int AddExtraWindows()
    {
        Transform source = null;
        System.Collections.Generic.List<Transform> windows = new System.Collections.Generic.List<Transform>();

        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
        {
            if (t.name != WindowName) continue;
            windows.Add(t);
            if (source == null) source = t;
        }

        if (source == null) return 0;

        int added = 0;

        foreach (Vector3 position in ExtraWindows)
        {
            bool exists = false;
            foreach (Transform w in windows)
            {
                if ((w.localPosition - position).sqrMagnitude < 0.01f) { exists = true; break; }
            }
            if (exists) continue;

            GameObject copy = Object.Instantiate(source.gameObject, source.parent);
            copy.name = WindowName;
            copy.SetActive(true);
            copy.transform.localPosition = position;
            copy.transform.localRotation = Quaternion.identity; // faces -Z: the room side of a north wall
            Undo.RegisterCreatedObjectUndo(copy, "Add living room window");
            added++;
        }

        return added;
    }
}
