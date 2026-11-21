using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;

// Stage 6 of the monster: hiding places and capture.
//   1. Every "HideSpot*" object of the house (3 wardrobes and the shower) becomes a hiding place: it gets a
//      collider if it has none, an Interactable ("Esconderse"), a HidingSpot and its doors animated (OpenablePart).
//   2. A "GameFlow" object with the CaptureSequence (jumpscare, "¡TE ATRAPÓ!" screen and the retry button).
//   3. The current scene is added to the Build Settings if it is not there yet. This is a project setting: it is
//      needed so that "Reintentar" can reload the level, and it is also needed to build the game later.
// Run it from the menu: Tools > Escape > Setup Hiding And Capture. Safe to run more than once.
public static class SetupHidingAndCapture
{
    [MenuItem("Tools/Escape/Setup Hiding And Capture")]
    public static void Setup()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de configurar los escondites.", "OK");
            return;
        }

        // ---- 1. Hiding places ----
        List<string> names = new List<string>();

        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
        {
            if (!t.name.StartsWith("HideSpot")) continue;

            GameObject spot = t.gameObject;
            if (spot.GetComponentInChildren<Collider>() == null) AddBoxCollider(spot);

            Interactable interactable = spot.GetComponent<Interactable>();
            if (interactable == null) interactable = Undo.AddComponent<Interactable>(spot);
            interactable.promptText = "Esconderse";

            HidingSpot hiding = spot.GetComponent<HidingSpot>();
            if (hiding == null) hiding = Undo.AddComponent<HidingSpot>(spot);

            // The doors of the model ("doorLeft", "doorRight"...) open and close around the player.
            foreach (Transform child in spot.GetComponentsInChildren<Transform>(true))
            {
                if (child == spot.transform) continue;
                if (!child.name.ToLowerInvariant().StartsWith("door")) continue;
                if (child.GetComponentInChildren<Renderer>() == null) continue;

                OpenablePart part = child.GetComponent<OpenablePart>();
                if (part == null) part = Undo.AddComponent<OpenablePart>(child.gameObject);
                part.kind = OpenablePart.Kind.Door;
                EditorUtility.SetDirty(part);
            }

            if (interactable.onInteract.GetPersistentEventCount() == 0)
            {
                UnityEventTools.AddPersistentListener(interactable.onInteract, hiding.Toggle);
            }

            EditorUtility.SetDirty(interactable);
            EditorUtility.SetDirty(hiding);
            names.Add(spot.name);
        }

        // ---- 2. The capture sequence ----
        CaptureSequence capture = Object.FindFirstObjectByType<CaptureSequence>();
        if (capture == null)
        {
            GameObject flow = new GameObject("GameFlow");
            Undo.RegisterCreatedObjectUndo(flow, "Create GameFlow");
            capture = flow.AddComponent<CaptureSequence>();
        }

        // ---- 3. Build Settings ----
        string scenePath = EditorSceneManager.GetActiveScene().path;
        string buildNote = "";

        if (!string.IsNullOrEmpty(scenePath))
        {
            bool inBuild = false;
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            {
                if (s.path == scenePath) { inBuild = true; break; }
            }

            if (!inBuild)
            {
                List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
                scenes.Add(new EditorBuildSettingsScene(scenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
                buildNote = " The scene " + scenePath + " was added to the Build Settings.";
            }
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = capture.gameObject;

        string message = "Hiding places: " + names.Count + " (" + string.Join(", ", names) + "). "
                         + "CaptureSequence on '" + capture.gameObject.name + "'." + buildNote;
        Debug.Log(message + " Save the scene with Ctrl+S.");
        EditorUtility.DisplayDialog("Escape de la oscuridad",
            names.Count + " escondites listos y pantalla de captura creada." + (buildNote != "" ? "\nLa escena se añadió a Build Settings (hace falta para Reintentar)." : "")
            + "\n\nGuarda la escena con Ctrl+S.", "OK");
    }

    // A box around all the renderers, in the object's own space.
    static void AddBoxCollider(GameObject target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds local = new Bounds();
        bool first = true;

        foreach (Renderer r in renderers)
        {
            MeshFilter filter = r.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;

            Bounds b = filter.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3(
                    (i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 point = target.transform.InverseTransformPoint(r.transform.TransformPoint(corner));

                if (first) { local = new Bounds(point, Vector3.zero); first = false; }
                else local.Encapsulate(point);
            }
        }

        if (first) return;

        BoxCollider box = Undo.AddComponent<BoxCollider>(target);
        box.center = local.center;
        box.size = local.size;
    }
}
