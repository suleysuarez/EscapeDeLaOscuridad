using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Generates two small textures by code (wall panelling and wooden floor planks), creates
// materials with a tiling that matches each wall / floor size, and applies them to the
// existing House objects. Nothing is rebuilt or moved.
// Run it from the menu: Tools > Escape > Apply House Textures. It is safe to run more than once.
public static class ApplyHouseTextures
{
    const string SceneName = "Level1_House";
    const string TexturesFolder = "Assets/Textures";
    const string MaterialsFolder = "Assets/Materials";
    const int TextureSize = 256;

    // World size covered by one tile of each texture.
    const float WallTileWidth = 3f;   // a wall tile is 3 units wide and 3 units high
    const float FloorTileSize = 4f;

    [MenuItem("Tools/Escape/Apply House Textures")]
    public static void Apply()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de aplicar las texturas.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Abre la escena " + SceneName + " antes de aplicar las texturas.", "OK");
            return;
        }

        GameObject house = GameObject.Find("House");
        if (house == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "No existe el objeto House. Construye la casa primero.", "OK");
            return;
        }

        Texture2D wallTexture = CreateTexture("Tex_WallPanel", GenerateWallPixels());
        Texture2D floorTexture = CreateTexture("Tex_FloorPlanks", GenerateFloorPixels());

        int walls = 0;
        Transform wallGroup = house.transform.Find("Walls");
        if (wallGroup != null)
        {
            foreach (Transform wall in wallGroup)
            {
                Vector3 size = wall.localScale;
                float length = Mathf.Max(size.x, size.z); // the thin side is the wall thickness
                float rounded = Mathf.Round(length * 4f) / 4f;

                Material mat = GetOrCreateMaterial(
                    "Mat_WallPanel_" + rounded.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                    wallTexture, rounded / WallTileWidth, 1f, 0f);

                Assign(wall.gameObject, mat);
                walls++;
            }
        }

        int floors = 0;
        Transform floorGroup = house.transform.Find("Floors");
        if (floorGroup != null)
        {
            foreach (Transform floor in floorGroup)
            {
                Material mat = GetOrCreateMaterial("Mat_FloorPlanks_" + floor.name, floorTexture,
                    floor.localScale.x / FloorTileSize, floor.localScale.z / FloorTileSize, 0.05f);
                Assign(floor.gameObject, mat);
                floors++;
            }
        }

        // Porch platform and step.
        Transform porch = house.transform.Find("Porch");
        if (porch != null)
        {
            foreach (string partName in new[] { "Porch_Platform", "Porch_Step" })
            {
                Transform part = porch.Find(partName);
                if (part != null)
                {
                    Material mat = GetOrCreateMaterial("Mat_FloorPlanks_" + partName, floorTexture,
                        part.localScale.x / FloorTileSize, part.localScale.z / FloorTileSize, 0.05f);
                    Assign(part.gameObject, mat);
                    floors++;
                }
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Textures applied to " + walls + " wall segments and " + floors + " floor pieces. Save the scene with Ctrl+S.");
    }

    // ---------- Texture generation ----------

    // Wall: baseboard, vertical wooden panelling, chair rail and plaster above.
    // y = 0 is the bottom of the wall.
    static Color[] GenerateWallPixels()
    {
        Color[] pixels = new Color[TextureSize * TextureSize];
        System.Random rng = new System.Random(1234);

        const int planks = 8;
        float[] tint = new float[planks];
        for (int i = 0; i < planks; i++)
        {
            tint[i] = 0.85f + (float)rng.NextDouble() * 0.3f;
        }

        Color baseboard = new Color(0.16f, 0.11f, 0.07f);
        Color wood = new Color(0.30f, 0.20f, 0.12f);
        Color rail = new Color(0.22f, 0.15f, 0.10f);
        Color plaster = new Color(0.62f, 0.55f, 0.44f);

        for (int y = 0; y < TextureSize; y++)
        {
            float v = (float)y / (TextureSize - 1);

            for (int x = 0; x < TextureSize; x++)
            {
                float u = (float)x / TextureSize;
                Color c;

                if (v < 0.06f)
                {
                    c = Shade(baseboard, v > 0.052f ? 1.35f : 1f);
                }
                else if (v < 0.38f)
                {
                    int p = Mathf.Min(planks - 1, (int)(u * planks));
                    float inPlank = u * planks - p;
                    float grain = 0.9f + 0.2f * Hash(x, y / 16);
                    c = Shade(wood, tint[p] * grain);

                    if (inPlank < 0.04f || inPlank > 0.96f)
                    {
                        c = Shade(c, 0.5f);
                    }
                }
                else if (v < 0.42f)
                {
                    bool edge = v < 0.385f || v > 0.415f;
                    c = Shade(rail, edge ? 1.3f : 1f);
                }
                else
                {
                    c = Shade(plaster, 0.94f + 0.12f * Hash(x / 2, y / 2));
                }

                pixels[y * TextureSize + x] = c;
            }
        }

        return pixels;
    }

    // Floor: horizontal planks with staggered end joints and tone variation.
    static Color[] GenerateFloorPixels()
    {
        Color[] pixels = new Color[TextureSize * TextureSize];
        System.Random rng = new System.Random(4321);

        const int rows = 8;
        const int perRow = 2;
        int rowHeight = TextureSize / rows;
        int plankLength = TextureSize / perRow;

        float[,] tint = new float[rows, perRow];
        int[] offset = new int[rows];
        for (int r = 0; r < rows; r++)
        {
            offset[r] = rng.Next(TextureSize);
            for (int s = 0; s < perRow; s++)
            {
                tint[r, s] = 0.8f + (float)rng.NextDouble() * 0.4f;
            }
        }

        Color wood = new Color(0.30f, 0.20f, 0.13f);

        for (int y = 0; y < TextureSize; y++)
        {
            int r = y / rowHeight;
            int yInRow = y % rowHeight;

            for (int x = 0; x < TextureSize; x++)
            {
                int shifted = (x + offset[r]) % TextureSize;
                int s = shifted / plankLength;
                int xInPlank = shifted % plankLength;

                float grain = 0.9f + 0.2f * Hash(x / 16, y);
                Color c = Shade(wood, tint[r, s] * grain);

                if (yInRow < 2 || xInPlank < 2)
                {
                    c = Shade(c, 0.45f);
                }

                pixels[y * TextureSize + x] = c;
            }
        }

        return pixels;
    }

    static float Hash(int x, int y)
    {
        return Mathf.Repeat(Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f, 1f);
    }

    static Color Shade(Color c, float factor)
    {
        return new Color(Mathf.Clamp01(c.r * factor), Mathf.Clamp01(c.g * factor), Mathf.Clamp01(c.b * factor), 1f);
    }

    // ---------- Assets ----------

    static Texture2D CreateTexture(string name, Color[] pixels)
    {
        string assetPath = TexturesFolder + "/" + name + ".png";
        string diskPath = Path.Combine(Application.dataPath, "Textures/" + name + ".png");

        Texture2D temp = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
        temp.SetPixels(pixels);
        temp.Apply();
        File.WriteAllBytes(diskPath, temp.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(temp);

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
        if (importer != null)
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    static Material GetOrCreateMaterial(string name, Texture2D texture, float tilingX, float tilingY, float smoothness)
    {
        string path = MaterialsFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_BaseMap", texture);
        mat.SetTextureScale("_BaseMap", new Vector2(tilingX, tilingY));
        mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void Assign(GameObject go, Material mat)
    {
        Renderer r = go.GetComponent<Renderer>();
        if (r != null)
        {
            Undo.RecordObject(r, "Apply house texture");
            r.sharedMaterial = mat;
        }
    }
}
