using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Turns the walls into a "cutaway" view, like a dolls' house: the walls that could hide the
// rooms from the camera are drawn low, and they never disappear. Each low wall keeps its full
// height as an invisible shadow caster (so it still blocks the flashlight) and keeps its
// collider. The walls at the back (north and east perimeter) stay tall.
// Run it from the menu: Tools > Escape > Apply Wall Cutaway. It is safe to run more than once.
// If you rebuild the house with the house builder, run this again afterwards.
public static class ApplyWallCutaway
{
    const string SceneName = "Level1_House";
    // Height of the walls between the camera and the rooms (south and west perimeter): low
    // enough to see the furniture behind them. Interior walls are a bit taller.
    const float PerimeterLowHeight = 2.2f;
    const float InteriorLowHeight = 2.6f;

    static readonly string[] PerimeterLowPrefixes = { "Wall_Front_", "Wall_West_" };

    // Wall segments that stay tall (far side of the house, away from the camera).
    static readonly string[] TallWallPrefixes =
    {
        "Wall_East_Front_", "Wall_East_Wing_", "Wall_Back_Front_Arm_", "Wall_Back_Wing_"
    };

    [MenuItem("Tools/Escape/Apply Wall Cutaway")]
    public static void Apply()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de aplicar el corte de muros.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Abre la escena " + SceneName + " antes de aplicar el corte de muros.", "OK");
            return;
        }

        GameObject house = GameObject.Find("House");
        if (house == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "No existe el objeto House.", "OK");
            return;
        }

        int low = 0;
        int tall = 0;

        Transform walls = house.transform.Find("Walls");
        if (walls != null)
        {
            foreach (Transform wall in walls)
            {
                // Walls must never disappear.
                RemoveOccludable(wall.gameObject);

                if (IsTall(wall.name))
                {
                    tall++;
                    continue;
                }

                MakeLow(wall);
                low++;
            }
        }

        // Lintels would float above a low wall: keep them only as shadow casters.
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
                    Undo.RecordObject(r, "Hide lintel");
                    r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    lintels++;
                }
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Wall cutaway applied: " + low + " low walls, " + tall + " tall walls, " + lintels
                  + " lintels hidden. Save the scene with Ctrl+S.");
    }

    static bool IsTall(string wallName)
    {
        foreach (string prefix in TallWallPrefixes)
        {
            if (wallName.StartsWith(prefix))
            {
                return true;
            }
        }

        return false;
    }

    static float LowHeightFor(string wallName)
    {
        foreach (string prefix in PerimeterLowPrefixes)
        {
            if (wallName.StartsWith(prefix))
            {
                return PerimeterLowHeight;
            }
        }

        return InteriorLowHeight;
    }

    static void RemoveOccludable(GameObject go)
    {
        OccludableWall occludable = go.GetComponent<OccludableWall>();
        if (occludable != null)
        {
            Undo.DestroyObjectImmediate(occludable);
        }
    }

    // The tall wall becomes an invisible shadow caster and a low copy is drawn on its lower part.
    static void MakeLow(Transform wall)
    {
        Renderer tallRenderer = wall.GetComponent<Renderer>();
        if (tallRenderer == null)
        {
            return;
        }

        Undo.RecordObject(tallRenderer, "Cutaway wall");
        tallRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;

        Transform visual = wall.Find("LowVisual");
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
        float fraction = Mathf.Clamp01(LowHeightFor(wall.name) / wall.localScale.y);
        visual.localPosition = new Vector3(0f, -0.5f + fraction / 2f, 0f);
        visual.localRotation = Quaternion.identity;
        visual.localScale = new Vector3(1f, fraction, 1f);

        Renderer visualRenderer = visual.GetComponent<Renderer>();
        visualRenderer.sharedMaterial = tallRenderer.sharedMaterial;
        visualRenderer.shadowCastingMode = ShadowCastingMode.Off;
    }
}
