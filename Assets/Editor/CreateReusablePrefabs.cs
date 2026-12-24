using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Phase 2 of the forest level: turns the player and the monster of Level 1 into reusable prefabs,
// so Level 2 can place one player and three monsters without copying the objects by hand.
// Run it from the menu: Tools > Escape > Create Reusable Prefabs.
// It is safe to run more than once: it overwrites the two prefabs and never changes Level 1.
//
// The prefabs are exact copies of the objects that already work in the house (same model, lights,
// scripts and values). Only the references to objects of the scene are cleared, because those
// objects do not exist in the prefab:
//   - Player:  PlayerItems keeps the item names and icons, but without the pickups of Level 1.
//   - Monster: MonsterBrain keeps a null patrolRoot (the Setup of Level 2 gives it its own area).
public static class CreateReusablePrefabs
{
    const string Folder = "Assets/Prefabs";
    const string PlayerPrefabPath = Folder + "/Player.prefab";
    const string MonsterPrefabPath = Folder + "/Monster.prefab";
    const string Level1Path = "Assets/Scenes/Level1_House.unity";

    [MenuItem("Tools/Escape/Create Reusable Prefabs")]
    public static void Create()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de crear los prefabs.", "OK");
            return;
        }

        Scene previous = SceneManager.GetActiveScene();
        bool openedLevel1 = previous.path != Level1Path;

        if (openedLevel1)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Level1Path, OpenSceneMode.Single);
        }

        PlayerMovement movement = Object.FindFirstObjectByType<PlayerMovement>();
        MonsterBrain brain = Object.FindFirstObjectByType<MonsterBrain>();

        if (movement == null || brain == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad",
                "Necesito el jugador y el monstruo de Level1_House para crear los prefabs.", "OK");
            return;
        }

        if (!AssetDatabase.IsValidFolder(Folder))
        {
            AssetDatabase.CreateFolder("Assets", "Prefabs");
        }

        GameObject playerPrefab = SavePlayer(movement);
        GameObject monsterPrefab = SaveMonster(brain);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Selection.objects = new Object[] { playerPrefab, monsterPrefab };

        string report = "Prefabs creados:\n"
                        + PlayerPrefabPath + "\n"
                        + MonsterPrefabPath + "\n\n"
                        + "El Nivel 1 no se ha modificado. Para el bosque, ejecuta ahora\n"
                        + "Tools > Escape > Build Level 2 Forest y después Setup Level 2 Gameplay.";

        Debug.Log(report);
        if (!Application.isBatchMode) EditorUtility.DisplayDialog("Escape de la oscuridad", report, "OK");

        // If the user was working on another scene, leave it as it was (Level 1 is not saved).
        if (openedLevel1 && !string.IsNullOrEmpty(previous.path))
        {
            EditorSceneManager.OpenScene(previous.path, OpenSceneMode.Single);
        }
    }

    static GameObject SavePlayer(PlayerMovement movement)
    {
        GameObject clone = Object.Instantiate(movement.transform.root.gameObject);
        clone.name = "Player";

        PlayerItems items = clone.GetComponent<PlayerItems>();
        if (items != null)
        {
            // The pickups belong to Level 1; Level 2 wires its own (flashlight and battery).
            foreach (PlayerItems.ItemIcon icon in items.icons)
            {
                icon.pickupObject = null;
            }
        }

        clone.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(clone, PlayerPrefabPath);
        Object.DestroyImmediate(clone);
        return prefab;
    }

    static GameObject SaveMonster(MonsterBrain brain)
    {
        GameObject clone = Object.Instantiate(brain.gameObject);
        clone.name = "Monster";

        MonsterBrain cloneBrain = clone.GetComponent<MonsterBrain>();
        if (cloneBrain != null)
        {
            cloneBrain.patrolRoot = null;   // each monster of Level 2 gets its own area
            cloneBrain.showDebug = false;   // no debug text in the forest
        }

        clone.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(clone, MonsterPrefabPath);
        Object.DestroyImmediate(clone);
        return prefab;
    }
}
