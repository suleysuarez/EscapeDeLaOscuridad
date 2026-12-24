using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Reorganizes the horizontal layout of level 1 without scaling any object.
// The house keeps the same rooms and furniture, but the walks between them are much shorter:
//   old footprint: x -12..24, z -6..20  (36 x 26 local units)
//   new footprint: x -12..12, z -6..17  (24 x 23 local units)
// The World object is still scaled x2; every coordinate below is house-local.
//
// Run it from Tools > Escape > Reorganize Level 1 (Compact). Safe to run more than once:
// each furniture rule finds its source position, or detects that it was already applied.
public static class ReorganizeLevel1Compact
{
    const string SceneName = "Level1_House";
    const float WallHeight = 3f;
    const float WallThickness = 0.3f;
    const float MaxSegment = 6f;

    const string LR = "Furniture/LivingRoom";
    const string KD = "Furniture/KitchenDining";
    const string BR = "Furniture/Bedroom";
    const string ST = "Furniture/Study";
    const string BA = "Furniture/Bathroom";
    const string NEWS = "Decor/Newspapers";
    const string PHOTOS = "Decor/Photos";
    const string WINDOWS = "Decor/Windows";
    const string HALL = "Decor/Hallway";
    const string DECOR_BA = "Decor/Bathroom";

    struct MoveRule
    {
        public string room;
        public string name;
        public Vector3 from;
        public Vector3 to;
    }

    static MoveRule M(string room, string name, float fx, float fz, float tx, float tz)
    {
        return new MoveRule { room = room, name = name, from = new Vector3(fx, 0f, fz), to = new Vector3(tx, 0f, tz) };
    }

    static MoveRule M(string room, string name, float fx, float fy, float fz, float tx, float ty, float tz)
    {
        return new MoveRule { room = room, name = name, from = new Vector3(fx, fy, fz), to = new Vector3(tx, ty, tz) };
    }

    static readonly MoveRule[] Moves =
    {
        // ---------------- Living room: narrower, entrance moved to x = -6 ----------------
        M(LR, "bookcaseClosedDoors", 2.48f, 7.55f, -4.2f, 5.55f),
        M(LR, "bookcaseClosedDoors", 4.292741f, -5.55f, -3.0f, -5.55f),
        M(LR, "sideTableDrawers", 3.1413705f, -5.58324f, -3.0f, -5.58324f),
        M(LR, "rugDoormat", 0f, -5.3f, -6f, -5.3f),
        M(LR, "loungeChair", -10.4f, 4.8f, -10.4f, 1.5f),
        M(LR, "loungeSofa", -6.5f, 2.6f, -6.5f, 2f),
        M(LR, "cabinetTelevision", -6.5f, 7.55f, -6.5f, 5.55f),
        M(LR, "televisionModern", -6.5f, 0.74f, 7.55f, -6.5f, 0.74f, 5.55f),
        M(LR, "TV_Glow", -6.5f, 1.3f, 6.6f, -6.5f, 1.3f, 4.9f),
        M(LR, "Lamp_Table", -9f, 1.35f, 7.45f, -9f, 1.35f, 5.55f),
        M(LR, "sideTable", -9f, 7.586f, -9f, 5.59f),
        M(LR, "lampRoundTable", -9f, 0.92f, 7.55f, -9f, 0.92f, 5.55f),
        M(LR, "Picture", -10.3f, 1.25f, 7.8f, -10.3f, 1.25f, 5.8f),
        M(LR, "Picture", -3.4f, 1.25f, 7.8f, -7.5f, 1.25f, 5.8f),
        M(LR, "Picture", 5.8f, 1.2f, -3.9f, -2.18f, 1.2f, -3.9f),
        M(LR, "Stain", -3.2f, 0.011f, 5.4f, -3.2f, 0.011f, 4.4f),
        M(LR, "Stain", 3.6f, 0.011f, 2.5f, -3.0f, 0.011f, 2.5f),
        M(LR, "cardboardBoxClosed", 4.3f, 7.35f, -3.0f, 5.35f),
        M(LR, "cardboardBoxOpen", 5.2f, 7.25f, -2.8f, 5.25f),

        // ---------------- Kitchen / dining: counter moved to z = 5.3, table nearer the living room ----------------
        M(KD, "kitchenSink", 9.115001f, 7.31f, 0.615f, 5.31f),
        M(KD, "kitchenCabinet", 10.145f, 7.31f, 1.645f, 5.31f),
        M(KD, "kitchenCabinet", 11.175f, 7.31f, 2.675f, 5.31f),
        M(KD, "kitchenStove", 12.205f, 7.31f, 3.705f, 5.31f),
        M(KD, "kitchenCabinetDrawer", 13.235001f, 7.31f, 4.735f, 5.31f),
        M(KD, "kitchenCabinet", 14.265f, 7.31f, 5.765f, 5.31f),
        M(KD, "kitchenCabinetDrawer", 15.295f, 7.31f, 6.795f, 5.31f),
        M(KD, "kitchenFridgeLarge", 16.6f, 7.365f, 8.1f, 5.365f),
        M(KD, "hoodModern", 12.205f, 1.95f, 7.51f, 3.705f, 1.95f, 5.51f),
        M(KD, "kitchenCoffeeMachine", 11.175f, 1.08f, 7.3f, 2.675f, 1.08f, 5.3f),
        M(KD, "kitchenMicrowave", 14.265f, 1.08f, 7.3f, 5.765f, 1.08f, 5.3f),
        M(KD, "toaster", 15.3f, 1.08f, 7.3f, 6.8f, 1.08f, 5.3f),
        M(KD, "kitchenCabinetUpper", 10.145f, 1.95f, 7.585f, 1.645f, 1.95f, 5.585f),
        M(KD, "kitchenCabinetUpper", 11.175f, 1.95f, 7.585f, 2.675f, 1.95f, 5.585f),
        M(KD, "kitchenCabinetUpper", 13.235001f, 1.95f, 7.585f, 4.735f, 1.95f, 5.585f),
        M(KD, "kitchenCabinetUpper", 14.265f, 1.95f, 7.585f, 5.765f, 1.95f, 5.585f),
        M(KD, "kitchenCabinetUpper", 15.295f, 1.95f, 7.585f, 6.795f, 1.95f, 5.585f),
        M(KD, "table", 15f, 1.5f, 7f, 1.5f),
        M(KD, "rugRectangle", 15f, 1.5f, 7f, 1.5f),
        M(KD, "chair", 13.7f, 1.5f, 5.7f, 1.5f),
        M(KD, "chair", 14.35f, 0.62f, 6.35f, 0.62f),
        M(KD, "chair", 14.35f, 2.38f, 6.35f, 2.38f),
        M(KD, "chair", 15.65f, 0.62f, 7.65f, 0.62f),
        M(KD, "chair", 15.65f, 2.38f, 7.65f, 2.38f),
        M(KD, "chair", 16.3f, 1.5f, 8.3f, 1.5f),
        M(KD, "bookcaseClosedWide", 7.36f, -5.55f, 0f, -5.55f),
        M(KD, "bookcaseClosedDoors", 8.83f, -5.55f, 2f, -5.55f),
        M(KD, "cabinetTelevisionDoors", 14f, -5.5379996f, 5f, -5.5379996f),
        M(KD, "bookcaseClosedWide", 21.349998f, -5.55f, 8.5f, -5.55f),
        M(KD, "bookcaseClosedDoors", 19.88f, -5.55f, 10.5f, -5.55f),
        M(KD, "lampRoundTable", 13.4f, 0.74f, -5.55f, 5f, 0.74f, -5.55f),
        M(KD, "bookcaseClosedWide", 23.550001f, -4.54f, 11.55f, -4.54f),
        M(KD, "bookcaseClosedDoors", 23.550001f, -3.0700006f, 11.55f, -3.07f),
        M(KD, "bookcaseOpen", 23.550001f, -2.080001f, 11.55f, -2.08f),
        M(KD, "bookcaseClosedDoors", 23.550001f, -1.0900016f, 11.55f, -1.09f),
        M(KD, "bookcaseClosedWide", 23.550001f, 0.3799979f, 11.55f, 0.38f),
        M(KD, "bookcaseClosedDoors", 18.08f, 7.5499997f, 9.3f, 5.55f),
        M(KD, "bookcaseClosedWide", 19.55f, 7.5499997f, 10.3f, 5.55f),
        M(KD, "bookcaseClosedDoors", 21.02f, 7.5499997f, 11.3f, 5.55f),

        // ---------------- Bedroom: depth cut from 12 to 11, east wall moved to x = -4 ----------------
        M(BR, "HideSpot_Wardrobe_Bedroom", -11.55f, 13.96f, -11.55f, 11.3f),
        M(BR, "bookcaseClosedDoors", -11.55f, 15.429999f, -11.55f, 13.0f),
        M(BR, "sideTableDrawers", -11.5832405f, 9.241371f, -11.5832405f, 7.6f),
        M(BR, "bedDouble", -7.784401f, 18.5f, -7.784401f, 15.5f),
        M(BR, "cabinetBedDrawerTable", -9.280801f, 19.589241f, -9.280801f, 16.2f),
        M(BR, "cabinetBedDrawerTable", -6.2880006f, 19.589241f, -6.2880006f, 16.2f),
        M(BR, "lampRoundTable", -6.2880006f, 0.63167995f, 19.589241f, -6.2880006f, 0.63167995f, 16.2f),
        M(BR, "Lamp_Bedroom", -6.2880006f, 1.2316799f, 19.48924f, -6.2880006f, 1.2316799f, 16.1f),
        M(BR, "Picture", -7.784401f, 1.9f, 19.8f, -7.784401f, 1.9f, 16.78f),
        M(BR, "cardboardBoxClosed", -3.2f, 19.2f, -4.5f, 16.0f),
        M(BR, "pillow", -9f, 14.5f, -9f, 12.0f),
        M(BR, "rugRectangle", -7f, 16.3f, -7f, 13.8f),
        M(BR, "Stain", -6.5f, 0.011f, 13.8f, -6.5f, 0.011f, 11.0f),
        M(BR, "books", -5.5f, 12.8f, -6.0f, 10.8f),

        // ---------------- Study: moved forward and made narrower ----------------
        M(ST, "HideSpot_Wardrobe_Study", 2.96f, 8.45f, 1.5f, 6.5f),
        M(ST, "bookcaseClosedDoors", 4.43f, 8.45f, 4.2f, 6.5f),
        M(ST, "bookcaseClosedDoors", 9.55f, 9.869999f, 7.55f, 8.8f),
        M(ST, "bookcaseOpen", 9.55f, 8.879999f, 7.55f, 7.85f),
        M(ST, "bookcaseOpen", 9.55f, 10.859999f, 7.55f, 9.75f),
        M(ST, "books", 3.5f, 9.2f, 3.2f, 7.6f),
        M(ST, "Stain", 7f, 0.011f, 10.5f, 6f, 0.011f, 9.8f),
        M(ST, "cardboardBoxOpen", 9f, 13.2f, 6.8f, 10.3f),
        M(ST, "desk", 5.5f, 13.37924f, 5.0f, 10.8f),
        M(ST, "chairDesk", 5.3f, 12.5f, 4.8f, 9.6f),
        M(ST, "computerScreen", 5.2f, 0.922578f, 13.52924f, 4.7f, 0.922578f, 10.95f),
        M(ST, "lampRoundTable", 6.2f, 0.922578f, 13.47924f, 5.7f, 0.922578f, 10.9f),
        M(ST, "Lamp_Study", 6.2f, 1.522578f, 13.37924f, 5.7f, 1.522578f, 10.8f),
        M(ST, "rugRectangle", 5.5f, 10.8f, 4.8f, 9.2f),
        M(ST, "KeySpot_Study", 5.5f, 0.8f, 13.37924f, 5.0f, 0.8f, 10.8f),
        M(ST, "Picture", 2.8f, 1.25f, 13.8f, 2.8f, 1.25f, 11.28f),

        // ---------------- Bathroom: moved forward, same six functional pieces ----------------
        M(BA, "HideSpot_Shower_Bathroom", 9.133201f, 15.2f, 7.13f, 12.8f),
        M(BA, "bathtub", 9.29f, 17.95f, 7.29f, 14.8f),
        M(BA, "toilet", 2.8f, 19.322594f, 1.0f, 16.3f),
        M(BA, "bathroomSink", 4.8f, 19.531f, 3.0f, 16.4f),
        M(BA, "bathroomCabinet", 6.6f, 19.655f, 4.8f, 16.5f),
        M(BA, "rugDoormat", 3f, 17f, 1.5f, 14f),
        M(BA, "Stain", 3.8f, 0.011f, 15f, 2.3f, 0.011f, 12.8f),
        M(BA, "Stain", 5.5f, 0.011f, 16.5f, 4.0f, 0.011f, 14.3f),
        M(BA, "Light_Bathroom", 5f, 2.2f, 17f, 3.5f, 2.2f, 14.5f),

        // ---------------- Decor ----------------
        M(DECOR_BA, "Shower_Curtain", 8.38f, 1.3f, 15.2f, 6.38f, 1.3f, 12.8f),
        M(DECOR_BA, "Bathroom_Tiles", 5.5f, 0.012f, 17f, 3.5f, 0.012f, 14f),
        M(DECOR_BA, "Mirror_Frame", 4.8f, 1.75f, 19.8f, 3.0f, 1.75f, 16.78f),
        M(DECOR_BA, "Mirror_Glass", 4.8f, 1.75f, 19.77f, 3.0f, 1.75f, 16.75f),
        M(HALL, "Hall_Light_Cold", -0.5f, 2.3f, 18f, -2.5f, 2.3f, 15.5f),
        M(HALL, "Hall_Light_Warm", -0.5f, 2.3f, 12.5f, -2.5f, 2.3f, 9.5f),
        M(HALL, "cardboardBoxOpen", -1.35f, 18.7f, -2.5f, 16.2f),
        M(NEWS, "Newspaper", -4.8f, 0.03f, 15.2f, -5.5f, 0.03f, 11.5f),
        M(NEWS, "Newspaper", -0.4f, 0.03f, 14f, -2.5f, 0.03f, 10.5f),
        M(NEWS, "Newspaper", 6f, 0.04f, 16f, 5.5f, 0.04f, 10f),
        M(NEWS, "Newspaper", 6.5f, 0.03f, 9.4f, 5.5f, 0.03f, 8.5f),
        M(NEWS, "Newspaper", 10.5f, 0.03f, 2.8f, 8.5f, 0.03f, 2.8f),
        M(NEWS, "Newspaper", 20f, 0.03f, -1.5f, 10f, 0.03f, -1.5f),
        M(PHOTOS, "Photo", -6.5f, 2.25f, 7.8f, -6.5f, 2.25f, 5.8f),
        M(PHOTOS, "Photo", -6.3f, 1.95f, 19.8f, -7.0f, 1.95f, 16.78f),
        M(PHOTOS, "Photo", 0.8f, 1.45f, 14f, -0.8f, 1.45f, 10.5f),
        M(PHOTOS, "Photo", 0.8f, 1.5f, 19f, -0.8f, 1.5f, 15.5f),
        M(PHOTOS, "Photo", 8.2f, 1.5f, 13.8f, 6.5f, 1.5f, 11.28f),
        M(WINDOWS, "Window", -10.6f, 1.7f, 7.82f, -10.6f, 1.7f, 5.82f),
        M(WINDOWS, "Window", -3.4f, 1.7f, 7.82f, -4.6f, 1.7f, 5.82f),
        M(WINDOWS, "Window", 4.6f, 1.7f, 7.82f, 9.5f, 1.7f, 5.82f),
        M(WINDOWS, "Window", -4.6f, 1.75f, 19.82f, -6.5f, 1.75f, 16.82f),
        M(WINDOWS, "Window", 8.6f, 1.75f, 19.82f, 4.8f, 1.75f, 16.82f),
        M(WINDOWS, "Window", 23.82f, 1.75f, 5.5f, 11.82f, 1.75f, 1.5f),
    };

    [MenuItem("Tools/Escape/Reorganize Level 1 (Compact)")]
    public static void Apply()
    {
        if (Application.isPlaying)
        {
            Dialog("Detén el modo Play antes de reorganizar la casa.");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            // Useful in batch mode, where Unity does not open a scene by default.
            scene = EditorSceneManager.OpenScene("Assets/Scenes/" + SceneName + ".unity");
        }
        if (scene.name != SceneName)
        {
            Dialog("Abre la escena " + SceneName + " antes de reorganizar la casa.");
            return;
        }

        Transform world = GameObject.Find("World") != null ? GameObject.Find("World").transform : null;
        if (world == null)
        {
            Dialog("No encuentro el objeto 'World'.");
            return;
        }

        int moved = 0, already = 0, missing = 0;

        // Actors and pickups (top-level, already in final world coordinates).
        // Keep the level-1 spawns consistent if this menu is ever run again.
        SetPosition("Player", new Vector3(-17f, 1f, -3f));
        SetPosition("Monster", new Vector3(-16f, 0f, 24f));
        SetPosition("Flashlight_Pickup", new Vector3(-11.8f, 1.1f, 8.2f));
        SetPosition("Key_Pickup", new Vector3(10f, 0.8f, 21.6f));
        FramePlayer(); // the camera must follow the compact spawn, not the old one at (0, 0, 0)

        foreach (MoveRule rule in Moves)
        {
            ApplyMove(world, rule, ref moved, ref already, ref missing);
        }

        RebuildStructure(world);
        CarveSolidFurniture(world);

        // The dollhouse treatment (low south/west walls and window visibility) must be
        // reapplied after the walls are recreated; it does not change wall height.
        ApplyWallCutaway.Apply();

        // Rebake the NavMesh and rebuild patrol points with the new room centres.
        SetupMonsterNavigation.Setup();
        SetupMonsterBrain.Setup();

        EditorSceneManager.MarkSceneDirty(scene);
        if (Application.isBatchMode) EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        string report = "Compact layout applied: " + moved + " objects moved, " + already
                        + " already in place, " + missing + " rules with problems. See the Console for the NavMesh and patrol reports.";
        Debug.Log(report);
        if (!Application.isBatchMode) Dialog(report + "\n\nGuarda la escena con Ctrl+S.");
    }

    static void ApplyMove(Transform world, MoveRule rule, ref int moved, ref int already, ref int missing)
    {
        Transform group = world.Find(rule.room);
        if (group == null)
        {
            Debug.LogWarning("Compact layout: missing group " + rule.room);
            missing++;
            return;
        }

        Transform best = null;
        float bestDistance = float.MaxValue;
        foreach (Transform child in group)
        {
            if (child.name != rule.name) continue;
            float d = Vector3.Distance(child.localPosition, rule.from);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = child;
            }
        }

        if (best != null && bestDistance < 0.4f)
        {
            Undo.RecordObject(best, "Compact level 1 layout");
            best.localPosition = rule.to;
            moved++;
            return;
        }

        foreach (Transform child in group)
        {
            if (child.name == rule.name && Vector3.Distance(child.localPosition, rule.to) < 0.4f)
            {
                already++;
                return;
            }
        }

        Debug.LogWarning("Compact layout: could not find " + rule.room + "/" + rule.name
                         + " near " + rule.from + " (or already at " + rule.to + ")");
        missing++;
    }

    static void SetPosition(string objectName, Vector3 worldPosition)
    {
        GameObject go = GameObject.Find(objectName);
        if (go == null)
        {
            Debug.LogWarning("Compact layout: missing object " + objectName);
            return;
        }
        Undo.RecordObject(go.transform, "Compact level 1 layout");
        go.transform.position = worldPosition;
    }

    // The camera used to frame the player at (0, 0, 0). Keep the same offset from the compact spawn.
    static void FramePlayer()
    {
        GameObject player = GameObject.Find("Player");
        GameObject cameraGo = GameObject.Find("Main Camera");
        if (player == null || cameraGo == null) return;

        CameraFollow follow = cameraGo.GetComponent<CameraFollow>();
        if (follow != null && follow.target == null)
        {
            Undo.RecordObject(follow, "Compact camera target");
            follow.target = player.transform;
            EditorUtility.SetDirty(follow);
        }

        Vector3 target = player.transform.position + new Vector3(-12.7f, 13f, -12.7f);
        if ((cameraGo.transform.position - target).sqrMagnitude < 0.0001f) return;
        Undo.RecordObject(cameraGo.transform, "Compact camera framing");
        cameraGo.transform.position = target;
    }

    static void RebuildStructure(Transform world)
    {
        Transform house = world.Find("House");
        if (house == null)
        {
            Debug.LogWarning("Compact layout: missing House");
            return;
        }

        Transform walls = house.Find("Walls");
        if (walls != null)
        {
            Material wallMaterial = null;
            if (walls.childCount > 0)
            {
                Renderer r = walls.GetChild(0).GetComponent<Renderer>();
                if (r != null) wallMaterial = r.sharedMaterial;
            }

            for (int i = walls.childCount - 1; i >= 0; i--)
            {
                Undo.DestroyObjectImmediate(walls.GetChild(i).gameObject);
            }

            if (wallMaterial == null) wallMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_Wall.mat");

            // Perimeter.
            Run(walls, wallMaterial, "Front_Left", true, -6f, -12f, -7f, true, false);
            Run(walls, wallMaterial, "Front_Right", true, -6f, -5f, 12f, false, true);
            Run(walls, wallMaterial, "East_Front", false, 12f, -6f, 6f, false, true);
            Run(walls, wallMaterial, "Back_Front_Arm", true, 6f, 8f, 12f, false, true);
            Run(walls, wallMaterial, "East_Wing", false, 8f, 6f, 17f, false, true);
            Run(walls, wallMaterial, "Back_Wing", true, 17f, -12f, 8f, true, true);
            Run(walls, wallMaterial, "West", false, -12f, -6f, 17f, false, true);

            // Interior walls, with the same openings as before.
            Run(walls, wallMaterial, "Wing_Divider_Left", true, 6f, -12f, -4f, true, false);
            Run(walls, wallMaterial, "Wing_Divider_Right", true, 6f, -1f, 8f, false, true);
            // The living-room / kitchen opening stays 4 units (z = -2..2). The back half of the
            // divider is moved east to x = -1 so it no longer crosses the hallway mouth.
            Run(walls, wallMaterial, "Kitchen_Divider_Front", false, -2f, -6f, -2f, false, false);
            Run(walls, wallMaterial, "Kitchen_Divider_Back", false, -1f, 2f, 6f, false, true);
            Run(walls, wallMaterial, "Hall_West_1", false, -4f, 6f, 7.5f, false, false);
            Run(walls, wallMaterial, "Hall_West_2", false, -4f, 9.5f, 17f, false, false);
            Run(walls, wallMaterial, "Hall_East_1", false, -1f, 6f, 7.5f, false, false);
            Run(walls, wallMaterial, "Hall_East_2", false, -1f, 9.5f, 13.5f, false, false);
            Run(walls, wallMaterial, "Hall_East_3", false, -1f, 15.5f, 17f, false, false);
            Run(walls, wallMaterial, "Study_Bath_Divider", true, 11.5f, -1f, 8f, false, true);
        }

        SetFloor(house, "Floor_Front", new Vector3(0f, -0.05f, 0f), new Vector3(24f, 0.1f, 12f));
        SetFloor(house, "Floor_Wing", new Vector3(-2f, -0.05f, 11.5f), new Vector3(20f, 0.1f, 11f));

        SetLintel(house, "Lintel_Entrance", new Vector3(-6f, 2.7f, -6f), new Vector3(2f, 0.6f, WallThickness));
        SetLintel(house, "Lintel_Hallway", new Vector3(-2.5f, 2.7f, 6f), new Vector3(3f, 0.6f, WallThickness));
        SetLintel(house, "Lintel_Kitchen", new Vector3(-2f, 2.7f, 0f), new Vector3(WallThickness, 0.6f, 4f));
        SetLintel(house, "Lintel_Bedroom", new Vector3(-4f, 2.7f, 8.5f), new Vector3(WallThickness, 0.6f, 2f));
        SetLintel(house, "Lintel_Study", new Vector3(-1f, 2.7f, 8.5f), new Vector3(WallThickness, 0.6f, 2f));
        SetLintel(house, "Lintel_Bathroom", new Vector3(-1f, 2.7f, 14.5f), new Vector3(WallThickness, 0.6f, 2f));

        SetChildPosition(house, "Doors/Door_Basement", new Vector3(-2.5f, 1.2f, 16.8f));
        SetChildPosition(house, "Doors/Door_Bedroom", new Vector3(-4f, 0f, 7.52f));
        SetChildPosition(house, "Doors/Door_Study", new Vector3(-1f, 0f, 7.52f));
        SetChildPosition(house, "Doors/Door_Bathroom", new Vector3(-1f, 0f, 13.52f));

        SetChildPosition(house, "Porch/Porch_Step", new Vector3(-6f, 0.05f, -9.5f));
        SetChildPosition(house, "Porch/Porch_Platform", new Vector3(-6f, 0.1f, -7.5f));
        SetChildPosition(house, "Porch/Porch_Column_Left", new Vector3(-9.2f, 1.5f, -8.8f));
        SetChildPosition(house, "Porch/Porch_Column_Right", new Vector3(-2.8f, 1.5f, -8.8f));
    }

    // Some Kenney furniture leaves a thin NavMesh sliver inside its collider when the
    // house is baked from a scaled parent. A carving obstacle removes that sliver
    // without changing the object's size or its collider.
    static void CarveSolidFurniture(Transform world)
    {
        Transform sofa = world.Find(LR + "/loungeSofa");
        if (sofa == null) return;
        BoxCollider box = sofa.GetComponent<BoxCollider>();
        if (box == null) return;

        NavMeshObstacle obstacle = sofa.GetComponent<NavMeshObstacle>();
        if (obstacle == null) obstacle = Undo.AddComponent<NavMeshObstacle>(sofa.gameObject);
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = box.size;
        obstacle.center = box.center;
        obstacle.carving = true;
        obstacle.carveOnlyStationary = false;
        EditorUtility.SetDirty(obstacle);
    }

    static void Run(Transform parent, Material mat, string name, bool alongX, float fixedCoord,
                    float from, float to, bool extendFrom, bool extendTo)
    {
        if (extendFrom) from -= WallThickness / 2f;
        if (extendTo) to += WallThickness / 2f;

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

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Wall_" + name + "_" + (i + 1);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }

    static void SetFloor(Transform house, string name, Vector3 position, Vector3 scale)
    {
        Transform t = house.Find("Floors/" + name);
        if (t == null) return;
        Undo.RecordObject(t, "Compact floor");
        t.localPosition = position;
        t.localScale = scale;
    }

    static void SetLintel(Transform house, string name, Vector3 position, Vector3 scale)
    {
        Transform t = house.Find("Lintels/" + name);
        if (t == null) return;
        Undo.RecordObject(t, "Compact lintel");
        t.localPosition = position;
        t.localScale = scale;
    }

    static void SetChildPosition(Transform root, string path, Vector3 position)
    {
        Transform t = root.Find(path);
        if (t == null) return;
        Undo.RecordObject(t, "Compact structure");
        t.localPosition = position;
    }

    static void Dialog(string message)
    {
        if (!Application.isBatchMode)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", message, "OK");
        }
        else
        {
            Debug.Log(message);
        }
    }
}
