using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Stage 7 of the monster: sounds and scares.
//   - Monster: MonsterAudio (steps, breathing and growls in 3D, muffled by walls).
//   - GameFlow: ScareDirector (controlled scares), AmbientAudio (rain, hum, creaks) and FearAudio (heartbeat).
//   It also checks what the scares need: an AudioListener, the patrol points of the rooms and the interior doors.
// Needs the brain (Setup Monster Brain) and the capture (Setup Hiding And Capture).
// Run it from the menu: Tools > Escape > Setup Monster Audio And Scares. Safe to run more than once.
public static class SetupMonsterAudioAndScares
{
    [MenuItem("Tools/Escape/Setup Monster Audio And Scares")]
    public static void Setup()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de configurar el sonido y los sustos.", "OK");
            return;
        }

        GameObject monster = GameObject.Find("Monster");
        if (monster == null || monster.GetComponent<MonsterBrain>() == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad",
                "Falta el monstruo con su cerebro. Ejecuta antes Tools > Escape > Setup Monster Brain.", "OK");
            return;
        }

        GameObject flow = GameObject.Find("GameFlow");
        if (flow == null)
        {
            flow = new GameObject("GameFlow");
            Undo.RegisterCreatedObjectUndo(flow, "Create GameFlow");
        }

        string added = "";
        if (monster.GetComponent<MonsterAudio>() == null) { Undo.AddComponent<MonsterAudio>(monster); added += " MonsterAudio"; }
        if (flow.GetComponent<ScareDirector>() == null) { Undo.AddComponent<ScareDirector>(flow); added += " ScareDirector"; }
        if (flow.GetComponent<AmbientAudio>() == null) { Undo.AddComponent<AmbientAudio>(flow); added += " AmbientAudio"; }
        if (flow.GetComponent<FearAudio>() == null) { Undo.AddComponent<FearAudio>(flow); added += " FearAudio"; }

        // ---- What the scares need ----
        StringBuilder report = new StringBuilder();
        report.AppendLine("=== Monster audio and scares report ===");
        report.AppendLine("Added:" + (added == "" ? " nothing (already there)" : added));

        int problems = 0;

        AudioListener listener = Object.FindFirstObjectByType<AudioListener>();
        if (listener == null)
        {
            report.AppendLine("  [FAIL] There is no AudioListener: nothing can be heard. The Main Camera should have one.");
            problems++;
        }
        else
        {
            report.AppendLine("  [ok]   AudioListener on '" + listener.name + "'.");
        }

        MonsterPatrolPoint[] points = Object.FindObjectsByType<MonsterPatrolPoint>(FindObjectsSortMode.None);
        report.AppendLine(points.Length >= 6
            ? "  [ok]   " + points.Length + " patrol points."
            : "  [FAIL] only " + points.Length + " patrol points (run Setup Monster Brain).");
        if (points.Length < 6) problems++;

        string[] rooms = { "Dormitorio", "Estudio", "Bano" };
        string[] doorNames = { "Door_Bedroom", "Door_Study", "Door_Bathroom" };

        for (int i = 0; i < rooms.Length; i++)
        {
            bool hasRoom = false, hasDoor = false;
            foreach (MonsterPatrolPoint p in points) if (p.name == rooms[i]) hasRoom = true;
            foreach (Door d in Object.FindObjectsByType<Door>(FindObjectsSortMode.None)) if (d.name == doorNames[i]) hasDoor = true;

            if (hasRoom && hasDoor)
            {
                report.AppendLine("  [ok]   \"door ajar\" scare: " + doorNames[i] + " + patrol point '" + rooms[i] + "'.");
            }
            else
            {
                report.AppendLine("  [FAIL] \"door ajar\" scare: " + (hasDoor ? "" : doorNames[i] + " missing ")
                                  + (hasRoom ? "" : "patrol point '" + rooms[i] + "' missing"));
                problems++;
            }
        }

        report.AppendLine(problems == 0 ? "RESULT: sounds and scares are ready." : "RESULT: " + problems + " problem(s). See above.");

        EditorSceneManager.MarkSceneDirty(monster.scene);
        Selection.activeGameObject = flow;

        Debug.Log(report.ToString());
        if (!Application.isBatchMode)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad",
                "Sonido y sustos listos (" + problems + " problemas). Detalle en la Console.\n\nGuarda la escena con Ctrl+S.", "OK");
        }
    }
}
