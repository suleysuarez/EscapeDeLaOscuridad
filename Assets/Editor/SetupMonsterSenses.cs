using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Stage 4 of the monster: the senses.
//   - Player: PlayerRun (hold Shift to run, without touching PlayerMovement) and PlayerNoise (steps make noise).
//   - Monster: MonsterSenses (sight with gradual awareness, hearing).
// Doors, furniture drawers and dropped items already report their noise through NoiseSystem.
// Needs the brain of stage 3 (Tools > Escape > Setup Monster Brain).
// Run it from the menu: Tools > Escape > Setup Monster Senses. Safe to run more than once.
public static class SetupMonsterSenses
{
    [MenuItem("Tools/Escape/Setup Monster Senses")]
    public static void Setup()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de configurar los sentidos.", "OK");
            return;
        }

        GameObject monster = GameObject.Find("Monster");
        GameObject player = GameObject.Find("Player");

        if (monster == null || player == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Necesito los objetos 'Monster' y 'Player' en la escena.", "OK");
            return;
        }

        if (monster.GetComponent<MonsterBrain>() == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad",
                "Falta el cerebro del monstruo. Ejecuta antes Tools > Escape > Setup Monster Brain.", "OK");
            return;
        }

        if (player.GetComponent<PlayerMovement>() == null || player.GetComponent<CharacterController>() == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "El Player necesita PlayerMovement y CharacterController.", "OK");
            return;
        }

        string added = "";
        if (player.GetComponent<PlayerRun>() == null) { Undo.AddComponent<PlayerRun>(player); added += " PlayerRun"; }
        if (player.GetComponent<PlayerNoise>() == null) { Undo.AddComponent<PlayerNoise>(player); added += " PlayerNoise"; }
        if (monster.GetComponent<MonsterSenses>() == null) { Undo.AddComponent<MonsterSenses>(monster); added += " MonsterSenses"; }

        EditorSceneManager.MarkSceneDirty(monster.scene);
        Selection.activeGameObject = monster;

        Debug.Log("Monster senses ready. Added:" + (added == "" ? " nothing (already there)" : added)
                  + ". Hold Shift to run. Save the scene with Ctrl+S.");
        EditorUtility.DisplayDialog("Escape de la oscuridad",
            "Sentidos listos. Mantén Shift para correr.\n\nGuarda la escena con Ctrl+S.", "OK");
    }
}
