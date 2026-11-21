using System.Collections.Generic;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

// Stage 2 of the monster: navigation through the house.
//   1. A NavMeshSurface on the "World" object (everything of the house) bakes the walkable floor from the
//      physics colliders, so walls and solid furniture are left out.
//   2. The ground outside the house and the interior doors are NOT part of the NavMesh: the doorways stay
//      open for the NavMesh and the monster opens the door leaf itself when it walks through (MonsterNavigation).
//   3. The Monster gets a NavMeshAgent, MonsterNavigation and the temporary MonsterNavTest (it wanders).
//   4. It checks the result and writes a report in the Console: can the monster reach every room from the start,
//      and are there islands of NavMesh it could never reach?
// The agent type is the project's default (Humanoid: radius 0.5, height 2, step 0.4, slope 45); no global
// navigation setting is changed. The baked data is saved in Assets/Navigation.
// Run it from the menu: Tools > Escape > Setup Monster Navigation. Safe to run more than once
// (run it again whenever furniture or walls change).
public static class SetupMonsterNavigation
{
    const string WorldName = "World";
    const string MonsterName = "Monster";
    const string NavFolder = "Assets/Navigation";
    const string NavAssetPath = "Assets/Navigation/NavMesh_Level1.asset";

    // Places to check, in world coordinates (the house is scaled x2): name, position.
    static readonly string[] CheckNames =
        { "Salón", "Cocina/comedor", "Pasillo", "Dormitorio", "Estudio", "Baño", "Porche (entrada)" };
    static readonly Vector3[] CheckPoints =
    {
        new Vector3(-6f, 0f, 2f), new Vector3(30f, 0f, 4f), new Vector3(-1f, 0f, 28f), new Vector3(-14f, 0f, 28f),
        new Vector3(11f, 0f, 22f), new Vector3(11f, 0f, 34f), new Vector3(0f, 0f, -14f)
    };
    static readonly Vector3 StartPoint = new Vector3(0f, 0f, 0f); // where the player starts

    [MenuItem("Tools/Escape/Setup Monster Navigation")]
    public static void Setup()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de configurar la navegación.", "OK");
            return;
        }

        GameObject world = GameObject.Find(WorldName);
        GameObject monster = GameObject.Find(MonsterName);
        if (world == null || monster == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad",
                "Necesito los objetos '" + WorldName + "' (la casa) y '" + MonsterName + "' en la escena.", "OK");
            return;
        }

        // ---- 1. What does not belong to the NavMesh: the ground outside and the interior doors ----
        int ignored = 0;
        foreach (Transform t in world.GetComponentsInChildren<Transform>(true))
        {
            if (t.name != "Ground" && t.GetComponent<Door>() == null) continue;

            NavMeshModifier modifier = t.GetComponent<NavMeshModifier>();
            if (modifier == null) modifier = Undo.AddComponent<NavMeshModifier>(t.gameObject);
            modifier.ignoreFromBuild = true;
            modifier.applyToChildren = true;
            EditorUtility.SetDirty(modifier);
            ignored++;
        }

        // ---- 2. The surface and the bake ----
        NavMeshSurface surface = world.GetComponent<NavMeshSurface>();
        if (surface == null) surface = Undo.AddComponent<NavMeshSurface>(world);

        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = ~0;
        surface.agentTypeID = NavMesh.GetSettingsByIndex(0).agentTypeID;
        surface.defaultArea = 0;
        surface.minRegionArea = 2f;
        surface.buildHeightMesh = false;

        NavMeshData old = surface.navMeshData;
        string oldPath = old != null && AssetDatabase.Contains(old) ? AssetDatabase.GetAssetPath(old) : null;
        surface.RemoveData();
        surface.navMeshData = null;
        if (!string.IsNullOrEmpty(oldPath)) AssetDatabase.DeleteAsset(oldPath);

        Physics.SyncTransforms();
        surface.BuildNavMesh();

        if (surface.navMeshData == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "No se pudo hornear el NavMesh. Revisa la Console.", "OK");
            return;
        }

        if (!AssetDatabase.IsValidFolder(NavFolder)) AssetDatabase.CreateFolder("Assets", "Navigation");
        AssetDatabase.DeleteAsset(NavAssetPath);
        AssetDatabase.CreateAsset(surface.navMeshData, NavAssetPath);
        EditorUtility.SetDirty(surface);

        // ---- 3. The monster: agent, navigation and the temporary wandering test ----
        NavMeshAgent agent = monster.GetComponent<NavMeshAgent>();
        if (agent == null) agent = Undo.AddComponent<NavMeshAgent>(monster);
        agent.agentTypeID = surface.agentTypeID;
        agent.speed = 2.4f;
        agent.acceleration = 9f;
        agent.angularSpeed = 220f;
        agent.stoppingDistance = 0.4f;
        agent.autoBraking = true;
        agent.radius = 0.45f;
        agent.height = 2.7f;
        agent.baseOffset = 0f;
        agent.updateRotation = true;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;

        if (monster.GetComponent<MonsterNavigation>() == null) Undo.AddComponent<MonsterNavigation>(monster);
        if (monster.GetComponent<MonsterNavTest>() == null) Undo.AddComponent<MonsterNavTest>(monster);

        EditorSceneManager.MarkSceneDirty(world.scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = monster;

        // ---- 4. Check the result ----
        string report = Verify(ignored);
        Debug.Log(report);
        EditorUtility.DisplayDialog("Escape de la oscuridad",
            "NavMesh creado. Mira el informe en la Console (resumen):\n\n" + report.Split('\n')[1] + "\n\nGuarda la escena con Ctrl+S.", "OK");
    }

    static string Verify(int ignored)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("=== Monster navigation report ===");

        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        float area = 0f;
        for (int i = 0; i + 2 < tri.indices.Length; i += 3)
        {
            Vector3 a = tri.vertices[tri.indices[i]], b = tri.vertices[tri.indices[i + 1]], c = tri.vertices[tri.indices[i + 2]];
            area += Mathf.Abs((b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z)) * 0.5f;
        }
        sb.AppendLine("NavMesh: " + (tri.indices.Length / 3) + " triangles, " + Mathf.RoundToInt(area)
                      + " m2 walkable (floor of the house is about 3000 m2 minus furniture). Ignored in the bake: "
                      + ignored + " objects (ground, doors).");

        NavMeshHit startHit;
        if (!NavMesh.SamplePosition(StartPoint, out startHit, 6f, NavMesh.AllAreas))
        {
            sb.AppendLine("PROBLEM: the player start is not on the NavMesh.");
            return sb.ToString();
        }

        int failures = 0;
        for (int i = 0; i < CheckPoints.Length; i++)
        {
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(CheckPoints[i], out hit, 6f, NavMesh.AllAreas))
            {
                sb.AppendLine("  [FAIL] " + CheckNames[i] + ": no NavMesh near " + CheckPoints[i]);
                failures++;
                continue;
            }

            NavMeshPath path = new NavMeshPath();
            bool ok = NavMesh.CalculatePath(startHit.position, hit.position, NavMesh.AllAreas, path)
                      && path.status == NavMeshPathStatus.PathComplete;
            if (ok)
            {
                sb.AppendLine("  [ok]   " + CheckNames[i] + ": reachable, path of " + Mathf.RoundToInt(PathLength(path)) + " m");
            }
            else
            {
                sb.AppendLine("  [FAIL] " + CheckNames[i] + ": NOT reachable from the start (status " + path.status + ")");
                failures++;
            }
        }

        // Random points on the NavMesh that cannot be reached from the start = islands.
        int onMesh = 0, islands = 0;
        System.Random rng = new System.Random(5);
        for (int i = 0; i < 300; i++)
        {
            Vector3 p = new Vector3(Mathf.Lerp(-22f, 46f, (float)rng.NextDouble()), 0f, Mathf.Lerp(-10f, 38f, (float)rng.NextDouble()));
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(p, out hit, 0.3f, NavMesh.AllAreas)) continue;

            onMesh++;
            NavMeshPath path = new NavMeshPath();
            if (!NavMesh.CalculatePath(startHit.position, hit.position, NavMesh.AllAreas, path)
                || path.status != NavMeshPathStatus.PathComplete)
            {
                islands++;
            }
        }
        sb.AppendLine("Random points on the NavMesh: " + onMesh + ", unreachable from the start (islands): " + islands + ".");

        sb.AppendLine(failures == 0 && islands == 0
            ? "RESULT: every room is reachable and there are no islands."
            : "RESULT: " + failures + " room(s) not reachable and " + islands + " unreachable point(s). See above.");
        return sb.ToString();
    }

    static float PathLength(NavMeshPath path)
    {
        float length = 0f;
        for (int i = 0; i < path.corners.Length - 1; i++) length += Vector3.Distance(path.corners[i], path.corners[i + 1]);
        return length;
    }
}
