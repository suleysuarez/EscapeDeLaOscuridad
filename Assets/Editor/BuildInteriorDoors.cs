using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds the hinged doors of the bedroom, the study and the bathroom (the 2-unit openings of
// the hallway). Each door is a pivot on the hinge with Door + Interactable (E opens/closes it)
// and a leaf with a collider and a knob. They go inside the existing "Doors" group of the house.
// The hallway and kitchen openings are wide archways and stay open; the entrance is not touched
// (it will be the locked exit door).
// Run it from the menu: Tools > Escape > Build Interior Doors.
// Safe to run more than once: it rebuilds only the doors it owns.
public static class BuildInteriorDoors
{
    const string GroupName = "Doors";
    const string DoorMaterial = "Assets/Materials/Mat_Door.mat";
    const string KnobMaterial = "Assets/Materials/Mat_Door_Knob.mat";

    const float ClearHeight = 2.4f;   // same as the lintels above the openings
    const float OpeningWidth = 2f;
    const float Thickness = 0.1f;
    const float Gap = 0.02f;

    struct Spec
    {
        public string name;
        public float x;
        public float zStart;      // south edge of the opening, where the hinge goes
        public float openAngle;   // +90 swings towards +X, -90 towards -X

        public Spec(string name, float x, float zStart, float openAngle)
        {
            this.name = name;
            this.x = x;
            this.zStart = zStart;
            this.openAngle = openAngle;
        }
    }

    static readonly Spec[] Doors =
    {
        new Spec("Door_Bedroom", -4f, 7.5f, -90f),   // opens into the bedroom (west)
        new Spec("Door_Study", -1f, 7.5f, 90f),      // opens into the study (east)
        new Spec("Door_Bathroom", -1f, 13.5f, 90f)   // opens into the bathroom (east)
    };

    [MenuItem("Tools/Escape/Build Interior Doors")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de crear las puertas.", "OK");
            return;
        }

        GameObject group = GameObject.Find(GroupName);
        if (group == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "No encuentro el grupo '" + GroupName + "'. ¿Está construida la casa?", "OK");
            return;
        }

        Material door = LoadOrCreate(DoorMaterial, new Color(0.30f, 0.18f, 0.10f), 0.2f);
        Material knob = LoadOrCreate(KnobMaterial, new Color(0.75f, 0.6f, 0.2f), 0.7f);

        foreach (Spec spec in Doors)
        {
            Transform old = group.transform.Find(spec.name);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            GameObject pivot = new GameObject(spec.name);
            pivot.transform.SetParent(group.transform, false);
            pivot.transform.localPosition = new Vector3(spec.x, 0f, spec.zStart + Gap);

            float width = OpeningWidth - Gap * 2f;
            float height = ClearHeight - Gap;

            // Leaf: closed it spans the opening along +Z from the hinge.
            GameObject leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leaf.name = "Leaf";
            leaf.transform.SetParent(pivot.transform, false);
            leaf.transform.localPosition = new Vector3(0f, height / 2f, width / 2f);
            leaf.transform.localScale = new Vector3(Thickness, height, width);
            leaf.GetComponent<MeshRenderer>().sharedMaterial = door;

            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handle.name = "Knob";
            handle.transform.SetParent(pivot.transform, false);
            handle.transform.localPosition = new Vector3(0f, 1.1f, width - 0.2f);
            handle.transform.localScale = new Vector3(Thickness + 0.14f, 0.1f, 0.1f);
            handle.GetComponent<MeshRenderer>().sharedMaterial = knob;
            Object.DestroyImmediate(handle.GetComponent<Collider>());

            Door doorScript = pivot.AddComponent<Door>();
            doorScript.openAngle = spec.openAngle;

            Interactable interactable = pivot.AddComponent<Interactable>();
            interactable.promptText = doorScript.openPrompt;
            UnityEventTools.AddPersistentListener(interactable.onInteract, doorScript.Toggle);
        }

        EditorSceneManager.MarkSceneDirty(group.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Built " + Doors.Length + " interior doors (bedroom, study, bathroom). Save the scene with Ctrl+S.");
    }

    static Material LoadOrCreate(string path, Color color, float smoothness)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(mat, path);
        }
        return mat;
    }
}
