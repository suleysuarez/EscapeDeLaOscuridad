using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Phase 5 to 8 of the forest level: places the player and the three monsters (from the prefabs),
// builds the battery, the radio, the HUD and the rescue helicopter, wires everything and saves.
// Run it after "Tools > Escape > Build Level 2 Forest" (it needs the NavMesh to place the spawns).
// Safe to run more than once: it deletes its own "Level2Gameplay" root and the camera and rebuilds them.
//
// Three monsters, one AI:
//   MonsterA  west zone   patrols from the start
//   MonsterB  north zone  patrols from the start
//   MonsterC  east zone   asleep (inactive) until the radio sends the signal
// Each one has its own patrolRoot, so MonsterBrain, MonsterSenses, MonsterNavigation, MonsterAudio
// and the ScareDirector work with them without a second AI.
public static class SetupLevel2Gameplay
{
    public const string RootName = "Level2Gameplay";
    const string ScenePath = "Assets/Scenes/Level2_Forest.unity";
    const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
    const string MonsterPrefabPath = "Assets/Prefabs/Monster.prefab";
    const string MaterialsFolder = "Assets/Materials/Level2";
    const string IconsFolder = "Assets/UI/Icons";

    const string HelicopterRootPath = "Forest/Helicopter";
    const string StartMarkerPath = "Forest/Markers/HelicopterStart";
    const string LandingMarkerPath = "Forest/Markers/HelicopterLanding";

    static readonly Vector3 PlayerSpawn = new Vector3(0f, 0f, -45f);
    // Batería 1: junto a la fogata (sobre el tronco viejo).
    static readonly Vector3 Battery1Position = new Vector3(-23f, 0.2f, -2f);
    // Batería 2: en un árbol elevado, sobre una plataforma de madera (accesible).
    static readonly Vector3 Battery2Position = new Vector3(8f, 0.5f, 32f);
    // Batería 3: escondida entre rocas y vegetación.
    static readonly Vector3 Battery3Position = new Vector3(36f, 0.2f, 14f);

    // The three areas, with the centre and the radius where their patrol points are looked for.
    // The areas overlap the routes of the level on purpose: the west one covers the camp and the
    // path to battery 1, the north one the tree zone and battery 2, the east one the tower and clearing.
    static readonly Vector3[] ZoneCentres =
    {
        new Vector3(-22f, 0f, 8f),
        new Vector3(8f, 0f, 30f),
        new Vector3(30f, 0f, 14f)
    };
    static readonly float[] ZoneRadii = { 14f, 14f, 12f };
    static readonly string[] ZoneNames = { "ZoneA", "ZoneB", "ZoneC" };

    [MenuItem("Tools/Escape/Setup Level 2 Gameplay")]
    public static void Setup()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de configurar el Nivel 2.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!File.Exists(ScenePath))
            {
                EditorUtility.DisplayDialog("Escape de la oscuridad",
                    "Primero ejecuta Tools > Escape > Build Level 2 Forest.", "OK");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        GameObject monsterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabPath);
        if (playerPrefab == null || monsterPrefab == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad",
                "Faltan los prefabs. Ejecuta antes Tools > Escape > Create Reusable Prefabs.", "OK");
            return;
        }

        Transform helicopterRoot = FindByPath(HelicopterRootPath);
        Transform helicopterStart = FindByPath(StartMarkerPath);
        Transform helicopterLanding = FindByPath(LandingMarkerPath);
        if (helicopterRoot == null || helicopterStart == null || helicopterLanding == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad",
                "No encuentro el helicóptero ni sus marcadores. Ejecuta Build Level 2 Forest.", "OK");
            return;
        }

        // Navigation is needed to place the agents, the patrol points and the spawns.
        NavMeshHit probe;
        if (!NavMesh.SamplePosition(PlayerSpawn, out probe, 6f, NavMesh.AllAreas))
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad",
                "El NavMesh del Nivel 2 no está horneado. Ejecuta Build Level 2 Forest.", "OK");
            return;
        }

        EnsureFolder(MaterialsFolder);

        DestroyRoot(RootName);
        DestroyRoot("Level2Systems");
        DestroyRoot("Main Camera");
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "Player") Object.DestroyImmediate(root);
        }

        GameObject gameplay = new GameObject(RootName);

        GameObject player = BuildPlayer(gameplay.transform, playerPrefab);
        Transform cameraRig = BuildCamera(player.transform);

        GameObject gameFlow = Group(gameplay.transform, "GameFlow").gameObject;
        Level2Spawns spawns = gameFlow.AddComponent<Level2Spawns>();
        Level2Objectives objectives = gameFlow.AddComponent<Level2Objectives>();
        gameFlow.AddComponent<NightAtmosphere>();
        gameFlow.AddComponent<AmbientAudio>();
        gameFlow.AddComponent<FearAudio>();
        gameFlow.AddComponent<CaptureSequence>();

        ScareDirector scares = gameFlow.AddComponent<ScareDirector>();
        scares.allowDoorAjar = false;    // there are no bedroom/study doors in a forest
        scares.firstScareDelay = 45f;

        objectives.helicopterArrivalTime = 14f; // the flight from the start point lasts about 11 s

        // ---- Monsters and their own patrol areas ----
        Transform zonesRoot = Group(gameplay.transform, "MonsterZones");
        Transform monstersRoot = Group(gameplay.transform, "Monsters");

        List<Level2Spawns.MonsterPlacement> placements = new List<Level2Spawns.MonsterPlacement>();
        MonsterBrain[] brains = new MonsterBrain[3];

        for (int i = 0; i < 3; i++)
        {
            Transform zone = Group(zonesRoot, ZoneNames[i]);
            zone.position = ZoneCentres[i];

            List<Transform> points = BuildPatrolPoints(zone, ZoneCentres[i], ZoneRadii[i], i);

            Vector3 spawn = points.Count > 0 ? points[0].position : ZoneCentres[i];
            Vector3 onMesh;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(spawn, out hit, 8f, NavMesh.AllAreas)) onMesh = hit.position;
            else onMesh = spawn;

            GameObject monster = (GameObject)PrefabUtility.InstantiatePrefab(monsterPrefab, monstersRoot);
            monster.name = "Monster" + (char)('A' + i);
            monster.transform.position = onMesh;
            monster.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            MonsterBrain brain = monster.GetComponent<MonsterBrain>();
            brain.patrolRoot = zone;
            brain.debugIndex = i;
            brain.showDebug = false;
            // Aún más difícil: menos gracia, patrulla más rápida, menos espera, menos tiempo quieto.
            brain.initialGracePeriod = i == 2 ? 0f : 8f + i * 3f;
            brain.patrolWait = new Vector2(1f, 2.5f);
            brain.minPatrolDistance = 8f;
            brain.observeChance = 0.35f;

            MonsterNavigation navigation = monster.GetComponent<MonsterNavigation>();
            if (navigation != null)
            {
                navigation.walkSpeed = 3.0f;
                navigation.runSpeed = i == 2 ? 6.0f : 5.8f;
            }

            MonsterSenses senses = monster.GetComponent<MonsterSenses>();
            if (senses != null)
            {
                // Más visión y conciencia más rápida: más difícil esconderse.
                senses.viewDistanceDark = 16f;
                senses.viewDistanceLit = 30f;
                senses.gainPerSecond = 1.2f;
                senses.closeRadius = 4f; // te notas más de cerca
            }

            brains[i] = brain;
            placements.Add(new Level2Spawns.MonsterPlacement { monster = brain, spawnPoints = points });
        }

        // The third one is asleep until the radio sends the signal (RadioStation wakes it).
        brains[2].gameObject.SetActive(false);

        // ---- Player start and the items he escaped with ----
        Transform playerSpawn = Group(gameplay.transform, "PlayerSpawn");
        playerSpawn.position = new Vector3(PlayerSpawn.x, 1.02f, PlayerSpawn.z);
        playerSpawn.rotation = Quaternion.identity;
        player.transform.position = playerSpawn.position;

        spawns.playerSpawnPoint = playerSpawn;
        spawns.monsters = placements;
        spawns.minPlayerDistance = 34f;
        spawns.minMonsterDistance = 24f;
        spawns.startingItem = "Linterna";

        // ---- Tres baterías y radio en la torre ----
        GameObject battery1 = BuildBattery1(gameplay.transform);
        GameObject battery2 = BuildBattery2(gameplay.transform);
        GameObject battery3 = BuildBattery3(gameplay.transform);
        RadioParts radio = BuildRadio(gameplay.transform);

        ConfigurePlayerItems(player, battery1, battery2, battery3);

        // ---- Helicopter and the end of the level ----
        HelicopterSequence rescue = BuildRescue(gameplay.transform, helicopterRoot, helicopterStart, helicopterLanding);
        radio.station.helicopter = rescue;
        radio.station.dormantMonster = brains[2].gameObject;

        // The camera sits where CameraFollow expects it (player + fixed offset of level 1).
        cameraRig.position = player.transform.position + new Vector3(-12.7f, 13f, -12.7f);
        cameraRig.rotation = Quaternion.Euler(36f, 45f, 0f);
        CameraViewSwitch view = cameraRig.GetComponent<CameraViewSwitch>();
        if (view != null) view.startInFirstPerson = true;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeGameObject = gameplay;

        string report = "Nivel 2 jugable: jugador, tres monstruos (el tercero dormido), batería,"
                        + "\nradio, HUD de objetivos, helicóptero y final. Escena guardada."
                        + "\n\nComprueba con Tools > Escape > Validate Level 2.";
        Debug.Log(report);
        if (!Application.isBatchMode) EditorUtility.DisplayDialog("Escape de la oscuridad", report, "OK");
    }

    // ================================================================ player and camera

    static GameObject BuildPlayer(Transform parent, GameObject prefab)
    {
        GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        player.name = "Player";

        PlayerItems items = player.GetComponent<PlayerItems>();
        if (items != null)
        {
            // Level 1 keeps its own list: this instance is the one of the forest.
            items.icons.Clear();
            items.icons.Add(new PlayerItems.ItemIcon
            {
                itemName = "Linterna",
                icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconsFolder + "/Icon_Flashlight.png")
            });
            items.icons.Add(new PlayerItems.ItemIcon
            {
                itemName = "Bateria",
                icon = MakeBatteryIcon()
            });
        }

        // The forest is much darker and more open than the house: the same spot light of level 1
        // would barely reach the trees. It is still the same light (MonsterSenses reads it).
        TuneFlashlight(player);

        return player;
    }

    static void TuneFlashlight(GameObject player)
    {
        FlashlightController controller = player.GetComponentInChildren<FlashlightController>(true);
        Light spot = controller != null ? controller.GetComponent<Light>() : null;
        if (spot == null && controller != null) spot = controller.GetComponentInChildren<Light>(true);

        if (spot == null)
        {
            foreach (Light candidate in player.GetComponentsInChildren<Light>(true))
            {
                if (candidate.type == LightType.Spot) { spot = candidate; break; }
            }
        }

        if (spot == null) return;

        spot.type = LightType.Spot;
        spot.range = Mathf.Max(spot.range, 35f);   // más alcance para el bosque oscuro
        spot.intensity = Mathf.Max(spot.intensity, 8f); // más intensa
        spot.spotAngle = 110f;                      // cono más amplio
        spot.innerSpotAngle = 50f;
        spot.shadows = LightShadows.None; // Intel UHD: sin sombras en tiempo real

        FlashlightBeam beam = spot.GetComponent<FlashlightBeam>();
        if (beam != null)
        {
            beam.beamLength = 9f;
            beam.beamAlpha = 0.085f;
        }
    }

    static Transform BuildCamera(Transform player)
    {
        GameObject cameraGo = new GameObject("Main Camera");
        cameraGo.tag = "MainCamera";

        Camera camera = cameraGo.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 6.5f;
        camera.nearClipPlane = 0.3f;
        camera.farClipPlane = 400f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.fieldOfView = 60f;

        cameraGo.AddComponent<AudioListener>();

        CameraFollow follow = cameraGo.AddComponent<CameraFollow>();
        follow.target = player;

        CameraViewSwitch view = cameraGo.AddComponent<CameraViewSwitch>();
        view.startInFirstPerson = true;

        UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;

        return cameraGo.transform;
    }

    // ================================================================ patrol points

    static List<Transform> BuildPatrolPoints(Transform zone, Vector3 centre, float radius, int seed)
    {
        System.Random random = new System.Random(3101 + seed);
        List<Transform> points = new List<Transform>();
        List<Vector3> used = new List<Vector3>();

        int tries = 0;
        while (points.Count < 9 && tries < 500)
        {
            tries++;

            double angle = random.NextDouble() * System.Math.PI * 2.0;
            double distance = radius * (0.55 + random.NextDouble() * 0.45);
            Vector3 candidate = centre + new Vector3((float)System.Math.Cos(angle) * (float)distance, 0f,
                                                     (float)System.Math.Sin(angle) * (float)distance);

            NavMeshHit hit;
            if (!NavMesh.SamplePosition(candidate, out hit, 5f, NavMesh.AllAreas)) continue;

            bool tooClose = false;
            foreach (Vector3 other in used)
            {
                if ((other - hit.position).sqrMagnitude < 4.5f * 4.5f) { tooClose = true; break; }
            }
            if (tooClose) continue;

            GameObject point = new GameObject("Point" + (points.Count + 1).ToString("00"));
            point.transform.SetParent(zone, false);
            point.transform.position = hit.position;
            point.transform.rotation = Quaternion.identity;
            point.AddComponent<MonsterPatrolPoint>();

            points.Add(point.transform);
            used.Add(hit.position);
        }

        if (points.Count < 3)
        {
            Debug.LogWarning("Setup Level 2 Gameplay: very few patrol points for " + zone.name);
        }

        return points;
    }

    // ================================================================ pickups and radio

    // ================================================================ tres baterías

    static GameObject BuildBattery1(Transform parent)
    {
        // Batería 1: junto a la fogata, sobre el tronco viejo.
        return BuildBatteryAt(parent, "Battery1", Battery1Position,
            "Recoger batería 1/3", "Has encontrado la batería 1 de 3",
            new Vector3(0f, 0.35f, 0f));
    }

    static GameObject BuildBattery2(Transform parent)
    {
        // Batería 2: en un árbol elevado, sobre una plataforma de madera.
        return BuildBatteryAt(parent, "Battery2", Battery2Position,
            "Recoger batería 2/3", "Has encontrado la batería 2 de 3",
            new Vector3(0f, 0.35f, 0f));
    }

    static GameObject BuildBattery3(Transform parent)
    {
        // Batería 3: escondida entre rocas y vegetación.
        return BuildBatteryAt(parent, "Battery3", Battery3Position,
            "Recoger batería 3/3", "Has encontrado la batería 3 de 3",
            new Vector3(0f, 0.35f, 0f));
    }

    static GameObject BuildBatteryAt(Transform parent, string name, Vector3 position,
        string promptText, string pickupMessage, Vector3 glowOffset)
    {
        Material shell = MakeMaterial("Mat_Level2_Battery", new Color(0.12f, 0.16f, 0.12f), 0.35f);
        Material band = MakeMaterial("Mat_Level2_BatteryBand", new Color(0.85f, 0.7f, 0.12f), 0.4f,
            new Color(1f, 0.8f, 0.1f) * 1.2f);

        GameObject battery = new GameObject(name);
        battery.transform.SetParent(parent, false);
        battery.transform.position = position;
        battery.transform.rotation = Quaternion.Euler(0f, 35f, 0f);

        Box(battery.transform, "Body", Vector3.zero, new Vector3(0.34f, 0.2f, 0.2f), shell, false);
        Box(battery.transform, "Band", new Vector3(0.06f, 0f, 0f), new Vector3(0.1f, 0.22f, 0.22f), band, false);
        Box(battery.transform, "Tip", new Vector3(0.19f, 0.02f, 0f), new Vector3(0.06f, 0.1f, 0.1f), band, false);

        BoxCollider box = battery.AddComponent<BoxCollider>();
        box.size = new Vector3(0.45f, 0.3f, 0.3f);

        Interactable interactable = battery.AddComponent<Interactable>();
        interactable.promptText = promptText;

        Level2Pickup pickup = battery.AddComponent<Level2Pickup>();
        pickup.itemName = name; // "Battery1", "Battery2", "Battery3"
        pickup.pickupMessage = pickupMessage;
        pickup.isRadioBattery = true;

        // Glow so it can be seen in the dark.
        GameObject glow = new GameObject("Glow");
        glow.transform.SetParent(battery.transform, false);
        glow.transform.localPosition = glowOffset;

        Light light = glow.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.78f, 0.35f);
        light.range = 3.5f;
        light.intensity = 0.9f;
        light.shadows = LightShadows.None;

        return battery;
    }

    struct RadioParts
    {
        public RadioStation station;
    }

    static RadioParts BuildRadio(Transform parent)
    {
        // Buscar la radio que ya está construida en la torre (BuildTower crea "Tower/RadioTable/RadioStation").
        // La torre está en (0, 0, 12), la radio está sobre la mesa de la torre.
        GameObject radio = GameObject.Find("Tower/RadioTable/RadioStation");
        if (radio == null)
        {
            // Fallback: buscar cualquier objeto llamado RadioStation en la escena.
            radio = GameObject.Find("RadioStation");
        }

        if (radio == null)
        {
            Debug.LogWarning("Build Level 2 Gameplay: no se encontró el objeto de radio en la torre. Se creará uno nuevo.");
            radio = new GameObject("RadioStation");
            radio.transform.SetParent(parent, false);
            radio.transform.position = new Vector3(0f, 11.2f, 11.6f);
            radio.transform.rotation = Quaternion.identity;

            Box(radio.transform, "Body", Vector3.zero, new Vector3(0.62f, 0.28f, 0.3f), MakeMaterial("Mat_Level2_RadioBody", new Color(0.16f, 0.14f, 0.11f), 0.35f), false);
            Box(radio.transform, "Panel", new Vector3(0f, 0.02f, -0.155f), new Vector3(0.5f, 0.15f, 0.02f), MakeMaterial("Mat_Level2_RadioPanel", new Color(0.08f, 0.08f, 0.08f), 0.2f), false);
            Box(radio.transform, "Dial", new Vector3(-0.1f, 0.03f, -0.17f), new Vector3(0.22f, 0.07f, 0.01f), MakeMaterial("Mat_Level2_RadioDial", new Color(0.85f, 0.75f, 0.4f), 0.5f, new Color(1f, 0.85f, 0.5f) * 0.5f), false);
            Box(radio.transform, "Knob", new Vector3(0.17f, 0.02f, -0.17f), new Vector3(0.06f, 0.06f, 0.04f), MakeMaterial("Mat_Level2_RadioPanel", new Color(0.08f, 0.08f, 0.08f), 0.2f), false);

            GameObject ledGo = Box(radio.transform, "Led", new Vector3(0.22f, 0.09f, -0.17f), Vector3.one * 0.035f, MakeMaterial("Mat_Level2_RadioLed", new Color(0.45f, 0.06f, 0.05f), 0.3f, new Color(0.5f, 0.05f, 0.04f) * 0.6f), false);

            BoxCollider box = radio.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.12f, 0f);
            box.size = new Vector3(0.66f, 0.45f, 0.34f);

            Interactable interactable = radio.AddComponent<Interactable>();
            interactable.promptText = "Usar la radio";

            RadioStation station = radio.AddComponent<RadioStation>();
            station.ledRenderer = ledGo.GetComponent<Renderer>();
            station.requiredBatteries = 3;

            GameObject glow = new GameObject("Glow");
            glow.transform.SetParent(radio.transform, false);
            glow.transform.localPosition = new Vector3(0f, 0.35f, -0.25f);

            Light light = glow.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.74f, 0.42f);
            light.range = 2.6f;
            light.intensity = 0.45f;
            light.shadows = LightShadows.None;

            return new RadioParts { station = station };
        }

        // La radio ya existe en la torre: solo añadir los componentes de interacción.
        Debug.Log("Build Level 2 Gameplay: usando radio existente en la torre.");

        // Buscar el LED dentro del objeto radio.
        Transform ledTransform = radio.transform.Find("RadioLed");
        if (ledTransform == null)
        {
            ledTransform = radio.transform.Find("Led");
        }
        if (ledTransform == null)
        {
            // Buscar cualquier objeto con "Led" en el nombre dentro de la radio.
            foreach (Transform child in radio.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.Contains("Led", System.StringComparison.OrdinalIgnoreCase) ||
                    child.name.Contains("LED", System.StringComparison.OrdinalIgnoreCase))
                {
                    ledTransform = child;
                    break;
                }
            }
        }

        Interactable radioInteractable = radio.GetComponent<Interactable>();
        if (radioInteractable == null)
        {
            radioInteractable = radio.AddComponent<Interactable>();
        }
        radioInteractable.promptText = "Usar la radio";

        // Añadir collider si no tiene.
        if (radio.GetComponent<Collider>() == null)
        {
            BoxCollider box = radio.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.12f, 0f);
            box.size = new Vector3(0.66f, 0.45f, 0.34f);
        }

        RadioStation radioStation = radio.GetComponent<RadioStation>();
        if (radioStation == null)
        {
            radioStation = radio.AddComponent<RadioStation>();
        }
        radioStation.ledRenderer = ledTransform != null ? ledTransform.GetComponent<Renderer>() : null;
        radioStation.requiredBatteries = 3;

        Debug.Log("Build Level 2 Gameplay: radio configurada en " + radio.transform.position);

        return new RadioParts { station = radioStation };
    }

    static void ConfigurePlayerItems(GameObject player, GameObject battery1, GameObject battery2, GameObject battery3)
    {
        PlayerItems items = player.GetComponent<PlayerItems>();
        if (items == null) return;

        foreach (PlayerItems.ItemIcon icon in items.icons)
        {
            if (icon.itemName == "Bateria1") icon.pickupObject = battery1;
            if (icon.itemName == "Bateria2") icon.pickupObject = battery2;
            if (icon.itemName == "Bateria3") icon.pickupObject = battery3;
        }
    }

    // ================================================================ rescue and final screen

    static HelicopterSequence BuildRescue(Transform parent, Transform helicopter, Transform start, Transform landing)
    {
        GameObject rescueGo = new GameObject("HelicopterRescue");
        rescueGo.transform.SetParent(parent, false);
        rescueGo.transform.position = new Vector3(landing.position.x, 0.5f, landing.position.z);

        SphereCollider trigger = rescueGo.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 8f;

        HelicopterSequence rescue = rescueGo.AddComponent<HelicopterSequence>();
        rescue.helicopter = helicopter;
        rescue.startPoint = start;
        rescue.landingPoint = landing;
        rescue.landingHeight = 3.2f;
        rescue.mainRotor = helicopter.Find("MainRotor");
        rescue.tailRotor = helicopter.Find("TailRotor");
        rescue.spotlight = helicopter.Find("Spotlight")?.gameObject;
        rescue.navigationLights = helicopter.Find("NavigationLights")?.gameObject;

        rescue.title = "¡HAS SOBREVIVIDO!";
        rescue.lines = new[] { "La noche terminó.", "Has logrado escapar." };
        rescue.menuHint = "Pulsa R para volver al menú principal";

        return rescue;
    }

    // ================================================================ small helpers

    static Transform FindByPath(string path)
    {
        GameObject go = GameObject.Find(path);
        return go != null ? go.transform : null;
    }

    static Transform Group(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static void DestroyRoot(string name)
    {
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == name) Object.DestroyImmediate(root);
        }
    }

    static GameObject Box(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material, bool collider)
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

    static void Cylinder(Transform parent, string name, Vector3 localPosition, float diameter, float length,
                         Material material, bool vertical = false)
    {
        GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cylinder.name = name;
        cylinder.transform.SetParent(parent, false);
        cylinder.transform.localPosition = localPosition;
        if (!vertical) cylinder.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        cylinder.transform.localScale = new Vector3(diameter, length * 0.5f, diameter);
        cylinder.GetComponent<MeshRenderer>().sharedMaterial = material;
        Object.DestroyImmediate(cylinder.GetComponent<Collider>());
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

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string name = Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    // A small battery drawn by code (there is no picture of one in the project).
    static Texture2D MakeBatteryIcon()
    {
        const string assetPath = IconsFolder + "/Icon_Battery.png";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        if (existing != null) return existing;

        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color shell = new Color(0.18f, 0.2f, 0.18f, 1f);
        Color band = new Color(0.92f, 0.78f, 0.18f, 1f);
        Color glow = new Color(1f, 0.9f, 0.35f, 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Color color = clear;

                bool body = x >= 14 && x < 50 && y >= 14 && y < 54;
                bool tip = x >= 24 && x < 40 && y >= 54 && y < 60;
                bool stripe = body && y >= 34 && y < 42;

                if (body) color = shell;
                if (tip) color = glow;
                if (stripe) color = band;

                texture.SetPixel(x, y, color);
            }
        }

        texture.Apply();
        File.WriteAllBytes(Path.Combine(Application.dataPath, "UI/Icons/Icon_Battery.png"),
                           texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(assetPath);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }
}
