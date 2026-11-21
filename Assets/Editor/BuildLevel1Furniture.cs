using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Builds the furniture of the living room and the dining room / kitchen of level 1
// out of Unity primitives. Run it from the menu:
// Tools > Escape > Build Furniture - Living Room and Kitchen.
// It is safe to run more than once: it only rebuilds the two groups it owns
// ("LivingRoom" and "KitchenDining") inside the "Furniture" object.
//
// House reference (x to the right, z to the back, the player starts at 0,0):
//   Living room  x -12..6,  z -6..8
//   Dining/kitchen x 6..24, z -6..8 (opening to the living room at x = 6, z -2..4)
// A clear strip x -2..2 is kept from the entrance to the hallway opening.
public static class BuildLevel1Furniture
{
    const string SceneName = "Level1_House";
    const string RootName = "Furniture";
    const string MaterialsFolder = "Assets/Materials";

    static Material wood, fabric, rug, counter, metal, white, dark, leaf, trim, lamp;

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

        LoadMaterials();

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
                  + kitchen.childCount + " pieces). Save the scene with Ctrl+S.");
    }

    // ---------- Living room ----------

    static void BuildLivingRoom(Transform group)
    {
        // Rug under the seating area.
        Transform rugPiece = Piece(group, "Rug_Living", new Vector3(-7.5f, 0f, 1f));
        Cube(rugPiece, "Rug", new Vector3(0f, 0.02f, 0f), new Vector3(6f, 0.04f, 4.5f), rug, false);

        // Sofa facing the TV (west).
        Transform sofa = Piece(group, "Sofa", new Vector3(-4.1f, 0f, 1f));
        Cube(sofa, "Seat", new Vector3(0f, 0.225f, 0f), new Vector3(1.1f, 0.45f, 3.2f), fabric, true);
        Cube(sofa, "Back", new Vector3(0.4f, 0.55f, 0f), new Vector3(0.3f, 1.1f, 3.2f), fabric, true);
        Cube(sofa, "Arm_Left", new Vector3(0f, 0.3f, -1.55f), new Vector3(1.1f, 0.6f, 0.3f), fabric, false);
        Cube(sofa, "Arm_Right", new Vector3(0f, 0.3f, 1.55f), new Vector3(1.1f, 0.6f, 0.3f), fabric, false);

        // TV and its stand against the west wall.
        Transform tv = Piece(group, "TV_Stand", new Vector3(-11.45f, 0f, 1f));
        Cube(tv, "Stand", new Vector3(0f, 0.35f, 0f), new Vector3(0.6f, 0.7f, 3f), wood, true);
        Cube(tv, "Screen", new Vector3(0f, 1.1f, 0f), new Vector3(0.12f, 0.9f, 1.7f), dark, false);

        // Coffee table.
        Transform coffee = Piece(group, "CoffeeTable", new Vector3(-7.6f, 0f, 1f));
        Cube(coffee, "Top", new Vector3(0f, 0.4f, 0f), new Vector3(1.6f, 0.06f, 1f), wood, true);
        foreach (float x in new[] { -0.7f, 0.7f })
        {
            foreach (float z in new[] { -0.4f, 0.4f })
            {
                Cube(coffee, "Leg", new Vector3(x, 0.185f, z), new Vector3(0.08f, 0.37f, 0.08f), wood, false);
            }
        }

        // Armchair facing the coffee table.
        Transform chair = Piece(group, "Armchair", new Vector3(-8.5f, 0f, 5.6f), 169f);
        Cube(chair, "Seat", new Vector3(0f, 0.25f, 0f), new Vector3(1.1f, 0.5f, 1.1f), fabric, true);
        Cube(chair, "Back", new Vector3(0f, 0.5f, -0.42f), new Vector3(1.1f, 1f, 0.25f), fabric, false);
        Cube(chair, "Arm_Left", new Vector3(-0.5f, 0.35f, 0f), new Vector3(0.2f, 0.7f, 1.1f), fabric, false);
        Cube(chair, "Arm_Right", new Vector3(0.5f, 0.35f, 0f), new Vector3(0.2f, 0.7f, 1.1f), fabric, false);

        // Bookshelf against the north wall.
        Transform shelf = Piece(group, "Bookshelf", new Vector3(-9.5f, 0f, 7.6f));
        Cube(shelf, "Body", new Vector3(0f, 1f, 0f), new Vector3(3f, 2f, 0.5f), trim, true);
        foreach (float y in new[] { 0.25f, 0.75f, 1.25f, 1.75f })
        {
            Cube(shelf, "Board", new Vector3(0f, y, -0.01f), new Vector3(2.9f, 0.04f, 0.54f), dark, false);
        }

        Material[] bookColors = { rug, fabric, leaf, wood, metal };
        float[] bookX = { -1.0f, -0.15f, 0.7f };
        float[] bookWidth = { 0.8f, 0.7f, 0.9f };
        int colorIndex = 0;
        foreach (float y in new[] { 0.45f, 0.95f, 1.45f })
        {
            for (int i = 0; i < bookX.Length; i++)
            {
                Cube(shelf, "Books", new Vector3(bookX[i], y, -0.29f), new Vector3(bookWidth[i], 0.35f, 0.08f),
                     bookColors[colorIndex % bookColors.Length], false);
                colorIndex++;
            }
        }

        // Floor lamp next to the sofa.
        Transform floorLamp = Piece(group, "FloorLamp", new Vector3(-3.7f, 0f, -2.2f));
        Part(floorLamp, PrimitiveType.Cylinder, "Base", new Vector3(0f, 0.03f, 0f), new Vector3(0.35f, 0.03f, 0.35f), dark, false);
        Part(floorLamp, PrimitiveType.Cylinder, "Pole", new Vector3(0f, 0.8f, 0f), new Vector3(0.06f, 0.8f, 0.06f), dark, false);
        Part(floorLamp, PrimitiveType.Cylinder, "Shade", new Vector3(0f, 1.75f, 0f), new Vector3(0.4f, 0.2f, 0.4f), lamp, false);

        // Plant in the south-west corner (near the camera, so it can hide).
        Transform plant = Piece(group, "Plant", new Vector3(-11.2f, 0f, -5.2f), 0f, true);
        Part(plant, PrimitiveType.Cylinder, "Pot", new Vector3(0f, 0.3f, 0f), new Vector3(0.5f, 0.3f, 0.5f), wood, true);
        Part(plant, PrimitiveType.Sphere, "Leaves_1", new Vector3(0f, 1f, 0f), new Vector3(0.9f, 0.9f, 0.9f), leaf, false);
        Part(plant, PrimitiveType.Sphere, "Leaves_2", new Vector3(0.2f, 1.4f, 0.1f), new Vector3(0.55f, 0.55f, 0.55f), leaf, false);

        // Shoe cabinet beside the entrance.
        Transform shoes = Piece(group, "ShoeCabinet", new Vector3(-4.2f, 0f, -5.55f), 0f, true);
        Cube(shoes, "Body", new Vector3(0f, 0.55f, 0f), new Vector3(2f, 1.1f, 0.5f), wood, true);

        // Console table on the other side of the entrance.
        Transform console = Piece(group, "ConsoleTable", new Vector3(4.5f, 0f, -5.55f), 0f, true);
        Cube(console, "Top", new Vector3(0f, 0.78f, 0f), new Vector3(2.5f, 0.06f, 0.5f), wood, true);
        foreach (float x in new[] { -1.15f, 1.15f })
        {
            foreach (float z in new[] { -0.2f, 0.2f })
            {
                Cube(console, "Leg", new Vector3(x, 0.375f, z), new Vector3(0.07f, 0.75f, 0.07f), wood, false);
            }
        }
        Part(console, PrimitiveType.Cylinder, "Vase", new Vector3(0.6f, 0.93f, 0f), new Vector3(0.2f, 0.12f, 0.2f), leaf, false);
    }

    // ---------- Dining room and kitchen ----------

    static void BuildKitchenDining(Transform group)
    {
        // Kitchen counter along the north wall.
        Transform kitchen = Piece(group, "KitchenCounter", new Vector3(14.25f, 0f, 7.5f));
        Cube(kitchen, "Base", new Vector3(0f, 0.45f, 0f), new Vector3(11.5f, 0.9f, 0.7f), wood, true);
        Cube(kitchen, "Top", new Vector3(0f, 0.93f, 0f), new Vector3(11.6f, 0.06f, 0.78f), counter, false);
        Cube(kitchen, "Sink", new Vector3(-3f, 0.97f, 0f), new Vector3(0.9f, 0.03f, 0.5f), metal, false);
        Cube(kitchen, "CuttingBoard", new Vector3(-1.25f, 0.97f, 0f), new Vector3(0.6f, 0.03f, 0.4f), wood, false);
        Cube(kitchen, "StoveTop", new Vector3(2.25f, 0.97f, 0f), new Vector3(0.9f, 0.03f, 0.6f), dark, false);
        foreach (float x in new[] { 2.0f, 2.5f })
        {
            foreach (float z in new[] { -0.12f, 0.12f })
            {
                Part(kitchen, PrimitiveType.Cylinder, "Burner", new Vector3(x, 0.99f, z), new Vector3(0.18f, 0.005f, 0.18f), metal, false);
            }
        }
        Part(kitchen, PrimitiveType.Cylinder, "Pot", new Vector3(2f, 1.07f, 0.12f), new Vector3(0.3f, 0.1f, 0.3f), metal, false);

        // Upper cabinets on the north wall.
        Transform upper = Piece(group, "UpperCabinets", new Vector3(13.5f, 0f, 7.65f));
        Cube(upper, "Cabinet_A", new Vector3(-2.25f, 2f, 0f), new Vector3(3.5f, 0.7f, 0.35f), trim, false);
        Cube(upper, "Cabinet_B", new Vector3(2f, 2f, 0f), new Vector3(3.5f, 0.7f, 0.35f), trim, false);

        // Fridge.
        Transform fridge = Piece(group, "Fridge", new Vector3(21f, 0f, 7.4f));
        Cube(fridge, "Body", new Vector3(0f, 1f, 0f), new Vector3(0.9f, 2f, 0.8f), white, true);
        Cube(fridge, "FreezerLine", new Vector3(0f, 1.45f, -0.405f), new Vector3(0.88f, 0.02f, 0.01f), dark, false);
        Cube(fridge, "Handle", new Vector3(0.3f, 1.3f, -0.42f), new Vector3(0.04f, 0.5f, 0.04f), metal, false);

        // Dining table with six chairs and a rug.
        Transform rugDining = Piece(group, "Rug_Dining", new Vector3(15f, 0f, 1.5f));
        Cube(rugDining, "Rug", new Vector3(0f, 0.02f, 0f), new Vector3(4.8f, 0.04f, 3.4f), rug, false);

        Transform table = Piece(group, "DiningTable", new Vector3(15f, 0f, 1.5f));
        Cube(table, "Top", new Vector3(0f, 0.76f, 0f), new Vector3(3f, 0.08f, 1.6f), wood, true);
        foreach (float x in new[] { -1.35f, 1.35f })
        {
            foreach (float z in new[] { -0.65f, 0.65f })
            {
                Cube(table, "Leg", new Vector3(x, 0.36f, z), new Vector3(0.1f, 0.72f, 0.1f), wood, false);
            }
        }

        BuildChair(group, new Vector3(14.25f, 0f, 0.1f), 0f);
        BuildChair(group, new Vector3(15.75f, 0f, 0.1f), 0f);
        BuildChair(group, new Vector3(14.25f, 0f, 2.9f), 180f);
        BuildChair(group, new Vector3(15.75f, 0f, 2.9f), 180f);
        BuildChair(group, new Vector3(12.9f, 0f, 1.5f), 90f);
        BuildChair(group, new Vector3(17.1f, 0f, 1.5f), -90f);

        // Sideboard against the south wall (near the camera, so it can hide).
        Transform sideboard = Piece(group, "Sideboard", new Vector3(18.5f, 0f, -5.5f), 0f, true);
        Cube(sideboard, "Body", new Vector3(0f, 0.5f, 0f), new Vector3(3f, 1f, 0.5f), wood, true);

        // Pantry against the east wall.
        Transform pantry = Piece(group, "Pantry", new Vector3(23.45f, 0f, 2.5f));
        Cube(pantry, "Body", new Vector3(0f, 1.1f, 0f), new Vector3(0.8f, 2.2f, 2.4f), wood, true);

        // Trash bin in the south-east corner.
        Transform bin = Piece(group, "TrashBin", new Vector3(21.8f, 0f, -5.2f), 0f, true);
        Part(bin, PrimitiveType.Cylinder, "Bin", new Vector3(0f, 0.35f, 0f), new Vector3(0.4f, 0.35f, 0.4f), metal, true);
    }

    // A chair whose back is on its local -z side, so it faces +z at yaw 0.
    static void BuildChair(Transform group, Vector3 position, float yaw)
    {
        Transform chair = Piece(group, "Chair", position, yaw);
        Cube(chair, "Seat", new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0.06f, 0.5f), trim, true);
        Cube(chair, "Back", new Vector3(0f, 0.8f, -0.22f), new Vector3(0.5f, 0.6f, 0.05f), trim, false);
        foreach (float x in new[] { -0.2f, 0.2f })
        {
            foreach (float z in new[] { -0.2f, 0.2f })
            {
                Cube(chair, "Leg", new Vector3(x, 0.21f, z), new Vector3(0.05f, 0.42f, 0.05f), trim, false);
            }
        }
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

    // An empty object that holds the parts of one piece of furniture. Its origin is
    // on the floor. 'occludable' lets the camera hide the whole piece when it blocks the view.
    static Transform Piece(Transform parent, string name, Vector3 position, float yaw = 0f, bool occludable = false)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

        if (occludable)
        {
            go.AddComponent<OccludableWall>();
        }

        return go.transform;
    }

    static GameObject Cube(Transform piece, string name, Vector3 localPosition, Vector3 scale, Material mat, bool collider)
    {
        return Part(piece, PrimitiveType.Cube, name, localPosition, scale, mat, collider);
    }

    static GameObject Part(Transform piece, PrimitiveType type, string name, Vector3 localPosition, Vector3 scale,
                           Material mat, bool collider)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(piece, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;

        if (!collider)
        {
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        return go;
    }

    static void LoadMaterials()
    {
        wood = GetOrCreateMaterial("Mat_Wood", new Color(0.38f, 0.25f, 0.14f), 0f);
        fabric = GetOrCreateMaterial("Mat_Fabric", new Color(0.20f, 0.28f, 0.30f), 0f);
        rug = GetOrCreateMaterial("Mat_Rug", new Color(0.45f, 0.12f, 0.10f), 0f);
        counter = GetOrCreateMaterial("Mat_Counter", new Color(0.55f, 0.55f, 0.55f), 0.1f);
        metal = GetOrCreateMaterial("Mat_Metal", new Color(0.45f, 0.47f, 0.50f), 0.4f);
        white = GetOrCreateMaterial("Mat_White", new Color(0.75f, 0.75f, 0.72f), 0.2f);
        dark = GetOrCreateMaterial("Mat_Dark", new Color(0.05f, 0.05f, 0.06f), 0.1f);
        leaf = GetOrCreateMaterial("Mat_Leaf", new Color(0.12f, 0.30f, 0.12f), 0f);
        trim = GetOrCreateMaterial("Mat_Trim", new Color(0.22f, 0.15f, 0.10f), 0f);
        lamp = GetOrCreateMaterial("Mat_Lamp", new Color(0.70f, 0.60f, 0.40f), 0f);
    }

    static Material GetOrCreateMaterial(string name, Color color, float smoothness)
    {
        string path = MaterialsFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null)
        {
            return mat;
        }

        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
