using System.Collections.Generic;
using UnityEngine;

// Procedural art for the main-menu buttons: smoked, cracked glass slabs with worn, irregular
// borders, a deep inner shadow and a thin rim light. Everything is generated with code (no extra
// image assets), so the buttons keep the same look at any resolution and can be re-tinted from
// the Inspector.
//
// It produces three layers per button:
//   panel : the glass itself (translucent, with cracks and grime)
//   rim   : only the worn highlight of the border (used with the animated GlassRim shader)
//   glow  : a soft halo, reused as the outer glow and as the drop shadow
public static class GlassButtonArt
{
    public enum Style { Play, Options, Credits, Quit }

    public class Set
    {
        public Sprite panel;
        public Sprite rim;
        public Sprite glow;
    }

    struct Definition
    {
        public Vector3 baseColor;
        public Vector3 edgeColor;
        public Vector3 rimColor;
        public float fill;
        public float rimStrength;
        public int cracks;
        public int chips;
        public int reach;
    }

    static readonly Definition[] Definitions =
    {
        // Play: deep blood glass, the brightest rim.
        new Definition
        {
            baseColor = new Vector3(0.26f, 0.040f, 0.048f),
            edgeColor = new Vector3(0.58f, 0.085f, 0.095f),
            rimColor = new Vector3(1.00f, 0.42f, 0.38f),
            fill = 0.46f, rimStrength = 0.52f, cracks = 6, chips = 12, reach = 120
        },
        // Options: smoked grey with a cold blue reflection.
        new Definition
        {
            baseColor = new Vector3(0.065f, 0.075f, 0.095f),
            edgeColor = new Vector3(0.19f, 0.24f, 0.32f),
            rimColor = new Vector3(0.58f, 0.75f, 1.00f),
            fill = 0.44f, rimStrength = 0.38f, cracks = 4, chips = 10, reach = 95
        },
        // Credits: the same glass with a faint violet sheen.
        new Definition
        {
            baseColor = new Vector3(0.075f, 0.070f, 0.085f),
            edgeColor = new Vector3(0.23f, 0.21f, 0.27f),
            rimColor = new Vector3(0.82f, 0.74f, 0.92f),
            fill = 0.44f, rimStrength = 0.34f, cracks = 5, chips = 10, reach = 95
        },
        // Quit: the most worn and least illuminated.
        new Definition
        {
            baseColor = new Vector3(0.062f, 0.062f, 0.067f),
            edgeColor = new Vector3(0.19f, 0.18f, 0.18f),
            rimColor = new Vector3(0.74f, 0.70f, 0.64f),
            fill = 0.44f, rimStrength = 0.30f, cracks = 6, chips = 11, reach = 85
        }
    };

    static readonly Dictionary<string, Set> cache = new Dictionary<string, Set>();

    // ================================================================ PUBLIC

    public static Set Get(Style style, int width, int height)
    {
        width = Mathf.Clamp(width, 32, 2048);
        height = Mathf.Clamp(height, 16, 1024);

        string key = ((int)style) + "_" + width + "x" + height;
        Set cached;
        if (cache.TryGetValue(key, out cached) && cached != null && cached.panel != null)
        {
            return cached;
        }

        Set set = Build(Definitions[(int)style], 100 + (int)style * 37, width, height);
        cache[key] = set;
        return set;
    }

    // ================================================================ BUILD

    static Set Build(Definition def, int seed, int w, int h)
    {
        System.Random rng = new System.Random(seed);

        float[] d = BuildDistance(def, w, h, seed, rng);
        float[] dark;
        float[] light;
        BuildCracks(def, d, w, h, rng, out dark, out light);

        Set set = new Set();
        set.panel = PanelSprite(def, d, dark, light, seed, w, h);
        set.rim = RimSprite(def, d, seed, w, h);
        set.glow = GlowSprite(d, w, h);
        return set;
    }

    // Signed distance to the rounded rectangle, with noise along the border and real chips. The
    // result is negative inside the slab.
    static float[] BuildDistance(Definition def, int w, int h, int seed, System.Random rng)
    {
        float[] d = new float[w * h];
        float radius = h * 0.11f;
        float halfW = (w - 1) * 0.5f;
        float halfH = (h - 1) * 0.5f;

        for (int y = 0; y < h; y++)
        {
            float py = y - halfH;
            for (int x = 0; x < w; x++)
            {
                float px = x - halfW;
                float qx = Mathf.Abs(px) - (halfW - radius);
                float qy = Mathf.Abs(py) - (halfH - radius);
                float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) +
                                           Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
                d[y * w + x] = outside + inside - radius;
            }
        }

        float[] n1 = Noise(w, h, 26f, seed + 1);
        float[] n2 = Noise(w, h, 7f, seed + 2);
        float amp1 = h * 0.018f;
        float amp2 = h * 0.006f;

        for (int i = 0; i < d.Length; i++)
        {
            d[i] += (n1[i] - 0.5f) * amp1 + (n2[i] - 0.5f) * amp2;
        }

        for (int c = 0; c < def.chips; c++)
        {
            Vector2 point = BorderPoint(d, w, h, rng);
            float chipRadius = 4f + (float)rng.NextDouble() * 7f;
            float r2 = chipRadius * chipRadius;
            int minX = Mathf.Max(0, Mathf.FloorToInt(point.x - chipRadius));
            int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(point.x + chipRadius));
            int minY = Mathf.Max(0, Mathf.FloorToInt(point.y - chipRadius));
            int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(point.y + chipRadius));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - point.x;
                    float dy = y - point.y;
                    if (dx * dx + dy * dy > r2) continue;
                    float chip = chipRadius - Mathf.Sqrt(dx * dx + dy * dy);
                    int i = y * w + x;
                    if (chip > d[i]) d[i] = chip;
                }
            }
        }

        return d;
    }

    static Vector2 BorderPoint(float[] d, int w, int h, System.Random rng)
    {
        float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        float ca = Mathf.Cos(angle);
        float sa = Mathf.Sin(angle);
        float lo = 0f;
        float hi = Mathf.Max(w, h);

        for (int i = 0; i < 26; i++)
        {
            float mid = (lo + hi) * 0.5f;
            int x = Mathf.Clamp(Mathf.RoundToInt(cx + ca * mid), 0, w - 1);
            int y = Mathf.Clamp(Mathf.RoundToInt(cy + sa * mid), 0, h - 1);
            if (d[y * w + x] < 0f) lo = mid;
            else hi = mid;
        }

        return new Vector2(cx + ca * lo, cy + sa * lo);
    }

    // ================================================================ PANEL

    static Sprite PanelSprite(Definition def, float[] d, float[] dark, float[] light, int seed,
        int w, int h)
    {
        float[] rough = Noise(w, h, 5f, seed + 11);
        float[] stain = Noise(w, h, 70f, seed + 12);
        float[] grime = Noise(w, h, 26f, seed + 13);
        float[] specNoise = Noise(w, h, 30f, seed + 14);
        float[] wear = Noise(w, h, 7f, seed + 15);
        float[] broken = Noise(w, h, 22f, seed + 16);
        float[] scratches = Noise(w, h, 2f, seed + 17);

        Color32[] pixels = new Color32[w * h];
        float hf = h;
        float invW = 1f / w;
        float invH = 1f / h;

        for (int y = 0; y < h; y++)
        {
            float py = y - (h - 1) * 0.5f;
            int row = (h - 1 - y) * w;
            float py01 = y * invH;

            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                float inside = Mathf.Clamp01(0.5f - d[i]);
                if (inside <= 0.002f)
                {
                    pixels[row + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float thickness = Mathf.Exp(-Mathf.Abs(d[i]) / (hf * 0.055f));
                float rough01 = rough[i];

                float shadeTop = 0.82f + 0.18f * Mathf.Clamp01(1f - py01);

                Vector3 colour = def.baseColor * shadeTop;
                colour *= 0.86f + 0.30f * rough01;
                colour *= 0.88f + 0.22f * stain[i];

                float alpha = inside * def.fill * (0.82f + 0.34f * thickness) *
                              (0.90f + 0.14f * rough01);

                colour += def.edgeColor * (thickness * 0.55f);

                float inner = Mathf.Exp(-Mathf.Pow((d[i] + hf * 0.035f) / (hf * 0.035f), 2f)) * inside;
                colour *= 1f - 0.45f * inner;

                float bottom = Mathf.Clamp01((py01 - 0.25f) / 0.75f) * inside;
                colour *= 1f - 0.35f * bottom;

                // Grime and moisture, heavier towards the bottom.
                float grimeMask = Mathf.Clamp01((grime[i] - 0.42f) * 2.2f) * inside;
                float grimeWeight = 0.22f + 0.55f * Mathf.Clamp01((py01 - 0.25f) / 0.75f);
                colour *= 1f - grimeMask * grimeWeight;
                alpha += grimeMask * grimeWeight * 0.12f;

                // Faint diagonal reflection of the night sky.
                float px = x - (w - 1) * 0.5f;
                float band = Mathf.Exp(-Mathf.Pow(((px * 0.82f + py * 0.57f) - w * 0.16f) /
                                                  (hf * 0.30f), 2f)) * inside;
                colour += new Vector3(0.60f, 0.68f, 0.86f) * (band * 0.055f);
                alpha += band * 0.03f;

                // Normal of the contour, used by the rim and the top bevel.
                int yUp = Mathf.Min(h - 1, y + 1);
                int yDown = Mathf.Max(0, y - 1);
                int xRight = Mathf.Min(w - 1, x + 1);
                int xLeft = Mathf.Max(0, x - 1);
                float gx = d[y * w + xRight] - d[y * w + xLeft];
                float gy = d[yUp * w + x] - d[yDown * w + x];
                float gl = Mathf.Sqrt(gx * gx + gy * gy) + 1e-4f;
                float topness = Mathf.Clamp01(-(gy / gl) * 1.6f);

                // Narrow specular streak near the top edge.
                float spec = Mathf.Exp(-Mathf.Pow((d[i] + hf * 0.022f) / (hf * 0.012f), 2f)) *
                             Mathf.Clamp01(px * invW + 0.5f);
                spec *= (0.35f + 0.65f * specNoise[i]) * 0.16f;
                colour += def.rimColor * (spec * 0.6f);
                alpha += spec * 0.35f;

                // Fine scratches: very thin, very dim.
                float scr = Mathf.Clamp01((scratches[i] - 0.86f) * 6f) * inside * 0.10f;
                colour += new Vector3(scr * 0.5f, scr * 0.5f, scr * 0.5f);
                alpha += scr * 0.35f;

                // Cracks: dark groove plus a thin lit edge.
                colour *= 1f - 0.55f * dark[i];
                colour += new Vector3(light[i] * 0.10f, light[i] * 0.10f, light[i] * 0.10f);
                alpha += light[i] * 0.10f;

                // Worn rim light along the contour.
                float rimLine = Mathf.Exp(-Mathf.Pow((d[i] + 0.4f) / (hf * 0.0070f), 2f));
                float brokenMask = Mathf.Clamp01((broken[i] - 0.34f) * 3.2f);
                float rim = rimLine * (0.55f + 0.75f * wear[i]) * brokenMask * def.rimStrength *
                            (0.20f + 0.90f * topness);
                colour += def.rimColor * (rim * 0.30f);
                alpha += rim * 0.24f;

                // Thick glass edge, slightly brighter than the surface.
                float rimBand = Mathf.Exp(-Mathf.Pow((d[i] + hf * 0.014f) / (hf * 0.012f), 2f));
                colour += def.edgeColor * (rimBand * 0.30f);
                alpha += rimBand * 0.30f;

                // Bevel where the light catches the top edge.
                float bevel = Mathf.Exp(-Mathf.Pow((d[i] + hf * 0.018f) / (hf * 0.016f), 2f)) * topness;
                colour += def.rimColor * (bevel * 0.30f);
                alpha += bevel * 0.18f;

                // Dark outer contour: volume against the scene.
                float darkEdge = Mathf.Exp(-Mathf.Pow((d[i] - 1.6f) / 1.8f, 2f));
                colour *= 1f - 0.70f * darkEdge;
                alpha += darkEdge * 0.32f;

                pixels[row + x] = ToColor32(colour, alpha);
            }
        }

        return MakeSprite(pixels, w, h, "GlassPanel");
    }

    // ================================================================ RIM

    static Sprite RimSprite(Definition def, float[] d, int seed, int w, int h)
    {
        float[] wear = Noise(w, h, 6f, seed + 21);
        float[] broken = Noise(w, h, 24f, seed + 22);

        Color32[] pixels = new Color32[w * h];
        float hf = h;

        for (int y = 0; y < h; y++)
        {
            int row = (h - 1 - y) * w;
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                int yUp = Mathf.Min(h - 1, y + 1);
                int yDown = Mathf.Max(0, y - 1);
                int xRight = Mathf.Min(w - 1, x + 1);
                int xLeft = Mathf.Max(0, x - 1);

                float gx = d[y * w + xRight] - d[y * w + xLeft];
                float gy = d[yUp * w + x] - d[yDown * w + x];
                float gl = Mathf.Sqrt(gx * gx + gy * gy) + 1e-4f;
                float topness = 0.30f + 0.70f * Mathf.Clamp01(-(gy / gl) * 1.5f);

                float line = Mathf.Exp(-Mathf.Pow((d[i] + 0.6f) / (hf * 0.0090f), 2f));
                float brokenMask = Mathf.Clamp01((broken[i] - 0.36f) * 3.4f);
                float a = Mathf.Clamp01(line * (0.30f + 0.85f * wear[i]) * brokenMask * topness *
                                        def.rimStrength * 0.85f);

                pixels[row + x] = new Color32(
                    (byte)(Mathf.Clamp01(def.rimColor.x) * 255f),
                    (byte)(Mathf.Clamp01(def.rimColor.y) * 255f),
                    (byte)(Mathf.Clamp01(def.rimColor.z) * 255f),
                    (byte)(a * 255f));
            }
        }

        return MakeSprite(pixels, w, h, "GlassRim");
    }

    // ================================================================ GLOW

    static Sprite GlowSprite(float[] d, int w, int h)
    {
        int gw = Mathf.Max(8, w / 2);
        int gh = Mathf.Max(8, h / 2);
        float[] alpha = new float[gw * gh];
        float hf = h;

        for (int y = 0; y < gh; y++)
        {
            int sy = Mathf.Min(h - 1, y * 2);
            for (int x = 0; x < gw; x++)
            {
                int sx = Mathf.Min(w - 1, x * 2);
                alpha[y * gw + x] = Mathf.Clamp01(Mathf.Exp(-Mathf.Abs(d[sy * w + sx]) / (hf * 0.09f)) * 0.85f);
            }
        }

        int radius = Mathf.Max(2, Mathf.RoundToInt(gh * 0.14f));
        float[] blurred = new float[alpha.Length];
        float[] temp = new float[alpha.Length];
        BoxBlur(alpha, temp, blurred, gw, gh, radius, 2);

        Color32[] pixels = new Color32[gw * gh];
        for (int y = 0; y < gh; y++)
        {
            int row = (gh - 1 - y) * gw;
            for (int x = 0; x < gw; x++)
            {
                byte a = (byte)(Mathf.Clamp01(blurred[y * gw + x]) * 255f);
                pixels[row + x] = new Color32(255, 255, 255, a);
            }
        }

        return MakeSprite(pixels, gw, gh, "GlassGlow");
    }

    // ================================================================ CRACKS

    static void BuildCracks(Definition def, float[] d, int w, int h, System.Random rng,
        out float[] dark, out float[] light)
    {
        dark = new float[w * h];
        light = new float[w * h];

        Vector2[] corners =
        {
            new Vector2(0.13f, 0.18f), new Vector2(0.87f, 0.20f),
            new Vector2(0.12f, 0.80f), new Vector2(0.88f, 0.82f),
            new Vector2(0.50f, 0.10f), new Vector2(0.50f, 0.90f),
            new Vector2(0.09f, 0.50f), new Vector2(0.91f, 0.48f)
        };

        for (int c = 0; c < def.cracks; c++)
        {
            Vector2 basePoint = corners[rng.Next(corners.Length)];
            Vector2 start = Vector2.zero;
            bool found = false;

            for (int attempt = 0; attempt < 120 && !found; attempt++)
            {
                int bx = Mathf.RoundToInt(basePoint.x * w) + rng.Next(-w / 10, w / 10 + 1);
                int by = Mathf.RoundToInt(basePoint.y * h) + rng.Next(-h / 6, h / 6 + 1);
                bx = Mathf.Clamp(bx, 2, w - 3);
                by = Mathf.Clamp(by, 2, h - 3);
                float value = d[by * w + bx];
                if (value > -5f && value < -0.5f)
                {
                    start = new Vector2(bx, by);
                    found = true;
                }
            }

            if (!found) continue;

            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float angle = Mathf.Atan2(cy - start.y, cx - start.x) +
                          Mathf.Lerp(-0.5f, 0.5f, (float)rng.NextDouble());
            int steps = Mathf.RoundToInt(def.reach * Mathf.Lerp(0.45f, 1f, (float)rng.NextDouble()));

            List<Vector2> points = new List<Vector2>();
            points.Add(start);
            float px = start.x;
            float py = start.y;

            for (int s = 0; s < steps; s++)
            {
                angle += Mathf.Lerp(-0.24f, 0.24f, (float)rng.NextDouble());
                px += Mathf.Cos(angle);
                py += Mathf.Sin(angle);

                int ix = Mathf.Clamp(Mathf.RoundToInt(px), 0, w - 1);
                int iy = Mathf.Clamp(Mathf.RoundToInt(py), 0, h - 1);
                if (d[iy * w + ix] > -1f) break;
                points.Add(new Vector2(px, py));

                if (rng.NextDouble() < 0.018 && points.Count > 5)
                {
                    float ba = angle + (rng.Next(2) == 0 ? -1f : 1f);
                    float bx = px;
                    float by = py;
                    List<Vector2> branch = new List<Vector2>();
                    branch.Add(new Vector2(bx, by));

                    int branchSteps = Mathf.Max(3, Mathf.RoundToInt(steps * 0.35f));
                    for (int bs = 0; bs < branchSteps; bs++)
                    {
                        ba += Mathf.Lerp(-0.26f, 0.26f, (float)rng.NextDouble());
                        bx += Mathf.Cos(ba);
                        by += Mathf.Sin(ba);
                        int jx = Mathf.Clamp(Mathf.RoundToInt(bx), 0, w - 1);
                        int jy = Mathf.Clamp(Mathf.RoundToInt(by), 0, h - 1);
                        if (d[jy * w + jx] > -1f) break;
                        branch.Add(new Vector2(bx, by));
                    }

                    DrawPolyline(branch, dark, light, w, h, 0.84f, 2f, 1.3f, 0.43f);
                }
            }

            if (points.Count > 2)
            {
                DrawPolyline(points, dark, light, w, h, 0.88f, 2f, 1.3f, 0.47f);
            }
        }
    }

    static void DrawPolyline(List<Vector2> points, float[] dark, float[] light, int w, int h,
        float darkValue, float darkWidth, float lightOffsetX, float lightValue)
    {
        for (int i = 0; i < points.Count - 1; i++)
        {
            DrawLine(dark, w, h, points[i], points[i + 1], darkValue, darkWidth);
            DrawLine(light, w, h,
                points[i] + new Vector2(lightOffsetX, lightOffsetX * 0.7f),
                points[i + 1] + new Vector2(lightOffsetX, lightOffsetX * 0.7f),
                lightValue, 1f);
        }
    }

    // Soft, short line rasteriser (only the bounding box of the segment is touched).
    static void DrawLine(float[] mask, int w, int h, Vector2 a, Vector2 b, float value, float width)
    {
        float half = width * 0.5f;
        float feather = 0.7f;

        int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - half - feather));
        int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + half + feather));
        int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - half - feather));
        int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + half + feather));

        Vector2 ab = b - a;
        float abLengthSq = ab.sqrMagnitude;
        if (abLengthSq < 0.0001f) return;

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / abLengthSq);
                Vector2 closest = a + ab * t;
                float distance = Vector2.Distance(p, closest);
                float v = value * Mathf.Clamp01((half + feather - distance) / feather);
                if (v <= 0f) continue;
                int i = y * w + x;
                if (v > mask[i]) mask[i] = v;
            }
        }
    }

    // ================================================================ HELPERS

    static float[] Noise(int w, int h, float cell, int seed)
    {
        float[] values = new float[w * h];
        float offsetX = (seed % 89) * 0.173f;
        float offsetY = (seed % 53) * 0.311f;

        for (int y = 0; y < h; y++)
        {
            float ny = offsetY + y / cell;
            for (int x = 0; x < w; x++)
            {
                values[y * w + x] = Mathf.PerlinNoise(offsetX + x / cell, ny);
            }
        }

        return values;
    }

    static void BoxBlur(float[] source, float[] temp, float[] result, int w, int h, int radius,
        int passes)
    {
        System.Array.Copy(source, temp, source.Length);

        for (int pass = 0; pass < passes; pass++)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float sum = 0f;
                    int count = 0;
                    for (int k = -radius; k <= radius; k++)
                    {
                        int sx = Mathf.Clamp(x + k, 0, w - 1);
                        sum += temp[y * w + sx];
                        count++;
                    }
                    result[y * w + x] = sum / count;
                }
            }

            System.Array.Copy(result, temp, result.Length);
        }
    }

    static Color32 ToColor32(Vector3 colour, float alpha)
    {
        return new Color32(
            (byte)(Mathf.Clamp01(colour.x) * 255f),
            (byte)(Mathf.Clamp01(colour.y) * 255f),
            (byte)(Mathf.Clamp01(colour.z) * 255f),
            (byte)(Mathf.Clamp01(alpha) * 255f));
    }

    static Sprite MakeSprite(Color32[] pixels, int w, int h, string name)
    {
        Texture2D texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        texture.name = name;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        texture.hideFlags = HideFlags.HideAndDontSave;

        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, w, h),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}
