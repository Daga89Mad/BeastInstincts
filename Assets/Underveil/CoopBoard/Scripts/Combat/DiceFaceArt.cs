using System.Collections.Generic;
using UnityEngine;

namespace Underveil.CoopBoard.Combat
{
    /// <summary>
    /// Texturas procedurales de las caras de los dados (y de los iconos del menú).
    /// Placeholder hasta tener arte definitivo: basta con sustituir Get() por texturas importadas.
    /// </summary>
    public static class DiceFaceArt
    {
        public const int Size = 128;
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        public static Color ColorOf(DieFace f)
        {
            switch (f)
            {
                case DieFace.Sword: return new Color(1f, 0.35f, 0.3f);
                case DieFace.Shield: return new Color(0.3f, 0.8f, 1f);
                case DieFace.Run: return new Color(0.35f, 1f, 0.45f);
                case DieFace.Stumble: return new Color(1f, 0.7f, 0.2f);
                default: return new Color(0.55f, 0.55f, 0.65f);
            }
        }

        /// <summary>Cara de dado: fondo oscuro con borde y el icono en color.</summary>
        public static Texture2D Face(DieFace f) => Get("face_" + f, () =>
        {
            var px = New(new Color(0.08f, 0.07f, 0.12f, 1f));
            Border(px, 6, new Color(0.35f, 0.3f, 0.5f, 1f));
            Icon(px, f, ColorOf(f));
            return px;
        });

        /// <summary>Cara con el aspecto de la magia o de la habilidad (DiceStyleArt).</summary>
        public static Texture2D Face(DieFace f, DieStyle style) => style == DieStyle.Normal ? Face(f)
            : Get($"face_{style}_{f}", () => DiceStyleArt.Face(style, f), DiceStyleArt.Size);

        /// <summary>Mancha de luz blanca y redonda.</summary>
        public static Sprite HaloSprite()
        {
            var t = Get("halo", () => DiceStyleArt.Halo(Size));
            return Sprite.Create(t, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
        }

        /// <summary>Icono suelto sobre transparente (para botones).</summary>
        public static Texture2D IconTex(DieFace f, Color c) => Get($"icon_{f}_{ColorUtility.ToHtmlStringRGB(c)}", () =>
        {
            var px = New(new Color(0, 0, 0, 0));
            Icon(px, f, c);
            return px;
        });

        public static Sprite IconSprite(DieFace f, Color c)
        {
            var t = IconTex(f, c);
            return Sprite.Create(t, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Destello de cuatro puntas (icono de magia).</summary>
        public static Sprite SparkSprite(Color c)
        {
            var t = Get("icon_spark", () =>
            {
                var px = New(new Color(0, 0, 0, 0));
                Poly(px, c, new Vector2(64, 120), new Vector2(52, 76), new Vector2(8, 64), new Vector2(52, 52),
                     new Vector2(64, 8), new Vector2(76, 52), new Vector2(120, 64), new Vector2(76, 76));
                return px;
            });
            return Sprite.Create(t, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Rayo (icono de habilidad).</summary>
        public static Sprite BoltSprite(Color c)
        {
            var t = Get("icon_bolt", () =>
            {
                var px = New(new Color(0, 0, 0, 0));
                Poly(px, c, new Vector2(70, 118), new Vector2(34, 60), new Vector2(60, 60), new Vector2(50, 10), new Vector2(94, 74), new Vector2(66, 74));
                return px;
            });
            return Sprite.Create(t, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
        }

        // ───────────── Dibujo ─────────────

        private static void Icon(Color[] px, DieFace f, Color c)
        {
            switch (f)
            {
                case DieFace.Sword:
                    Poly(px, c, new Vector2(64, 116), new Vector2(74, 98), new Vector2(72, 44), new Vector2(56, 44), new Vector2(54, 98));   // hoja
                    FillRect(px, 38, 36, 52, 9, c);    // guarda
                    FillRect(px, 59, 14, 10, 24, c * 0.8f + new Color(0, 0, 0, 0.2f)); // empuñadura
                    Disc(px, 64, 12, 7, c);        // pomo
                    break;
                case DieFace.Shield:
                    Poly(px, c, new Vector2(26, 104), new Vector2(102, 104), new Vector2(100, 62), new Vector2(64, 16), new Vector2(28, 62));
                    Poly(px, new Color(0.08f, 0.07f, 0.12f, 1f), new Vector2(38, 94), new Vector2(90, 94), new Vector2(89, 64), new Vector2(64, 30), new Vector2(39, 64));
                    FillRect(px, 59, 34, 10, 56, c);
                    FillRect(px, 42, 70, 44, 10, c);
                    break;
                case DieFace.Blank:
                    FillRect(px, 30, 58, 68, 12, c);
                    break;
                case DieFace.Run:
                    Disc(px, 76, 102, 11, c);                       // cabeza
                    Line(px, 72, 90, 60, 58, 8, c);                 // tronco inclinado
                    Line(px, 70, 82, 92, 72, 6, c);                 // brazo delante
                    Line(px, 68, 84, 46, 90, 6, c);                 // brazo detrás
                    Line(px, 60, 58, 84, 40, 7, c); Line(px, 84, 40, 80, 16, 7, c);   // pierna delante
                    Line(px, 60, 58, 42, 38, 7, c); Line(px, 42, 38, 22, 34, 7, c);   // pierna detrás
                    Line(px, 14, 70, 34, 70, 4, c); Line(px, 10, 56, 30, 56, 4, c);   // líneas de velocidad
                    break;
                case DieFace.Stumble:
                    Disc(px, 92, 62, 11, c);                        // cabeza caída hacia delante
                    Line(px, 82, 58, 50, 46, 8, c);                 // tronco casi horizontal
                    Line(px, 74, 56, 90, 32, 6, c);                 // brazo apoyándose
                    Line(px, 70, 52, 66, 80, 6, c);                 // brazo arriba
                    Line(px, 50, 46, 34, 72, 7, c); Line(px, 34, 72, 22, 90, 7, c);   // pierna levantada
                    Line(px, 50, 46, 40, 22, 7, c);                 // pierna de apoyo
                    Disc(px, 54, 18, 7, c);                         // piedra
                    Line(px, 96, 84, 104, 96, 4, c); Line(px, 104, 80, 114, 88, 4, c);   // estrellitas
                    break;
            }
        }

        private static Texture2D Get(string key, System.Func<Color[]> draw, int size = Size)
        {
            if (Cache.TryGetValue(key, out var t) && t != null) return t;
            t = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = key, filterMode = FilterMode.Bilinear };
            t.SetPixels(draw());
            t.Apply(true);
            Cache[key] = t;
            return t;
        }

        private static Color[] New(Color bg)
        {
            var px = new Color[Size * Size];
            for (int i = 0; i < px.Length; i++) px[i] = bg;
            return px;
        }

        private static void Set(Color[] px, int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= Size || y >= Size) return;
            px[y * Size + x] = c;
        }

        private static void Border(Color[] px, int w, Color c)
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    if (x < w || y < w || x >= Size - w || y >= Size - w) px[y * Size + x] = c;
        }

        private static void FillRect(Color[] px, int x0, int y0, int w, int h, Color c)
        {
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++) Set(px, x, y, c);
        }

        private static void Disc(Color[] px, float cx, float cy, float r, Color c)
        {
            for (int y = (int)(cy - r - 1); y <= cy + r + 1; y++)
                for (int x = (int)(cx - r - 1); x <= cx + r + 1; x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) Set(px, x, y, c);
        }

        private static void Line(Color[] px, float x0, float y0, float x1, float y1, float thick, Color c)
        {
            var a = new Vector2(x0, y0); var b = new Vector2(x1, y1);
            float r = thick * 0.5f;
            int minX = (int)(Mathf.Min(x0, x1) - r - 1), maxX = (int)(Mathf.Max(x0, x1) + r + 1);
            int minY = (int)(Mathf.Min(y0, y1) - r - 1), maxY = (int)(Mathf.Max(y0, y1) + r + 1);
            var ab = b - a; float len2 = Mathf.Max(ab.sqrMagnitude, 0.001f);
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    var p = new Vector2(x, y);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                    if ((a + ab * t - p).sqrMagnitude <= r * r) Set(px, x, y, c);
                }
        }

        private static void Poly(Color[] px, Color c, params Vector2[] pts)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var p in pts) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y); }
            for (int y = (int)minY; y <= maxY; y++)
                for (int x = (int)minX; x <= maxX; x++)
                {
                    bool inside = false;
                    for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
                        if (((pts[i].y > y) != (pts[j].y > y)) &&
                            (x < (pts[j].x - pts[i].x) * (y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x))
                            inside = !inside;
                    if (inside) Set(px, x, y, c);
                }
        }
    }
}
