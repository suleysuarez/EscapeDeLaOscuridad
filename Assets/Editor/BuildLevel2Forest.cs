using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Phase 3, 4 and 5 of the forest level: builds the whole environment of Level 2 from the free
// Kenney Nature Kit models that are already in Assets/Models/Forest (trees, rocks, logs, grass,
// mushrooms, a campfire and stone paths) plus a small cabin and a helicopter made of primitives.
// It also lights the night, bakes the NavMesh and saves the scene.
// Run it from the menu: Tools > Escape > Build Level 2 Forest.
// It is safe to run more than once: it deletes and rebuilds only its own "Forest" root, so the
// building blocks are always the same and no trees pile up.
//
// Map (x to the right, z to the back, the player starts at the south edge):
//   start       (0, 0, -45)     the path goes north
//   fogata      (-25, 0, -4)    campfire with battery 1 nearby
//   torre       (0, 0, 12)      communications tower with radio on top
//   claro       (28, 0, 4)      helicopter landing
//   monster A   (-22, 0, 8)     west zone: fogata
//   monster B   (8, 0, 30)      north zone: trees
//   monster C   (30, 0, 14)     east zone: near tower/clearing, asleep until radio
// The trees are kept out of those areas, the path, and the ring of invisible walls at the border.
public static class BuildLevel2Forest
{
    const string ScenePath = "Assets/Scenes/Level2_Forest.unity";
    const string ForestName = "Forest";
    const string MaterialsFolder = "Assets/Materials/Level2";
    const string ModelsFolder = "Assets/Models/Forest";
    const string NavAssetPath = "Assets/Navigation/NavMesh_Level2.asset";

    // Keep-out areas (x, z, radius): no trees or rocks inside them.
    static readonly Vector4[] ClearAreas =
    {
        new Vector4(0f, -45f, 8f),     // player start
        new Vector4(-25f, -4f, 8f),    // fogata
        new Vector4(0f, 12f, 10f),     // torre de comunicaciones
        new Vector4(28f, 4f, 12f),     // clearing
        new Vector4(-22f, 8f, 11f),    // monster zone A
        new Vector4(8f, 30f, 11f),     // monster zone B
        new Vector4(30f, 14f, 11f)     // monster zone C
    };

    // Tree models of the kit (the palms are left out: they are not a northern forest).
    static readonly string[] PineTrees =
        { "tree_pineTallA", "tree_pineTallB", "tree_pineRoundA", "tree_pineRoundB", "tree_pineSmallA", "tree_pineDefaultA" };
    static readonly string[] LeafTrees =
        { "tree_default", "tree_detailed", "tree_oak", "tree_fat", "tree_thin", "tree_tall" };

    static readonly string[] Rocks = { "rock_largeA", "rock_largeC", "rock_tallA", "rock_tallC", "rock_smallA" };

    static System.Random rng;

    // One URP material per kind of surface of the kit. The embedded materials of the Kenney
    // models can come with the built-in shader (pink in URP), so every placed model is remapped
    // to these few materials, chosen by the name of the material inside the FBX.
    static readonly Dictionary<string, Material> natureMaterials = new Dictionary<string, Material>();

    [MenuItem("Tools/Escape/Build Level 2 Forest")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de construir el bosque.", "OK");
            return;
        }

        Scene scene = OpenOrCreateScene();
        if (!scene.IsValid())
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "No se pudo abrir la escena del Nivel 2.", "OK");
            return;
        }

        rng = new System.Random(20261212);
        natureMaterials.Clear();

        EnsureFolder("Assets/Materials");
        EnsureFolder(MaterialsFolder);
        EnsureFolder("Assets/Navigation");

        // The old environment (and the gameplay of a previous run) is removed: both builders own
        // their roots, so repeating the whole sequence never duplicates anything.
        DestroyRoot(ForestName);
        DestroyRoot(SetupLevel2Gameplay.RootName);

        GameObject forest = new GameObject(ForestName);
        Undo.RegisterCreatedObjectUndo(forest, "Build Forest");

        BuildGround(forest.transform);
        BuildTrees(forest.transform);
        BuildDetails(forest.transform);
        BuildTower(forest.transform);
        BuildCampsite(forest.transform);
        BuildClearing(forest.transform);
        BuildHelicopter(forest.transform);
        BuildLighting(forest.transform);
        BuildMarkers(forest.transform);
        BuildClimbableLinks(forest.transform);
        BakeNavMesh(forest);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuildSettings(ScenePath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeGameObject = forest;

        string report = "Bosque construido: " + ScenePath
                        + "\n\nÁrboles, rocas y vegetación del Kenney Nature Kit, torre de comunicaciones,"
                        + "\nfogata con llamas, claro de evacuación, helicóptero y NavMesh guardado en " + NavAssetPath + "."
                        + "\n\nAhora ejecuta: Tools > Escape > Setup Level 2 Gameplay.";
        Debug.Log(report);
        if (!Application.isBatchMode) EditorUtility.DisplayDialog("Escape de la oscuridad", report, "OK");
    }

    // ================================================================ scene, folders, settings

    static Scene OpenOrCreateScene()
    {
        Scene active = SceneManager.GetActiveScene();
        if (active.path == ScenePath) return active;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return default;

        if (File.Exists(ScenePath))
        {
            return EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EnsureFolder("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        return scene;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string name = Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    static void DestroyRoot(string name)
    {
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == name) Object.DestroyImmediate(root);
        }
    }

    static void AddToBuildSettings(string path)
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);

        // Enabled, and as close after Level 1 as possible (the order of the levels).
        scenes.RemoveAll(s => s.path == path);

        int level1 = scenes.FindIndex(s => s.path == "Assets/Scenes/Level1_House.unity");
        EditorBuildSettingsScene entry = new EditorBuildSettingsScene(path, true);
        if (level1 >= 0) scenes.Insert(level1 + 1, entry);
        else scenes.Add(entry);

        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // ================================================================ ground, trees and props

    static void BuildGround(Transform parent)
    {
        Material ground = MakeMaterial("Mat_Level2_Ground", new Color(0.075f, 0.105f, 0.06f), 0.05f);

        // Usar un cubo plano en el suelo (y=0) para asegurar que el NavMesh lo hornee correctamente.
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Ground";
        floor.transform.SetParent(parent, false);
        floor.transform.localPosition = Vector3.zero;
        floor.transform.localScale = new Vector3(100f, 0.1f, 100f); // 100 x 100 m
        floor.GetComponent<MeshRenderer>().sharedMaterial = ground;
        GameObjectUtility.SetStaticEditorFlags(floor, StaticEditorFlags.BatchingStatic);

        var floorCollider = floor.GetComponent<BoxCollider>();
        if (floorCollider == null) floorCollider = floor.AddComponent<BoxCollider>();
        floorCollider.isTrigger = false;

        // Invisible walls: the playable area ends here (they also close the NavMesh).
        Material invisible = MakeMaterial("Mat_Level2_Invisible", Color.black, 0f);
        Wall(parent, "EdgeNorth", new Vector3(0f, 2f, 49f), new Vector3(100f, 4f, 2f), invisible, false);
        Wall(parent, "EdgeSouth", new Vector3(0f, 2f, -49f), new Vector3(100f, 4f, 2f), invisible, false);
        Wall(parent, "EdgeEast", new Vector3(49f, 2f, 0f), new Vector3(2f, 4f, 100f), invisible, false);
        Wall(parent, "EdgeWest", new Vector3(-49f, 2f, 0f), new Vector3(2f, 4f, 100f), invisible, false);
    }

    static void Wall(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool visible)
    {
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = name;
        wall.transform.SetParent(parent, false);
        wall.transform.position = position;
        wall.transform.localScale = size;
        if (visible) wall.GetComponent<MeshRenderer>().sharedMaterial = material;
        else Object.DestroyImmediate(wall.GetComponent<MeshRenderer>());
    }

    static void BuildTrees(Transform parent)
    {
        Transform group = Group(parent, "Trees");
        List<Vector3> placed = new List<Vector3>();

        // Two rings around the map: the wall of the forest that closes the view.
        for (int i = 0; i < 44; i++)
        {
            float angle = i * Mathf.PI * 2f / 44f + Jitter(0.05f);
            float radius = 45f + Jitter(2.5f);
            Vector3 point = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Tree(group, point, Jitter(360f), 9f, 14f);
        }

        for (int i = 0; i < 16; i++)
        {
            float angle = i * Mathf.PI * 2f / 16f + Jitter(0.2f);
            float radius = 38f + Jitter(3f);
            Vector3 point = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Tree(group, point, Jitter(360f), 8f, 12f);
        }

        // Scattered trees inside the forest, never inside a clear area or on the path.
        int tries = 0;
        int placedInside = 0;
        while (placedInside < 36 && tries < 5000)
        {
            tries++;
            Vector3 point = new Vector3(Range(-40f, 40f), 0f, Range(-42f, 42f));
            if (!FreeForTree(point)) continue;

            bool tooClose = false;
            foreach (Vector3 other in placed)
            {
                if ((other - point).sqrMagnitude < 6f * 6f) { tooClose = true; break; }
            }
            if (tooClose) continue;

            Tree(group, point, Jitter(360f), 7f, 12f);
            placed.Add(point);
            placedInside++;
        }

        // Rocks and logs: visual landmarks to find the way back.
        Transform rocks = Group(parent, "Rocks");
        for (int i = 0; i < 14; i++)
        {
            Vector3 point = new Vector3(Range(-42f, 42f), 0f, Range(-44f, 44f));
            if (!FreeForTree(point)) continue;

            GameObject rock = PlaceModel(rocks, Rocks[i % Rocks.Length], point, Jitter(360f), Range(0.5f, 2.2f), true);
            if (rock != null) rock.isStatic = true;
        }

        Transform logs = Group(parent, "Logs");
        for (int i = 0; i < 4; i++)
        {
            Vector3 point = new Vector3(Range(-38f, 38f), 0f, Range(-38f, 38f));
            if (!FreeForTree(point)) continue;

            GameObject log = PlaceModel(logs, "log", point, Jitter(360f), 0.9f, true);
            if (log != null) log.isStatic = true;
        }
    }

    static void Tree(Transform parent, Vector3 position, float yaw, float minHeight, float maxHeight)
    {
        string[] pool = rng.NextDouble() < 0.65 ? PineTrees : LeafTrees;
        string model = pool[rng.Next(pool.Length)];

        GameObject tree = PlaceModel(parent, model, position, yaw, Range(minHeight, maxHeight), false);
        if (tree == null) return;

        tree.isStatic = true;

        // Only the trunk blocks: a thin capsule is enough and the NavMesh stays cheap.
        // Los colliders se añaden tras el escalado de PlaceModel, así que Unity
        // aplica la escala automáticamente: no dividir por lossyScale.
        CapsuleCollider trunk = tree.AddComponent<CapsuleCollider>();
        trunk.isTrigger = false;
        trunk.radius = 0.4f;
        trunk.height = 3f;
        trunk.center = new Vector3(0f, 1.5f, 0f);

        // El árbol bloquea al jugador pero no al NavMesh (monstruos caminan entre árboles).
        var trunkModifier = trunk.gameObject.AddComponent<NavMeshModifier>();
        trunkModifier.ignoreFromBuild = true;
    }

    static void BuildDetails(Transform parent)
    {
        Transform grass = Group(parent, "Grass");
        for (int i = 0; i < 34; i++)
        {
            Vector3 point = new Vector3(Range(-42f, 42f), 0f, Range(-44f, 44f));
            if (!FreeForTree(point)) continue;
            string model = rng.NextDouble() < 0.5 ? "grass" : "grass_large";
            GameObject tuft = PlaceModel(grass, model, point, Jitter(360f), Range(0.25f, 0.5f), false);
            if (tuft != null) tuft.isStatic = true;
        }

        Transform mushrooms = Group(parent, "Mushrooms");
        for (int i = 0; i < 10; i++)
        {
            Vector3 point = new Vector3(Range(-38f, 38f), 0f, Range(-40f, 40f));
            if (!FreeForTree(point)) continue;
            string model = rng.NextDouble() < 0.5 ? "mushroom_red" : "mushroom_tan";
            GameObject mushroom = PlaceModel(mushrooms, model, point, Jitter(360f), Range(0.15f, 0.3f), false);
            if (mushroom != null) mushroom.isStatic = true;
        }

        // Stones of the path: a visual guide from the start to the tower (and to the clearing).
        Transform path = Group(parent, "Path");
        for (int i = 0; i < 18; i++)
        {
            float z = Mathf.Lerp(-42f, 12f, i / 17f);
            Vector3 point = new Vector3(Mathf.Sin(i * 0.7f) * 0.8f, 0f, z);
            GameObject stone = PlaceModel(path, "path_stone", point, Jitter(360f), Range(0.3f, 0.55f), false);
            if (stone != null) stone.isStatic = true;
        }
        for (int i = 0; i < 8; i++)
        {
            float t = i / 7f;
            Vector3 point = new Vector3(Mathf.Lerp(4f, 24f, t), 0f, Mathf.Lerp(12f, 6f, t));
            GameObject stone = PlaceModel(path, "path_stone", point, Jitter(360f), Range(0.3f, 0.5f), false);
            if (stone != null) stone.isStatic = true;
        }
    }

    static bool FreeForTree(Vector3 point)
    {
        // The path from the start to the tower.
        if (Mathf.Abs(point.x) < 4.5f && point.z > -44f && point.z < 14f) return false;

        foreach (Vector4 area in ClearAreas)
        {
            float dx = point.x - area.x;
            float dz = point.z - area.y;
            if (dx * dx + dz * dz < area.z * area.z) return false;
        }

        return true;
    }

    // ================================================================ torre de vigilancia de madera abandonada

    [MenuItem("Tools/Escape/Fix Tower Interior")]
    public static void FixTowerInterior()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de modificar la torre.", "OK");
            return;
        }

        GameObject forest = GameObject.Find(ForestName);
        if (forest == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "No se encontró 'Forest' en la escena.", "OK");
            return;
        }

        Transform oldTower = forest.transform.Find("Tower");
        if (oldTower != null) Object.DestroyImmediate(oldTower.gameObject);

        BuildTower(forest.transform);

        // Reconectar RadioStation con HelicopterRescue y MonsterC si existen en Gameplay.
        RadioStation station = Object.FindFirstObjectByType<RadioStation>();
        if (station != null)
        {
            HelicopterSequence heli = Object.FindFirstObjectByType<HelicopterSequence>();
            if (heli != null) station.helicopter = heli;

            GameObject monsterC = GameObject.Find("MonsterC");
            if (monsterC != null) station.dormantMonster = monsterC;
            EditorUtility.SetDirty(station);
        }

        // Actualizar OffMeshLink de la escalera si existe ClimbLinks.
        Transform climbLinks = forest.transform.Find("ClimbLinks");
        if (climbLinks != null)
        {
            Object.DestroyImmediate(climbLinks.gameObject);
            BuildClimbableLinks(forest.transform);
        }

        BakeNavMesh(forest);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("Fix Tower Interior: torre ampliada, hueco de escalera abierto, radio mejorada y NavMesh actualizado.");
    }

    static void BuildTower(Transform parent)
    {
        Transform tower = Group(parent, "Tower");
        tower.position = new Vector3(0f, 0f, 12f);

        // Cargar el modelo .fbx de la torre (watchtower.FBX tiene eje Z vertical y PreRotation -90 en X).
        GameObject towerAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Furniture/watchtower.FBX");
        GameObject towerModel = null;

        // 18m da un interior de cabina amplio (~3.46m x 3.46m) para caminar y girar libremente en 3ra persona.
        const float targetHeight = 18f;
        float towerHeight = targetHeight;
        float scaleFactor = 1f;

        if (towerAsset != null)
        {
            towerModel = Object.Instantiate(towerAsset, tower);
            towerModel.name = "TowerModel";
            towerModel.transform.localPosition = Vector3.zero;
            // Preservar la orientación original del FBX (PreRotation -90° en X pone el eje Z vertical).
            towerModel.transform.localRotation = towerAsset.transform.localRotation;
            towerModel.transform.localScale = Vector3.one;

            Bounds bounds = GetExactWorldBounds(towerModel);
            if (bounds.size.y > 0.01f)
            {
                scaleFactor = targetHeight / bounds.size.y;
                towerModel.transform.localScale = Vector3.one * scaleFactor;
                bounds = GetExactWorldBounds(towerModel);
            }

            // Centrar la malla en X/Z sobre Tower (watchtower.FBX tiene pivote desplazado) y apoyar la base en y = 0.
            towerModel.transform.position += new Vector3(
                tower.position.x - bounds.center.x,
                tower.position.y - bounds.min.y,
                tower.position.z - bounds.center.z);
            bounds = GetExactWorldBounds(towerModel);
            towerHeight = bounds.size.y;

            // Aplicar material de madera muy mojada, envejecida y con musgo húmedo.
            Material wetTowerMat = CreateWetTowerWoodMaterial();
            foreach (Renderer r in towerModel.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = wetTowerMat;
                r.sharedMaterials = mats;
            }

            // Let the physics-based NavMesh bake respect the tower walls and stairs.
            foreach (MeshFilter mesh in towerModel.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mesh.sharedMesh == null || mesh.GetComponent<Collider>() != null) continue;
                MeshCollider meshCollider = mesh.gameObject.AddComponent<MeshCollider>();
                meshCollider.sharedMesh = mesh.sharedMesh;
            }
        }
        else
        {
            Debug.LogWarning("Build Level 2 Forest: no se pudo cargar Assets/Models/Furniture/watchtower.FBX.");
        }

        // Altura real de la plataforma superior en watchtower.FBX (~80.13% de la altura total).
        float platformY = towerHeight * 0.8013f;
        float ladderScale = towerHeight / 14f;
        // Offset exacto de la escalera respecto al centro de la malla en watchtower.FBX.
        Vector3 ladderOffset = new Vector3(-0.72f * ladderScale, 0f, -0.34f * ladderScale);

        // Materiales húmedos para accesorios (mesa, radio, farol, charcos).
        Material wetWood = MakeMaterial("Mat_Level2_WetWood", new Color(0.18f, 0.14f, 0.10f), 0.72f);
        Material wetWoodDark = MakeMaterial("Mat_Level2_WetWoodDark", new Color(0.10f, 0.08f, 0.07f), 0.78f);
        Material wetMoss = MakeMaterial("Mat_Level2_WetMoss", new Color(0.09f, 0.16f, 0.07f), 0.45f);
        Material wetPuddle = MakeMaterial("Mat_Level2_WetPuddle", new Color(0.04f, 0.06f, 0.07f), 0.96f);
        Material glassDark = MakeMaterial("Mat_Level2_GlassDark", new Color(0.08f, 0.10f, 0.12f), 0.92f);
        Material radioBody = MakeMaterial("Mat_Level2_RadioBody", new Color(0.14f, 0.16f, 0.14f), 0.45f);
        Material radioMetal = MakeMaterial("Mat_Level2_RadioMetal", new Color(0.32f, 0.34f, 0.36f), 0.75f);
        Material radioNeedle = MakeMaterial("Mat_Level2_RadioNeedle", new Color(0.90f, 0.20f, 0.15f), 0.5f,
            new Color(0.90f, 0.20f, 0.15f) * 0.4f);
        Material radioDialGlow = MakeMaterial("Mat_Level2_RadioDialGlow", new Color(0.85f, 0.72f, 0.35f), 0.5f,
            new Color(0.95f, 0.75f, 0.35f) * 0.65f);
        Material radioLedGlow = MakeMaterial("Mat_Level2_RadioLedGlow", new Color(0.65f, 0.08f, 0.06f), 0.4f,
            new Color(0.85f, 0.10f, 0.08f) * 0.9f);
        Material lanternGlass = MakeMaterial("Mat_Level2_LanternGlass", new Color(0.95f, 0.65f, 0.30f), 0.85f,
            new Color(1f, 0.68f, 0.32f) * 1.6f);

        // ---- Suelo sólido transitable dividido en 4 losas alrededor del hueco de la escalera ----
        // Landing widening is limited to the radio area. The imported tower remains at
        // its original size and one continuous upper landing surrounds the stair opening.
        float fy = platformY - 0.05f;
        Box(tower, "FloorNorth", new Vector3(0f, fy, 1.825f), new Vector3(5.2f, 0.10f, 1.55f), wetWoodDark, true);
        Box(tower, "FloorSouth", new Vector3(0f, fy, -1.825f), new Vector3(5.2f, 0.10f, 1.55f), wetWoodDark, true);
        Box(tower, "FloorEast", new Vector3(1.25f, fy, 0f), new Vector3(2.7f, 0.10f, 2.1f), wetWoodDark, true);
        Box(tower, "FloorWest", new Vector3(-2.2f, fy, 0f), new Vector3(0.8f, 0.10f, 2.1f), wetWoodDark, true);

        // Marco de madera visible alrededor del hueco de la escalera
        Box(tower, "HatchFrameN", new Vector3(-0.95f, platformY + 0.02f, 1.05f), new Vector3(1.70f, 0.04f, 0.06f), wetWood, false);
        Box(tower, "HatchFrameS", new Vector3(-0.95f, platformY + 0.02f, -1.05f), new Vector3(1.70f, 0.04f, 0.06f), wetWood, false);
        Box(tower, "HatchFrameE", new Vector3(-0.10f, platformY + 0.02f, 0f), new Vector3(0.06f, 0.04f, 2.1f), wetWood, false);
        Box(tower, "HatchFrameW", new Vector3(-1.80f, platformY + 0.02f, 0f), new Vector3(0.06f, 0.04f, 2.1f), wetWood, false);

        Transform colliders = Group(tower, "TowerColliders");
        colliders.localPosition = Vector3.zero;
        // Barandas perimetrales bajas (1.15m) para evitar caídas sin bloquear al jugador ni el techo.
        AddInvisibleBoxCollider(colliders, "RailNorth", new Vector3(0f, platformY + 0.58f, 2.53f), new Vector3(5.2f, 1.15f, 0.14f));
        AddInvisibleBoxCollider(colliders, "RailSouth", new Vector3(0f, platformY + 0.58f, -2.53f), new Vector3(5.2f, 1.15f, 0.14f));
        AddInvisibleBoxCollider(colliders, "RailEast", new Vector3(2.53f, platformY + 0.58f, 0f), new Vector3(0.14f, 1.15f, 5.2f));
        AddInvisibleBoxCollider(colliders, "RailWest", new Vector3(-2.53f, platformY + 0.58f, 0f), new Vector3(0.14f, 1.15f, 5.2f));
        // Soportes en el suelo para los 4 pilares principales.
        AddInvisibleBoxCollider(colliders, "LegNW", new Vector3(-2.25f, 2f, 2.25f), new Vector3(0.45f, 4f, 0.45f));
        AddInvisibleBoxCollider(colliders, "LegNE", new Vector3(2.25f, 2f, 2.25f), new Vector3(0.45f, 4f, 0.45f));
        AddInvisibleBoxCollider(colliders, "LegSW", new Vector3(-2.25f, 2f, -2.25f), new Vector3(0.45f, 4f, 0.45f));
        AddInvisibleBoxCollider(colliders, "LegSE", new Vector3(2.25f, 2f, -2.25f), new Vector3(0.45f, 4f, 0.45f));

        // ---- Charcos y musgo en las esquinas, sin estorbar el paso ----
        Transform wetDetails = Group(tower, "WetDetails");
        wetDetails.localPosition = Vector3.zero;
        Box(wetDetails, "PlatformPuddleA", new Vector3(-0.20f, platformY + 0.008f, -1.05f),
            new Vector3(0.85f, 0.01f, 0.55f), wetPuddle, false);
        Box(wetDetails, "PlatformPuddleB", new Vector3(0.95f, platformY + 0.008f, -0.55f),
            new Vector3(0.60f, 0.01f, 0.60f), wetPuddle, false);
        Box(wetDetails, "PlatformMossA", new Vector3(-1.35f, platformY + 0.015f, 1.25f),
            new Vector3(0.35f, 0.025f, 0.35f), wetMoss, false);
        Box(wetDetails, "PlatformMossB", new Vector3(1.30f, platformY + 0.015f, -1.25f),
            new Vector3(0.30f, 0.025f, 0.35f), wetMoss, false);

        // ---- Radio de emergencia sobre mesa en esquina trasera derecha (espacio central libre) ----
        Transform radioTable = Group(tower, "RadioTable");
        radioTable.localPosition = new Vector3(0.80f, platformY + 0.56f, 0.90f);

        Box(radioTable, "TableTop", Vector3.zero, new Vector3(1.05f, 0.06f, 0.70f), wetWood);
        Box(radioTable, "TableLegNW", new Vector3(-0.43f, -0.28f, -0.28f), new Vector3(0.08f, 0.55f, 0.08f), wetWoodDark, false);
        Box(radioTable, "TableLegNE", new Vector3(0.43f, -0.28f, -0.28f), new Vector3(0.08f, 0.55f, 0.08f), wetWoodDark, false);
        Box(radioTable, "TableLegSW", new Vector3(-0.43f, -0.28f, 0.28f), new Vector3(0.08f, 0.55f, 0.08f), wetWoodDark, false);
        Box(radioTable, "TableLegSE", new Vector3(0.43f, -0.28f, 0.28f), new Vector3(0.08f, 0.55f, 0.08f), wetWoodDark, false);

        GameObject radioGo = Box(radioTable, "RadioStation", new Vector3(0f, 0.23f, 0f),
            new Vector3(0.82f, 0.44f, 0.48f), radioBody, false);
        // Rugged, clearly readable field-radio silhouette: metal corner guards, a carry handle,
        // and a raised bezel make the prop read as equipment rather than a plain box.
        Box(radioGo.transform, "RadioBezel", new Vector3(0f, 0.015f, -0.247f), new Vector3(0.74f, 0.34f, 0.025f), radioMetal, false);
        Box(radioGo.transform, "RadioFaceInset", new Vector3(0f, 0.015f, -0.265f), new Vector3(0.68f, 0.29f, 0.018f), glassDark, false);
        Box(radioGo.transform, "RadioHandleTop", new Vector3(0f, 0.27f, 0.015f), new Vector3(0.40f, 0.035f, 0.035f), radioMetal, false);
        Box(radioGo.transform, "RadioHandleLeft", new Vector3(-0.18f, 0.22f, 0.015f), new Vector3(0.035f, 0.12f, 0.035f), radioMetal, false);
        Box(radioGo.transform, "RadioHandleRight", new Vector3(0.18f, 0.22f, 0.015f), new Vector3(0.035f, 0.12f, 0.035f), radioMetal, false);
        for (int side = -1; side <= 1; side += 2)
        {
            Box(radioGo.transform, "RadioCornerGuard" + side, new Vector3(side * 0.36f, -0.16f, -0.245f), new Vector3(0.07f, 0.06f, 0.025f), radioMetal, false);
        }
        // Panel frontal metálico y bisel superior
        Box(radioGo.transform, "RadioFaceplate", new Vector3(0f, 0f, -0.278f), new Vector3(0.62f, 0.25f, 0.02f), glassDark, false);
        Box(radioGo.transform, "RadioTopTrim", new Vector3(0f, 0.205f, 0f), new Vector3(0.84f, 0.035f, 0.49f), radioMetal, false);
        // Rejilla de altavoz con ranuras horizontales a la izquierda
        Box(radioGo.transform, "RadioSpeakerBg", new Vector3(-0.16f, -0.01f, -0.205f), new Vector3(0.18f, 0.18f, 0.01f), wetWoodDark, false);
        for (int s = 0; s < 4; s++)
        {
            Box(radioGo.transform, "SpeakerSlat" + s, new Vector3(-0.16f, -0.06f + s * 0.04f, -0.212f),
                new Vector3(0.16f, 0.012f, 0.01f), radioMetal, false);
        }
        // Dial de frecuencia iluminado con aguja roja
        Box(radioGo.transform, "RadioDial", new Vector3(0.11f, 0.06f, -0.208f), new Vector3(0.24f, 0.08f, 0.012f), radioDialGlow, false);
        Box(radioGo.transform, "RadioNeedle", new Vector3(0.08f, 0.06f, -0.216f), new Vector3(0.014f, 0.075f, 0.008f), radioNeedle, false);
        // Perillas cilíndricas metálicas
        CreateCylinderPart(radioGo.transform, "RadioKnob1", new Vector3(0.05f, -0.06f, -0.215f), Quaternion.Euler(90f, 0f, 0f),
            new Vector3(0.055f, 0.02f, 0.055f), radioMetal);
        CreateCylinderPart(radioGo.transform, "RadioKnob2", new Vector3(0.17f, -0.06f, -0.215f), Quaternion.Euler(90f, 0f, 0f),
            new Vector3(0.055f, 0.02f, 0.055f), radioMetal);
        // LED de estado
        Box(radioGo.transform, "RadioLed", new Vector3(-0.22f, 0.10f, -0.21f), new Vector3(0.035f, 0.035f, 0.012f), radioLedGlow, false);
        // Micrófono de mano acoplado al costado derecho
        Box(radioGo.transform, "RadioMic", new Vector3(0.35f, 0.01f, -0.05f), new Vector3(0.05f, 0.15f, 0.07f), radioBody, false);
        // Antena telescópica cilíndrica con base y punta
        CreateCylinderPart(radioGo.transform, "RadioAntennaBase", new Vector3(0.24f, 0.21f, 0.10f), Quaternion.identity,
            new Vector3(0.045f, 0.04f, 0.045f), radioMetal);
        CreateCylinderPart(radioGo.transform, "RadioAntenna", new Vector3(0.24f, 0.48f, 0.10f), Quaternion.identity,
            new Vector3(0.018f, 0.28f, 0.018f), radioMetal);
        Box(radioGo.transform, "RadioAntennaTip", new Vector3(0.24f, 0.76f, 0.10f), new Vector3(0.028f, 0.028f, 0.028f), radioDialGlow, false);

        Interactable radioInteractable = radioGo.AddComponent<Interactable>();
        radioInteractable.promptText = "Usar la radio";

        BoxCollider radioBox = radioGo.AddComponent<BoxCollider>();
        radioBox.center = new Vector3(0f, 0.08f, 0f);
        radioBox.size = new Vector3(0.75f, 0.50f, 0.52f);

        RadioStation radioStation = radioGo.AddComponent<RadioStation>();
        radioStation.requiredBatteries = 3;
        Transform ledTransform = radioGo.transform.Find("RadioLed");
        radioStation.ledRenderer = ledTransform != null ? ledTransform.GetComponent<Renderer>() : null;

        // ---- Triggers de escalada (subir y bajar con la tecla E) ----
        GameObject ladderBase = new GameObject("LadderBaseTrigger");
        ladderBase.transform.SetParent(tower, false);
        ladderBase.transform.localPosition = new Vector3(ladderOffset.x, 0.9f, ladderOffset.z);
        BoxCollider baseCollider = ladderBase.AddComponent<BoxCollider>();
        baseCollider.isTrigger = true;
        baseCollider.size = new Vector3(1.2f, 1.8f, 1.2f);

        // El trigger superior se coloca justo junto al hueco sobre el suelo firme (x = -0.10) para no caer por el hueco.
        GameObject ladderPlatform = new GameObject("LadderPlatformTrigger");
        ladderPlatform.transform.SetParent(tower, false);
        ladderPlatform.transform.localPosition = new Vector3(0.75f, platformY + 0.55f, -0.44f);
        BoxCollider platformCollider = ladderPlatform.AddComponent<BoxCollider>();
        platformCollider.isTrigger = true;
        platformCollider.size = new Vector3(1.4f, 2.0f, 1.8f);

        System.Type ladderType = GetTypeByName("LadderClimb");
        if (ladderType != null)
        {
            ladderBase.AddComponent(ladderType);
            ladderPlatform.AddComponent(ladderType);
        }

        // ---- Iluminación tenue y cálida en el interior de la cabina, plataforma y base ----
        GameObject lanternGo = new GameObject("Lantern");
        lanternGo.transform.SetParent(tower, false);
        lanternGo.transform.localPosition = new Vector3(-0.95f, platformY + 0.35f, 0.95f);
        Box(lanternGo.transform, "LanternPole", new Vector3(0f, -0.18f, 0f), new Vector3(0.07f, 0.36f, 0.07f), wetWoodDark, false);
        Box(lanternGo.transform, "LanternBody", new Vector3(0f, 0.12f, 0f), new Vector3(0.24f, 0.30f, 0.24f), lanternGlass, false);
        Box(lanternGo.transform, "LanternTop", new Vector3(0f, 0.31f, 0f), new Vector3(0.32f, 0.10f, 0.32f), wetWoodDark, false);

        Light lanternLight = lanternGo.AddComponent<Light>();
        lanternLight.type = LightType.Point;
        lanternLight.color = new Color(1f, 0.72f, 0.40f);
        lanternLight.range = 16f;
        lanternLight.intensity = 2.6f;
        lanternLight.shadows = LightShadows.None;

        GameObject interiorLightGo = new GameObject("TowerInteriorLight");
        interiorLightGo.transform.SetParent(tower, false);
        interiorLightGo.transform.localPosition = new Vector3(0.3f, platformY + 1.6f, 0.2f);
        Light interiorLight = interiorLightGo.AddComponent<Light>();
        interiorLight.type = LightType.Point;
        interiorLight.color = new Color(1f, 0.78f, 0.52f);
        interiorLight.range = 10f;
        interiorLight.intensity = 1.4f;
        interiorLight.shadows = LightShadows.None;

        GameObject towerLight = new GameObject("TowerLight");
        towerLight.transform.SetParent(tower, false);
        towerLight.transform.localPosition = new Vector3(0f, platformY * 0.45f, -1.8f);
        Light towerLightComp = towerLight.AddComponent<Light>();
        towerLightComp.type = LightType.Point;
        towerLightComp.color = new Color(0.90f, 0.72f, 0.52f);
        towerLightComp.range = 18f;
        towerLightComp.intensity = 1.8f;
        towerLightComp.shadows = LightShadows.None;

        GameObject ladderLight = new GameObject("LadderLight");
        ladderLight.transform.SetParent(tower, false);
        ladderLight.transform.localPosition = new Vector3(ladderOffset.x, 1.3f, ladderOffset.z);
        Light ladderLightComp = ladderLight.AddComponent<Light>();
        ladderLightComp.type = LightType.Point;
        ladderLightComp.color = new Color(1f, 0.70f, 0.38f);
        ladderLightComp.range = 8f;
        ladderLightComp.intensity = 1.3f;
        ladderLightComp.shadows = LightShadows.None;

        tower.gameObject.isStatic = false;
    }

    static Material CreateWetTowerWoodMaterial()
    {
        const int size = 256;
        string albedoPath = MaterialsFolder + "/Tex_Level2_TowerWetWood_Albedo.png";
        string bumpPath = MaterialsFolder + "/Tex_Level2_TowerWetWood_Bump.png";

        Texture2D albedo = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Texture2D bump = new Texture2D(size, size, TextureFormat.RGBA32, true);

        System.Random texRng = new System.Random(1987);
        float[,] heights = new float[size, size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                float v = y / (float)size;

                // Vetas verticales de madera envejecida + tablones
                float plank = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 8f));
                float seam = plank < 0.08f ? 0.55f : 1f;
                float grain = Mathf.PerlinNoise(u * 42f, v * 5f) * 0.5f + Mathf.PerlinNoise(u * 18f, v * 12f) * 0.5f;
                float rainStreak = Mathf.PerlinNoise(u * 14f + 3.1f, v * 2.2f);
                float dampPatch = Mathf.PerlinNoise(u * 4.5f + 7.4f, v * 4.5f + 1.9f);
                float mossMask = Mathf.Clamp01((Mathf.PerlinNoise(u * 6f + 11.2f, v * 6f + 5.7f) - 0.62f) * 3.5f);

                // Base oscura empapada (evitando negro puro para que conserve lectura con luz tenue)
                float lum = Mathf.Lerp(0.18f, 0.36f, grain) * seam;
                if (rainStreak > 0.55f) lum *= 0.72f;
                if (dampPatch > 0.58f) lum *= 0.78f;

                Color woodCol = new Color(lum * 1.15f, lum * 0.88f, lum * 0.66f, 1f);
                Color mossCol = new Color(0.07f, 0.14f, 0.05f, 1f);
                Color finalCol = Color.Lerp(woodCol, mossCol, mossMask * 0.7f);

                // Alpha = Smoothness: zonas muy mojadas con brillo húmedo (0.78-0.90), musgo más mate (0.28)
                float wetness = Mathf.Clamp01(0.55f + rainStreak * 0.35f + (dampPatch > 0.55f ? 0.15f : 0f));
                float smoothness = Mathf.Lerp(wetness * 0.90f, 0.28f, mossMask);
                finalCol.a = Mathf.Clamp(smoothness, 0.22f, 0.92f);

                // Pequeñas gotas brillantes en bordes
                if (texRng.NextDouble() < 0.004 && seam > 0.9f)
                {
                    finalCol.a = 0.96f;
                }

                albedo.SetPixel(x, y, finalCol);
                heights[x, y] = grain * seam * 0.8f + mossMask * 0.2f;
            }
        }

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float hL = heights[(x - 1 + size) % size, y];
                float hR = heights[(x + 1) % size, y];
                float hD = heights[x, (y - 1 + size) % size];
                float hU = heights[x, (y + 1) % size];
                Vector3 n = new Vector3((hL - hR) * 2.4f, (hD - hU) * 2.4f, 1f).normalized;
                bump.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f));
            }
        }

        albedo.Apply();
        bump.Apply();

        File.WriteAllBytes(albedoPath, albedo.EncodeToPNG());
        File.WriteAllBytes(bumpPath, bump.EncodeToPNG());
        Object.DestroyImmediate(albedo);
        Object.DestroyImmediate(bump);

        AssetDatabase.ImportAsset(albedoPath, ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset(bumpPath, ImportAssetOptions.ForceUpdate);

        TextureImporter bumpImporter = AssetImporter.GetAtPath(bumpPath) as TextureImporter;
        if (bumpImporter != null && bumpImporter.textureType != TextureImporterType.NormalMap)
        {
            bumpImporter.textureType = TextureImporterType.NormalMap;
            bumpImporter.SaveAndReimport();
        }

        Texture2D albedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        Texture2D bumpTex = AssetDatabase.LoadAssetAtPath<Texture2D>(bumpPath);

        Material mat = MakeMaterial("Mat_Level2_TowerWetWood", Color.white, 0.88f);
        mat.SetTexture("_BaseMap", albedoTex);
        mat.SetTexture("_BumpMap", bumpTex);
        mat.SetFloat("_BumpScale", 0.65f);
        mat.SetFloat("_Metallic", 0.05f);
        // Usar el canal alfa del BaseMap como mapa de smoothness (1 = Albedo Alpha en URP Lit)
        mat.SetFloat("_SmoothnessTextureChannel", 1f);
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Obtener los bounds combinados de todos los renderers en un objeto y sus hijos
    static void CreateCylinderPart(Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
    {
        GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cyl.name = name;
        cyl.transform.SetParent(parent, false);
        cyl.transform.localPosition = localPos;
        cyl.transform.localRotation = localRot;
        cyl.transform.localScale = localScale;
        cyl.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(cyl.GetComponent<Collider>());
    }

    static void AddInvisibleBoxCollider(Transform parent, string name, Vector3 localPos, Vector3 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        BoxCollider col = go.AddComponent<BoxCollider>();
        col.size = size;
    }

    static Bounds GetExactWorldBounds(GameObject go)
    {
        MeshFilter[] filters = go.GetComponentsInChildren<MeshFilter>(true);
        bool hasBounds = false;
        Bounds worldBounds = new Bounds(go.transform.position, Vector3.zero);

        foreach (MeshFilter mf in filters)
        {
            if (mf.sharedMesh == null) continue;
            Bounds localB = mf.sharedMesh.bounds;
            Matrix4x4 m = mf.transform.localToWorldMatrix;

            for (int ix = -1; ix <= 1; ix += 2)
            for (int iy = -1; iy <= 1; iy += 2)
            for (int iz = -1; iz <= 1; iz += 2)
            {
                Vector3 corner = localB.center + Vector3.Scale(localB.extents, new Vector3(ix, iy, iz));
                Vector3 worldPt = m.MultiplyPoint3x4(corner);
                if (!hasBounds)
                {
                    worldBounds = new Bounds(worldPt, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    worldBounds.Encapsulate(worldPt);
                }
            }
        }

        return worldBounds;
    }

    static void SaveClipAsWav(string path, AudioClip clip)
    {
        float[] samples = new float[clip.samples * clip.channels];
        clip.GetData(samples, 0);

        using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (BinaryWriter bw = new BinaryWriter(fs))
        {
            int dataBytes = samples.Length * 2;
            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataBytes);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1);
            bw.Write((short)clip.channels);
            bw.Write(clip.frequency);
            bw.Write(clip.frequency * clip.channels * 2);
            bw.Write((short)(clip.channels * 2));
            bw.Write((short)16);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            bw.Write(dataBytes);

            foreach (float s in samples)
            {
                short pcm = (short)(Mathf.Clamp(s, -1f, 1f) * 32767f);
                bw.Write(pcm);
            }
        }
    }

    static Bounds GetCombinedBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }
        return bounds;
    }

    // ================================================================ fogata (con partículas de llama)

    static void BuildCampsite(Transform parent)
    {
        Transform camp = Group(parent, "Campsite");
        camp.position = new Vector3(-25f, 0f, -4f);

        PlaceModel(camp, "campfire_logs", Vector3.zero, 25f, 1.4f, false);
        PlaceModel(camp, "campfire_stones", Vector3.zero, 25f, 1.7f, false);
        PlaceModel(camp, "log_large", new Vector3(2.6f, 0f, 1.2f), 70f, 0.8f, true);
        PlaceModel(camp, "stump_old", new Vector3(-2.4f, 0f, 0.8f), 0f, 0.6f, true);

        // ---- Partículas de llamas ----
        GameObject flames = new GameObject("Flames");
        flames.transform.SetParent(camp, false);
        flames.transform.localPosition = new Vector3(0f, 0.6f, 0f);

        ParticleSystem flamePS = flames.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = flamePS.main;
        main.duration = 1f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.5f, 0f, 0.9f),
            new Color(1f, 0.9f, 0.2f, 0.7f));
        main.gravityModifier = -0.3f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 60;

        ParticleSystem.EmissionModule emission = flamePS.emission;
        emission.rateOverTime = 25f;

        ParticleSystem.ShapeModule shape = flamePS.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 25f;
        shape.radius = 0.35f;
        shape.position = new Vector3(0f, 0.05f, 0f);
        shape.rotation = new Vector3(0f, 0f, 0f);

        ParticleSystem.ColorOverLifetimeModule colorOverLife = flamePS.colorOverLifetime;
        colorOverLife.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        colorOverLife.color = new ParticleSystem.MinMaxGradient(gradient);

        ParticleSystemRenderer flameRenderer = flames.GetComponent<ParticleSystemRenderer>();
        flameRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        var flameMat = MakeMaterial("Mat_Level2_Flame", new Color(1f, 0.5f, 0f, 0.9f), 0f,
            new Color(1f, 0.4f, 0f) * 2f);
        flameRenderer.sharedMaterial = flameMat;
        flameMat.renderQueue = 3000;
        flameRenderer.sortMode = ParticleSystemSortMode.None;
        flameRenderer.alignment = ParticleSystemRenderSpace.View;

        // ---- Partículas de humo ----
        GameObject smoke = new GameObject("Smoke");
        smoke.transform.SetParent(camp, false);
        smoke.transform.localPosition = new Vector3(0f, 1.2f, 0f);

        ParticleSystem smokePS = smoke.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule smokeMain = smokePS.main;
        smokeMain.duration = 2f;
        smokeMain.loop = true;
        smokeMain.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f);
        smokeMain.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
        smokeMain.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        smokeMain.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f);
        smokeMain.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.4f, 0.4f, 0.4f, 0.6f),
            new Color(0.2f, 0.2f, 0.2f, 0f));
        smokeMain.gravityModifier = -0.1f;
        smokeMain.simulationSpace = ParticleSystemSimulationSpace.World;
        smokeMain.maxParticles = 40;

        ParticleSystem.EmissionModule smokeEmission = smokePS.emission;
        smokeEmission.rateOverTime = 8f;

        ParticleSystem.ShapeModule smokeShape = smokePS.shape;
        smokeShape.shapeType = ParticleSystemShapeType.Cone;
        smokeShape.angle = 15f;
        smokeShape.radius = 0.2f;
        smokeShape.position = new Vector3(0f, 0.05f, 0f);

        ParticleSystemRenderer smokeRenderer = smoke.GetComponent<ParticleSystemRenderer>();
        smokeRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        var smokeMat = MakeMaterial("Mat_Level2_Smoke", new Color(0.4f, 0.4f, 0.4f, 0.6f), 0f);
        smokeRenderer.sharedMaterial = smokeMat;
        smokeRenderer.sortMode = ParticleSystemSortMode.None;
        smokeRenderer.alignment = ParticleSystemRenderSpace.View;

        // ---- Luz cálida de la fogata (ilumina árboles y suelo cercanos) ----
        GameObject fireLightObject = new GameObject("FireLight");
        fireLightObject.transform.SetParent(camp, false);
        fireLightObject.transform.localPosition = new Vector3(0f, 0.9f, 0f);

        Light fireLight = fireLightObject.AddComponent<Light>();
        fireLight.type = LightType.Point;
        fireLight.color = new Color(1f, 0.5f, 0.2f);
        fireLight.range = 10f;
        fireLight.intensity = 1.4f;
        fireLight.shadows = LightShadows.None;

        // Variación de intensidad para que el fuego parpadee suavemente.
        System.Type flickerType = System.Type.GetType("FireLightFlicker");
        if (flickerType != null)
        {
            var flicker = fireLightObject.AddComponent(flickerType);
            flickerType.GetProperty("minIntensity")?.SetValue(flicker, 1.0f);
            flickerType.GetProperty("maxIntensity")?.SetValue(flicker, 1.8f);
            flickerType.GetProperty("speed")?.SetValue(flicker, 3f);
        }

        // Preferir el audio de fogata existente en Assets/Audio/fogata_loop.mp3.
        AudioClip fireClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/fogata_loop.mp3");
        if (fireClip == null)
        {
            System.Type proceduralSoundsType = GetTypeByName("ProceduralSounds");
            if (proceduralSoundsType != null)
            {
                var fireMethod = proceduralSoundsType.GetMethod("Fire");
                if (fireMethod != null) fireClip = fireMethod.Invoke(null, null) as AudioClip;
            }
        }

        // Fallback: si no se pudo crear el clip por reflection, crear un sonido de crepitido simple aquí.
        if (fireClip == null)
        {
            const int rate = 22050;
            const float duration = 2f;
            int count = (int)(rate * duration);
            int fade = (int)(rate * 0.2f);
            float[] data = new float[count + fade];
            System.Random rng = new System.Random(101);
            float low = 0f, mid = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                low += (noise - low) * 0.2f;
                mid += (noise - mid) * 0.7f;
                float pop = rng.NextDouble() < 0.02f ? (float)rng.NextDouble() * 0.4f : 0f;
                float swell = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 0.8f * t + 1f);
                float sample = (0.5f * low + 0.3f * (mid - low) + pop) * swell * 0.06f;
                data[i] = (float)System.Math.Tanh(sample * 1.5f);
            }

            for (int i = 0; i < fade; i++)
                data[count + i] = data[i];

            fireClip = AudioClip.Create("FireFallback", data.Length, 1, rate, false);
            fireClip.SetData(data, 0);
            Debug.Log("[BuildLevel2Forest] Fallback fire clip created.");
        }

        if (fireClip != null)
        {
            // Si es un clip en memoria, guardarlo como .wav persistente para que no se pierda al guardar la escena.
            if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(fireClip)))
            {
                EnsureFolder("Assets/Audio");
                string wavPath = "Assets/Audio/CampfireLoop.wav";
                SaveClipAsWav(wavPath, fireClip);
                AssetDatabase.ImportAsset(wavPath, ImportAssetOptions.ForceUpdate);
                AudioClip savedFireClip = AssetDatabase.LoadAssetAtPath<AudioClip>(wavPath);
                if (savedFireClip != null) fireClip = savedFireClip;
            }

            GameObject fireSoundGo = new GameObject("FireSound");
            fireSoundGo.transform.SetParent(camp, false);
            fireSoundGo.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            AudioSource fireAudio = fireSoundGo.AddComponent<AudioSource>();
            fireAudio.clip = fireClip;
            fireAudio.loop = true;
            fireAudio.spatialBlend = 1f;
            fireAudio.minDistance = 3f;
            fireAudio.maxDistance = 25f;
            fireAudio.volume = 0.85f;
            fireAudio.playOnAwake = true;
            Debug.Log("[BuildLevel2Forest] Fire AudioSource created with clip: " + AssetDatabase.GetAssetPath(fireClip));
        }
        else
        {
            Debug.LogWarning("[BuildLevel2Forest] No se pudo crear el clip de audio de la fogata.");
        }
    }

    static void BuildClearing(Transform parent)
    {
        Transform clearing = Group(parent, "Clearing");
        clearing.position = new Vector3(28f, 0f, 4f);

        GameObject circle = PlaceModelWidth(clearing, "path_stoneCircle", Vector3.zero, 0f, 10f, false);
        if (circle != null) circle.isStatic = true;

        // Marker of the landing point: a small cross of stones (not a collider).
        for (int i = 0; i < 4; i++)
        {
            float angle = i * Mathf.PI * 0.5f;
            PlaceModelWidth(clearing, "rock_smallFlatA",
                new Vector3(Mathf.Cos(angle) * 2.2f, 0f, Mathf.Sin(angle) * 2.2f), Jitter(360f), 0.8f, false);
        }
    }

    static void BuildHelicopter(Transform parent)
    {
        Transform helicopter = Group(parent, "Helicopter");
        helicopter.position = new Vector3(62f, 20f, 40f);
        helicopter.rotation = Quaternion.Euler(0f, -140f, 0f);

        Material body = MakeMaterial("Mat_Level2_HeliBody", new Color(0.13f, 0.15f, 0.17f), 0.45f);
        Material dark = MakeMaterial("Mat_Level2_HeliDark", new Color(0.05f, 0.05f, 0.06f), 0.2f);
        Material glass = MakeMaterial("Mat_Level2_HeliGlass", new Color(0.25f, 0.35f, 0.4f), 0.9f,
            new Color(0.25f, 0.4f, 0.5f) * 0.25f);

        Box(helicopter, "Body", new Vector3(0f, 0f, 0f), new Vector3(2.2f, 1.6f, 4.2f), body);
        Box(helicopter, "Nose", new Vector3(0f, -0.1f, 2.4f), new Vector3(1.8f, 1.2f, 1.2f), glass, false);
        Box(helicopter, "TailBoom", new Vector3(0f, 0.3f, -4f), new Vector3(0.45f, 0.45f, 4.2f), body, false);
        Box(helicopter, "TailFin", new Vector3(0f, 0.9f, -5.8f), new Vector3(0.12f, 1.1f, 0.8f), body, false);
        Box(helicopter, "SkidLeft", new Vector3(-1.1f, -1.1f, 0f), new Vector3(0.12f, 0.12f, 3.4f), dark);
        Box(helicopter, "SkidRight", new Vector3(1.1f, -1.1f, 0f), new Vector3(0.12f, 0.12f, 3.4f), dark);
        Box(helicopter, "Mast", new Vector3(0f, 1.05f, 0f), new Vector3(0.18f, 0.5f, 0.18f), dark, false);

        // Rotors: empty pivots with thin blades so the code only has to turn them.
        Transform main = Group(helicopter, "MainRotor");
        main.localPosition = new Vector3(0f, 1.3f, 0f);
        Box(main, "BladeA", Vector3.zero, new Vector3(7f, 0.06f, 0.35f), dark, false);
        Box(main, "BladeB", Vector3.zero, new Vector3(0.35f, 0.06f, 7f), dark, false);

        Transform tail = Group(helicopter, "TailRotor");
        tail.localPosition = new Vector3(0.35f, 0.9f, -5.9f);
        tail.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Box(tail, "BladeA", Vector3.zero, new Vector3(1.8f, 0.05f, 0.2f), dark, false);
        Box(tail, "BladeB", Vector3.zero, new Vector3(0.2f, 0.05f, 1.8f), dark, false);

        // Navigation lights (red, green and white at the tail) and the searchlight.
        Transform navLights = Group(helicopter, "NavigationLights");
        Material red = MakeMaterial("Mat_Level2_LightRed", new Color(1f, 0.1f, 0.08f), 0.2f, new Color(1f, 0.08f, 0.06f) * 3f);
        Material green = MakeMaterial("Mat_Level2_LightGreen", new Color(0.1f, 1f, 0.25f), 0.2f, new Color(0.08f, 1f, 0.2f) * 3f);
        Material white = MakeMaterial("Mat_Level2_LightWhite", new Color(1f, 1f, 0.95f), 0.2f, new Color(1f, 1f, 0.9f) * 3f);

        Box(navLights, "Red", new Vector3(-1.2f, 0.2f, 1.6f), Vector3.one * 0.14f, red, false);
        Box(navLights, "Green", new Vector3(1.2f, 0.2f, 1.6f), Vector3.one * 0.14f, green, false);
        Box(navLights, "White", new Vector3(0f, 1f, -5.8f), Vector3.one * 0.12f, white, false);
        navLights.gameObject.SetActive(false);

        GameObject spotlight = new GameObject("Spotlight");
        spotlight.transform.SetParent(helicopter, false);
        spotlight.transform.localPosition = new Vector3(0f, -0.7f, 1.8f);
        spotlight.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
        Light spot = spotlight.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = new Color(1f, 0.95f, 0.8f);
        spot.range = 55f;
        spot.spotAngle = 50f;
        spot.intensity = 6f;
        spot.shadows = LightShadows.None;
        spotlight.SetActive(false);

        // The lights of the scene are found by name by the Setup.
        helicopter.gameObject.SetActive(true);
    }

    static void BuildLighting(Transform parent)
    {
        Transform lights = Group(parent, "Lighting");

        GameObject moonGo = new GameObject("Moonlight");
        moonGo.transform.SetParent(lights, false);
        moonGo.transform.rotation = Quaternion.Euler(46f, -28f, 0f);
        Light moon = moonGo.AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.color = new Color(0.45f, 0.5f, 0.7f);
        moon.intensity = 0.2f; // más oscuro que antes (0.38)
        moon.shadows = LightShadows.Soft;
        moon.shadowStrength = 0.75f;

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.008f, 0.01f, 0.015f); // aún más oscuro
        RenderSettings.skybox = null;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.01f, 0.012f, 0.018f); // niebla más oscura
        RenderSettings.fogDensity = 0.022f; // niebla más densa (era 0.018)
    }

    static void BuildMarkers(Transform parent)
    {
        Transform markers = Group(parent, "Markers");

        Marker(markers, "PlayerSpawn", new Vector3(0f, 0f, -45f), Quaternion.identity);
        Marker(markers, "HelicopterStart", new Vector3(62f, 20f, 40f), Quaternion.Euler(0f, -140f, 0f));
        Marker(markers, "HelicopterLanding", new Vector3(28f, 0f, 4f), Quaternion.Euler(0f, -140f, 0f));
    }

    static Transform Marker(Transform parent, string name, Vector3 position, Quaternion rotation)
    {
        GameObject marker = new GameObject(name);
        marker.transform.SetParent(parent, false);
        marker.transform.SetPositionAndRotation(position, rotation);
        return marker.transform;
    }

    // ================================================================ enlaces de escalada (monstruos suben a la torre y árboles)

    static void BuildClimbableLinks(Transform parent)
    {
        Transform links = Group(parent, "ClimbLinks");

        // ---- Torre: escalera de suelo a plataforma (el extremo superior apoya en FloorEast junto al hueco) ----
        Vector3 towerBase = new Vector3(0f, 0f, 12f);
        Vector3 ladderStart = towerBase + new Vector3(-0.93f, 0.05f, -0.44f);
        // End well inside the walkable platform; placing it on the hatch edge can leave
        // the NavMeshLink disconnected after agent-radius erosion.
        Vector3 ladderEnd = towerBase + new Vector3(0.75f, 14.42f, -0.44f);
        AddOffMeshLink(links, "TowerLadder", ladderStart, ladderEnd, true);

        // ---- Árbol escalable 1: cerca de la fogata ----
        Vector3 tree1Base = new Vector3(-28f, 0f, -2f);
        Vector3 tree1Start = tree1Base + new Vector3(0f, 0.2f, 0f);
        Vector3 tree1End = tree1Base + new Vector3(0f, 4.5f, 0f);
        AddOffMeshLink(links, "TreeClimb1", tree1Start, tree1End, true);

        // ---- Árbol escalable 2: cerca del claro ----
        Vector3 tree2Base = new Vector3(24f, 0f, 2f);
        Vector3 tree2Start = tree2Base + new Vector3(0f, 0.2f, 0f);
        Vector3 tree2End = tree2Base + new Vector3(0f, 4.5f, 0f);
        AddOffMeshLink(links, "TreeClimb2", tree2Start, tree2End, true);

        // ---- Árbol escalable 3: zona norte ----
        Vector3 tree3Base = new Vector3(6f, 0f, 32f);
        Vector3 tree3Start = tree3Base + new Vector3(0f, 0.2f, 0f);
        Vector3 tree3End = tree3Base + new Vector3(0f, 4.5f, 0f);
        AddOffMeshLink(links, "TreeClimb3", tree3Start, tree3End, true);
    }

    static void AddOffMeshLink(Transform parent, string name, Vector3 start, Vector3 end, bool bidirectional)
    {
        GameObject linkGo = new GameObject(name);
        linkGo.transform.SetParent(parent, false);

        GameObject startGo = new GameObject("Start");
        startGo.transform.SetParent(linkGo.transform, false);
        startGo.transform.position = start;

        GameObject endGo = new GameObject("End");
        endGo.transform.SetParent(linkGo.transform, false);
        endGo.transform.position = end;

        NavMeshLink link = linkGo.AddComponent<NavMeshLink>();
        link.startTransform = startGo.transform;
        link.endTransform = endGo.transform;
        link.bidirectional = bidirectional;
        link.costModifier = 1;
        link.width = name == "TowerLadder" ? 1.2f : 0.5f;
        link.autoUpdate = true;
        link.activated = true;
    }

    // ================================================================ NavMesh

    static void BakeNavMesh(GameObject forest)
    {
        // The door of the cabin is not part of the bake (the monster opens it), like in level 1.
        foreach (Door door in forest.GetComponentsInChildren<Door>(true))
        {
            NavMeshModifier modifier = door.GetComponent<NavMeshModifier>();
            if (modifier == null) modifier = door.gameObject.AddComponent<NavMeshModifier>();
            modifier.ignoreFromBuild = true;
            modifier.applyToChildren = true;
        }

        NavMeshSurface surface = forest.GetComponent<NavMeshSurface>();
        if (surface == null) surface = forest.AddComponent<NavMeshSurface>();

        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = ~0;
        surface.agentTypeID = NavMesh.GetSettingsByIndex(0).agentTypeID;
        surface.defaultArea = 0;
        surface.minRegionArea = 0.1f; // más pequeño para que no filtre regiones
        surface.buildHeightMesh = true; // mejor navegación

        NavMeshData old = surface.navMeshData;
        string oldPath = old != null && AssetDatabase.Contains(old) ? AssetDatabase.GetAssetPath(old) : null;
        surface.RemoveData();
        surface.navMeshData = null;
        if (!string.IsNullOrEmpty(oldPath)) AssetDatabase.DeleteAsset(oldPath);

        Physics.SyncTransforms();
        surface.BuildNavMesh();

        if (surface.navMeshData == null)
        {
            Debug.LogError("Build Level 2 Forest: no se pudo hornear el NavMesh.");
            return;
        }

        AssetDatabase.DeleteAsset(NavAssetPath);
        AssetDatabase.CreateAsset(surface.navMeshData, NavAssetPath);
        EditorUtility.SetDirty(surface);

        // Quick check: the four points the player must be able to walk to.
        CheckNavPoint("inicio", new Vector3(0f, 0f, -45f));
        CheckNavPoint("fogata", new Vector3(-25f, 0f, -4f));
        CheckNavPoint("plataforma de la torre", new Vector3(0f, 0f, 12f));
        CheckNavPoint("claro", new Vector3(28f, 0f, 4f));
        CheckNavPoint("campamento", new Vector3(-25f, 0f, -4f));
    }

    static void CheckNavPoint(string name, Vector3 point)
    {
        NavMeshHit hit;
        if (!NavMesh.SamplePosition(point, out hit, 5f, NavMesh.AllAreas))
        {
            Debug.LogWarning("Build Level 2 Forest: no hay NavMesh cerca de " + name + " " + point);
        }
    }

    // ================================================================ helpers

    static Transform Group(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static GameObject Box(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material, bool collider = true)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = localPosition;
        box.transform.localScale = size;
        box.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (!collider) Object.DestroyImmediate(box.GetComponent<Collider>());
        return box;
    }

    // Places a Kenney model resting on the ground. 'position' is in the parent's local space,
    // scaled so that the model's height is 'height'.
    static GameObject PlaceModel(Transform parent, string model, Vector3 position, float yaw, float height,
                                 bool boxCollider)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "/" + model + ".fbx");
        if (asset == null)
        {
            Debug.LogWarning("Build Level 2 Forest: falta el modelo " + model);
            return null;
        }

        Vector3 world = parent.TransformPoint(position);
        GameObject go = Object.Instantiate(asset, world, Quaternion.Euler(0f, yaw, 0f), parent);
        go.name = model;
        ApplyNatureMaterials(go);

        Bounds bounds = CombinedBounds(go);
        if (bounds.size.y > 0.01f)
        {
            float factor = height / bounds.size.y;
            go.transform.localScale = Vector3.Scale(go.transform.localScale, Vector3.one * factor);
        }

        // Rest it on the floor at 'position' (the model pivot is not always at its base).
        bounds = CombinedBounds(go);
        go.transform.position += Vector3.up * (world.y - bounds.min.y);

        if (boxCollider) AddBoxCollider(go);
        return go;
    }

    // Places a model scaled by its footprint (stones, campfire), not by its height.
    static GameObject PlaceModelWidth(Transform parent, string model, Vector3 position, float yaw, float width, bool boxCollider)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "/" + model + ".fbx");
        if (asset == null)
        {
            Debug.LogWarning("Build Level 2 Forest: falta el modelo " + model);
            return null;
        }

        Vector3 world = parent.TransformPoint(position);
        GameObject go = Object.Instantiate(asset, world, Quaternion.Euler(0f, yaw, 0f), parent);
        go.name = model;
        ApplyNatureMaterials(go);

        Bounds bounds = CombinedBounds(go);
        float footprint = Mathf.Max(bounds.size.x, bounds.size.z);
        if (footprint > 0.01f)
        {
            float factor = width / footprint;
            go.transform.localScale = Vector3.Scale(go.transform.localScale, Vector3.one * factor);
        }

        bounds = CombinedBounds(go);
        go.transform.position += Vector3.up * (world.y - bounds.min.y);

        if (boxCollider) AddBoxCollider(go);
        return go;
    }

    static void AddBoxCollider(GameObject go)
    {
        Bounds bounds = CombinedBounds(go);
        Vector3 scale = go.transform.lossyScale;

        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = go.transform.InverseTransformPoint(bounds.center);
        box.size = new Vector3(bounds.size.x / Mathf.Max(0.01f, scale.x),
                               bounds.size.y / Mathf.Max(0.01f, scale.y),
                               bounds.size.z / Mathf.Max(0.01f, scale.z)) * 0.75f;
    }

    static Bounds CombinedBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    // Replaces the materials embedded in a Kenney model with the URP materials of this level.
    // It keeps one material per submesh (trunk and leaves, for example), choosing the colour by
    // the name of the original material ("woodBark", "leafsGreen", "stone"...).
    static void ApplyNatureMaterials(GameObject go)
    {
        foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            if (materials == null || materials.Length == 0) continue;

            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = NatureMaterial(materials[i] != null ? materials[i].name : "");
            }

            renderer.sharedMaterials = materials;
        }
    }

    static Material NatureMaterial(string sourceName)
    {
        string name = string.IsNullOrEmpty(sourceName) ? "default" : sourceName.ToLowerInvariant();

        string key;
        Color color;
        float smoothness = 0.05f;

        if (name.Contains("leaf") || name.Contains("plant") || name.Contains("pine"))
        {
            if (name.Contains("fall")) { key = "LeavesAutumn"; color = new Color(0.42f, 0.22f, 0.07f); }
            else if (name.Contains("dark") || name.Contains("pine")) { key = "LeavesPine"; color = new Color(0.07f, 0.16f, 0.09f); }
            else { key = "Leaves"; color = new Color(0.11f, 0.26f, 0.12f); }
        }
        else if (name.Contains("grass") || name.Contains("flower"))
        {
            key = "Grass";
            color = new Color(0.14f, 0.25f, 0.1f);
        }
        else if (name.Contains("wood") || name.Contains("bark") || name.Contains("log") || name.Contains("stump"))
        {
            if (name.Contains("inner")) { key = "WoodInner"; color = new Color(0.48f, 0.35f, 0.19f); }
            else if (name.Contains("birch")) { key = "WoodBirch"; color = new Color(0.56f, 0.52f, 0.44f); }
            else if (name.Contains("dark")) { key = "WoodDark"; color = new Color(0.12f, 0.08f, 0.05f); }
            else { key = "Bark"; color = new Color(0.22f, 0.14f, 0.08f); }
        }
        else if (name.Contains("stone") || name.Contains("rock") || name.Contains("cliff"))
        {
            if (name.Contains("dark")) { key = "StoneDark"; color = new Color(0.19f, 0.19f, 0.18f); }
            else { key = "Stone"; color = new Color(0.34f, 0.34f, 0.32f); }
        }
        else if (name.Contains("dirt") || name.Contains("ground") || name.Contains("path"))
        {
            key = "Dirt";
            color = new Color(0.24f, 0.2f, 0.15f);
        }
        else if (name.Contains("mushroom"))
        {
            if (name.Contains("tan")) { key = "MushroomTan"; color = new Color(0.52f, 0.4f, 0.24f); }
            else { key = "MushroomRed"; color = new Color(0.5f, 0.13f, 0.1f); }
        }
        else if (name.Contains("carpet") || name.Contains("fabric") || name.Contains("cloth"))
        {
            key = "Fabric";
            color = new Color(0.4f, 0.35f, 0.28f);
            smoothness = 0f;
        }
        else if (name.Contains("water"))
        {
            key = "Water";
            color = new Color(0.08f, 0.13f, 0.16f);
            smoothness = 0.7f;
        }
        else
        {
            key = "Stone";
            color = new Color(0.3f, 0.3f, 0.28f);
        }

        Material material;
        if (natureMaterials.TryGetValue(key, out material) && material != null) return material;

        material = MakeMaterial("Mat_Level2_Nature" + key, color, smoothness);
        natureMaterials[key] = material;
        return material;
    }

    static Material MakeMaterial(string name, Color color, float smoothness, Color? emission = null)
    {
        string path = MaterialsFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);

        if (emission.HasValue)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission.Value);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }

        EditorUtility.SetDirty(material);
        return material;
    }

    static float Range(float min, float max)
    {
        return min + (float)rng.NextDouble() * (max - min);
    }

    static float Jitter(float amount)
    {
        return Range(-amount, amount);
    }

    // Busca un tipo por nombre en todos los assemblies cargados (útil para tipos del assembly de runtime
    // desde un script de Editor, que no puede referenciarlos directamente).
    static System.Type GetTypeByName(string typeName)
    {
        foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
        {
            var t = asm.GetType(typeName);
            if (t != null) return t;
        }
        return null;
    }
}
