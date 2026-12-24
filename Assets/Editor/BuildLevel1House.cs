using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Builds the L-shaped house of level 1: floors, perimeter and interior walls
// (in short segments), door openings, porch and basement door.
// Run it from the menu: Tools > Escape > Build Level 1 House (L-shaped).
// It is safe to run more than once: it deletes and rebuilds only the "House" object.
//
// LEGACY BUILDER: this creates the original, larger layout. After running
// Tools > Escape > Reorganize Level 1 (Compact), do NOT run this builder again.
// Layout (x to the right, z towards the back, the player starts at 0,0):
//   Front arm  x -12..24, z -6..8   -> living room (x -12..6) + dining/kitchen (x 6..24)
//   Back wing  x -12..10, z 8..20   -> bedroom (x -12..-2), hallway (x -2..1),
//                                      study (x 1..10, z 8..14), bathroom (x 1..10, z 14..20)
//   Entrance at z = -6, x = 0, with a porch in front of it.
public static class BuildLevel1House
{
    const string SceneName = "Level1_House";
    const string RootName = "House";
    const string MaterialsFolder = "Assets/Materials";

    const float WallHeight = 3f;
    const float WallThickness = 0.3f;
    const float MaxSegment = 6f;

    // Objects from the old 20x20 prototype that this build replaces.
    static readonly string[] OldObjects =
    {
        "Wall_Back", "Wall_Left", "Wall_Right", "Wall_Rigth",
        "Wall_Front_A", "Wall_Front_B", "Wall_Inner_A", "Wall_Inner_B", "floor"
    };

    [MenuItem("Tools/Escape/Build Level 1 House (L-shaped)")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de construir la casa.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Abre la escena " + SceneName + " antes de construir la casa.", "OK");
            return;
        }

        Material wall = GetOrCreateMaterial("Mat_Wall", new Color(0.42f, 0.30f, 0.20f));
        Material floorMat = GetOrCreateMaterial("Mat_Floor", new Color(0.25f, 0.17f, 0.11f));
        Material roofMat = GetOrCreateMaterial("Mat_Roof", new Color(0.18f, 0.15f, 0.17f));
        Material trim = GetOrCreateMaterial("Mat_Trim", new Color(0.22f, 0.15f, 0.10f));
        Material door = GetOrCreateMaterial("Mat_Door", new Color(0.30f, 0.18f, 0.10f));

        // Remove the old prototype pieces and any previous build.
        foreach (string objectName in OldObjects)
        {
            GameObject old = GameObject.Find(objectName);
            if (old != null)
            {
                Undo.DestroyObjectImmediate(old);
            }
        }

        GameObject previous = GameObject.Find(RootName);
        if (previous != null)
        {
            Undo.DestroyObjectImmediate(previous);
        }

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build Level 1 House");

        Transform floors = NewChild("Floors", root.transform);
        Transform walls = NewChild("Walls", root.transform);
        Transform lintels = NewChild("Lintels", root.transform);
        Transform doors = NewChild("Doors", root.transform);
        Transform porch = NewChild("Porch", root.transform);

        BuildFloors(floors, floorMat);
        BuildPerimeter(walls, wall);
        BuildInterior(walls, wall);
        BuildLintels(lintels, trim);
        BuildDoors(doors, door);
        BuildPorch(porch, floorMat, trim, roofMat);

        // The ground must cover the whole house and its surroundings.
        GameObject ground = GameObject.Find("Ground");
        if (ground != null)
        {
            Undo.RecordObject(ground.transform, "Resize ground");
            ground.transform.localScale = new Vector3(12f, 1f, 12f);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = root;

        Debug.Log("Level 1 house built (" + walls.childCount + " wall segments). Save the scene with Ctrl+S.");
    }

    // ---------- Floors ----------

    static void BuildFloors(Transform parent, Material floorMat)
    {
        Box("Floor_Front", parent, new Vector3(6f, -0.05f, 1f), new Vector3(36f, 0.1f, 14f), floorMat, true, false);
        Box("Floor_Wing", parent, new Vector3(-1f, -0.05f, 14f), new Vector3(22f, 0.1f, 12f), floorMat, true, false);
    }

    // ---------- Walls ----------

    static void BuildPerimeter(Transform parent, Material wall)
    {
        // Front wall (z = -6) with the entrance opening at x -1..1.
        Run(parent, "Front_Left", wall, true, -6f, -12f, -1f, true, false);
        Run(parent, "Front_Right", wall, true, -6f, 1f, 24f, false, true);

        // Right wall of the front arm (x = 24); the extension closes the corner at z = 8.
        Run(parent, "East_Front", wall, false, 24f, -6f, 8f, false, true);

        // Back wall of the front arm, right of the wing (z = 8, x 10..24).
        Run(parent, "Back_Front_Arm", wall, true, 8f, 10f, 24f);

        // Right wall of the wing (x = 10).
        Run(parent, "East_Wing", wall, false, 10f, 8f, 20f);

        // Back wall of the wing (z = 20). The basement door stands in front of it.
        Run(parent, "Back_Wing", wall, true, 20f, -12f, 10f, false, true);

        // Left wall (x = -12), the whole depth of the house.
        Run(parent, "West", wall, false, -12f, -6f, 20f, false, true);
    }

    static void BuildInterior(Transform parent, Material wall)
    {
        // Wall between the front arm and the wing (z = 8), with the hallway opening at x -2..1.
        Run(parent, "Wing_Divider_Left", wall, true, 8f, -12f, -2f);
        Run(parent, "Wing_Divider_Right", wall, true, 8f, 1f, 10f);

        // Living room / kitchen divider (x = 6), with a wide opening at z -2..4.
        Run(parent, "Kitchen_Divider_Front", wall, false, 6f, -6f, -2f);
        Run(parent, "Kitchen_Divider_Back", wall, false, 6f, 4f, 8f);

        // Hallway wall on the left (x = -2), bedroom door at z 10..12.
        Run(parent, "Hall_West_1", wall, false, -2f, 8f, 10f);
        Run(parent, "Hall_West_2", wall, false, -2f, 12f, 20f);

        // Hallway wall on the right (x = 1), study door at z 10..12 and bathroom door at z 16..18.
        Run(parent, "Hall_East_1", wall, false, 1f, 8f, 10f);
        Run(parent, "Hall_East_2", wall, false, 1f, 12f, 16f);
        Run(parent, "Hall_East_3", wall, false, 1f, 18f, 20f);

        // Wall between the study and the bathroom (z = 14).
        Run(parent, "Study_Bath_Divider", wall, true, 14f, 1f, 10f);
    }

    static void BuildLintels(Transform parent, Material trim)
    {
        // Pieces above every opening (they leave 2.4 units of clear height).
        Box("Lintel_Entrance", parent, new Vector3(0f, 2.7f, -6f), new Vector3(2f, 0.6f, WallThickness), trim, true, true);
        Box("Lintel_Hallway", parent, new Vector3(-0.5f, 2.7f, 8f), new Vector3(3f, 0.6f, WallThickness), trim, true, true);
        Box("Lintel_Kitchen", parent, new Vector3(6f, 2.7f, 1f), new Vector3(WallThickness, 0.6f, 6f), trim, true, true);
        Box("Lintel_Bedroom", parent, new Vector3(-2f, 2.7f, 11f), new Vector3(WallThickness, 0.6f, 2f), trim, true, true);
        Box("Lintel_Study", parent, new Vector3(1f, 2.7f, 11f), new Vector3(WallThickness, 0.6f, 2f), trim, true, true);
        Box("Lintel_Bathroom", parent, new Vector3(1f, 2.7f, 17f), new Vector3(WallThickness, 0.6f, 2f), trim, true, true);
    }

    static void BuildDoors(Transform parent, Material doorMat)
    {
        // Closed basement door at the end of the hallway (placeholder for level 2).
        Box("Door_Basement", parent, new Vector3(-0.5f, 1.2f, 19.8f), new Vector3(2.6f, 2.4f, 0.12f), doorMat, true, false);
    }

    // ---------- Porch ----------

    static void BuildPorch(Transform parent, Material floorMat, Material trim, Material roofMat)
    {
        Box("Porch_Step", parent, new Vector3(0f, 0.05f, -9.5f), new Vector3(3f, 0.1f, 1f), floorMat, true, false);
        Box("Porch_Platform", parent, new Vector3(0f, 0.1f, -7.5f), new Vector3(7f, 0.2f, 3f), floorMat, true, false);
        Box("Porch_Column_Left", parent, new Vector3(-3.2f, 1.5f, -8.8f), new Vector3(0.3f, 2.6f, 0.3f), trim, true, true);
        Box("Porch_Column_Right", parent, new Vector3(3.2f, 1.5f, -8.8f), new Vector3(0.3f, 2.6f, 0.3f), trim, true, true);

        // No porch roof: it was visible from the camera and the user asked to remove it.
    }

    // ---------- Helpers ----------

    // Builds a straight wall between 'from' and 'to' along one axis, split into
    // segments of at most MaxSegment units. 'extendFrom' / 'extendTo' add half
    // a wall thickness at that end to close outside corners.
    static void Run(Transform parent, string name, Material mat, bool alongX, float fixedCoord,
                    float from, float to, bool extendFrom = false, bool extendTo = false)
    {
        if (extendFrom)
        {
            from -= WallThickness / 2f;
        }

        if (extendTo)
        {
            to += WallThickness / 2f;
        }

        float length = to - from;
        int pieces = Mathf.Max(1, Mathf.CeilToInt(length / MaxSegment - 0.001f));
        float step = length / pieces;

        for (int i = 0; i < pieces; i++)
        {
            float center = from + step * (i + 0.5f);

            Vector3 position = alongX
                ? new Vector3(center, WallHeight / 2f, fixedCoord)
                : new Vector3(fixedCoord, WallHeight / 2f, center);

            Vector3 size = alongX
                ? new Vector3(step, WallHeight, WallThickness)
                : new Vector3(WallThickness, WallHeight, step);

            Box("Wall_" + name + "_" + (i + 1), parent, position, size, mat, true, true);
        }
    }

    static Transform NewChild(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static GameObject Box(string name, Transform parent, Vector3 position, Vector3 scale, Material mat,
                          bool withCollider, bool occludable)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;

        if (!withCollider)
        {
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        if (occludable)
        {
            go.AddComponent<OccludableWall>();
        }

        return go;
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
