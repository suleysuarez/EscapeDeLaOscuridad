using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Gives every wall of the house the same visible height and makes sure no wall ever disappears.
// The walls are built 3 units tall. With WallHeight = 3 each wall is drawn at its full height (any
// "low copy" left by the old cutaway is removed). With a smaller value, each wall is drawn low and
// keeps its full height only as an invisible shadow caster (so it still blocks the flashlight),
// plus its collider.
// Run it from the menu: Tools > Escape > Apply Wall Height (Uniform). It is safe to run more than
// once. If you rebuild the house with the house builder, run this again afterwards.
public static class ApplyWallCutaway
{
    const string SceneName = "Level1_House";

    // Visible height of every wall (the same for all of them).
    const float WallHeight = 3f;

    [MenuItem("Tools/Escape/Apply Wall Height (Uniform)")]
    public static void Apply()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de aplicar la altura de los muros.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Abre la escena " + SceneName + " antes de aplicar la altura de los muros.", "OK");
            return;
        }

        GameObject house = GameObject.Find("House");
        if (house == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "No existe el objeto House.", "OK");
            return;
        }

        int walls = 0;
        Transform wallGroup = house.transform.Find("Walls");
        if (wallGroup != null)
        {
            foreach (Transform wall in wallGroup)
            {
                // Walls must never disappear.
                RemoveOccludable(wall.gameObject);
                SetWallHeight(wall);
                walls++;
            }
        }

        // Lintels sit above the doorways, at the top of the wall. They are visible only when the
        // walls are drawn at full height; otherwise they would float above a lower wall.
        bool fullHeight = WallHeight >= 3f - 0.01f;
        int lintels = 0;
        Transform lintelGroup = house.transform.Find("Lintels");
        if (lintelGroup != null)
        {
            foreach (Transform lintel in lintelGroup)
            {
                RemoveOccludable(lintel.gameObject);

                Renderer r = lintel.GetComponent<Renderer>();
                if (r != null)
                {
                    Undo.RecordObject(r, "Lintel visibility");
                    r.shadowCastingMode = fullHeight ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
                    lintels++;
                }
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Wall height applied: " + walls + " walls at " + WallHeight + " units, " + lintels
                  + " lintels " + (fullHeight ? "shown" : "hidden") + ". Save the scene with Ctrl+S.");
    }

    static void RemoveOccludable(GameObject go)
    {
        OccludableWall occludable = go.GetComponent<OccludableWall>();
        if (occludable != null)
        {
            Undo.DestroyObjectImmediate(occludable);
        }
    }

    static void SetWallHeight(Transform wall)
    {
        Renderer tallRenderer = wall.GetComponent<Renderer>();
        if (tallRenderer == null)
        {
            return;
        }

        float fullHeight = wall.localScale.y;
        Transform visual = wall.Find("LowVisual");

        // Full height: the wall is drawn as it is; remove any low copy from the old cutaway.
        if (WallHeight >= fullHeight - 0.01f)
        {
            Undo.RecordObject(tallRenderer, "Full height wall");
            tallRenderer.shadowCastingMode = ShadowCastingMode.On;

            if (visual != null)
            {
                Undo.DestroyObjectImmediate(visual.gameObject);
            }

            return;
        }

        // Lower than the wall: the tall wall becomes an invisible shadow caster and a low copy is
        // drawn on its lower part.
        Undo.RecordObject(tallRenderer, "Low wall");
        tallRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;

        if (visual == null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "LowVisual";
            Undo.RegisterCreatedObjectUndo(go, "Create low wall");
            go.transform.SetParent(wall, false);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            visual = go.transform;
        }

        // The wall is a cube scaled to its full height, so its local cube spans y -0.5..0.5.
        float fraction = Mathf.Clamp01(WallHeight / fullHeight);
        visual.localPosition = new Vector3(0f, -0.5f + fraction / 2f, 0f);
        visual.localRotation = Quaternion.identity;
        visual.localScale = new Vector3(1f, fraction, 1f);

        Renderer visualRenderer = visual.GetComponent<Renderer>();
        visualRenderer.sharedMaterial = tallRenderer.sharedMaterial;
        visualRenderer.shadowCastingMode = ShadowCastingMode.Off;
    }
}
