using UnityEngine;

namespace Underveil.CoopBoard.Combat
{
    /// <summary>Aspecto de los dados según la acción. Solo cambia el dibujo: las caras y las reglas son las mismas.</summary>
    public enum DieStyle { Normal, Magic, Skill }

    /// <summary>
    /// Caras de los dados de magia (cristal morado con un círculo de runas) y de habilidad (piedra oscura con zarpazos
    /// verdes). Se dibujan por distancias, así que los bordes salen suaves y los iconos llevan halo. Coordenadas de 0 a 128,
    /// como en DiceFaceArt.
    /// </summary>
    public static class DiceStyleArt
    {
        public const int Size = 256;

        public static DieStyle StyleOf(CombatAction a) =>
            a == CombatAction.Magic ? DieStyle.Magic : a == CombatAction.Skill ? DieStyle.Skill : DieStyle.Normal;

        /// <summary>Color del brillo alrededor del dado y de sus chispas.</summary>
        public static Color Glow(DieStyle s) => s == DieStyle.Magic ? new Color(0.68f, 0.35f, 1f) : new Color(0.45f, 1f, 0.2f);
        /// <summary>Color de las aristas.</summary>
        public static Color Body(DieStyle s) => s == DieStyle.Magic ? new Color(0.3f, 0.1f, 0.55f) : new Color(0.1f, 0.24f, 0.07f);

        public static Color[] Face(DieStyle style, DieFace face)
        {
            var px = new Color[Size * Size];
            bool magic = style == DieStyle.Magic;
            bool blank = face == DieFace.Blank;
            var glow = Glow(style);
            var core = magic ? new Color(0.97f, 0.9f, 1f) : new Color(0.93f, 1f, 0.8f);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    var p = new Vector2((x + 0.5f) * 128f / Size, (y + 0.5f) * 128f / Size);
                    var c = magic ? MagicBase(p, blank) : SkillBase(p, blank);
                    float d = IconDistance(p, face);
                    float k = blank ? 0.45f : 1f;
                    c = Color.Lerp(c, c * 0.25f, Soft(d - 5f, 5f) * 0.85f * k);   // sombra detrás del icono
                    c += glow * (Mathf.Exp(-Mathf.Max(0f, d) / 4.5f) * 0.9f * k);
                    c = Color.Lerp(c, blank ? Color.Lerp(glow, core, 0.25f) : core, Soft(d, 0.6f) * (blank ? 0.7f : 1f));
                    c.a = 1f;
                    px[y * Size + x] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
                }
            return px;
        }

        /// <summary>Mancha de luz redonda para el halo (blanca; el color lo pone el SpriteRenderer).</summary>
        public static Color[] Halo(int size)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = new Vector2((x + 0.5f) / size - 0.5f, (y + 0.5f) / size - 0.5f).magnitude * 2f;
                    float a = Mathf.Clamp01(1f - r);
                    px[y * size + x] = new Color(1f, 1f, 1f, a * a);
                }
            return px;
        }

        // ───────────── Fondos ─────────────

        private static readonly Vector2 Mid = new Vector2(64f, 64f);

        private static Color MagicBase(Vector2 p, bool blank)
        {
            var q = p - Mid;
            float r = q.magnitude, ang = Mathf.Atan2(q.y, q.x);
            // Cristal: claro en el centro, con vetas
            float vein = Mathf.Sin(p.x * 0.09f + Mathf.Sin(p.y * 0.07f) * 2.2f) * Mathf.Sin(p.y * 0.08f - p.x * 0.03f);
            var c = Color.Lerp(new Color(0.34f, 0.13f, 0.62f), new Color(0.07f, 0.02f, 0.17f), Mathf.Clamp01(r / 78f));
            c += new Color(0.16f, 0.07f, 0.28f) * (Mathf.Max(0f, vein) * 0.55f);

            // Círculo doble y ocho runas entre los dos
            var line = new Color(0.72f, 0.42f, 1f);
            float ring = Mathf.Min(Mathf.Abs(r - 55f), Mathf.Abs(r - 42f)) - 0.7f;
            float rune = RuneDistance(r, ang);
            float d = Mathf.Min(ring, rune);
            c += line * (Mathf.Exp(-Mathf.Max(0f, d) / 2.2f) * 0.35f);
            c = Color.Lerp(c, line, Soft(d, 0.5f) * (blank ? 0.9f : 0.75f));

            // Marco con un rombo en cada esquina
            float edge = Mathf.Min(Mathf.Min(p.x, p.y), Mathf.Min(128f - p.x, 128f - p.y));
            float corner = Mathf.Min(p.x, 128f - p.x) + Mathf.Min(p.y, 128f - p.y);
            c += line * (Mathf.Exp(-edge / 3.5f) * 0.55f);
            return Color.Lerp(c, new Color(0.85f, 0.65f, 1f), Mathf.Max(Soft(edge - 2.2f, 0.6f), Soft(corner - 15f, 0.8f)) * 0.85f);
        }

        // Cada runa son tres trazos dentro de una casilla de 8 x 10
        private static readonly Vector4[][] Runes =
        {
            new[] { new Vector4(-2, -4, -2, 4), new Vector4(-2, 4, 3, 1), new Vector4(-2, 0, 3, -3) },
            new[] { new Vector4(0, -4, 0, 4), new Vector4(0, 4, 3, 1), new Vector4(0, 4, -3, 1) },
            new[] { new Vector4(-3, -4, 3, 4), new Vector4(-3, 4, 3, -4), new Vector4(-3, -4, -3, 4) },
            new[] { new Vector4(-2, -4, -2, 4), new Vector4(-2, 1, 3, 4), new Vector4(-2, 1, 3, -4) },
        };

        private static float RuneDistance(float r, float ang)
        {
            const float step = Mathf.PI / 4f;
            int slot = Mathf.FloorToInt(ang / step + 0.5f);
            float local = ang - slot * step;
            var q = new Vector2(-Mathf.Sin(local) * r, Mathf.Cos(local) * r - 48.5f);   // de pie, mirando hacia fuera
            float d = 99f;
            foreach (var s in Runes[((slot % 4) + 4) % 4]) d = Mathf.Min(d, Segment(q, new Vector2(s.x, s.y), new Vector2(s.z, s.w)));
            return d - 0.75f;
        }

        private static Color SkillBase(Vector2 p, bool blank)
        {
            // Piedra oscura con grano
            float n = Noise(p * 0.11f) * 0.6f + Noise(p * 0.37f) * 0.4f;
            float r = (p - Mid).magnitude;
            var c = Color.Lerp(new Color(0.13f, 0.17f, 0.11f), new Color(0.035f, 0.055f, 0.035f), Mathf.Clamp01(r / 85f)) * (0.65f + n * 0.7f);

            // Tres zarpazos en diagonal, con luz por dentro
            var hot = new Color(0.5f, 1f, 0.15f);
            float d = 99f;
            for (int i = -1; i <= 1; i++)
            {
                var off = new Vector2(i * 27f, i * -9f);
                d = Mathf.Min(d, Slash(p, new Vector2(88f, 120f) + off, new Vector2(42f, 8f) + off, 4.6f));
            }
            c = Color.Lerp(c, c * 0.3f, Soft(d - 2.5f, 1.5f));          // borde hundido
            c += hot * (Mathf.Exp(-Mathf.Max(0f, d) / 4f) * 0.3f);
            c = Color.Lerp(c, new Color(0.24f, 0.62f, 0.08f), Soft(d, 0.7f) * (blank ? 1f : 0.85f));

            // Marco mellado
            float edge = Mathf.Min(Mathf.Min(p.x, p.y), Mathf.Min(128f - p.x, 128f - p.y));
            float chip = 3.2f + (Noise(p * 0.3f) - 0.5f) * 5f;
            c += hot * (Mathf.Exp(-edge / 3f) * 0.25f);
            return Color.Lerp(c, new Color(0.42f, 0.8f, 0.2f), Soft(edge - chip, 0.7f) * 0.9f);
        }

        // ───────────── Iconos ─────────────

        private static readonly Vector2[] Blade = { new Vector2(64, 114), new Vector2(72, 100), new Vector2(71, 46), new Vector2(57, 46), new Vector2(56, 100) };
        private static readonly Vector2[] Ward = { new Vector2(64, 104), new Vector2(95, 92), new Vector2(92, 56), new Vector2(64, 24), new Vector2(36, 56), new Vector2(33, 92) };

        private static float IconDistance(Vector2 p, DieFace f)
        {
            switch (f)
            {
                case DieFace.Sword:
                    float guard = Segment(p, new Vector2(44, 42), new Vector2(84, 42)) - 4.5f;
                    float grip = Segment(p, new Vector2(64, 38), new Vector2(64, 24)) - 3.8f;
                    float pommel = (p - new Vector2(64, 18)).magnitude - 6f;
                    return Mathf.Min(Polygon(p, Blade), Mathf.Min(guard, Mathf.Min(grip, pommel)));
                case DieFace.Shield:
                    float s = Polygon(p, Ward);
                    float cross = Mathf.Min(Segment(p, new Vector2(64, 38), new Vector2(64, 92)), Segment(p, new Vector2(46, 72), new Vector2(82, 72))) - 3.4f;
                    return Mathf.Min(Mathf.Abs(s + 3.5f) - 3.5f, cross);
                default:
                    return Segment(p, new Vector2(46, 64), new Vector2(82, 64)) - 4f;
            }
        }

        // ───────────── Distancias ─────────────

        /// <summary>1 dentro de la forma, 0 fuera, con un borde suave de 'w'.</summary>
        private static float Soft(float d, float w) => Mathf.Clamp01(0.5f - d / (2f * w));

        private static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            return (p - a - ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude)).magnitude;
        }

        /// <summary>Trazo que se afila hacia las dos puntas.</summary>
        private static float Slash(Vector2 p, Vector2 a, Vector2 b, float width)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            var bow = new Vector2(ab.y, -ab.x).normalized * (Mathf.Sin(t * Mathf.PI) * 5f);
            return (p - a - ab * t - bow).magnitude - width * Mathf.Sin(t * Mathf.PI);
        }

        private static float Polygon(Vector2 p, Vector2[] v)
        {
            float d = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
            {
                d = Mathf.Min(d, Segment(p, v[i], v[j]));
                if ((v[i].y > p.y) != (v[j].y > p.y) && p.x < (v[j].x - v[i].x) * (p.y - v[i].y) / (v[j].y - v[i].y) + v[i].x) inside = !inside;
            }
            return inside ? -d : d;
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        private static float Noise(Vector2 p)
        {
            int x = (int)p.x, y = (int)p.y;   // siempre positivos
            float fx = p.x - x, fy = p.y - y;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(x, y), Hash(x + 1, y), fx), Mathf.Lerp(Hash(x, y + 1), Hash(x + 1, y + 1), fx), fy);
        }
    }
}
