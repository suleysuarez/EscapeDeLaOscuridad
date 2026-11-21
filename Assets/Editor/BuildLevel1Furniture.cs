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
//   Living room    x -12..6,  z -6..8   (wall faces: west x=-11.85, north z=7.85, south z=-5.85)
//   Dining/kitchen x 6..24,   z -6..8   (east wall face x=23.85)
// A clear strip x -2..2 is kept from the entrance to the hallway opening.
//
// The camera looks from the south-west, so the walls it sees from inside are the
// north and east ones: pictures go only there.
public static class BuildLevel1Furniture
{
    const string SceneName = "Level1_House";
    const string RootName = "Furniture";
    const string ModelsFolder = "Assets/Models/Furniture";
    const string MaterialsFolder = "Assets/Materials";

    // The Kenney models are about 4 times bigger than the game world.
    const float ModelScale = 0.24f;

    // Extra rotation for all models. The Kenney models actually face -Z when they are
    // not rotated, so they are turned 180 degrees to make "yaw 0" mean "faces +Z".
    // If the furniture ever looks turned the wrong way again, change this to 0, 90 or -90.
    const float ModelFrontYaw = 180f;

    static readonly Color WarmLamp = new Color(1f, 0.75f, 0.45f);

    static int missingModels;
    static float lastWidth;
    static float lastDepth;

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
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = root;

        Debug.Log("Furniture built: living room (" + living.childCount + " pieces) and kitchen/dining ("
                  + kitchen.childCount + " pieces). Missing models: " + missingModels
                  + ". Save the scene with Ctrl+S.");
    }

    // ---------- Living room ----------

    static void BuildLivingRoom(Transform group)
    {
        Material frame = GetOrCreateMaterial("Mat_Trim", new Color(0.22f, 0.15f, 0.10f));
        Material fabric = GetOrCreateMaterial("Mat_Fabric", new Color(0.20f, 0.28f, 0.30f));
        Material rug = GetOrCreateMaterial("Mat_Rug", new Color(0.45f, 0.12f, 0.10f));
        Material leaf = GetOrCreateMaterial("Mat_Leaf", new Color(0.12f, 0.30f, 0.12f));
        Material stain = GetOrCreateMaterial("Mat_Stain", new Color(0.10f, 0.06f, 0.04f));

        // --- Resting area, north-west quarter ---

        // Sofa with its back against the west wall, facing east towards the TV.
        Model(group, "loungeSofa", new Vector3(-11.85f, 0f, 0.5f), 90f, true, false, true);

        // Rug and coffee table between the sofa and the TV.
        Model(group, "rugRectangle", new Vector3(-9.3f, 0f, 0.5f), 90f, false);
        Model(group, "tableCoffee", new Vector3(-9.4f, 0f, 0.5f), 90f);
        Model(group, "books", new Vector3(-9.4f, 0.55f, 0.6f), 20f, false);

        // TV on a low cabinet in front of the sofa, with a faint blue glow.
        Model(group, "cabinetTelevision", new Vector3(-7f, 0f, 0.5f), -90f, true, true);
        Model(group, "televisionModern", new Vector3(-7f, 0.74f, 0.5f), -90f, false, true);
        AddLight(group, "TV_Glow", new Vector3(-7.9f, 1.3f, 0.5f), new Color(0.4f, 0.6f, 1f), 1f, 4.5f);

        // Floor lamp at the end of the sofa, with a soft warm light.
        Model(group, "lampRoundFloor", new Vector3(-11.3f, 0f, -1.25f), 0f, false);
        AddLight(group, "Lamp_Floor", new Vector3(-10.8f, 1.9f, -1.2f), WarmLamp, 0.9f, 4.5f);

        // Armchair in the north-west corner, slightly turned towards the coffee table,
        // with a side table and a small lamp next to it.
        Model(group, "loungeChair", new Vector3(-10.6f, 0f, 6.6f), 160f, true, true);
        Model(group, "sideTable", new Vector3(-8.9f, 0f, 7.85f), 180f, true, false, true);
        Model(group, "lampRoundTable", new Vector3(-8.9f, 0.92f, 7.55f), 0f, false);
        AddLight(group, "Lamp_Table", new Vector3(-8.9f, 1.35f, 7.45f), WarmLamp, 1f, 4.5f);

        // --- Storage against the walls ---

        // West wall: a bookcase and a big wardrobe (future hiding spot).
        Model(group, "bookcaseOpen", new Vector3(-11.85f, 0f, 4.4f), 90f, true, true, true);
        Transform wardrobe = Model(group, "bookcaseClosedWide", new Vector3(-11.85f, 0f, -3.6f), 90f, true, true, true);
        if (wardrobe != null)
        {
            wardrobe.name = "HideSpot_Wardrobe_LivingRoom";
        }

        // North wall: bookcase and cabinet next to the side table, and a wardrobe right of the hallway.
        Row(group, new[] { "bookcaseOpen", "bookcaseClosedDoors" }, new Vector3(-7.4f, 0f, 7.85f), Vector3.right, 180f, false);
        Row(group, new[] { "bookcaseClosedDoors" }, new Vector3(2f, 0f, 7.85f), Vector3.right, 180f, false);

        // South wall (near the camera, so these can hide): left and right of the entrance.
        Row(group, new[] { "bookcaseClosedDoors", "sideTableDrawers" },
            new Vector3(-11.6f, 0f, -5.85f), Vector3.right, 0f, true);
        Row(group, new[] { "sideTableDrawers", "bookcaseClosedDoors" },
            new Vector3(2.5f, 0f, -5.85f), Vector3.right, 0f, true);

        // Doormat at the entrance.
        Model(group, "rugDoormat", new Vector3(0f, 0f, -5.3f), 0f, false);

        // --- Abandoned details ---

        // Crooked pictures on the far walls (north and east).
        // They hang low enough to stay inside the height of the (cutaway) walls and away from the
        // tall furniture: north wall above the armchair corner and next to the hallway, and the
        // east divider wall.
        Picture(group, new Vector3(-10.3f, 1.25f, 7.8f), 0f, 8f, 0.9f, 0.6f, frame, fabric);
        Picture(group, new Vector3(-3.4f, 1.25f, 7.8f), 0f, 10f, 0.9f, 0.6f, frame, leaf);
        Picture(group, new Vector3(5.8f, 1.2f, -3.9f), 90f, -7f, 0.8f, 0.6f, frame, rug);

        // Cardboard boxes by the north wall, and things left on the floor.
        Model(group, "cardboardBoxClosed", new Vector3(4.3f, 0f, 7.35f), 10f);
        Model(group, "cardboardBoxOpen", new Vector3(5.2f, 0f, 7.25f), -15f);
        Model(group, "books", new Vector3(-10.3f, 0f, 3.1f), 40f, false);
        Model(group, "pillow", new Vector3(-9.9f, 0f, 3.2f), 70f, false);

        // Dark stains on the floor.
        Stain(group, new Vector3(-5f, 0.011f, -2.6f), new Vector3(1.4f, 0.02f, 1.1f), 20f, stain);
        Stain(group, new Vector3(-3.2f, 0.011f, 5.4f), new Vector3(1f, 0.02f, 1.3f), -35f, stain);
        Stain(group, new Vector3(3.6f, 0.011f, 2.5f), new Vector3(1.2f, 0.02f, 0.9f), 60f, stain);
    }

    // ---------- Dining room and kitchen ----------

    static void BuildKitchenDining(Transform group)
    {
        // --- Against the walls ---

        // North wall: counter run (the modules face the room, i.e. -z).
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

        // Fridge at the end of the counter, then pantry wardrobes.
        Model(group, "kitchenFridgeLarge", new Vector3(16.6f, 0f, 7.365f), 180f);
        Row(group, new[] { "bookcaseClosedDoors", "bookcaseClosedWide", "bookcaseClosedDoors" },
            new Vector3(17.6f, 0f, 7.85f), Vector3.right, 180f, false);

        // East wall: a long row of wardrobes and bookcases.
        Row(group, new[] { "bookcaseClosedWide", "bookcaseClosedDoors", "bookcaseOpen", "bookcaseClosedDoors", "bookcaseClosedWide" },
            new Vector3(23.85f, 0f, -5.5f), Vector3.forward, -90f, false);

        // South wall (near the camera, so these can hide): wardrobes and a sideboard with a lamp.
        Row(group, new[] { "bookcaseClosedWide", "bookcaseClosedDoors" },
            new Vector3(6.4f, 0f, -5.85f), Vector3.right, 0f, true);
        Model(group, "cabinetTelevisionDoors", new Vector3(14f, 0f, -5.85f), 0f, true, true, true);
        Model(group, "lampRoundTable", new Vector3(13.4f, 0.74f, -5.55f), 0f, false);
        Row(group, new[] { "bookcaseClosedDoors", "bookcaseClosedWide" },
            new Vector3(19.4f, 0f, -5.85f), Vector3.right, 0f, true);

        // --- Island in the middle: dining table, six chairs and a rug ---

        Model(group, "rugRectangle", new Vector3(15f, 0f, 1.5f), 0f, false);
        Model(group, "table", new Vector3(15f, 0f, 1.5f), 0f);

        Model(group, "chair", new Vector3(14.35f, 0f, 0.62f), 0f);
        Model(group, "chair", new Vector3(15.65f, 0f, 0.62f), 0f);
        Model(group, "chair", new Vector3(14.35f, 0f, 2.38f), 180f);
        Model(group, "chair", new Vector3(15.65f, 0f, 2.38f), 180f);
        Model(group, "chair", new Vector3(13.7f, 0f, 1.5f), 90f);
        Model(group, "chair", new Vector3(16.3f, 0f, 1.5f), -90f);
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

    // Places pieces one after another along a wall. 'start' is a point on the wall surface
    // where the row begins, 'along' is the direction of the row, and 'yaw' makes the
    // pieces face the room (0 faces +z, 90 faces +x, 180 faces -z, -90 faces -x).
    static void Row(Transform parent, string[] models, Vector3 start, Vector3 along, float yaw, bool occludable)
    {
        Vector3 cursor = start;

        foreach (string modelName in models)
        {
            Transform piece = Model(parent, modelName, cursor, yaw, true, occludable, true);
            if (piece == null)
            {
                continue;
            }

            piece.position += along * (lastWidth / 2f);
            cursor += along * (lastWidth + 0.03f);
        }
    }

    // Places one model. 'position' is the point on the floor (or on a surface) where the
    // center of the model's footprint goes. The model is scaled, centered and rested on
    // that point, and 'yaw' rotates it around the vertical axis (0 = front towards +z).
    // With 'againstWall', 'position' is a point on the wall surface instead: the model is
    // pushed out from the wall by half its depth, so its back touches the wall.
    static Transform Model(Transform parent, string modelName, Vector3 position, float yaw = 0f,
                           bool collider = true, bool occludable = false, bool againstWall = false)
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

        lastWidth = bounds.size.x;
        lastDepth = bounds.size.z;

        if (collider)
        {
            BoxCollider box = wrapper.AddComponent<BoxCollider>();
            box.center = bounds.center - position;
            box.size = bounds.size;
        }

        // Rotate last so the collider turns with the model.
        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
        wrapper.transform.rotation = rotation;

        if (againstWall)
        {
            wrapper.transform.position = position + rotation * Vector3.forward * (lastDepth / 2f);
        }

        if (occludable)
        {
            wrapper.AddComponent<OccludableWall>();
        }

        return wrapper.transform;
    }

    // A framed picture hanging on a wall. 'position' is the center on the wall surface,
    // 'yaw' faces the room (0 faces +z... the picture is thin, so it only needs to be
    // parallel to the wall) and 'roll' tilts it so it looks crooked. It can hide with the wall.
    static void Picture(Transform parent, Vector3 position, float yaw, float roll,
                        float width, float height, Material frame, Material canvas)
    {
        GameObject piece = new GameObject("Picture");
        piece.transform.SetParent(parent, false);
        piece.transform.position = position;
        piece.transform.rotation = Quaternion.Euler(0f, yaw, roll);

        BoxPart(piece.transform, "Frame", new Vector3(width, height, 0.06f), frame);
        BoxPart(piece.transform, "Canvas", new Vector3(width - 0.14f, height - 0.14f, 0.08f), canvas);

        // The collider lets the camera ray detect the picture so it hides together with its wall.
        BoxCollider box = piece.AddComponent<BoxCollider>();
        box.size = new Vector3(width, height, 0.1f);
        piece.AddComponent<OccludableWall>();
    }

    // A thin dark patch on the floor (no collider).
    static void Stain(Transform parent, Vector3 position, Vector3 scale, float yaw, Material mat)
    {
        GameObject go = BoxPart(parent, "Stain", scale, mat);
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    static GameObject BoxPart(Transform parent, string name, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // A small point light without shadows, used for lamps and screens.
    static void AddLight(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;

        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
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

    static Material GetOrCreateMaterial(string name, Color color)
    {
        string path = MaterialsFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null)
        {
            return mat;
        }

        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", 0f);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
