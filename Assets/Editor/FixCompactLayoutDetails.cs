using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Small, surgical corrections to the compact layout. It does NOT rebuild the house:
// it only moves the wall segments, lintels and furniture listed below, restores the
// flashlight pickup and adds the missing audio components. Safe to run more than once.
public static class FixCompactLayoutDetails
{
    const string SceneName = "Level1_House";
    const string House = "House";
    const string Walls = "House/Walls";
    const string Lintels = "House/Lintels";
    const string Living = "Furniture/LivingRoom";

    [MenuItem("Tools/Escape/Fix Compact Layout Details")]
    public static void Apply()
    {
        if (Application.isPlaying)
        {
            Dialog("Detén el modo Play antes de corregir la casa.");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            scene = EditorSceneManager.OpenScene("Assets/Scenes/" + SceneName + ".unity");
        }

        GameObject worldGo = GameObject.Find("World");
        if (worldGo == null)
        {
            Dialog("No encuentro el objeto 'World'.");
            return;
        }
        Transform world = worldGo.transform;
        int changed = 0;

        // 1. Hallway mouth. It stays 3 units wide: narrowing it to 2 disconnected the back wing
        //    in the NavMesh bake, so the original x = -1 split is restored.
        changed += SetWall(world, "Wall_Wing_Divider_Right_1", new Vector3(1.2875f, 1.5f, 6f), new Vector3(4.575f, 3f, 0.3f));
        changed += SetWall(world, "Wall_Wing_Divider_Right_2", new Vector3(5.8625f, 1.5f, 6f), new Vector3(4.575f, 3f, 0.3f));
        changed += SetLintel(world, "Lintel_Hallway", new Vector3(-2.5f, 2.7f, 6f), new Vector3(3f, 0.6f, 0.3f));

        // 2. Wider living-room / kitchen opening (4 -> 6 local units).
        changed += SetWall(world, "Wall_Kitchen_Divider_Front_1", new Vector3(-2f, 1.5f, -4.5f), new Vector3(0.3f, 3f, 3f));
        changed += SetWall(world, "Wall_Kitchen_Divider_Back_1", new Vector3(-2f, 1.5f, 4.575f), new Vector3(0.3f, 3f, 3.15f));
        changed += SetLintel(world, "Lintel_Kitchen", new Vector3(-2f, 2.7f, 0f), new Vector3(0.3f, 0.6f, 6f));

        // 3. Fill the empty front half of the living room without changing any scale.
        changed += SetLocal(world.Find(Living + "/loungeChair"), new Vector3(-10.4f, 0f, 1.5f));
        changed += SetLocal(world.Find(Living + "/lampRoundFloor"), new Vector3(-8.3f, 0f, -1f));
        changed += SetLocal(world.Find(Living + "/Lamp_Floor"), new Vector3(-8f, 1.9f, -0.8f));

        // 4. The flashlight was left hanging in mid-air: put it back on the coffee table.
        GameObject pickup = GameObject.Find("Flashlight_Pickup");
        if (pickup != null)
        {
            Vector3 target = new Vector3(-11.8f, 1.1f, 8.2f);
            if ((pickup.transform.position - target).sqrMagnitude > 0.0001f)
            {
                Undo.RecordObject(pickup.transform, "Compact layout detail");
                pickup.transform.position = target;
                changed++;
            }
        }

        // 5. Sounds and scares were never saved into the scene.
        SetupMonsterAudioAndScares.Setup();

        // Walls moved: rebake the NavMesh and recheck the patrol points.
        SetupMonsterNavigation.Setup();
        SetupMonsterBrain.Setup();

        EditorSceneManager.MarkSceneDirty(scene);
        if (Application.isBatchMode) EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        string report = "Compact layout details applied: " + changed + " objects adjusted. Guarda la escena con Ctrl+S.";
        Debug.Log(report);
        Dialog(report);
    }

    static int SetWall(Transform world, string name, Vector3 position, Vector3 scale)
    {
        Transform t = world.Find(Walls + "/" + name);
        return SetTransform(t, position, scale, "Compact wall");
    }

    static int SetLintel(Transform world, string name, Vector3 position, Vector3 scale)
    {
        Transform t = world.Find(Lintels + "/" + name);
        return SetTransform(t, position, scale, "Compact lintel");
    }

    static int SetLocal(Transform t, Vector3 position)
    {
        if (t == null) return 0;
        if ((t.localPosition - position).sqrMagnitude < 0.0001f) return 0;
        Undo.RecordObject(t, "Compact layout detail");
        t.localPosition = position;
        return 1;
    }

    static int SetTransform(Transform t, Vector3 position, Vector3 scale, string undoName)
    {
        if (t == null)
        {
            Debug.LogWarning("Fix compact layout: missing " + t);
            return 0;
        }
        if ((t.localPosition - position).sqrMagnitude < 0.0001f
            && (t.localScale - scale).sqrMagnitude < 0.0001f) return 0;
        Undo.RecordObject(t, undoName);
        t.localPosition = position;
        t.localScale = scale;
        return 1;
    }

    static void Dialog(string message)
    {
        if (!Application.isBatchMode) EditorUtility.DisplayDialog("Escape de la oscuridad", message, "OK");
    }
}
