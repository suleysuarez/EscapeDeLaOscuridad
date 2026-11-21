using UnityEditor;
using UnityEngine;

// Replaces the test cube of "Flashlight_Pickup" with a small low-poly flashlight
// made of cylinders. It keeps the object, its Interactable and its On Interact
// events; only the cube mesh is removed and a "Model" child is added.
// Run it from the menu: Tools > Escape > Build Flashlight Pickup Model.
// Safe to run more than once: it rebuilds only the "Model" child.
public static class BuildFlashlightPickupModel
{
    const string PickupName = "Flashlight_Pickup";
    const string ModelName = "Model";
    const string MaterialsFolder = "Assets/Materials";
    const float ModelScale = 2.5f; // 1 = about 30 cm long

    [MenuItem("Tools/Escape/Build Flashlight Pickup Model")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de construir la linterna.", "OK");
            return;
        }

        // Search by trimmed name among all Interactables (also finds inactive objects
        // and names with stray spaces, e.g. " Flashlight_Pickup").
        GameObject pickup = null;
        foreach (Interactable item in Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (item.gameObject.name.Trim() == PickupName)
            {
                pickup = item.gameObject;
                break;
            }
        }

        if (pickup != null) pickup.name = PickupName;

        if (pickup == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "No encuentro el objeto '" + PickupName + "' en la escena.", "OK");
            return;
        }

        // Remove the test cube's own mesh (keeps the object and its components).
        MeshRenderer oldRenderer = pickup.GetComponent<MeshRenderer>();
        MeshFilter oldFilter = pickup.GetComponent<MeshFilter>();
        if (oldRenderer != null) Object.DestroyImmediate(oldRenderer);
        if (oldFilter != null) Object.DestroyImmediate(oldFilter);

        // Scales the whole pickup (model and collider). Bigger so it is visible from the camera.
        pickup.transform.localScale = Vector3.one * ModelScale;
        pickup.transform.rotation = Quaternion.Euler(0f, 25f, 0f);

        // Collider used by PlayerInteractor: a box around the flashlight.
        BoxCollider box = pickup.GetComponent<BoxCollider>();
        if (box == null) box = pickup.AddComponent<BoxCollider>();
        box.center = new Vector3(0.03f, 0.07f, 0f);
        box.size = new Vector3(0.4f, 0.16f, 0.2f);
        box.isTrigger = false;

        Transform previous = pickup.transform.Find(ModelName);
        if (previous != null) Object.DestroyImmediate(previous.gameObject);

        Material body = FlatMaterial("Mat_Flashlight_Body", new Color(0.18f, 0.18f, 0.2f), 0.5f);
        Material head = FlatMaterial("Mat_Flashlight_Head", new Color(0.75f, 0.6f, 0.12f), 0.4f);
        Material lens = LensMaterial("Mat_Flashlight_Lens");
        Material button = FlatMaterial("Mat_Flashlight_Button", new Color(0.7f, 0.12f, 0.1f), 0.3f);

        Transform model = new GameObject(ModelName).transform;
        model.SetParent(pickup.transform, false);

        // Cylinders lie along X. Y = radius so the flashlight rests on the floor.
        Cylinder(model, "Body", new Vector3(-0.05f, 0.06f, 0f), 0.12f, 0.26f, body);
        Cylinder(model, "Head", new Vector3(0.12f, 0.07f, 0f), 0.17f, 0.09f, head);
        Cylinder(model, "Lens", new Vector3(0.166f, 0.07f, 0f), 0.15f, 0.012f, lens);
        Cylinder(model, "Tail", new Vector3(-0.19f, 0.06f, 0f), 0.13f, 0.03f, head);

        GameObject btn = GameObject.CreatePrimitive(PrimitiveType.Cube);
        btn.name = "Button";
        btn.transform.SetParent(model, false);
        btn.transform.localPosition = new Vector3(-0.05f, 0.125f, 0f);
        btn.transform.localScale = new Vector3(0.04f, 0.02f, 0.03f);
        btn.GetComponent<MeshRenderer>().sharedMaterial = button;
        Object.DestroyImmediate(btn.GetComponent<Collider>());

        // Put it on the floor (y = 0) keeping its x/z.
        Vector3 pos = pickup.transform.position;
        pickup.transform.position = new Vector3(pos.x, 0.02f, pos.z);

        AssetDatabase.SaveAssets();
        Selection.activeGameObject = pickup;
        Debug.Log("Flashlight model built on '" + PickupName + "'. Save the scene with Ctrl+S.");
    }

    static void Cylinder(Transform parent, string name, Vector3 localPosition, float diameter, float length, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.Euler(0f, 0f, 90f); // lie along X
        go.transform.localScale = new Vector3(diameter, length * 0.5f, diameter);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    static Material FlatMaterial(string name, Color color, float smoothness)
    {
        Material mat = LoadOrCreate(name);
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material LensMaterial(string name)
    {
        Material mat = LoadOrCreate(name);
        Color glass = new Color(1f, 0.95f, 0.65f);
        mat.SetColor("_BaseColor", glass);
        mat.SetFloat("_Smoothness", 0.9f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", glass * 0.6f); // faint glow so it can be spotted in the dark
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material LoadOrCreate(string name)
    {
        string path = MaterialsFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        return mat;
    }
}
