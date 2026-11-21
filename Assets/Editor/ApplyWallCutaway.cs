using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// "Dollhouse" walls: only the south and west perimeter walls (the camera looks from the south-west)
// are drawn low so the whole house can be seen; every other wall, interior ones included, keeps its
// full height. No wall ever disappears or fades.
// Lintels over openings in low walls are hidden; windows that would hang over a low wall are
// switched off (and windows on tall walls are switched on).
// The walls are built 3 units tall. A low wall keeps its full height only as an invisible shadow
// caster (so it still blocks light) plus its full-height collider; a low copy is what is drawn.
// Run it from the menu: Tools > Escape > Apply Wall Height (Dollhouse). It is safe to run more than
// once. If you rebuild the house with the house builder, run this again afterwards.
public static class ApplyWallCutaway
{
    const string SceneName = "Level1_House";

    // Visible height of the walls that face the camera, and of all the others.
    internal const float LowWallHeight = 0.5f; // x2 with the World scale = 1 m on screen
    const float FullWallHeight = 3f;

    // Wall segments are named "Wall_<run>_<n>". Low: the south (z = -6, "Front_*") and west
    // (x = -12, "West") perimeter walls. Everything else (interior walls, East_*, Back_*) is full height.
    // To lower more walls, add their prefix here, e.g. "Wall_Hall_" or "Wall_Wing_Divider_".
    static readonly string[] LowWallPrefixes = { "Wall_Front_", "Wall_West_" };

    // Lintels over openings in low walls (they would float above a low wall).
    static readonly string[] LowLintels = { "Lintel_Entrance" };

    // Windows closer than this to a low wall are switched off (they would float in the air).
    const float WindowWallDistance = 0.6f;

    static float HeightFor(string wallName)
    {
        foreach (string prefix in LowWallPrefixes)
        {
            if (wallName.StartsWith(prefix)) return LowWallHeight;
        }
        return FullWallHeight;
    }

    [MenuItem("Tools/Escape/Apply Wall Height (Dollhouse)")]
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
                SetWallHeight(wall, HeightFor(wall.name));
                walls++;
            }
        }

        // Lintels sit above the doorways, at the top of the wall. They are drawn only when their wall
        // is at full height; otherwise they would float above a low wall.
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
                    bool low = System.Array.IndexOf(LowLintels, lintel.name) >= 0;
                    Undo.RecordObject(r, "Lintel visibility");
                    r.shadowCastingMode = low ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
                    lintels++;
                }
            }
        }

        int windowsOff = 0;
        int windowsOn = 0;
        if (wallGroup != null)
        {
            UpdateWindows(wallGroup, ref windowsOn, ref windowsOff);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Dollhouse walls applied: " + walls + " walls (low at " + LowWallHeight + ", full at "
                  + FullWallHeight + "), " + lintels + " lintels hidden, windows: " + windowsOn + " shown, "
                  + windowsOff + " switched off (on low walls). Save the scene with Ctrl+S.");
    }

    // A window next to a low wall would hang in the air, so it is switched off; next to a tall wall it is on.
    static void UpdateWindows(Transform wallGroup, ref int on, ref int off)
    {
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
        {
            if (t.name != "Window") continue;

            Transform nearest = null;
            float best = float.MaxValue;

            foreach (Transform wall in wallGroup)
            {
                Renderer r = wall.GetComponent<Renderer>();
                if (r == null) continue;

                float distance = (r.bounds.ClosestPoint(t.position) - t.position).magnitude;
                if (distance < best)
                {
                    best = distance;
                    nearest = wall;
                }
            }

            bool onLowWall = nearest != null && best < WindowWallDistance && HeightFor(nearest.name) < FullWallHeight;

            Undo.RecordObject(t.gameObject, "Window visibility");
            t.gameObject.SetActive(!onLowWall);
            if (onLowWall) off++; else on++;
        }
    }

    static void RemoveOccludable(GameObject go)
    {
        OccludableWall occludable = go.GetComponent<OccludableWall>();
        if (occludable != null)
        {
            Undo.DestroyObjectImmediate(occludable);
        }
    }

    static void SetWallHeight(Transform wall, float wallHeight)
    {
        Renderer tallRenderer = wall.GetComponent<Renderer>();
        if (tallRenderer == null)
        {
            return;
        }

        float fullHeight = wall.localScale.y;
        Transform visual = wall.Find("LowVisual");

        // Full height: the wall is drawn as it is; remove any low copy from the old cutaway.
        if (wallHeight >= fullHeight - 0.01f)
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
        float fraction = Mathf.Clamp01(wallHeight / fullHeight);
        visual.localPosition = new Vector3(0f, -0.5f + fraction / 2f, 0f);
        visual.localRotation = Quaternion.identity;
        visual.localScale = new Vector3(1f, fraction, 1f);

        Renderer visualRenderer = visual.GetComponent<Renderer>();
        visualRenderer.sharedMaterial = tallRenderer.sharedMaterial;
        visualRenderer.shadowCastingMode = ShadowCastingMode.Off;
    }
}
