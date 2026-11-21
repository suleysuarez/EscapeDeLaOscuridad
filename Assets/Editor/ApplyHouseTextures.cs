using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Generates two small textures by code (worn wall panelling and worn wooden floor planks),
// creates materials with a tiling that matches each wall / floor size, and applies them to the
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

                // Low (cutaway) walls have a visible copy that must use the same material.
                Transform lowVisual = wall.Find("LowVisual");
                if (lowVisual != null)
                {
                    Assign(lowVisual.gameObject, mat);
                }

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

    // Wall: dirty baseboard, scratched wooden panelling, chair rail and stained plaster above,
    // with water streaks, mould, peeling patches and cracks. y = 0 is the bottom of the wall.
    // Everything repeats horizontally so neighbouring wall segments join without a visible seam.
    static Color[] GenerateWallPixels()
    {
        int n = TextureSize;
        Color[] pixels = new Color[n * n];
        System.Random rng = new System.Random(1234);

        const int planks = 8;
        float[] tint = new float[planks];
        for (int i = 0; i < planks; i++)
        {
            tint[i] = 0.7f + (float)rng.NextDouble() * 0.4f;
        }

        // Water streaks running down from the top: centre (u), half width, length (v), strength.
        const int streakCount = 6;
        float[] streakU = new float[streakCount];
        float[] streakWidth = new float[streakCount];
        float[] streakLength = new float[streakCount];
        float[] streakStrength = new float[streakCount];
        for (int i = 0; i < streakCount; i++)
        {
            streakU[i] = (float)rng.NextDouble();
            streakWidth[i] = 0.01f + (float)rng.NextDouble() * 0.025f;
            streakLength[i] = 0.25f + (float)rng.NextDouble() * 0.45f;
            streakStrength[i] = 0.25f + (float)rng.NextDouble() * 0.3f;
        }

        // Cracks in the plaster (random walks) and scratches in the wood.
        float[] marks = new float[n * n];
        for (int i = 0; i < marks.Length; i++)
        {
            marks[i] = 1f;
        }

        for (int c = 0; c < 5; c++)
        {
            float x = (float)rng.NextDouble() * n;
            float y = n * (0.5f + (float)rng.NextDouble() * 0.45f);
            float angle = (float)rng.NextDouble() * Mathf.PI * 2f;

            for (int step = 0; step < 70; step++)
            {
                int px = Wrap((int)x, n);
                int py = Mathf.Clamp((int)y, 0, n - 1);
                marks[py * n + px] = 0.3f;

                angle += ((float)rng.NextDouble() - 0.5f) * 0.9f;
                x += Mathf.Cos(angle) * 1.4f;
                y += Mathf.Sin(angle) * 1.4f;
            }
        }

        for (int s = 0; s < 14; s++)
        {
            float x = (float)rng.NextDouble() * n;
            float y = n * (0.08f + (float)rng.NextDouble() * 0.25f);
            float length = 8f + (float)rng.NextDouble() * 22f;
            float shade = (s % 2 == 0) ? 0.65f : 1.25f;

            for (int step = 0; step < (int)length; step++)
            {
                int px = Wrap((int)(x + step * 0.15f), n);
                int py = Mathf.Clamp((int)(y + step), 0, n - 1);
                marks[py * n + px] = shade;
            }
        }

        Color baseboard = new Color(0.12f, 0.08f, 0.05f);
        Color wood = new Color(0.24f, 0.16f, 0.10f);
        Color rail = new Color(0.18f, 0.12f, 0.08f);
        Color plaster = new Color(0.52f, 0.47f, 0.38f);
        Color peeled = new Color(0.34f, 0.30f, 0.24f);
        Color mould = new Color(0.10f, 0.15f, 0.09f);

        for (int y = 0; y < n; y++)
        {
            float v = (float)y / (n - 1);

            for (int x = 0; x < n; x++)
            {
                float u = (float)x / n;
                Color c;

                if (v < 0.06f)
                {
                    c = baseboard;
                }
                else if (v < 0.38f)
                {
                    int p = Mathf.Min(planks - 1, (int)(u * planks));
                    float inPlank = u * planks - p;
                    c = Shade(wood, tint[p] * (0.85f + 0.3f * Hash(x, y / 16)));

                    if (inPlank < 0.05f || inPlank > 0.95f)
                    {
                        c = Shade(c, 0.4f);
                    }
                }
                else if (v < 0.42f)
                {
                    c = rail;
                }
                else
                {
                    c = plaster;

                    // Peeling plaster: lighter, darker-edged patches.
                    float peel = TileNoise(u + 0.37f, v, 4, 4);
                    if (peel > 0.74f)
                    {
                        c = Color.Lerp(c, peeled, 0.85f);
                    }
                    else if (peel > 0.71f)
                    {
                        c = Shade(c, 0.6f);
                    }
                }

                // Large blotches and fine grain.
                c = Shade(c, (0.7f + 0.55f * TileNoise(u, v, 6, 6)) * (0.9f + 0.2f * Hash(x, y)));

                // Dirt builds up near the floor.
                c = Shade(c, Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(v / 0.5f)));

                // Mould near the baseboard.
                float mouldAmount = TileNoise(u + 0.1f, v, 7, 4);
                if (v < 0.5f && mouldAmount > 0.6f)
                {
                    c = Color.Lerp(c, mould, Mathf.Clamp01((mouldAmount - 0.6f) * 3f) * (1f - v * 2f));
                }

                // Water streaks from the top.
                for (int s = 0; s < streakCount; s++)
                {
                    float d = Mathf.Abs(u - streakU[s]);
                    d = Mathf.Min(d, 1f - d);

                    if (d < streakWidth[s] && v > 1f - streakLength[s])
                    {
                        float side = 1f - d / streakWidth[s];
                        float down = (v - (1f - streakLength[s])) / streakLength[s];
                        c = Shade(c, 1f - streakStrength[s] * side * (0.4f + 0.6f * (1f - down)));
                    }
                }

                // Cracks and scratches.
                c = Shade(c, marks[y * n + x]);

                pixels[y * n + x] = c;
            }
        }

        return pixels;
    }

    // Floor: dark, scuffed horizontal planks with staggered end joints, stains and scratches.
    static Color[] GenerateFloorPixels()
    {
        int n = TextureSize;
        Color[] pixels = new Color[n * n];
        System.Random rng = new System.Random(4321);

        const int rows = 8;
        const int perRow = 2;
        int rowHeight = n / rows;
        int plankLength = n / perRow;

        float[,] tint = new float[rows, perRow];
        int[] offset = new int[rows];
        for (int r = 0; r < rows; r++)
        {
            offset[r] = rng.Next(n);
            for (int s = 0; s < perRow; s++)
            {
                tint[r, s] = 0.6f + (float)rng.NextDouble() * 0.5f;
            }
        }

        // Long scratches along the planks.
        float[] marks = new float[n * n];
        for (int i = 0; i < marks.Length; i++)
        {
            marks[i] = 1f;
        }

        for (int s = 0; s < 20; s++)
        {
            int x = rng.Next(n);
            int y = rng.Next(n);
            int length = 15 + rng.Next(40);
            float shade = (s % 3 == 0) ? 1.2f : 0.7f;

            for (int step = 0; step < length; step++)
            {
                int px = Wrap(x + step, n);
                int py = Mathf.Clamp(y + (step / 12), 0, n - 1);
                marks[py * n + px] = shade;
            }
        }

        Color wood = new Color(0.24f, 0.16f, 0.10f);

        for (int y = 0; y < n; y++)
        {
            int r = y / rowHeight;
            int yInRow = y % rowHeight;
            float v = (float)y / n;

            for (int x = 0; x < n; x++)
            {
                float u = (float)x / n;
                int shifted = (x + offset[r]) % n;
                int s = shifted / plankLength;
                int xInPlank = shifted % plankLength;

                Color c = Shade(wood, tint[r, s] * (0.85f + 0.3f * Hash(x / 16, y)));

                // Wear: blotchy dirt and darker stains.
                c = Shade(c, 0.75f + 0.5f * TileNoise(u, v, 8, 8));
                float stain = TileNoise(u + 0.5f, v, 3, 3);
                if (stain > 0.68f)
                {
                    c = Shade(c, 1f - (stain - 0.68f) * 2.2f);
                }

                // Joints filled with grime.
                if (yInRow < 2 || xInPlank < 2)
                {
                    c = Shade(c, 0.35f);
                }

                c = Shade(c, marks[y * n + x]);
                pixels[y * n + x] = c;
            }
        }

        return pixels;
    }

    static float Hash(int x, int y)
    {
        return Mathf.Repeat(Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f, 1f);
    }

    static int Wrap(int i, int count)
    {
        return ((i % count) + count) % count;
    }

    static float SmoothStep(float t)
    {
        return t * t * (3f - 2f * t);
    }

    // Smooth value noise in 0..1 that repeats horizontally every 'cellsX' cells.
    static float TileNoise(float u, float v, int cellsX, int cellsY)
    {
        float x = u * cellsX;
        float y = v * cellsY;
        int x0 = Mathf.FloorToInt(x);
        int y0 = Mathf.FloorToInt(y);
        float fx = SmoothStep(x - x0);
        float fy = SmoothStep(y - y0);

        float a = Hash(Wrap(x0, cellsX), y0);
        float b = Hash(Wrap(x0 + 1, cellsX), y0);
        float c = Hash(Wrap(x0, cellsX), y0 + 1);
        float d = Hash(Wrap(x0 + 1, cellsX), y0 + 1);

        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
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
