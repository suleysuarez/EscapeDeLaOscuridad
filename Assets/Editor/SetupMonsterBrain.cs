using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

// Stage 3 of the monster: the brain (state machine).
//   1. Creates the patrol points of the house under a "MonsterPatrol" object, each one snapped onto the NavMesh.
//   2. Adds the MonsterBrain to the Monster (and removes the temporary wandering test of stage 2).
//   3. Checks that the monster can reach every patrol point and reports it in the Console.
// Needs the NavMesh of stage 2 (Tools > Escape > Setup Monster Navigation).
// Run it from the menu: Tools > Escape > Setup Monster Brain. Safe to run more than once: it rebuilds the points.
public static class SetupMonsterBrain
{
    const string MonsterName = "Monster";
    const string PatrolRootName = "MonsterPatrol";

    struct Spec
    {
        public string name;
        public Vector3 position;     // world coordinates (the house is scaled x2)
        public float waitMin, waitMax; // -1 = default of the brain

        public Spec(string name, float x, float z, float waitMin = -1f, float waitMax = -1f)
        {
            this.name = name;
            this.position = new Vector3(x, 0f, z);
            this.waitMin = waitMin;
            this.waitMax = waitMax;
        }
    }

    // A few points per area. The brain picks them at random and prefers the ones visited long ago.
    static readonly Spec[] Points =
    {
        new Spec("Salon_Entrada", -12f, -10f),
        new Spec("Salon_Centro", -17f, -2f),
        new Spec("Salon_Oeste", -21f, 0f, 3f, 6f),
        new Spec("Salon_Norte", -12f, 9.6f),
        new Spec("Comedor", 18f, -4f),
        new Spec("Cocina", 8f, 9f, 3f, 6f),
        new Spec("Cocina_Este", 21f, 2f),
        new Spec("Pasillo_Sur", -5f, 16f, 1.5f, 3f),
        new Spec("Pasillo_Norte", -5f, 31f, 3f, 6f),
        new Spec("Dormitorio", -16f, 24f, 4f, 8f),
        new Spec("Dormitorio_Fondo", -18f, 30f, 3f, 6f),
        new Spec("Estudio", 8f, 18f, 4f, 8f),
        new Spec("Bano", 8f, 28f, 3f, 6f)
    };

    [MenuItem("Tools/Escape/Setup Monster Brain")]
    public static void Setup()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de configurar el cerebro.", "OK");
            return;
        }

        GameObject monster = GameObject.Find(MonsterName);
        if (monster == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "No encuentro el objeto 'Monster' en la escena.", "OK");
            return;
        }

        if (monster.GetComponent<NavMeshAgent>() == null || monster.GetComponent<MonsterNavigation>() == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad",
                "Falta la navegación del monstruo. Ejecuta antes Tools > Escape > Setup Monster Navigation.", "OK");
            return;
        }

        // The temporary test of stage 2 is gone; its leftover component shows as a missing script.
        int removed = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(monster);

        // ---- 1. Patrol points ----
        GameObject old = GameObject.Find(PatrolRootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        GameObject root = new GameObject(PatrolRootName);
        Undo.RegisterCreatedObjectUndo(root, "Create patrol points");

        StringBuilder report = new StringBuilder();
        report.AppendLine("=== Monster brain report ===");

        NavMeshHit start;
        bool hasStart = NavMesh.SamplePosition(monster.transform.position, out start, 10f, NavMesh.AllAreas);

        int created = 0, problems = 0;
        foreach (Spec spec in Points)
        {
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(spec.position, out hit, 6f, NavMesh.AllAreas))
            {
                report.AppendLine("  [FAIL] " + spec.name + ": no NavMesh near " + spec.position + " (skipped)");
                problems++;
                continue;
            }

            GameObject go = new GameObject(spec.name);
            go.transform.SetParent(root.transform, false);
            go.transform.position = hit.position;

            MonsterPatrolPoint point = go.AddComponent<MonsterPatrolPoint>();
            point.waitMin = spec.waitMin;
            point.waitMax = spec.waitMax;
            created++;

            float snapped = Vector3.Distance(spec.position, hit.position);
            string line = "  " + spec.name + ": ";

            if (hasStart)
            {
                NavMeshPath path = new NavMeshPath();
                bool reachable = NavMesh.CalculatePath(start.position, hit.position, NavMesh.AllAreas, path)
                                 && path.status == NavMeshPathStatus.PathComplete;
                line = (reachable ? "  [ok]   " : "  [FAIL] ") + spec.name + ": "
                       + (reachable ? "reachable" : "NOT reachable from the monster");
                if (!reachable) problems++;
            }

            if (snapped > 3f) line += " (moved " + snapped.ToString("0.0") + " m onto the NavMesh)";
            report.AppendLine(line);
        }

        // ---- 2. The brain ----
        if (monster.GetComponent<MonsterBrain>() == null) Undo.AddComponent<MonsterBrain>(monster);

        EditorSceneManager.MarkSceneDirty(monster.scene);
        Selection.activeGameObject = monster;

        report.AppendLine("Patrol points: " + created + " of " + Points.Length + ". Removed missing scripts: " + removed + ".");
        report.AppendLine(problems == 0
            ? "RESULT: the brain is ready and every patrol point is reachable."
            : "RESULT: " + problems + " problem(s). See above.");

        Debug.Log(report.ToString());
        if (!Application.isBatchMode)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad",
                "Cerebro listo: " + created + " puntos de patrulla, " + problems + " problemas. Detalle en la Console.\n\nGuarda la escena con Ctrl+S.", "OK");
        }
    }
}
