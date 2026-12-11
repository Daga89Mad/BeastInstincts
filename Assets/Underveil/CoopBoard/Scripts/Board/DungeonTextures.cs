using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Texturas procedurales con el estilo de la mazmorra: losas de piedra mojada,
    /// ladrillo, tablones, agua tóxica y círculo rúnico de neón. Todas son "tileables".
    /// </summary>
    public static class DungeonTextures
    {
        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 982451653;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        private static float Noise(float x, float y, int seed, int period)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int X0 = ((x0 % period) + period) % period, Y0 = ((y0 % period) + period) % period;
            int X1 = (X0 + 1) % period, Y1 = (Y0 + 1) % period;
            float a = Hash(X0, Y0, seed), b = Hash(X1, Y0, seed), c = Hash(X0, Y1, seed), d = Hash(X1, Y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Fbm(float u, float v, int seed, int baseFreq = 4)
        {
            float s = 0, amp = 0.5f; int f = baseFreq;
            for (int o = 0; o < 4; o++) { s += Noise(u * f, v * f, seed + o, f) * amp; amp *= 0.5f; f *= 2; }
            return s;
        }

        private static Texture2D New(int size, bool alpha = false)
        {
            var t = new Texture2D(size, size, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, true)
            { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            return t;
        }

        /// <summary>Losas irregulares (Voronoi) con juntas oscuras y charcos.</summary>
        public static Texture2D Cobble(int size, int seed)
        {
            var t = New(size);
            const int cells = 3;
            var pts = new Vector2[cells, cells];
            var tone = new float[cells, cells];
            for (int i = 0; i < cells; i++)
                for (int j = 0; j < cells; j++)
                {
                    pts[i, j] = new Vector2(i + 0.2f + Hash(i, j, seed) * 0.6f, j + 0.2f + Hash(j, i, seed + 7) * 0.6f);
                    tone[i, j] = Hash(i, j, seed + 3);
                }

            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size * cells, v = y / (float)size * cells;
                    float d1 = 9, d2 = 9; float tn = 0;
                    for (int i = -1; i <= cells; i++)
                        for (int j = -1; j <= cells; j++)
                        {
                            int ii = (i + cells) % cells, jj = (j + cells) % cells;
                            var p = pts[ii, jj] + new Vector2(i - ii, j - jj);
                            float d = Vector2.Distance(new Vector2(u, v), p);
                            if (d < d1) { d2 = d1; d1 = d; tn = tone[ii, jj]; }
                            else if (d < d2) d2 = d;
                        }
                    float edge = Mathf.SmoothStep(0f, 0.09f, d2 - d1);
                    float n = Fbm(x / (float)size, y / (float)size, seed);
                    float puddle = Mathf.SmoothStep(0.62f, 0.7f, Fbm(x / (float)size, y / (float)size, seed + 50, 2));
                    float g = Mathf.Lerp(0.33f, 0.58f, tn) * (0.75f + n * 0.5f);
                    g = Mathf.Lerp(0.08f, g, edge);
                    var c = new Color(g * 0.95f, g * 0.93f, g * 1.05f);
                    c = Color.Lerp(c, new Color(0.12f, 0.12f, 0.18f), puddle * 0.55f); // zonas mojadas
                    px[y * size + x] = c;
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        public static Texture2D Bricks(int size, int seed)
        {
            var t = New(size);
            var px = new Color[size * size];
            const int rows = 4, cols = 2;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float v = y / (float)size * rows;
                    int row = Mathf.FloorToInt(v);
                    float u = x / (float)size * cols + (row % 2) * 0.5f;
                    int col = Mathf.FloorToInt(u);
                    float fu = u - col, fv = v - row;
                    float mortar = Mathf.Min(Mathf.SmoothStep(0, 0.05f, fu), Mathf.SmoothStep(0, 0.05f, 1 - fu),
                                             Mathf.SmoothStep(0, 0.08f, fv), Mathf.SmoothStep(0, 0.08f, 1 - fv));
                    float tone = Hash(col % cols, row, seed);
                    float n = Fbm(x / (float)size, y / (float)size, seed);
                    float moss = Mathf.SmoothStep(0.6f, 0.75f, Fbm(x / (float)size, y / (float)size, seed + 9, 2)) * (1 - v / rows);
                    float g = Mathf.Lerp(0.3f, 0.5f, tone) * (0.7f + n * 0.6f);
                    var c = Color.Lerp(new Color(0.07f, 0.07f, 0.09f), new Color(g, g * 0.98f, g * 1.06f), mortar);
                    c = Color.Lerp(c, new Color(0.15f, 0.3f, 0.12f), moss * 0.6f);
                    px[y * size + x] = c;
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        public static Texture2D Planks(int size, int seed)
        {
            var t = New(size);
            var px = new Color[size * size];
            const int planks = 4;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size * planks;
                    int p = Mathf.FloorToInt(u);
                    float fu = u - p;
                    float gap = Mathf.Min(Mathf.SmoothStep(0, 0.06f, fu), Mathf.SmoothStep(0, 0.06f, 1 - fu));
                    float grain = Noise(x / (float)size * 6f, y / (float)size * 40f, seed + p, 40);
                    float g = Mathf.Lerp(0.45f, 0.75f, Hash(p, 0, seed)) * (0.7f + grain * 0.4f);
                    px[y * size + x] = Color.Lerp(new Color(0.05f, 0.03f, 0.02f), new Color(g, g * 0.8f, g * 0.65f), gap);
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        public static Texture2D Water(int size, int seed)
        {
            var t = New(size);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float n = Fbm(x / (float)size, y / (float)size, seed, 3);
                    float ripple = Mathf.Pow(Mathf.Abs(Mathf.Sin(n * 18f)), 6f);
                    float g = 0.35f + n * 0.4f + ripple * 0.5f;
                    px[y * size + x] = new Color(g * 0.25f, g, g * 0.35f);
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        /// <summary>Círculo rúnico: anillos, marcas de runas y el skyline de Underveil en el centro.</summary>
        public static Texture2D RuneCircle(int size, int seed)
        {
            var t = New(size, true);
            t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[size * size];
            float h = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - h) / h, dy = (y - h) / h;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = (Mathf.Atan2(dy, dx) / Mathf.PI + 1f) * 0.5f;
                    float v = 0;
                    v += Ring(r, 0.95f, 0.012f) + Ring(r, 0.88f, 0.008f) + Ring(r, 0.62f, 0.01f) + Ring(r, 0.56f, 0.006f);
                    // runas entre anillos
                    if (r > 0.89f && r < 0.94f || r > 0.64f && r < 0.86f)
                    {
                        int seg = Mathf.FloorToInt(a * 32f);
                        float fa = a * 32f - seg;
                        if (Hash(seg, r > 0.89f ? 1 : 2, seed) > 0.35f)
                        {
                            float line = Mathf.Max(
                                1f - Mathf.Abs(fa - 0.5f) * 14f,
                                1f - Mathf.Abs(r - (r > 0.89f ? 0.915f : 0.75f + Hash(seg, 5, seed) * 0.06f)) * 120f);
                            if (r > 0.89f || fa > 0.25f && fa < 0.75f) v += Mathf.Clamp01(line) * 0.8f;
                        }
                    }
                    // estrella de 8 puntas
                    float star = Mathf.Abs(Mathf.Cos(a * Mathf.PI * 8f));
                    v += Mathf.Clamp01(1f - Mathf.Abs(r - (0.38f + star * 0.16f)) * 60f) * 0.7f;
                    // skyline central
                    if (r < 0.32f && dy > -0.12f)
                    {
                        float bx = Mathf.Floor((dx + 0.3f) * 18f);
                        float top = -0.12f + 0.06f + Hash((int)bx, 9, seed) * 0.2f + (Mathf.Abs(dx) < 0.04f ? 0.15f : 0);
                        if (dy < top && Mathf.Abs(dx) < 0.28f) v += (dy > top - 0.02f ? 1f : 0.35f);
                    }
                    v += Mathf.Clamp01(1f - r) * 0.08f * (r < 1f ? 1 : 0); // brillo suave
                    v = Mathf.Clamp01(v);
                    px[y * size + x] = new Color(v, v, v, v);
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        private static float Ring(float r, float radius, float width) => Mathf.Clamp01(1f - Mathf.Abs(r - radius) / width);

        /// <summary>Marco de casilla con brillo hacia dentro (resaltado verde).</summary>
        public static Texture2D TileGlow(int size)
        {
            var t = New(size, true);
            t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (size - 1f), v = y / (size - 1f);
                    float d = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
                    float border = Mathf.Clamp01(1f - Mathf.Abs(d - 0.06f) * 30f);
                    float inner = Mathf.Clamp01(0.35f - d) * 0.9f + 0.12f;
                    float a = Mathf.Clamp01(border + inner);
                    px[y * size + x] = new Color(a, a, a, a);
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }
    }
}
