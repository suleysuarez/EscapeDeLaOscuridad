using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;

// Creates the level 1 key ("Key_Pickup") lying on the study desk, with a low-poly
// model made of simple shapes, an Interactable ("Recoger llave") and its events
// already wired: it hides itself and adds "Llave" to the player's item bar.
// Run it from the menu: Tools > Escape > Build Key Pickup (Study).
// Safe to run more than once: it rebuilds the model and keeps the existing object,
// its position and its events.
public static class BuildKeyPickup
{
    const string PickupName = "Key_Pickup";
    const string ModelName = "Model";
    const string SpotName = "KeySpot_Study";
    const string DeskName = "desk";
    const string ItemName = "Llave";
    const string MaterialsFolder = "Assets/Materials";
    const float PickupScale = 5f; // 1 = about 20 cm long

    [MenuItem("Tools/Escape/Build Key Pickup (Study)")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de crear la llave.", "OK");
            return;
        }

        PlayerItems items = Object.FindFirstObjectByType<PlayerItems>();
        if (items == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "No encuentro PlayerItems en el Player.", "OK");
            return;
        }

        GameObject pickup = GameObject.Find(PickupName);
        bool isNew = pickup == null;

        if (isNew)
        {
            pickup = new GameObject(PickupName);
            pickup.transform.position = FindDeskPosition();
            pickup.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
        }

        pickup.transform.localScale = Vector3.one * PickupScale;

        BoxCollider box = pickup.GetComponent<BoxCollider>();
        if (box == null) box = pickup.AddComponent<BoxCollider>();
        box.center = new Vector3(0.07f, 0.01f, 0f);
        box.size = new Vector3(0.28f, 0.04f, 0.1f);

        Interactable interactable = pickup.GetComponent<Interactable>();
        if (interactable == null) interactable = pickup.AddComponent<Interactable>();
        interactable.promptText = "Recoger llave";

        if (interactable.onInteract.GetPersistentEventCount() == 0)
        {
            UnityEventTools.AddBoolPersistentListener(interactable.onInteract, pickup.SetActive, false);
            UnityEventTools.AddStringPersistentListener(interactable.onInteract, items.Add, ItemName);
        }

        Transform previous = pickup.transform.Find(ModelName);
        if (previous != null) Object.DestroyImmediate(previous.gameObject);

        BuildModel(pickup.transform);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(pickup.scene);
        Selection.activeGameObject = pickup;
        Debug.Log("Key built on the study desk (" + (isNew ? "new" : "updated") + "). "
                  + "Check that PlayerItems > Icons has an entry named '" + ItemName + "'. Save the scene with Ctrl+S.");
    }

    // On the desk top: x/z of the KeySpot_Study marker, height of the desk's top surface.
    static Vector3 FindDeskPosition()
    {
        GameObject spot = FindByName(SpotName);
        Vector3 position = spot != null ? spot.transform.position : new Vector3(0f, 1.6f, 0f);

        GameObject desk = FindByName(DeskName);
        if (desk != null)
        {
            Renderer[] renderers = desk.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
                position.y = bounds.max.y + 0.01f;
            }
        }

        return position;
    }

    static GameObject FindByName(string name)
    {
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.name == name) return t.gameObject;
        }
        return null;
    }

    // Key lying flat, along X: ring on the left, shaft and two teeth to the right.
    static void BuildModel(Transform pickup)
    {
        Material gold = Material_("Mat_Key_Gold", new Color(0.85f, 0.65f, 0.15f), 0.7f, 0.25f);

        Transform model = new GameObject(ModelName).transform;
        model.SetParent(pickup, false);

        // Ring: gold disc with a smaller dark disc on top to look like a hole.
        Part(model, PrimitiveType.Cylinder, "Ring", new Vector3(-0.02f, 0.006f, 0f), new Vector3(0.08f, 0.006f, 0.08f), gold);
        Part(model, PrimitiveType.Cylinder, "RingHole", new Vector3(-0.02f, 0.0125f, 0f), new Vector3(0.04f, 0.0015f, 0.04f),
             Material_("Mat_Key_Hole", new Color(0.05f, 0.04f, 0.03f), 0.1f, 0f));

        // Shaft and teeth.
        Part(model, PrimitiveType.Cube, "Shaft", new Vector3(0.09f, 0.006f, 0f), new Vector3(0.14f, 0.012f, 0.018f), gold);
        Part(model, PrimitiveType.Cube, "Tooth1", new Vector3(0.135f, 0.006f, -0.017f), new Vector3(0.018f, 0.012f, 0.025f), gold);
        Part(model, PrimitiveType.Cube, "Tooth2", new Vector3(0.105f, 0.006f, -0.014f), new Vector3(0.014f, 0.012f, 0.02f), gold);
    }

    static void Part(Transform parent, PrimitiveType type, string name, Vector3 localPosition, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    // Faint emission on the gold so it can be spotted in the dark.
    static Material Material_(string name, Color color, float smoothness, float glow)
    {
        string path = MaterialsFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);

        if (glow > 0f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * glow);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }
}
