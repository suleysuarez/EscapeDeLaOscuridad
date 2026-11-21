using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Makes the whole house bigger relative to the player: puts House, Furniture, Decor and
// Ground under one "World" object and scales it. The Player, the camera and the sun stay
// as they are. Light ranges do not scale with the transform, so they are adjusted here,
// and the flashlight pickup is moved so it stays on its table.
// Run it from the menu: Tools > Escape > Scale House World.
// Safe to run more than once: it compares the new factor with the one already applied
// (stored in World's scale) and only applies the difference. To change the size, edit
// WorldScale below and run it again.
public static class ScaleHouseWorld
{
    const float WorldScale = 2f;

    const string WorldName = "World";
    const string PickupName = "Flashlight_Pickup";
    static readonly string[] Groups = { "House", "Furniture", "Decor", "Ground" };

    [MenuItem("Tools/Escape/Scale House World")]
    public static void Apply()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de escalar la casa.", "OK");
            return;
        }

        GameObject world = GameObject.Find(WorldName);
        float currentScale = 1f;

        if (world == null)
        {
            world = new GameObject(WorldName);
            Undo.RegisterCreatedObjectUndo(world, "Create World");
        }
        else
        {
            currentScale = world.transform.localScale.x;
        }

        int moved = 0;
        foreach (string groupName in Groups)
        {
            GameObject group = FindRoot(groupName);
            if (group == null) continue;

            Undo.SetTransformParent(group.transform, world.transform, "Group under World");
            moved++;
        }

        float ratio = WorldScale / currentScale;
        if (Mathf.Approximately(ratio, 1f))
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "La casa ya tiene la escala " + WorldScale + ".", "OK");
            return;
        }

        Undo.RecordObject(world.transform, "Scale World");
        world.transform.localPosition = Vector3.zero;
        world.transform.localRotation = Quaternion.identity;
        world.transform.localScale = Vector3.one * WorldScale;

        // Lights keep their range when the transform scales, so scale it by hand.
        int lights = 0;
        foreach (Light light in world.GetComponentsInChildren<Light>(true))
        {
            Undo.RecordObject(light, "Scale light range");
            light.range *= ratio;
            lights++;
        }

        // Keep the flashlight pickup on its table.
        GameObject pickup = FindPickup();
        if (pickup != null)
        {
            Undo.RecordObject(pickup.transform, "Move pickup");
            pickup.transform.position *= ratio;
        }

        EditorSceneManager.MarkSceneDirty(world.scene);
        Selection.activeGameObject = world;
        Debug.Log("World scaled to " + WorldScale + " (x" + ratio + " this run): " + moved + " groups, "
                  + lights + " lights adjusted"
                  + (pickup != null ? ", pickup moved." : ", pickup not found.")
                  + " Save the scene with Ctrl+S.");
    }

    // A group is either a scene root or already a child of World.
    static GameObject FindRoot(string name)
    {
        foreach (GameObject go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (go.name == name) return go;
        }
        return null;
    }

    static GameObject FindPickup()
    {
        foreach (Interactable item in Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (item.gameObject.name.Trim() == PickupName) return item.gameObject;
        }
        return null;
    }
}
