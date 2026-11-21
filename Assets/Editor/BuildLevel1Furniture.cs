using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Places the furniture of the living room and the dining room / kitchen of level 1
// using the free Kenney Furniture Kit models (CC0) in Assets/Models/Furniture.
// Run it from the menu: Tools > Escape > Build Furniture - Living Room and Kitchen.
// It is safe to run more than once: it only rebuilds the two groups it owns
// ("LivingRoom" and "KitchenDining") inside the "Furniture" object.
//
// House reference (x to the right, z to the back, the player starts at 0,0):
//   Living room    x -12..6,  z -6..8
//   Dining/kitchen x 6..24,   z -6..8 (opening to the living room at x = 6, z -2..4)
// A clear strip x -2..2 is kept from the entrance to the hallway opening.
public static class BuildLevel1Furniture
{
    const string SceneName = "Level1_House";
    const string RootName = "Furniture";
    const string ModelsFolder = "Assets/Models/Furniture";

    // The Kenney models are about 4 times bigger than the game world.
    const float ModelScale = 0.24f;

    // Extra rotation for all models. The Kenney models face +Z at yaw 0; if the
    // furniture looks turned the wrong way, change this to 90, 180 or -90.
    const float ModelFrontYaw = 0f;

    static int missingModels;

    [MenuItem("Tools/Escape/Build Furniture - Living Room and Kitchen")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de construir los muebles.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Abre la escena " + SceneName + " antes de construir los muebles.", "OK");
            return;
        }

        missingModels = 0;

        GameObject root = GameObject.Find(RootName);
        if (root == null)
        {
            root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build furniture");
        }

        Transform living = RebuildGroup(root.transform, "LivingRoom");
        Transform kitchen = RebuildGroup(root.transform, "KitchenDining");

        BuildLivingRoom(living);
        BuildKitchenDining(kitchen);

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;

        Debug.Log("Furniture built: living room (" + living.childCount + " pieces) and kitchen/dining ("
                  + kitchen.childCount + " pieces). Missing models: " + missingModels
                  + ". Save the scene with Ctrl+S.");
    }

    // ---------- Living room ----------

    static void BuildLivingRoom(Transform group)
    {
        // Rug and coffee table in front of the sofa.
        Model(group, "rugRectangle", new Vector3(-6.8f, 0f, 1f), 90f, false);
        Model(group, "tableCoffee", new Vector3(-6.8f, 0f, 1f), 90f);
        Model(group, "books", new Vector3(-6.8f, 0.55f, 1f), 20f, false);

        // Sofa facing the TV (west), with a floor lamp and a side table at its ends.
        Model(group, "loungeSofa", new Vector3(-4.6f, 0f, 1f), -90f, true, true);
        Model(group, "lampRoundFloor", new Vector3(-4.6f, 0f, -0.8f), 0f, false);
        Model(group, "sideTable", new Vector3(-4.6f, 0f, 3.1f), -90f);
        Model(group, "lampRoundTable", new Vector3(-4.6f, 0.92f, 3.1f), 0f, false);

        // TV cabinet and TV against the west wall.
        Model(group, "cabinetTelevision", new Vector3(-11.55f, 0f, 1f), 90f);
        Model(group, "televisionModern", new Vector3(-11.55f, 0.74f, 1f), 90f, false, true);

        // Armchair looking at the coffee table.
        Model(group, "loungeChair", new Vector3(-8.4f, 0f, 5f), 156f, true, true);

        // Two bookcases against the north wall.
        Model(group, "bookcaseOpen", new Vector3(-9.9f, 0f, 7.55f), 180f);
        Model(group, "bookcaseOpen", new Vector3(-8.7f, 0f, 7.55f), 180f);

        // Plants.
        Model(group, "plantSmall1", new Vector3(-11.3f, 0f, -5.3f), 0f, true, true);
        Model(group, "pottedPlant", new Vector3(-11.4f, 0f, 3.3f), 0f);

        // Entrance: doormat and two side tables with decoration (near the camera, so they can hide).
        Model(group, "rugDoormat", new Vector3(0f, 0f, -5.3f), 0f, false);
        Model(group, "sideTable", new Vector3(-4.2f, 0f, -5.55f), 0f, true, true);
        Model(group, "plantSmall2", new Vector3(-4.6f, 0.92f, -5.55f), 0f, false);
        Model(group, "sideTable", new Vector3(4.5f, 0f, -5.55f), 0f, true, true);
        Model(group, "lampRoundTable", new Vector3(4.5f, 0.92f, -5.55f), 0f, false);
    }

    // ---------- Dining room and kitchen ----------

    static void BuildKitchenDining(Transform group)
    {
        // Counter run along the north wall (the modules face the room, i.e. -z).
        string[] modules =
        {
            "kitchenSink", "kitchenCabinet", "kitchenCabinet", "kitchenStove",
            "kitchenCabinetDrawer", "kitchenCabinet", "kitchenCabinetDrawer"
        };

        const float startX = 8.6f;
        const float moduleWidth = 1.03f;
        const float counterZ = 7.31f;

        for (int i = 0; i < modules.Length; i++)
        {
            float x = startX + moduleWidth * (i + 0.5f);
            Model(group, modules[i], new Vector3(x, 0f, counterZ), 180f);
        }

        // Appliances on the counter.
        Model(group, "kitchenCoffeeMachine", new Vector3(11.175f, 1.08f, 7.3f), 180f, false);
        Model(group, "kitchenMicrowave", new Vector3(14.265f, 1.08f, 7.3f), 180f, false);
        Model(group, "toaster", new Vector3(15.3f, 1.08f, 7.3f), 180f, false);

        // Hood above the stove and upper cabinets on the wall.
        Model(group, "hoodModern", new Vector3(12.205f, 1.95f, 7.51f), 180f, false);
        foreach (int index in new[] { 1, 2, 4, 5, 6 })
        {
            float x = startX + moduleWidth * (index + 0.5f);
            Model(group, "kitchenCabinetUpper", new Vector3(x, 1.95f, 7.585f), 180f, false);
        }

        // Fridge at the end of the counter.
        Model(group, "kitchenFridgeLarge", new Vector3(16.6f, 0f, 7.365f), 180f);

        // Dining table with six chairs and a rug.
        Model(group, "rugRectangle", new Vector3(15f, 0f, 1.5f), 0f, false);
        Model(group, "table", new Vector3(15f, 0f, 1.5f), 0f);

        Model(group, "chair", new Vector3(14.35f, 0f, 0.62f), 0f);
        Model(group, "chair", new Vector3(15.65f, 0f, 0.62f), 0f);
        Model(group, "chair", new Vector3(14.35f, 0f, 2.38f), 180f);
        Model(group, "chair", new Vector3(15.65f, 0f, 2.38f), 180f);
        Model(group, "chair", new Vector3(13.7f, 0f, 1.5f), 90f);
        Model(group, "chair", new Vector3(16.3f, 0f, 1.5f), -90f);

        // Sideboard against the south wall, with a lamp and a plant (near the camera, so it can hide).
        Model(group, "cabinetTelevision", new Vector3(18.5f, 0f, -5.55f), 0f, true, true);
        Model(group, "lampRoundTable", new Vector3(18f, 0.74f, -5.55f), 0f, false);
        Model(group, "plantSmall2", new Vector3(19.2f, 0.74f, -5.55f), 0f, false);

        // East wall: a bookcase and a side table with a plant.
        Model(group, "bookcaseOpen", new Vector3(23.55f, 0f, 2.5f), -90f);
        Model(group, "sideTable", new Vector3(23.55f, 0f, -2f), -90f);
        Model(group, "pottedPlant", new Vector3(23.55f, 0.92f, -2f), 0f, false);
    }

    // ---------- Helpers ----------

    static Transform RebuildGroup(Transform root, string name)
    {
        Transform existing = root.Find(name);
        if (existing != null)
        {
            Undo.DestroyObjectImmediate(existing.gameObject);
        }

        GameObject group = new GameObject(name);
        group.transform.SetParent(root, false);
        return group.transform;
    }

    // Places one model. 'position' is the point on the floor (or on a surface) where the
    // center of the model's footprint goes. The model is scaled, centered and rested on
    // that point, and 'yaw' rotates it around the vertical axis (0 = front towards +z).
    static Transform Model(Transform parent, string modelName, Vector3 position, float yaw = 0f,
                           bool collider = true, bool occludable = false)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "/" + modelName + ".fbx");
        if (asset == null)
        {
            Debug.LogWarning("Missing model: " + modelName);
            missingModels++;
            return null;
        }

        GameObject wrapper = new GameObject(modelName);
        wrapper.transform.SetParent(parent, false);
        wrapper.transform.position = position;

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, wrapper.transform);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.Euler(0f, ModelFrontYaw, 0f);
        instance.transform.localScale = Vector3.one * ModelScale;

        // Center the footprint on 'position' and rest the model on it.
        Bounds bounds = GetBounds(instance);
        Vector3 shift = new Vector3(position.x - bounds.center.x, position.y - bounds.min.y, position.z - bounds.center.z);
        instance.transform.position += shift;
        bounds = GetBounds(instance);

        if (collider)
        {
            BoxCollider box = wrapper.AddComponent<BoxCollider>();
            box.center = bounds.center - position;
            box.size = bounds.size;
        }

        // Rotate last so the collider turns with the model.
        wrapper.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        if (occludable)
        {
            wrapper.AddComponent<OccludableWall>();
        }

        return wrapper.transform;
    }

    static Bounds GetBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        Bounds bounds = renderers[0].bounds;

        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds;
    }
}
