using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Configura el arbusto exacto Bush04 (dentro de Forest/Trees o Forest/Bushes) como escondite del Nivel 2.
// Menú: Tools > Escape > Setup Bush04 Hiding Spot
public static class SetupBush04Hiding
{
    [MenuItem("Tools/Escape/Setup Bush04 Hiding Spot")]
    public static void Setup()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de configurar Bush04.", "OK");
            return;
        }

        GameObject forest = GameObject.Find("Forest");
        if (forest == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "No se encontró el objeto raíz 'Forest' en la escena.", "OK");
            return;
        }

        GameObject bush04 = FindBush04(forest.transform);
        if (bush04 == null)
        {
            EditorUtility.DisplayDialog(
                "Escape de la oscuridad",
                "No se encontró 'Bush04' dentro de Forest/Trees ni Forest/Bushes.\nAsegúrate de que el GameObject se llame 'Bush04' (o 'P_Bush04').",
                "OK");
            return;
        }

        // 1. Eliminar colliders sólidos de hojas/ramas que puedan bloquear al jugador al acercarse.
        foreach (Collider col in bush04.GetComponentsInChildren<Collider>(true))
        {
            if (col.gameObject == bush04 && col is BoxCollider && col.isTrigger) continue;
            Object.DestroyImmediate(col);
        }

        // 2. Configurar un BoxCollider Trigger alrededor del arbusto para detectar proximidad.
        bush04.transform.localPosition = new Vector3(bush04.transform.localPosition.x, 0f,
            bush04.transform.localPosition.z);
        bush04.transform.localScale = Vector3.one * 6f;
        BoxCollider trigger = bush04.GetComponent<BoxCollider>();
        if (trigger == null) trigger = bush04.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.167f, 0f);
        trigger.size = new Vector3(0.47f, 0.4f, 0.47f);

        // 3. Configurar Interactable y SimpleHidingSpot.
        Interactable interactable = bush04.GetComponent<Interactable>();
        if (interactable == null) interactable = bush04.AddComponent<Interactable>();
        interactable.promptText = "Esconderse";

        SimpleHidingSpot hiding = bush04.GetComponent<SimpleHidingSpot>();
        if (hiding == null) hiding = bush04.AddComponent<SimpleHidingSpot>();
        hiding.promptEnter = "Esconderse";
        hiding.promptExit = "Salir del escondite";

        EditorUtility.SetDirty(bush04);
        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Selection.activeGameObject = bush04;
        string msg = "Escondite configurado en: " + GetPath(bush04.transform) + "\nEscena guardada.";
        Debug.Log("[SetupBush04Hiding] " + msg);
        EditorUtility.DisplayDialog("Escape de la oscuridad", msg, "OK");
    }

    static GameObject FindBush04(Transform forest)
    {
        Transform trees = forest.Find("Trees");
        GameObject found = SearchInParent(trees);
        if (found != null) return found;

        Transform bushes = forest.Find("Bushes");
        found = SearchInParent(bushes);
        if (found != null) return found;

        return SearchInParent(forest);
    }

    static GameObject SearchInParent(Transform parent)
    {
        if (parent == null) return null;

        // Prioridad 1: coincidencia exacta "Bush04" o "P_Bush04".
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == "Bush04" || child.name == "P_Bush04")
                return child.gameObject;
        }

        // Prioridad 2: nombre que empiece por Bush04 / P_Bush04 (pero no los LOD hijos).
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if ((child.name.StartsWith("Bush04") || child.name.StartsWith("P_Bush04")) && !child.name.Contains("_LOD"))
                return child.gameObject;
        }

        return null;
    }

    static string GetPath(Transform t)
    {
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }
}
