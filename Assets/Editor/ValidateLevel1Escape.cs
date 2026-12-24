using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Fast editor-only check of the level 1 escape integration. It does not enter Play Mode; it
// verifies the scene references that the runtime scripts need.
public static class ValidateLevel1Escape
{
    const string SceneName = "Level1_House";

    [MenuItem("Tools/Escape/Validate Level 1 Escape")]
    public static void Validate()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            scene = EditorSceneManager.OpenScene("Assets/Scenes/" + SceneName + ".unity");
        }

        StringBuilder report = new StringBuilder();
        bool ok = true;
        ok &= Check(report, scene.name == SceneName, "scene " + SceneName + " is open");

        Door door = FindMainDoor();
        ok &= Check(report, door != null, "main door exists");
        if (door != null)
        {
            ok &= Check(report, door.name == "Door_MainEntrance", "main door name");
            Collider leaf = door.GetComponentInChildren<Collider>();
            ok &= Check(report, leaf != null, "door leaf has a collider");
            if (leaf != null)
            {
                // The entrance opening runs along X: the closed leaf must be wide in X and thin in Z.
                Vector3 size = leaf.bounds.size;
                ok &= Check(report, size.x > 3f && size.z < 1f,
                            "closed leaf covers the entrance opening (x=" + size.x.ToString("F1") + ", z=" + size.z.ToString("F1") + ")");
            }
            ok &= Check(report, !door.IsOpen, "door starts closed");

            Level1ExitDoor locked = door.GetComponent<Level1ExitDoor>();
            ok &= Check(report, locked != null, "door has Level1ExitDoor");
            ok &= Check(report, locked != null && locked.keyItemName == "Llave", "door requires the key");

            Interactable interactable = door.GetComponent<Interactable>();
            bool wired = false;
            if (interactable != null)
            {
                for (int i = 0; i < interactable.onInteract.GetPersistentEventCount(); i++)
                {
                    if (interactable.onInteract.GetPersistentTarget(i) is Level1ExitDoor
                        && interactable.onInteract.GetPersistentMethodName(i) == "Interact")
                    {
                        wired = true;
                        break;
                    }
                }
            }
            ok &= Check(report, wired, "E opens the locked door (not Door.Toggle)");
        }

        Level1Exit exit = Object.FindFirstObjectByType<Level1Exit>();
        ok &= Check(report, exit != null, "exit trigger exists");
        if (exit != null)
        {
            BoxCollider box = exit.GetComponent<BoxCollider>();
            ok &= Check(report, box != null && box.isTrigger, "exit is a trigger");
            ok &= Check(report, exit.exitDoor == door, "exit is linked to the main door");
        }

        GameObject flow = GameObject.Find("GameFlow");
        ok &= Check(report, flow != null && flow.GetComponent<Level1KeyObserver>() != null, "key observer is on GameFlow");

        KeySpawner spawner = Object.FindFirstObjectByType<KeySpawner>();
        ok &= Check(report, spawner != null, "key spawner exists");
        if (spawner != null)
        {
            ok &= Check(report, spawner.containers.Count >= 3, "several random key containers");
            ok &= Check(report, spawner.keyPickup != null, "droppable key pickup is linked");
        }

        int alertPoints = 0;
        foreach (MonsterPatrolPoint point in Object.FindObjectsByType<MonsterPatrolPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (point.alertPatrolZone) alertPoints++;
        }
        ok &= Check(report, alertPoints >= 3, "living-room alert patrol points: " + alertPoints);

        MonsterBrain brain = Object.FindFirstObjectByType<MonsterBrain>();
        ok &= Check(report, brain != null, "monster brain exists");
        ok &= Check(report, brain != null && !brain.IsAlerted, "monster starts without the key alert");
        ok &= Check(report, brain != null && brain.initialGracePeriod >= 3f,
                    "initial grace period: " + (brain != null ? brain.initialGracePeriod.ToString("0.0") + " s" : "missing"));

        int agents = Object.FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None).Length;
        ok &= Check(report, agents == 1, "only one NavMeshAgent (" + agents + ")");

        Level1Spawns spawns = Object.FindFirstObjectByType<Level1Spawns>();
        ok &= Check(report, spawns != null, "level 1 spawn setup exists");
        if (spawns != null)
        {
            ok &= Check(report, spawns.playerSpawnPoint != null, "player spawn point assigned");
            ok &= Check(report, spawns.monsterSpawnPoints.Count >= 4,
                        "monster spawn points: " + spawns.monsterSpawnPoints.Count);
            ok &= Check(report, spawns.minSpawnDistance >= 18f,
                        "minimum spawn distance: " + spawns.minSpawnDistance.ToString("0") + " u");

            Vector3 playerSpawn = spawns.playerSpawnPoint != null ? spawns.playerSpawnPoint.position : Vector3.zero;
            bool inLivingRoom = playerSpawn.x >= -24f && playerSpawn.x <= -12f
                                && playerSpawn.z >= -12f && playerSpawn.z <= 12f;
            ok &= Check(report, inLivingRoom,
                        "player spawn is inside the living room (" + playerSpawn.x.ToString("0") + ", "
                        + playerSpawn.z.ToString("0") + ")");

            PlayerMovement player = Object.FindFirstObjectByType<PlayerMovement>();
            ok &= Check(report, player != null && FlatDistance(player.transform.position, playerSpawn) < 0.1f,
                        "player object starts at the spawn point");

            NavMeshHit playerHit;
            bool playerWalkable = NavMesh.SamplePosition(playerSpawn, out playerHit, 5f, NavMesh.AllAreas);
            ok &= Check(report, playerWalkable, "player spawn has walkable floor nearby");

            int valid = 0;
            foreach (Transform marker in spawns.monsterSpawnPoints)
            {
                if (marker == null) continue;

                NavMeshHit hit;
                if (!NavMesh.SamplePosition(marker.position, out hit, 3f, NavMesh.AllAreas)) continue;
                if (FlatDistance(playerSpawn, hit.position) < spawns.minSpawnDistance) continue;

                NavMeshPath path = new NavMeshPath();
                if (!NavMesh.CalculatePath(playerHit.position, hit.position, NavMesh.AllAreas, path)) continue;
                if (path.status != NavMeshPathStatus.PathComplete) continue;

                valid++;
            }
            ok &= Check(report, valid >= 4, "reachable monster spawns beyond the safety distance: " + valid);
        }

        Debug.Log(report.ToString());
        if (!ok) throw new System.Exception("Level 1 escape validation failed. See the Console.");
        Debug.Log("VALIDATION OK: level 1 escape is integrated in the scene.");
    }

    static Door FindMainDoor()
    {
        GameObject go = GameObject.Find("Door_MainEntrance");
        return go != null ? go.GetComponent<Door>() : null;
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    static bool Check(StringBuilder report, bool condition, string label)
    {
        report.AppendLine((condition ? "  [ok]   " : "  [FAIL] ") + label);
        return condition;
    }
}
