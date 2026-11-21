using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Replaces the bright colours of the Kenney furniture models with old, dirty ones (dark worn
// wood, rusty metal, dull fabric, yellowed ceramic, wilted plants, dirty glass). It does this by
// remapping each model's embedded materials to aged materials in Assets/Materials, so every piece
// of furniture in the scene updates by itself and the model files are not edited.
// Run it from the menu: Tools > Escape > Age Furniture Materials. It is safe to run more than once.
public static class AgeFurnitureMaterials
{
    const string ModelsFolder = "Assets/Models/Furniture";
    const string MaterialsFolder = "Assets/Materials";

    class Aged
    {
        public Color color;
        public float smoothness;

        public Aged(Color color, float smoothness)
        {
            this.color = color;
            this.smoothness = smoothness;
        }
    }

    // Names of the materials embedded in the Kenney models -> aged look.
    static readonly Dictionary<string, Aged> Palette = new Dictionary<string, Aged>
    {
        { "wood", new Aged(new Color(0.20f, 0.13f, 0.08f), 0.05f) },
        { "woodDark", new Aged(new Color(0.11f, 0.07f, 0.05f), 0.05f) },
        { "metal", new Aged(new Color(0.30f, 0.20f, 0.14f), 0.25f) },
        { "metalLight", new Aged(new Color(0.42f, 0.40f, 0.34f), 0.2f) },
        { "metalMedium", new Aged(new Color(0.27f, 0.22f, 0.19f), 0.2f) },
        { "metalDark", new Aged(new Color(0.07f, 0.06f, 0.06f), 0.2f) },
        { "carpet", new Aged(new Color(0.22f, 0.20f, 0.19f), 0f) },
        { "carpetDarker", new Aged(new Color(0.16f, 0.12f, 0.12f), 0f) },
        { "carpetWhite", new Aged(new Color(0.52f, 0.48f, 0.34f), 0.05f) },
        { "plant", new Aged(new Color(0.16f, 0.20f, 0.12f), 0f) },
        { "lamp", new Aged(new Color(0.50f, 0.42f, 0.26f), 0f) },
        { "glass", new Aged(new Color(0.12f, 0.16f, 0.18f), 0.4f) },
        { "_defaultMat", new Aged(new Color(0.40f, 0.38f, 0.34f), 0.05f) }
    };

    [MenuItem("Tools/Escape/Age Furniture Materials")]
    public static void Apply()
    {
        // Create (or update) one aged material per embedded material name.
        Dictionary<string, Material> aged = new Dictionary<string, Material>();
        foreach (KeyValuePair<string, Aged> entry in Palette)
        {
            aged[entry.Key] = GetOrCreateMaterial("Mat_Aged_" + entry.Key.TrimStart('_'), entry.Value);
        }

        string[] guids = AssetDatabase.FindAssets("t:Model", new[] { ModelsFolder });
        int remapped = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                continue;
            }

            bool changed = false;

            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                Material embedded = asset as Material;
                if (embedded != null && aged.ContainsKey(embedded.name))
                {
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name), aged[embedded.name]);
                    changed = true;
                    remapped++;
                }
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Aged materials applied: " + remapped + " material slots remapped in " + guids.Length + " models.");
    }

    static Material GetOrCreateMaterial(string name, Aged aged)
    {
        string path = MaterialsFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.SetColor("_BaseColor", aged.color);
        mat.SetFloat("_Smoothness", aged.smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
