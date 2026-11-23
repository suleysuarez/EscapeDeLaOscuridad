using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Makes the house look sharper and fuller from a distance, within what an integrated GPU can do:
//   1. Textures: anisotropic filtering 16x and trilinear filtering, so floors and walls seen at a
//      slant stay sharp instead of blurring.
//   2. URP asset: MSAA 2x, which removes the shimmering edges of far objects.
//   3. Ambient light: slightly lifted (still dark) so far objects are not lost in the black.
// Run it from the menu: Tools > Escape > Improve Visual Quality. Safe to run more than once.
public static class ImproveVisualQuality
{
    const string TexturesFolder = "Assets/Textures";
    const int AnisoLevel = 16;
    const int MsaaSamples = 2;

    // Was (0.009, 0.012, 0.021): almost black. Keep ApplyNightLighting.AmbientColor in sync.
    static readonly Color AmbientColor = new Color(0.035f, 0.045f, 0.075f);

    [MenuItem("Tools/Escape/Improve Visual Quality")]
    public static void Apply()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de mejorar la calidad visual.", "OK");
            return;
        }

        // 1. Textures.
        int textures = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexturesFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;

            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = AnisoLevel;
            importer.SaveAndReimport();
            textures++;
        }

        // 2. Antialiasing in the active URP asset.
        string urp = "no URP asset found";
        UniversalRenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (asset != null)
        {
            asset.msaaSampleCount = MsaaSamples;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            urp = asset.name + ": MSAA " + MsaaSamples + "x";
        }

        // 3. Ambient light of the open scene.
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = AmbientColor;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        Debug.Log("Visual quality: " + textures + " textures at aniso " + AnisoLevel + " (trilinear), "
                  + urp + ", ambient light lifted. Save the scene with Ctrl+S.");
    }
}
