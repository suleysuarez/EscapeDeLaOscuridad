using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Integrates the level 1 progression into the existing scene without touching the walls,
// furniture or the compact layout:
//   1. Builds the locked main door in the already-open entrance (house-local x -7..-5, z -6).
//   2. Adds an exterior trigger that only accepts the player when the door is open (the key is
//      used up when the door is unlocked).
//   3. Adds the key observer to GameFlow and marks the four Salon_* patrol points as alert zones.
// Safe to run more than once: it reuses the objects it owns.
public static class SetupLevel1Escape
{
    const string SceneName = "Level1_House";
    const string DoorName = "Door_MainEntrance";
    const string ExitName = "Level1Exit";
    const string GameFlowName = "GameFlow";
    const string DoorMaterial = "Assets/Materials/Mat_Door.mat";
    const string KnobMaterial = "Assets/Materials/Mat_Door_Knob.mat";
    const string SpawnRootName = "Level1Spawns";
    const string PlayerSpawnName = "PlayerSpawnPoint";
    const float MinSpawnDistance = 18f;
    const float InitialGrace = 6f;

    struct SpawnSpec
    {
        public string name;
        public float x, z;

        public SpawnSpec(string name, float x, float z)
        {
            this.name = name;
            this.x = x;
            this.z = z;
        }
    }

    // World coordinates (the house is inside World with scale x2). They match the reachable
    // patrol points that were already tested in the compact layout.
    static readonly SpawnSpec[] SpawnPoints =
    {
        new SpawnSpec("MonsterSpawn_Bedroom", -16f, 24f),
        new SpawnSpec("MonsterSpawn_Kitchen", 8f, 9f),
        new SpawnSpec("MonsterSpawn_Corridor", -5f, 16f),
        new SpawnSpec("MonsterSpawn_Study", 8f, 18f),
        new SpawnSpec("MonsterSpawn_Dining", 18f, -4f)
    };

    [MenuItem("Tools/Escape/Setup Level 1 Escape")]
    public static void Setup()
    {
        if (Application.isPlaying)
        {
            Dialog("Detén el modo Play antes de configurar la salida del Nivel 1.");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            scene = EditorSceneManager.OpenScene("Assets/Scenes/" + SceneName + ".unity");
        }
        if (scene.name != SceneName)
        {
            Dialog("Abre la escena " + SceneName + " antes de configurar la salida.");
            return;
        }

        Door door = BuildMainDoor();
        Level1Exit exit = BuildExitTrigger(door);
        BuildKeyObserver();
        int alertPoints = MarkLivingRoomPoints();
        int monsterSpawns = BuildSpawns();

        StringBuilder report = new StringBuilder();
        report.AppendLine("=== Level 1 escape report ===");
        report.AppendLine("Main door: " + (door != null ? door.name + ", leaf collider OK" : "MISSING"));
        report.AppendLine("Exit trigger: " + (exit != null ? exit.name + ", linked to the door" : "MISSING"));
        report.AppendLine("Living-room alert points: " + alertPoints + " of 4");
        report.AppendLine("Player spawn: " + (GameObject.Find(SpawnRootName + "/" + PlayerSpawnName) != null ? "living room" : "MISSING"));
        report.AppendLine("Monster spawn points: " + monsterSpawns + " of " + SpawnPoints.Length
                          + " (min distance " + MinSpawnDistance.ToString("0") + " u)");

        MonsterBrain brain = Object.FindFirstObjectByType<MonsterBrain>();
        report.AppendLine("Initial grace: " + (brain != null ? brain.initialGracePeriod.ToString("0.0") + " s" : "MISSING"));

        KeySpawner spawner = Object.FindFirstObjectByType<KeySpawner>();
        report.AppendLine("Key containers: " + (spawner != null ? spawner.containers.Count.ToString() : "MISSING")
                          + (spawner != null && spawner.keyPickup == null ? " (Key_Pickup missing!)" : ""));

        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        if (Application.isBatchMode)
        {
            EditorSceneManager.SaveScene(scene);
            Debug.Log(report.ToString());
        }
        else
        {
            Debug.Log(report + "\nGuarda la escena con Ctrl+S.");
            Dialog("Salida del Nivel 1 configurada. Detalle en la Console.\n\nGuarda la escena con Ctrl+S.");
        }
    }

    static Door BuildMainDoor()
    {
        GameObject doors = GameObject.Find("Doors");
        if (doors == null)
        {
            Debug.LogError("Setup Level 1 Escape: no se encontró el grupo 'Doors'.");
            return null;
        }

        Transform old = doors.transform.Find(DoorName);
        GameObject pivot;
        if (old != null)
        {
            pivot = old.gameObject;
        }
        else
        {
            pivot = new GameObject(DoorName);
            pivot.transform.SetParent(doors.transform, false);
        }

        // Hinge at the west edge of the widened entrance (house-local x -7.25, z -6).
        // The entrance opening runs along X, so the pivot is rotated 90 degrees.
        pivot.transform.localPosition = new Vector3(-7.25f, 0f, -6f);
        pivot.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

        Transform leaf = pivot.transform.Find("Leaf");
        if (leaf != null) Object.DestroyImmediate(leaf.gameObject);
        Transform knob = pivot.transform.Find("Knob");
        if (knob != null) Object.DestroyImmediate(knob.gameObject);

        Material doorMat = AssetDatabase.LoadAssetAtPath<Material>(DoorMaterial);
        Material knobMat = AssetDatabase.LoadAssetAtPath<Material>(KnobMaterial);

        const float width = 2.46f;
        const float height = 2.38f;
        const float thickness = 0.1f;

        GameObject leafGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        leafGo.name = "Leaf";
        leafGo.transform.SetParent(pivot.transform, false);
        leafGo.transform.localPosition = new Vector3(0f, height / 2f, width / 2f);
        leafGo.transform.localScale = new Vector3(thickness, height, width);
        if (doorMat != null) leafGo.GetComponent<Renderer>().sharedMaterial = doorMat;

        GameObject knobGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        knobGo.name = "Knob";
        knobGo.transform.SetParent(pivot.transform, false);
        knobGo.transform.localPosition = new Vector3(0f, 1.1f, width - 0.2f);
        knobGo.transform.localScale = new Vector3(thickness + 0.14f, 0.1f, 0.1f);
        if (knobMat != null) knobGo.GetComponent<Renderer>().sharedMaterial = knobMat;
        Collider knobCollider = knobGo.GetComponent<Collider>();
        if (knobCollider != null) Object.DestroyImmediate(knobCollider);

        Door door = pivot.GetComponent<Door>();
        if (door == null) door = pivot.AddComponent<Door>();
        door.openAngle = 90f;    // swings outwards, onto the porch: the interior stays clear
        door.speed = 150f;
        door.openPrompt = "Abrir puerta principal";
        door.closePrompt = "Cerrar puerta principal";

        Level1ExitDoor locked = pivot.GetComponent<Level1ExitDoor>();
        if (locked == null) locked = pivot.AddComponent<Level1ExitDoor>();
        locked.keyItemName = "Llave";
        locked.lockedMessage = "Necesitas encontrar la llave";
        locked.openMessage = "La puerta está abierta";

        Interactable interactable = pivot.GetComponent<Interactable>();
        if (interactable == null) interactable = pivot.AddComponent<Interactable>();
        interactable.promptText = door.openPrompt;

        // Replace any old listener: the exit door must never be opened by Door.Toggle directly.
        while (interactable.onInteract.GetPersistentEventCount() > 0)
        {
            UnityEventTools.RemovePersistentListener(interactable.onInteract, 0);
        }
        UnityEventTools.AddPersistentListener(interactable.onInteract, locked.Interact);

        EditorUtility.SetDirty(door);
        EditorUtility.SetDirty(locked);
        EditorUtility.SetDirty(interactable);
        return door;
    }

    static Level1Exit BuildExitTrigger(Door door)
    {
        GameObject go = GameObject.Find(ExitName);
        if (go == null)
        {
            go = new GameObject(ExitName);
        }

        // Just beyond the closed leaf (world z = -12). The collider of the leaf blocks the
        // player until the door is opened; the script checks the door and the key as well.
        go.transform.position = new Vector3(-12f, 1f, -13.4f);
        go.transform.rotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        BoxCollider box = go.GetComponent<BoxCollider>();
        if (box == null) box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = Vector3.zero;
        box.size = new Vector3(3.6f, 2.6f, 2.2f);

        Rigidbody body = go.GetComponent<Rigidbody>();
        if (body == null) body = go.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        Level1Exit exit = go.GetComponent<Level1Exit>();
        if (exit == null) exit = go.AddComponent<Level1Exit>();
        exit.exitDoor = door;
        exit.title = "Has escapado";
        exit.subtitle = "Nivel 1 completado";

        EditorUtility.SetDirty(box);
        EditorUtility.SetDirty(body);
        EditorUtility.SetDirty(exit);
        return exit;
    }

    static void BuildKeyObserver()
    {
        GameObject flow = GameObject.Find(GameFlowName);
        if (flow == null)
        {
            Debug.LogWarning("Setup Level 1 Escape: no se encontró 'GameFlow'.");
            return;
        }

        Level1KeyObserver observer = flow.GetComponent<Level1KeyObserver>();
        if (observer == null) observer = flow.AddComponent<Level1KeyObserver>();
        observer.keyItemName = "Llave";
        EditorUtility.SetDirty(observer);
    }

    static int MarkLivingRoomPoints()
    {
        int marked = 0;
        foreach (MonsterPatrolPoint point in Object.FindObjectsByType<MonsterPatrolPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool livingRoom = point.name.StartsWith("Salon_");
            if (point.alertPatrolZone != livingRoom)
            {
                point.alertPatrolZone = livingRoom;
                EditorUtility.SetDirty(point);
            }
            if (livingRoom) marked++;
        }
        return marked;
    }

    // Creates the fixed player spawn and the random monster spawns without touching walls,
    // furniture or the NavMesh bake. Safe to run more than once.
    static int BuildSpawns()
    {
        GameObject root = GameObject.Find(SpawnRootName);
        if (root == null)
        {
            root = new GameObject(SpawnRootName);
        }
        root.transform.position = Vector3.zero;
        root.transform.rotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        Transform playerMarker = root.transform.Find(PlayerSpawnName);
        if (playerMarker == null)
        {
            GameObject marker = new GameObject(PlayerSpawnName);
            marker.transform.SetParent(root.transform, false);
            playerMarker = marker.transform;
        }

        NavMeshHit hit;
        // Start aligned with the front door, facing outward, so W can carry the player
        // through the opening once the key has been found.
        Vector3 livingRoom = new Vector3(-12f, 0f, -3f);
        if (NavMesh.SamplePosition(livingRoom, out hit, 4f, NavMesh.AllAreas))
        {
            // The player pivot is the centre of the 2-unit capsule, 1 unit above the floor.
            playerMarker.position = hit.position + Vector3.up;
        }
        else
        {
            Debug.LogWarning("Setup Level 1 Escape: no NavMesh near the living-room player spawn.");
            playerMarker.position = livingRoom + Vector3.up;
        }
        playerMarker.rotation = Quaternion.Euler(0f, 180f, 0f);

        GameObject playerGo = GameObject.Find("Player");
        if (playerGo != null)
        {
            playerGo.transform.position = playerMarker.position;
            playerGo.transform.rotation = playerMarker.rotation;
            EditorUtility.SetDirty(playerGo.transform);
        }
        FrameCamera(playerMarker.position);

        List<Transform> markers = new List<Transform>();
        foreach (SpawnSpec spec in SpawnPoints)
        {
            Transform marker = root.transform.Find(spec.name);
            if (marker == null)
            {
                GameObject go = new GameObject(spec.name);
                go.transform.SetParent(root.transform, false);
                marker = go.transform;
            }

            Vector3 position = new Vector3(spec.x, 0f, spec.z);
            if (NavMesh.SamplePosition(position, out hit, 4f, NavMesh.AllAreas))
            {
                marker.position = hit.position;
            }
            else
            {
                Debug.LogWarning("Setup Level 1 Escape: no NavMesh near " + spec.name + ".");
                marker.position = position + Vector3.up * 0.05f;
            }
            marker.rotation = Quaternion.identity;
            markers.Add(marker);
        }

        Level1Spawns spawns = root.GetComponent<Level1Spawns>();
        if (spawns == null) spawns = root.AddComponent<Level1Spawns>();
        spawns.playerSpawnPoint = playerMarker;
        spawns.monsterSpawnPoints = markers;
        spawns.minSpawnDistance = MinSpawnDistance;
        EditorUtility.SetDirty(spawns);

        GameObject monsterGo = GameObject.Find("Monster");
        if (monsterGo != null && markers.Count > 0)
        {
            // Default scene position is already far away; the runtime script randomises it on Play.
            monsterGo.transform.position = markers[0].position;
            EditorUtility.SetDirty(monsterGo.transform);
        }

        MonsterBrain brain = Object.FindFirstObjectByType<MonsterBrain>();
        if (brain != null)
        {
            brain.initialGracePeriod = InitialGrace;
            EditorUtility.SetDirty(brain);
        }

        return markers.Count;
    }

    static void FrameCamera(Vector3 playerPosition)
    {
        GameObject cameraGo = GameObject.Find("Main Camera");
        if (cameraGo == null) return;

        GameObject playerGo = GameObject.Find("Player");
        CameraFollow follow = cameraGo.GetComponent<CameraFollow>();
        if (follow != null && follow.target == null && playerGo != null)
        {
            follow.target = playerGo.transform;
            EditorUtility.SetDirty(follow);
        }

        // Keep the existing isometric angle and offset, only move the camera with the player.
        cameraGo.transform.position = playerPosition + new Vector3(-12.7f, 13f, -12.7f);
        EditorUtility.SetDirty(cameraGo.transform);
    }

    static void Dialog(string message)
    {
        if (Application.isBatchMode) Debug.Log(message);
        else EditorUtility.DisplayDialog("Escape de la oscuridad", message, "OK");
    }
}
