using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Deletes the roof over the entrance of the house ("Porch_Roof"). The house builder no longer
// creates it, so it will not come back when the house is rebuilt.
// Run it from the menu: Tools > Escape > Remove Porch Roof. Safe to run more than once.
public static class RemovePorchRoof
{
    const string RoofName = "Porch_Roof";

    [MenuItem("Tools/Escape/Remove Porch Roof")]
    public static void Remove()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de borrar el techo.", "OK");
            return;
        }

        int removed = 0;

        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t == null || t.name != RoofName) continue;

            UnityEngine.SceneManagement.Scene scene = t.gameObject.scene;
            Undo.DestroyObjectImmediate(t.gameObject);
            EditorSceneManager.MarkSceneDirty(scene);
            removed++;
        }

        Debug.Log(removed > 0
            ? "Porch roof removed (" + removed + "). Save the scene with Ctrl+S."
            : "No '" + RoofName + "' in the scene (already removed).");
    }
}
