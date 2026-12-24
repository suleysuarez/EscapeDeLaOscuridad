using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Checks that the second level is complete and playable, without running it:
// scene in Build Settings, environment, NavMesh, player, three monsters with their own areas,
// battery, radio, HUD, helicopter, rescue trigger and final screen.
// Run it from the menu: Tools > Escape > Validate Level 2.
// It writes docs/level2_report.txt and shows a summary. It never changes the scene.
public static class ValidateLevel2
{
    const string ScenePath = "Assets/Scenes/Level2_Forest.unity";
    const string ReportPath = "docs/level2_report.txt";
    const string Level1Path = "Assets/Scenes/Level1_House.unity";

    static readonly StringBuilder report = new StringBuilder();
    static int checks, passed;

    [MenuItem("Tools/Escape/Validate Level 2")]
    public static void Validate()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de validar.", "OK");
            return;
        }

        report.Clear();
        checks = 0;
        passed = 0;

        report.AppendLine("=== Nivel 2 (bosque): comprobación ===");
        report.AppendLine();

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!File.Exists(ScenePath))
            {
                report.AppendLine("FALLO: no existe " + ScenePath + ". Ejecuta Build Level 2 Forest.");
                Finish("El Nivel 2 no existe.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        CheckBuildSettings();
        CheckPrefabs();
        CheckEnvironment();
        CheckNavMesh();
        CheckGameplay();

        Finish(passed + " de " + checks + " comprobaciones correctas.");
    }

    // ================================================================ checks

    static void CheckBuildSettings()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        int level1 = scenes.FindIndex(s => s.path == Level1Path && s.enabled);
        int level2 = scenes.FindIndex(s => s.path == ScenePath && s.enabled);

        Check(level2 >= 0, "La escena Level2_Forest está en Build Settings.");
        Check(level1 >= 0 && level2 == level1 + 1, "El Nivel 2 va justo después del Nivel 1 en Build Settings.");
    }

    static void CheckPrefabs()
    {
        Check(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab") != null,
              "Existe Assets/Prefabs/Player.prefab.");
        Check(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Monster.prefab") != null,
              "Existe Assets/Prefabs/Monster.prefab.");
    }

    static void CheckEnvironment()
    {
        GameObject forest = GameObject.Find("Forest");
        Check(forest != null, "Existe el entorno 'Forest'.");
        if (forest == null) return;

        Check(GameObject.Find("Forest/Markers/PlayerSpawn") != null, "Existe el punto de aparición del jugador.");
        Check(GameObject.Find("Forest/Markers/HelicopterLanding") != null, "Existe el punto de aterrizaje del helicóptero.");
        Check(forest.transform.Find("Tower") != null, "Existe la torre de comunicaciones.");
        Check(forest.transform.Find("Cabin") == null, "La caseta ha sido eliminada.");
        Check(forest.GetComponent<NavMeshSurface>() != null, "El NavMeshSurface está en 'Forest'.");

        int trees = forest.GetComponentsInChildren<CapsuleCollider>(true).Length;
        Check(trees >= 40, "Hay bosque suficiente (>= 40 troncos con collider): " + trees + ".");
    }

    static void CheckNavMesh()
    {
        NavMeshTriangulation triangulation = NavMesh.CalculateTriangulation();
        Check(triangulation.indices.Length >= 60, "El NavMesh está horneado (" + (triangulation.indices.Length / 3) + " triángulos).");

        NavMeshHit start;
        if (!NavMesh.SamplePosition(new Vector3(0f, 0f, -45f), out start, 6f, NavMesh.AllAreas))
        {
            Check(false, "El inicio del jugador está sobre el NavMesh.");
            return;
        }

        Check(true, "El inicio del jugador está sobre el NavMesh.");
        CheckReachable("la fogata", new Vector3(-25f, 0f, -4f), start.position);
        CheckReachable("la base de la torre", new Vector3(0f, 0f, 18f), start.position);
        CheckReachable("el claro del helicóptero", new Vector3(28f, 0f, 4f), start.position);
        CheckReachable("la zona del monstruo A", new Vector3(-22f, 0f, 8f), start.position);
        CheckReachable("la zona del monstruo B", new Vector3(8f, 0f, 30f), start.position);

        // Unreachable islands: random points around the playable area.
        int onMesh = 0, islands = 0;
        System.Random rng = new System.Random(9);
        for (int i = 0; i < 300; i++)
        {
            Vector3 point = new Vector3(Mathf.Lerp(-48f, 48f, (float)rng.NextDouble()), 0f,
                                        Mathf.Lerp(-48f, 48f, (float)rng.NextDouble()));
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(point, out hit, 0.4f, NavMesh.AllAreas)) continue;

            onMesh++;
            NavMeshPath path = new NavMeshPath();
            if (!NavMesh.CalculatePath(start.position, hit.position, NavMesh.AllAreas, path)
                || path.status != NavMeshPathStatus.PathComplete) islands++;
        }
        Check(islands <= 2, "No hay islas inalcanzables en el bosque: " + islands + " de " + onMesh + " puntos al azar.");
    }

    static void CheckReachable(string name, Vector3 point, Vector3 start)
    {
        NavMeshHit hit;
        if (!NavMesh.SamplePosition(point, out hit, 6f, NavMesh.AllAreas))
        {
            Check(false, "Se puede llegar a " + name + " (sin NavMesh cerca).");
            return;
        }

        NavMeshPath path = new NavMeshPath();
        bool ok = NavMesh.CalculatePath(start, hit.position, NavMesh.AllAreas, path)
                  && path.status == NavMeshPathStatus.PathComplete;

        Check(ok, "Se puede llegar a " + name + ".");
    }

    static void CheckGameplay()
    {
        PlayerMovement player = Object.FindFirstObjectByType<PlayerMovement>();
        Check(player != null, "Hay un jugador en la escena.");
        Check(Camera.main != null, "Hay una cámara principal.");

        MonsterBrain[] brains = Object.FindObjectsByType<MonsterBrain>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Check(brains.Length == 3, "Hay tres monstruos: " + brains.Length + ".");

        if (brains.Length == 3)
        {
            int dormant = 0, withArea = 0;
            List<Transform> roots = new List<Transform>();
            foreach (MonsterBrain brain in brains)
            {
                if (brain.gameObject.activeSelf) { }
                else dormant++;

                if (brain.patrolRoot == null) continue;
                withArea++;

                if (!roots.Contains(brain.patrolRoot)) roots.Add(brain.patrolRoot);
                Check(brain.patrolRoot.GetComponentsInChildren<MonsterPatrolPoint>(true).Length >= 5,
                      brain.name + " tiene al menos 5 puntos de patrulla.");
            }

            Check(withArea == 3, "Los tres monstruos tienen su propia zona de patrulla.");
            Check(roots.Count == 3, "Las tres zonas de patrulla son distintas.");
            Check(dormant == 1, "Uno de los monstruos empieza dormido: " + dormant + ".");
        }

        Level2Spawns spawns = Object.FindFirstObjectByType<Level2Spawns>();
        Check(spawns != null && spawns.playerSpawnPoint != null && spawns.monsters.Count == 3,
              "Level2Spawns coloca al jugador y a los tres monstruos.");

        Level2Objectives objectives = Object.FindFirstObjectByType<Level2Objectives>();
        Check(objectives != null, "El HUD de objetivos (Level2Objectives) está en la escena.");

        RadioStation radio = Object.FindFirstObjectByType<RadioStation>();
        Check(radio != null && radio.ledRenderer != null && radio.dormantMonster != null && radio.helicopter != null,
              "La radio está conectada (LED, monstruo dormido y helicóptero).");
        if (radio != null)
        {
            Check(radio.requiredBatteries == 3, "La radio pide tres baterías.");
        }

        Level2Pickup[] pickups = Object.FindObjectsByType<Level2Pickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int batteryCount = 0;
        foreach (Level2Pickup pickup in pickups) if (pickup.isRadioBattery) batteryCount++;
        Check(batteryCount >= 3, "Existen al menos 3 baterías recogibles: " + batteryCount + ".");

        HelicopterSequence rescue = Object.FindFirstObjectByType<HelicopterSequence>();
        Check(rescue != null && rescue.helicopter != null && rescue.startPoint != null && rescue.landingPoint != null,
              "El helicóptero y la zona de rescate están conectados.");
        if (rescue != null)
        {
            Check(rescue.mainRotor != null && rescue.tailRotor != null, "El helicóptero tiene rotores animados.");
            Check(rescue.GetComponent<Collider>() != null && rescue.GetComponent<Collider>().isTrigger,
                  "La zona de rescate es un trigger.");
        }

        ScareDirector scares = Object.FindFirstObjectByType<ScareDirector>();
        Check(scares != null && !scares.allowDoorAjar, "ScareDirector está listo para el bosque (sin puertas de habitación).");

        Check(Object.FindFirstObjectByType<CaptureSequence>() != null, "La pantalla de captura está en la escena.");
        Check(Object.FindFirstObjectByType<NightAtmosphere>() != null, "La niebla nocturna está en la escena.");
        Check(Object.FindFirstObjectByType<AmbientAudio>() != null, "El ambiente sonoro está en la escena.");
    }

    // ================================================================ report

    static void Check(bool condition, string text)
    {
        checks++;
        if (condition) passed++;
        report.AppendLine((condition ? "  [ok]   " : "  [FALLO] ") + text);
    }

    static void Finish(string summary)
    {
        report.AppendLine();
        report.AppendLine("Resultado: " + summary);

        string full = report.ToString();
        Debug.Log(full);

        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, full);

        if (!Application.isBatchMode)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", summary + "\n\nInforme completo: " + ReportPath, "OK");
        }
    }
}
