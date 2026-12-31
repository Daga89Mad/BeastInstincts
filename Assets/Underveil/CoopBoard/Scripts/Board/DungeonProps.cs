using UnityEngine;
using UnityEngine.Rendering;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Decorado procedural de la mazmorra, un laboratorio futurista abandonado: paneles oxidados, tubos de luz,
    /// tanques y consolas. Lo fijo va en LabMesh (pocas mallas); lo que se mueve o se abre, en objetos sueltos.
    /// Se puede sustituir cualquier pieza por un prefab real más adelante sin tocar la lógica del tablero.
    /// </summary>
    public class DungeonProps
    {
        private readonly DungeonTheme _t;
        private readonly Transform _root, _lights;
        private readonly System.Random _rnd;
        private readonly LabMaterials _m;
        private readonly LabMesh _mesh;
        private float T => _t.tileSize;

        public DungeonProps(DungeonTheme theme, LabMaterials materials, LabMesh mesh, Transform root, Transform lights, System.Random rnd)
        {
            _t = theme; _m = materials; _mesh = mesh; _root = root; _lights = lights; _rnd = rnd;
        }

        private float Range(float a, float b) => a + (b - a) * (float)_rnd.NextDouble();

        /// <summary>Material luminoso para el decorado fijo.</summary>
        private Material Lamp(Color c, float k) => _mesh.NoShadow(LabMaterials.Glow(c * k));

        /// <summary>Punto en un círculo horizontal.</summary>
        private static Vector3 Around(float angle, float radius, float y = 0f) => new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);

        /// <summary>Cable roto que cae hasta el suelo (y = 0) y se arrastra.</summary>
        private void LooseCable(Vector3 from, Vector3 dir, float length, float r)
        {
            const float step = 0.14f;
            var pts = new System.Collections.Generic.List<Vector3> { from };
            var v = dir.normalized * step;
            var p = from;
            for (float l = 0; l < length; l += step)
            {
                v += new Vector3(Range(-0.03f, 0.03f), -0.06f, Range(-0.03f, 0.03f));
                p += v;
                if (p.y < r) { p.y = r; v.y = 0f; }
                v = v.normalized * step;
                pts.Add(p);
            }
            _mesh.Tube(pts, r, _m.cable, 5);
        }

        /// <summary>Cascotes y trozos de panel.</summary>
        public void Rubble(Vector3 p, float radius, int count, float max)
        {
            for (int i = 0; i < count; i++)
            {
                float k = Range(0f, 1f), size = max * k * k + 0.02f;
                var f = new LabFrame(p + Around(Range(0f, 6.28f), radius * Mathf.Sqrt(Range(0f, 1f)), size * 0.3f)).At(0, 0, 0, Range(0f, 6.28f), Range(-0.4f, 0.4f));
                _mesh.Box(f, Vector3.zero, new Vector3(size * Range(0.7f, 1.7f), size * Range(0.3f, 0.8f), size * Range(0.6f, 1.4f)), i % 3 == 0 ? _m.metal : _m.white);
            }
        }

        // ───────────── básicos ─────────────

        private GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            DungeonBoard3D.Strip(go);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private Transform Group(string name, Vector3 pos)
        {
            var g = DungeonBoard3D.Child(_root, name);
            g.localPosition = pos;
            return g;
        }

        /// <summary>Ajuste general de los puntos de luz: súbelo si la sala se ve oscura en el móvil.</summary>
        private const float LightLevel = 0.6f;

        private Light PointLight(string name, Vector3 pos, Color color, float intensity, float range, bool flicker)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_lights, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity * LightLevel;
            l.range = range;
            l.shadows = LightShadows.None;
            if (flicker) go.AddComponent<FlameFlicker>();
            return l;
        }

        private Material GlowMat(Color c, float k) => LabMaterials.Glow(c * k);

        // ───────────── piezas ─────────────

        // ───────────── muros ─────────────

        /// <summary>
        /// Cara de muro de una casilla: rodapié, remate con tira de luz y un detalle. 'face' es el centro inferior y
        /// 'light' pide un tubo con luz de verdad; el resto de caras solo brillan.
        /// </summary>
        public void WallFace(Vector3 face, Vector3 outward, bool light, int style, bool overResidue)
        {
            var f = new LabFrame(face, outward);
            float half = T * 0.5f;
            _mesh.Box(f, new Vector3(0, 0.09f, 0.03f), new Vector3(T - 0.02f, 0.18f, 0.06f), _m.metal);
            _mesh.Box(f, new Vector3(0, 2.25f, 0.035f), new Vector3(T - 0.02f, 0.12f, 0.07f), _m.metal);
            if (style % 5 != 4)   // algunas tiras están fundidas
                _mesh.Box(f, new Vector3(0, 2.17f, 0.05f), new Vector3(style % 5 == 3 ? half * 0.7f : T - 0.14f, 0.03f, 0.03f), Lamp(_m.main, 2.6f));

            if (light) { LightTube(f, style % 4 == 1); return; }
            switch (overResidue && style % 6 == 2 ? 1 : style % 6)
            {
                case 0: Pipes(f); break;
                case 1: Monitors(f, style); break;
                case 2: BrokenPanel(f); break;
                case 3: Vent(f); break;
                case 4: Warning(f); break;
                default: Pipes(f); break;
            }
        }

        private void LightTube(LabFrame f, bool failing)
        {
            for (int s = -1; s <= 1; s += 2)
                _mesh.Box(f, new Vector3(s * 0.12f, 1.14f, 0.05f), new Vector3(0.09f, 1.75f, 0.1f), _m.metal);
            _mesh.Box(f, new Vector3(0, 1.14f, 0.035f), new Vector3(0.085f, 1.6f, 0.03f), Lamp(_m.main, 4.5f));
            PointLight("TubeLight", f.W(0, 1.4f, 0.7f), _m.main, 2.4f, T * 2.8f, failing);
        }

        private void Pipes(LabFrame f)
        {
            float[] x = { -0.7f, -0.5f, -0.36f }, r = { 0.075f, 0.045f, 0.03f };
            Material[] m = { _m.orange, _m.steel, _m.metal };
            for (int i = 0; i < 3; i++)
            {
                _mesh.Cylinder(f.W(x[i], 0.18f, 0.11f), f.W(x[i], 2.2f, 0.11f), r[i], m[i], 10, false);
                foreach (float y in new[] { 0.5f, 1.4f, 2f })
                    _mesh.Cylinder(f.W(x[i], y - 0.03f, 0.11f), f.W(x[i], y + 0.03f, 0.11f), r[i] * 1.35f, _m.dark, 10);
            }
            _mesh.Ring(f.W(-0.7f, 1f, 0.22f), f.z, 0.1f, 0.014f, _m.red, 14);
            _mesh.Box(f, new Vector3(0.4f, 1.2f, 0.05f), new Vector3(0.7f, 0.9f, 0.1f), _m.white, 0.015f);
            _mesh.Box(f, new Vector3(0.4f, 1.12f, 0.105f), new Vector3(0.56f, 0.6f, 0.02f), _m.metal);
            _mesh.Box(f, new Vector3(0.64f, 1.55f, 0.11f), new Vector3(0.05f, 0.05f, 0.03f), Lamp(_m.accent, 4f));
            _mesh.Box(f, new Vector3(0.54f, 1.55f, 0.11f), new Vector3(0.05f, 0.05f, 0.03f), Lamp(_m.toxic, 3f));
        }

        private void Monitors(LabFrame f, int style)
        {
            Monitor(f.At(-0.25f, 1.35f, 0.02f), 0.95f, 0.56f, style & 3, _m.main);
            Monitor(f.At(0.62f, 1.42f, 0.02f), 0.42f, 0.36f, (style + 1) & 3, _m.accent);
            _mesh.Box(f, new Vector3(0.62f, 1f, 0.05f), new Vector3(0.42f, 0.22f, 0.1f), _m.metal);
            for (int i = 0; i < 2; i++)
                _mesh.Cylinder(f.W(-0.25f + i * 0.1f, 1.04f, 0.05f), f.W(-0.25f + i * 0.1f, 0.18f, 0.05f), 0.02f, _m.cable, 6, false);
        }

        private void Monitor(LabFrame f, float w, float h, int picture, Color c)
        {
            _mesh.Box(f, new Vector3(0, 0, 0.03f), new Vector3(w + 0.07f, h + 0.07f, 0.06f), _m.dark, 0.012f);
            _mesh.Screen(f, new Vector3(0, 0, 0.063f), w, h, picture, _mesh.NoShadow(LabMaterials.Screen(c * 1.7f)));
        }

        /// <summary>Hueco con cables a la vista; el panel ha caído al suelo.</summary>
        private void BrokenPanel(LabFrame f)
        {
            _mesh.Box(f, new Vector3(0.1f, 1.15f, 0.012f), new Vector3(1.1f, 1f, 0.02f), _m.dark);
            for (int i = 0; i < 5; i++)
            {
                float x = Range(-0.35f, 0.55f);
                _mesh.Cable(f.W(x, 1.62f, 0.05f), f.W(x + Range(-0.3f, 0.3f), 0.7f, 0.05f), Range(-0.15f, 0.15f), Range(0.012f, 0.022f), i % 3 == 0 ? _m.orange : _m.cable, 5);
            }
            for (int i = 0; i < 2; i++) LooseCable(f.W(Range(-0.3f, 0.5f), Range(1f, 1.6f), 0.06f), f.z + f.x * Range(-0.5f, 0.5f), Range(1.6f, 2.2f), 0.014f);
            _mesh.Box(f.At(0.35f, 0.42f, 0.3f, 0.15f, -0.5f), Vector3.zero, new Vector3(1f, 0.9f, 0.03f), _m.white);
            _mesh.Box(f, new Vector3(-0.3f, 1.5f, 0.05f), new Vector3(0.05f, 0.05f, 0.05f), Lamp(new Color(1f, 0.55f, 0.2f), 6f));
            Rubble(f.W(0.2f, 0, 0.45f), 0.45f, 8, 0.09f);
        }

        private void Vent(LabFrame f)
        {
            _mesh.Box(f, new Vector3(0, 1.2f, 0.03f), new Vector3(1.25f, 0.75f, 0.06f), _m.metal, 0.015f);
            _mesh.Box(f, new Vector3(0, 1.2f, 0.055f), new Vector3(1.13f, 0.63f, 0.02f), _m.dark);
            for (int i = 0; i < 7; i++)
                _mesh.Box(f.At(0, 0.94f + i * 0.088f, 0.075f, 0f, 0.6f), Vector3.zero, new Vector3(1.12f, 0.012f, 0.06f), _m.steel);
            _mesh.Box(f, new Vector3(0, 0.42f, 0.03f), new Vector3(1.5f, 0.14f, 0.03f), _m.hazard);
        }

        private void Warning(LabFrame f)
        {
            for (int s = -1; s <= 1; s += 2)
                _mesh.Box(f, new Vector3(s * 0.8f, 1.14f, 0.05f), new Vector3(0.12f, 2.08f, 0.1f), _m.metal, 0.015f);
            _mesh.Box(f, new Vector3(0, 1.88f, 0.05f), new Vector3(0.46f, 0.15f, 0.1f), _m.dark);
            _mesh.Box(f, new Vector3(0, 1.88f, 0.1f), new Vector3(0.4f, 0.09f, 0.015f), Lamp(_m.accent, 2.6f));
            _mesh.Box(f, new Vector3(-0.05f, 0.95f, 0.05f), new Vector3(0.8f, 0.5f, 0.1f), _m.metal, 0.015f);
            _mesh.Box(f, new Vector3(-0.05f, 0.95f, 0.1f), new Vector3(0.7f, 0.4f, 0.02f), _m.orange);
        }

        /// <summary>Lo que hay encima de un muro: ventiladores, cajas y tuberías.</summary>
        public void WallTop(Vector3 p, float top, int style, bool alongX)
        {
            var f = new LabFrame(p + Vector3.up * top);
            if (style % 9 == 0)
            {
                _mesh.Box(f, new Vector3(0.1f, 0.12f, 0), new Vector3(1.1f, 0.26f, 0.9f), _m.metal, 0.03f);
                _mesh.Cylinder(f.W(0.1f, 0.25f, 0), f.W(0.1f, 0.27f, 0), 0.34f, _m.dark, 16);
                _mesh.Ring(f.W(0.1f, 0.26f, 0), Vector3.up, 0.36f, 0.025f, _m.steel, 18);
            }
            else if (style % 9 == 1)
            {
                _mesh.Box(f, new Vector3(-0.3f, 0.08f, 0.2f), new Vector3(0.7f, 0.16f, 0.7f), _m.white, 0.02f);
                _mesh.Box(f, new Vector3(-0.3f, 0.163f, 0.2f), new Vector3(0.4f, 0.01f, 0.05f), Lamp(_m.accent, 2.6f));
            }
            if (!alongX) return;
            _mesh.Cylinder(f.W(-T * 0.5f, 0.07f, -0.6f), f.W(T * 0.5f, 0.07f, -0.6f), 0.06f, _m.steel, 8, false);
            _mesh.Cylinder(f.W(-T * 0.5f, 0.05f, -0.42f), f.W(T * 0.5f, 0.05f, -0.42f), 0.035f, _m.orange, 8, false);
        }

        // ───────────── objetos ─────────────

        /// <summary>Canal con residuo tóxico que brilla.</summary>
        public void WaterChannel(Vector3 p, Vector2Int c, DungeonLayout layout)
        {
            float d = _t.waterDepth;
            var f = new LabFrame(p);
            var g = Group("Water", p);
            _mesh.Box(f, new Vector3(0, -d - 0.15f, 0), new Vector3(T, 0.3f, T), _m.dark);
            var water = Prim(PrimitiveType.Quad, "Surface", g, new Vector3(0, -d * 0.55f, 0), new Vector3(T, T, 1), _m.residue, new Vector3(90, 0, 0));
            water.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var scroll = water.AddComponent<WaterScroll>();
            scroll.speed = new Vector2(0.008f, 0.012f);   // espeso
            scroll.tile = new Vector2(0.4f, 0.4f);        // el dibujo ocupa dos casillas y media y sigue de una a otra
            scroll.offset = new Vector2(c.x * 0.4f, c.y * 0.4f);
            // borde del canal hacia casillas que no son residuo
            foreach (var dir in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                char n = layout.Get(c + dir);
                if (n == '~' || n == '=' || n == '#') continue;
                var o = new Vector3(dir.x, 0, dir.y) * (T * 0.5f - 0.06f);
                bool side = dir.x != 0;
                _mesh.Box(f, o + Vector3.down * d * 0.5f, side ? new Vector3(0.12f, d, T) : new Vector3(T, d, 0.12f), _m.metal);
                _mesh.Box(f, o + Vector3.up * 0.015f, side ? new Vector3(0.16f, 0.03f, T) : new Vector3(T, 0.03f, 0.16f), _m.hazard);
            }
            if ((c.x + c.y) % 3 == 0)
                PointLight("WaterGlow", p + Vector3.up * 0.35f, _m.toxic, 1.3f, T * 1.8f, false);
        }

        public void Bridge(Vector3 p, Vector2Int c, DungeonLayout layout, bool overWater)
        {
            var f = new LabFrame(p);
            bool alongX = layout.IsWalkable(c + Vector2Int.left) || layout.IsWalkable(c + Vector2Int.right);
            if (!overWater)   // umbral
            {
                _mesh.Box(f, new Vector3(0, 0.02f, 0), new Vector3(T * 0.8f, 0.04f, T * 0.8f), _m.metal, 0.01f);
                for (int s = -1; s <= 1; s += 2)
                    _mesh.Box(f, alongX ? new Vector3(s * T * 0.36f, 0.042f, 0) : new Vector3(0, 0.042f, s * T * 0.36f),
                              alongX ? new Vector3(0.05f, 0.02f, T * 0.7f) : new Vector3(T * 0.7f, 0.02f, 0.05f), Lamp(_m.main, 2f));
                return;
            }
            _mesh.Box(f, new Vector3(0, 0.02f, 0), alongX ? new Vector3(T, 0.08f, T * 0.86f) : new Vector3(T * 0.86f, 0.08f, T), _m.dark);
            for (int i = 0; i < 9; i++)   // rejilla
            {
                float k = -0.9f + i * 0.225f;
                _mesh.Box(f, alongX ? new Vector3(k, 0.07f, 0) : new Vector3(0, 0.07f, k), alongX ? new Vector3(0.05f, 0.03f, 1.6f) : new Vector3(1.6f, 0.03f, 0.05f), _m.steel);
            }
            for (int s = -1; s <= 1; s += 2)   // barandillas
            {
                Vector3 side = alongX ? new Vector3(0, 0, s * T * 0.43f) : new Vector3(s * T * 0.43f, 0, 0), along = alongX ? Vector3.right : Vector3.forward;
                float half = T * 0.5f;
                _mesh.Cylinder(p + side - along * half + Vector3.up * 0.72f, p + side + along * half + Vector3.up * 0.72f, 0.03f, _m.orange, 8, false);
                _mesh.Cylinder(p + side - along * half + Vector3.up * 0.4f, p + side + along * half + Vector3.up * 0.4f, 0.02f, _m.orange, 6, false);
                for (int k = -1; k <= 1; k++)
                    _mesh.Cylinder(p + side + along * (k * 0.9f), p + side + along * (k * 0.9f) + Vector3.up * 0.72f, 0.028f, _m.metal, 6, false);
                _mesh.Box(f, side + Vector3.up * 0.075f, alongX ? new Vector3(T, 0.025f, 0.03f) : new Vector3(0.03f, 0.025f, T), Lamp(_m.main, 2.6f));
            }
        }

        /// <summary>Baliza de emergencia (casilla 'F' de las salas normales).</summary>
        public void Brazier(Vector3 p)
        {
            _mesh.Cylinder(p, p + Vector3.up * 0.1f, 0.42f, _m.metal, 18);
            _mesh.Cylinder(p + Vector3.up * 0.1f, p + Vector3.up * 0.55f, 0.2f, _m.steel, 14);
            _mesh.Cylinder(p + Vector3.up * 0.55f, p + Vector3.up * 0.68f, 0.34f, _m.metal, 18);
            _mesh.Ring(p + Vector3.up * 0.61f, Vector3.up, 0.35f, 0.014f, Lamp(_m.accent, 3f), 18);
            _mesh.Cylinder(p + Vector3.up * 0.68f, p + Vector3.up * 1.34f, 0.13f, Lamp(_m.accent, 3.5f), 12);
            for (int i = 0; i < 4; i++)
                _mesh.Cylinder(p + Around(i * Mathf.PI * 0.5f + 0.4f, 0.28f, 0.68f), p + Around(i * Mathf.PI * 0.5f + 0.4f, 0.28f, 1.36f), 0.022f, _m.metal, 6, false);
            _mesh.Cylinder(p + Vector3.up * 1.34f, p + Vector3.up * 1.46f, 0.34f, _m.metal, 18);
            LooseCable(p + Vector3.up * 0.6f, Around(Range(0f, 6.28f), 1f, 0.2f), 1.5f, 0.018f);
            PointLight("BrazierLight", p + Vector3.up * 1.2f, _m.accent, 3f, T * 3f, true);
        }

        /// <summary>
        /// Tanque de contención (casilla 'F' de las salas de jefe). Entero, con líquido, luz y una criatura dentro
        /// ('specimen' = su carpeta en Resources); roto, con el cristal partido y los cables colgando.
        /// </summary>
        public void Tank(Vector3 p, Vector3 look, Color color, string specimen, bool broken)
        {
            const float r = 0.62f, h = 2.75f, y0 = 0.3f, y1 = h - 0.26f;
            _mesh.Cylinder(p, p + Vector3.up * 0.12f, r * 1.28f, _m.metal, 24);
            _mesh.Cylinder(p + Vector3.up * 0.12f, p + Vector3.up * y0, r * 1.14f, _m.steel, 24);
            _mesh.Ring(p + Vector3.up * (y0 + 0.01f), Vector3.up, r * 1.08f, 0.022f, Lamp(color, broken ? 1.6f : 3f), 28);
            _mesh.Cylinder(p + Vector3.up * y1, p + Vector3.up * h, r * 1.16f, _m.metal, 24);
            _mesh.Cylinder(p + Vector3.up * h, p + Vector3.up * (h + 0.12f), r * 0.8f, _m.steel, 18);
            float yaw = Mathf.Atan2(look.z, look.x);
            for (int i = 0; i < 4; i++)
            {
                float a = yaw + (i + 0.5f) * Mathf.PI * 0.5f;
                _mesh.Cylinder(p + Around(a, r * 1.1f, y0), p + Around(a, r * 1.1f, y1), 0.035f, _m.metal, 6, false);
            }
            for (int i = 0; i < 3; i++)
            {
                float a = yaw + i * 2.1f;
                _mesh.Tube(new[] { p + Around(a, r * 0.5f, h), p + Around(a, r * 0.5f, h + 0.3f), p + Around(a, r * 1.25f, h + 0.3f), p + Around(a, r * 1.4f, h - 0.15f) }, 0.035f, i == 0 ? _m.steel : _m.cable, 8);
            }

            const int sides = 24;
            var glass = _mesh.NoShadow(_m.glass);
            if (broken)
            {
                float Shard(int i) => 0.12f + 0.75f * Mathf.Pow(Mathf.PerlinNoise(i % sides * 0.9f + p.x, p.z), 2f);
                for (int i = 0; i < sides; i++)
                {
                    Vector3 a = p + Around(i * Mathf.PI * 2f / sides, r, y0), b = p + Around((i + 1) * Mathf.PI * 2f / sides, r, y0), n = (a + b) * 0.5f - p;
                    n.y = 0f;
                    _mesh.Quad(a, b, b + Vector3.up * Shard(i + 1), a + Vector3.up * Shard(i), n.normalized, glass);
                }
                for (int i = 0; i < 3; i++) LooseCable(p + new Vector3(Range(-0.2f, 0.2f), y1, Range(-0.2f, 0.2f)), new Vector3(Range(-0.3f, 0.3f), -1f, Range(-0.3f, 0.3f)), Range(1.4f, 2.2f), 0.014f);
                Rubble(p + look * 0.9f, 0.6f, 10, 0.07f);
                PointLight("TankLight", p + look * 0.8f + Vector3.up * 0.6f, color, 0.9f, T * 1.6f, true);
                return;
            }
            _mesh.Ring(p + Vector3.up * (y1 - 0.02f), Vector3.up, r * 1.06f, 0.018f, Lamp(color, 2.6f), 28);
            _mesh.Cylinder(p + Vector3.up * y0, p + Vector3.up * (y0 + 0.04f), r * 0.6f, Lamp(color, 1.6f), 16);
            _mesh.Cylinder(p + Vector3.up * y0, p + Vector3.up * y1, r * 0.97f, _mesh.NoShadow(LabMaterials.Liquid(color)), sides, false);
            for (int i = 0; i < 8; i++)   // burbujas
            {
                var c = p + Around(Range(0f, 6.28f), r * 0.8f * Mathf.Sqrt(Range(0f, 1f)), Range(y0 + 0.1f, y1 - 0.2f));
                _mesh.Box(new LabFrame(c).At(0, 0, 0, i), Vector3.zero, Vector3.one * Range(0.015f, 0.035f), Lamp(color, 1.2f), 0.004f);
            }
            Specimen(specimen, p + Vector3.up * (y0 + 0.06f), look, 1.85f);
            PointLight("TankLight", p + look * 1f + Vector3.up * 1.3f, color, 2f, T * 2.4f, false);
        }

        private void Specimen(string folder, Vector3 p, Vector3 look, float height)
        {
            var model = Resources.Load<GameObject>(folder + "/Modelo");
            if (model == null) return;   // el tanque se queda vacío
            var g = Group("Specimen", Vector3.zero);
            var go = Object.Instantiate(model, g);
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var mat = Resources.Load<Material>(folder + "/" + folder.Substring(folder.LastIndexOf('/') + 1));
            var b = renderers[0].bounds;
            foreach (var r in renderers)
            {
                b.Encapsulate(r.bounds);
                if (mat != null) r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            // de las medidas del modelo a la altura pedida, con los pies en el origen del grupo
            float k = height / Mathf.Max(b.size.y, 0.01f);
            var feet = g.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
            go.transform.localPosition -= feet;
            g.localScale = Vector3.one * k;
            g.localPosition = p;
            g.localRotation = Quaternion.LookRotation(look);
        }

        /// <summary>Cajas de transporte y un bidón.</summary>
        public void Crates(Vector3 p)
        {
            var f = new LabFrame(p).At(0, 0, 0, (_rnd.Next(0, 4) * 90 + Range(0f, 15f)) * Mathf.Deg2Rad);
            Crate(f.At(-0.33f, 0, -0.22f), 0.72f);
            Crate(f.At(-0.32f, 0.71f, -0.18f, 0.35f), 0.46f);
            var d = f.At(0.45f, 0, 0.38f);
            _mesh.Cylinder(d.o, d.W(0, 0.86f, 0), 0.27f, _m.orange, 18);
            foreach (float y in new[] { 0.03f, 0.3f, 0.57f, 0.84f }) _mesh.Ring(d.W(0, y, 0), Vector3.up, 0.272f, 0.012f, _m.metal, 18);
            _mesh.Cylinder(d.W(0, 0.37f, 0), d.W(0, 0.5f, 0), 0.274f, _m.hazard, 18, false);
            Rubble(p, 0.85f, 6, 0.06f);
        }

        private void Crate(LabFrame f, float s)
        {
            _mesh.Box(f, new Vector3(0, s * 0.5f, 0), new Vector3(s, s * 0.94f, s), _m.white, 0.03f);
            for (int a = -1; a <= 1; a += 2)
            {
                for (int b = -1; b <= 1; b += 2)
                    _mesh.Box(f, new Vector3(a * s * 0.46f, s * 0.5f, b * s * 0.46f), new Vector3(s * 0.13f, s, s * 0.13f), _m.metal);
                _mesh.Box(f, new Vector3(0, s * 0.66f, a * s * 0.5f), new Vector3(s * 0.5f, s * 0.05f, 0.02f), Lamp(_m.main, 2.4f));
                _mesh.Box(f, new Vector3(0, s * 0.36f, a * s * 0.5f), new Vector3(s * 0.6f, s * 0.16f, 0.015f), _m.hazard);
            }
        }

        /// <summary>Plataforma holográfica (antes, círculo rúnico).</summary>
        public void RuneCircle(Vector3 p)
        {
            float r = T * 1.32f;
            _mesh.Ring(p + Vector3.up * 0.005f, Vector3.up, r, 0.03f, _m.metal, 48);
            _mesh.Ring(p + Vector3.up * 0.012f, Vector3.up, r - 0.06f, 0.014f, Lamp(_m.main, 3f), 48);
            var g = Group("RuneCircle", p);
            var q = Prim(PrimitiveType.Quad, "Runes", g, new Vector3(0, 0.026f, 0), new Vector3(r * 1.9f, r * 1.9f, 1), _m.platform, new Vector3(90, 0, 0));
            q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var qm = q.AddComponent<PropMotion>(); qm.spinSpeed = 6f; qm.axis = Vector3.forward;
            PointLight("RuneLight", p + Vector3.up * 1.2f, _m.main, 3.2f, T * 3.5f, false);
            for (int i = 0; i < 4; i++)   // emisores
            {
                float a = (i + 0.5f) * Mathf.PI * 0.5f;
                var f = new LabFrame(p + Around(a, r + 0.28f), Around(a, -1f));
                _mesh.Box(f, new Vector3(0, 0.35f, 0), new Vector3(0.4f, 0.7f, 0.4f), _m.metal, 0.03f);
                _mesh.Box(f, new Vector3(0, 0.73f, 0), new Vector3(0.32f, 0.06f, 0.32f), _m.steel);
                _mesh.Box(f, new Vector3(0, 0.36f, 0.2f), new Vector3(0.05f, 0.5f, 0.015f), Lamp(_m.main, 3.5f));
                _mesh.Cylinder(f.W(0, 0.76f, 0), f.W(0, 0.98f, 0), 0.05f, Lamp(_m.main, 3f), 10);
            }
        }

        /// <summary>Núcleo de cristal dentro de su campana.</summary>
        public void Crystal(Vector3 p)
        {
            var g = Group("Crystal", p);
            _mesh.Cylinder(p, p + Vector3.up * 0.2f, 0.85f, _m.metal, 24);
            _mesh.Ring(p + Vector3.up * 0.2f, Vector3.up, 0.78f, 0.02f, Lamp(_m.main, 3f), 28);
            _mesh.Cylinder(p + Vector3.up * 0.2f, p + Vector3.up * 0.35f, 0.6f, _m.steel, 20);
            _mesh.Cylinder(p + Vector3.up * 0.35f, p + Vector3.up * 2.05f, 0.64f, _mesh.NoShadow(_m.glass), 24, false);
            _mesh.Ring(p + Vector3.up * 2.06f, Vector3.up, 0.64f, 0.035f, _m.metal, 24);
            for (int i = 0; i < 3; i++)
                _mesh.Cylinder(p + Around(i * 2.09f + 0.5f, 0.68f, 0.2f), p + Around(i * 2.09f + 0.5f, 0.68f, 2.05f), 0.03f, _m.metal, 6, false);
            var cluster = DungeonBoard3D.Child(g, "Cluster");
            cluster.localPosition = new Vector3(0, 0.35f, 0);
            cluster.gameObject.AddComponent<PropMotion>().spinSpeed = 12f;
            var cyan = GlowMat(_m.main, 3f);
            var purple = GlowMat(_t.neonPurple, 3f);
            Prim(PrimitiveType.Cube, "Main", cluster, new Vector3(0, 0.75f, 0), new Vector3(0.22f, 1.35f, 0.22f), cyan, new Vector3(0, 45, 4));
            for (int i = 0; i < 6; i++)
                Prim(PrimitiveType.Cube, "Shard" + i, cluster, Around(i * Mathf.PI / 3f, 0.24f, 0.36f), new Vector3(0.11f, 0.45f + 0.12f * (i % 3), 0.11f), i % 2 == 0 ? cyan : purple,
                     new Vector3(0, -i * 60f, -20f));
            PointLight("CrystalLight", p + Vector3.up * 1.6f, _m.main, 4.5f, T * 4f, false);
        }

        /// <summary>Caja de suministros abierta.</summary>
        public void Chest(Vector3 p)
        {
            var f = new LabFrame(p, Vector3.back);
            var gold = new Color(1f, 0.68f, 0.22f);
            CaseBody(f);
            _mesh.Box(f.At(0, 0.56f, -0.3f, 0f, -0.95f), new Vector3(0, 0.05f, 0.29f), new Vector3(0.96f, 0.1f, 0.6f), _m.white, 0.02f);
            _mesh.Box(f, new Vector3(0, 0.555f, 0), new Vector3(0.8f, 0.012f, 0.46f), Lamp(gold, 2.2f));
            for (int i = 0; i < 4; i++) _mesh.Cylinder(f.W(-0.27f + i * 0.18f, 0.55f, 0.02f), f.W(-0.27f + i * 0.18f, 0.67f, 0.02f), 0.045f, _m.steel, 10);
            PointLight("GoldLight", p + Vector3.up * 1f, gold, 2f, T * 2f, false);
        }

        /// <summary>Cuerpo de una caja de suministros (0,9 x 0,57 x 0,6).</summary>
        private void CaseBody(LabFrame f)
        {
            _mesh.Box(f, new Vector3(0, 0.3f, 0), new Vector3(0.9f, 0.5f, 0.58f), _m.white, 0.025f);
            _mesh.Box(f, new Vector3(0, 0.05f, 0), new Vector3(0.98f, 0.1f, 0.66f), _m.metal, 0.015f);
            for (int s = -1; s <= 1; s += 2) _mesh.Box(f, new Vector3(s * 0.38f, 0.3f, 0), new Vector3(0.09f, 0.53f, 0.62f), _m.metal);
            _mesh.Box(f, new Vector3(0, 0.2f, 0.293f), new Vector3(0.5f, 0.1f, 0.01f), _m.hazard);
        }

        /// <summary>Caja de suministros cerrada que se puede abrir (DungeonBoard3D.ShowChestOpen usa "Lid" y "Lock").</summary>
        public void LootChest(Vector3 p, string name)
        {
            var g = Group(name, p);
            g.localRotation = Quaternion.Euler(0, 180, 0);
            var gold = new Color(1f, 0.68f, 0.22f);
            CaseBody(new LabFrame(p, Vector3.back));
            _mesh.Box(new LabFrame(p), new Vector3(0, 0.56f, 0), new Vector3(0.78f, 0.02f, 0.46f), _m.dark);
            DungeonBoard3D.Box(g, "Lid", new Vector3(0, 0.64f, 0), new Vector3(0.94f, 0.13f, 0.64f), _m.white);
            var shine = DungeonBoard3D.Child(g, "Lock");
            Prim(PrimitiveType.Cube, "Plate", shine, new Vector3(0, 0.55f, 0.32f), new Vector3(0.18f, 0.22f, 0.04f), GlowMat(gold, 3f));
            Prim(PrimitiveType.Cube, "Band", shine, new Vector3(0, 0.71f, 0), new Vector3(0.12f, 0.02f, 0.66f), GlowMat(gold, 2f));
            PointLight("GoldLight", p + Vector3.up * 1f, gold, 2f, T * 2f, false);
        }

        /// <summary>Estación médica.</summary>
        public void HealShrine(Vector3 p)
        {
            var g = Group("Heal", p);
            _mesh.Cylinder(p, p + Vector3.up * 0.14f, 0.72f, _m.metal, 24);
            _mesh.Ring(p + Vector3.up * 0.15f, Vector3.up, 0.66f, 0.02f, Lamp(_t.neonGreen, 3f), 28);
            _mesh.Cylinder(p + Vector3.up * 0.14f, p + Vector3.up * 0.5f, 0.3f, _m.white, 18);
            _mesh.Cylinder(p + Vector3.up * 0.5f, p + Vector3.up * 0.56f, 0.46f, _m.steel, 22);
            _mesh.Cylinder(p + Vector3.up * 0.56f, p + Vector3.up * 0.57f, 0.38f, Lamp(_t.neonGreen, 1.2f), 20);
            var cross = DungeonBoard3D.Child(g, "Cross");
            cross.localPosition = new Vector3(0, 1.3f, 0);
            cross.gameObject.AddComponent<PropMotion>().spinSpeed = 40f;
            var m = GlowMat(_t.neonGreen, 3f);
            Prim(PrimitiveType.Cube, "V", cross, Vector3.zero, new Vector3(0.12f, 0.45f, 0.12f), m);
            Prim(PrimitiveType.Cube, "H", cross, Vector3.zero, new Vector3(0.45f, 0.12f, 0.12f), m);
            PointLight("HealLight", p + Vector3.up * 1.3f, _t.neonGreen, 2.5f, T * 2.2f, false);
        }

        /// <summary>Mesa de laboratorio (la tienda): probetas, microscopio y monitor, de cara a la cámara.</summary>
        public void AlchemyTable(Vector3 p)
        {
            var f = new LabFrame(p, Vector3.back);
            _mesh.Box(f, new Vector3(0, 0.82f, -0.35f), new Vector3(1.75f, 0.06f, 0.75f), _m.steel, 0.015f);
            _mesh.Box(f, new Vector3(-0.55f, 0.4f, -0.35f), new Vector3(0.55f, 0.8f, 0.65f), _m.white, 0.02f);
            _mesh.Box(f, new Vector3(0.6f, 0.4f, -0.35f), new Vector3(0.45f, 0.8f, 0.65f), _m.white, 0.02f);
            for (int i = 0; i < 2; i++) _mesh.Box(f, new Vector3(-0.55f, 0.55f - i * 0.25f, -0.015f), new Vector3(0.3f, 0.03f, 0.03f), _m.steel);
            _mesh.Cylinder(f.W(-0.45f, 0.85f, -0.5f), f.W(-0.45f, 1.05f, -0.5f), 0.03f, _m.metal, 8, false);
            Monitor(f.At(-0.45f, 1.22f, -0.52f, 0.1f), 0.62f, 0.38f, 3, _m.main);
            Color[] cols = { _t.neonGreen, _t.neonPurple, _m.main, new Color(1f, 0.3f, 0.6f) };
            for (int i = 0; i < 4; i++)
            {
                var q = f.W(0.05f + i * 0.17f, 0.85f, -0.42f + 0.06f * (i % 2));
                _mesh.Cylinder(q, q + Vector3.up * 0.11f, 0.045f, Lamp(cols[i], 1.8f), 10);
                _mesh.Cylinder(q, q + Vector3.up * 0.2f, 0.055f, _mesh.NoShadow(_m.glass), 10, false);
            }
            var m = f.At(0.15f, 0.85f, -0.16f);   // microscopio
            _mesh.Box(m, new Vector3(0, 0.02f, 0), new Vector3(0.2f, 0.04f, 0.24f), _m.dark);
            _mesh.Cylinder(m.W(0, 0.04f, -0.08f), m.W(0, 0.34f, -0.08f), 0.025f, _m.white, 8);
            _mesh.Cylinder(m.W(0, 0.2f, 0.02f), m.W(0, 0.42f, -0.04f), 0.03f, _m.dark, 8);
            PointLight("LabLight", p + new Vector3(0, 1.4f, -0.2f), _t.neonPurple, 1.8f, T * 2f, false);
        }

        public void StartMarker(Vector3 p, Color c)
        {
            var g = Group("Start", p);
            var m = DungeonMaterials.Decal(DungeonTextures.TileGlow(64), c * 1.2f);
            Prim(PrimitiveType.Quad, "Mark", g, new Vector3(0, 0.02f, 0), new Vector3(T * 0.7f, T * 0.7f, 1), m, new Vector3(90, 45, 0));
        }

        // ───────────── puertas y jefe ─────────────

        /// <summary>
        /// Puerta futurista encajada en el hueco del muro. Se orienta hacia la casilla transitable vecina.
        /// open = true → se abre al acercarse un personaje y lleva a la sala del jefe (marco magenta);
        /// open = false → sellada (marco cian con barra roja).
        /// </summary>
        public void Door(Vector3 p, Vector2Int c, DungeonLayout layout, float wallH, bool open, bool puzzle = false)
        {
            // Hacia dónde mira la puerta: la primera casilla vecina transitable
            Vector2Int inward = Vector2Int.up;
            foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                if (layout.IsWalkable(c + d)) { inward = d; break; }

            var g = Group(open ? "Door_Boss" : "Door_Sealed", p);
            g.localRotation = Quaternion.LookRotation(new Vector3(inward.x, 0, inward.y));

            float th = _t.floorThickness;
            float side = 0.32f;                       // ancho de cada jamba
            float gap = T - side * 2f;                // hueco libre
            float doorH = wallH * 0.78f;              // alto del hueco
            Color neon = open ? _t.neonPurple : _t.neonCyan;
            var neonMat = GlowMat(neon, 3.5f);
            var f = new LabFrame(p, new Vector3(inward.x, 0, inward.y));

            // Jambas y dintel (los mismos paneles que el muro, con tapa)
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (T * 0.5f - side * 0.5f);
                _mesh.Box(f, new Vector3(x, wallH * 0.5f - th * 0.5f, 0), new Vector3(side, wallH + th, T), _m.wall);
                _mesh.Box(f, new Vector3(s * (gap * 0.5f + 0.03f), doorH * 0.5f, T * 0.5f - 0.14f), new Vector3(0.1f, doorH, 0.34f), _m.metal, 0.01f);
                _mesh.Box(f, new Vector3(s * (gap * 0.5f + 0.02f), doorH * 0.5f, T * 0.5f + 0.035f), new Vector3(0.05f, doorH, 0.02f), Lamp(neon, 3.5f));
                _mesh.Box(f, new Vector3(s * (gap * 0.5f + 0.2f), doorH * 0.5f, T * 0.5f + 0.015f), new Vector3(0.13f, doorH, 0.04f), _m.hazard);
            }
            float lintelH = wallH - doorH;
            _mesh.Box(f, new Vector3(0, doorH + lintelH * 0.5f - th * 0.25f, 0), new Vector3(gap, lintelH + th * 0.5f, T), _m.wall);
            _mesh.Box(f, new Vector3(0, wallH + 0.06f - th * 0.5f, 0), new Vector3(T * 1.02f, 0.14f, T * 1.02f), _m.cap);
            _mesh.Box(f, new Vector3(0, doorH + lintelH * 0.45f, T * 0.5f + 0.02f), new Vector3(T * 0.85f, 0.32f, 0.08f), _m.metal, 0.015f);
            _mesh.Box(f, new Vector3(0, doorH + 0.02f, T * 0.5f + 0.035f), new Vector3(gap + 0.1f, 0.05f, 0.03f), Lamp(neon, 3.5f));
            _mesh.Box(f, new Vector3(0, doorH * 0.5f, -T * 0.4f), new Vector3(gap, doorH, 0.05f), _m.dark);

            // Holograma sobre el dintel (rombo para el jefe, candado para sellada)
            var holo = DungeonBoard3D.Child(g, "Holo");
            holo.localPosition = new Vector3(0, doorH + lintelH * 0.45f, T * 0.5f + 0.08f);
            if (open)
            {
                Prim(PrimitiveType.Cube, "Mark", holo, Vector3.zero, new Vector3(0.22f, 0.22f, 0.01f), GlowMat(neon, 7f), new Vector3(0, 0, 45));
                Prim(PrimitiveType.Cube, "Core", holo, new Vector3(0, 0, 0.005f), new Vector3(0.1f, 0.1f, 0.01f), GlowMat(new Color(1f, 0.15f, 0.25f), 8f), new Vector3(0, 0, 45));
                holo.gameObject.AddComponent<PropMotion>().bobAmplitude = 0.03f;
            }
            else
            {
                Prim(PrimitiveType.Cube, "Lock", holo, new Vector3(0, -0.04f, 0), new Vector3(0.2f, 0.15f, 0.01f), GlowMat(_t.neonCyan, 5f));
                Prim(PrimitiveType.Cube, "Shackle", holo, new Vector3(0, 0.07f, 0), new Vector3(0.12f, 0.1f, 0.01f), GlowMat(_t.neonCyan, 3f));
            }

            // Hojas deslizantes
            var panels = DungeonBoard3D.Child(g, "Panels");
            float pw = gap * 0.5f;
            var left = DungeonBoard3D.Child(panels, "Left");
            left.localPosition = new Vector3(-pw * 0.5f, 0, 0);
            var right = DungeonBoard3D.Child(panels, "Right");
            right.localPosition = new Vector3(pw * 0.5f, 0, 0);
            foreach (var leaf in new[] { left, right })
            {
                float sgn = leaf == left ? 1f : -1f;   // hacia el centro
                Prim(PrimitiveType.Cube, "Leaf", leaf, new Vector3(0, doorH * 0.5f, 0), new Vector3(pw - 0.02f, doorH, 0.16f), _m.metal);
                Prim(PrimitiveType.Cube, "Plate", leaf, new Vector3(0, doorH * 0.5f, 0.07f), new Vector3(pw * 0.74f, doorH * 0.86f, 0.03f), _m.white);
                for (int k = 0; k < 3; k++)   // ranuras horizontales luminosas
                    Prim(PrimitiveType.Cube, "Slot", leaf, new Vector3(0, doorH * (0.25f + k * 0.25f), 0.09f), new Vector3(pw * 0.6f, 0.025f, 0.01f), GlowMat(neon, 2f));
                Prim(PrimitiveType.Cube, "Seam", leaf, new Vector3(sgn * (pw * 0.5f - 0.03f), doorH * 0.5f, 0.085f), new Vector3(0.03f, doorH * 0.92f, 0.01f), neonMat);
            }

            var light = PointLight(open ? "DoorLight_Boss" : "DoorLight", g.localPosition + new Vector3(inward.x, 0, inward.y) * (T * 0.6f) + Vector3.up * doorH * 0.7f,
                                   neon, open ? 3f : 1.6f, T * 2.2f, false);

            var door = panels.gameObject.AddComponent<FuturisticDoor>();
            door.leftLeaf = left;
            door.rightLeaf = right;
            door.slideDistance = pw * 0.92f;
            door.locked = !open;
            door.doorLight = light;
            door.cell = c;
            if (puzzle)
            {
                // Sellada con un minijuego: candado ámbar en lugar del rombo y barra láser, hasta que alguien lo resuelve
                var amber = new Color(1f, 0.55f, 0.1f);
                var seal = DungeonBoard3D.Child(g, "Seal");
                var at = holo.localPosition;
                Prim(PrimitiveType.Cube, "Lock", seal, at + new Vector3(0, -0.04f, 0), new Vector3(0.26f, 0.18f, 0.01f), GlowMat(amber, 6f));
                Prim(PrimitiveType.Cube, "Shackle", seal, at + new Vector3(0, 0.09f, 0), new Vector3(0.15f, 0.1f, 0.01f), GlowMat(amber, 3f));
                for (int k = 0; k < 3; k++)
                    Prim(PrimitiveType.Cube, "LaserBar", seal, new Vector3(0, doorH * (0.25f + k * 0.25f), T * 0.5f + 0.02f), new Vector3(gap, 0.05f, 0.05f), GlowMat(amber, 6f))
                        .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                holo.gameObject.SetActive(false);
                door.locked = true;
                door.lockedVisual = seal.gameObject;
                door.unlockedVisual = holo.gameObject;
                door.unlockedColor = neon;
                light.color = amber;
            }

            if (!open)
            {
                // barra láser roja delante de la puerta sellada
                var bar = Prim(PrimitiveType.Cube, "LaserBar", g, new Vector3(0, doorH * 0.45f, 0.2f), new Vector3(gap, 0.05f, 0.05f), GlowMat(new Color(1f, 0.1f, 0.15f), 6f));
                bar.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                door.lockedVisual = bar;
            }
        }

        /// <summary>Jefe provisional: cubo grande flotando del color indicado (hasta tener el modelo definitivo).</summary>
        public void Boss(Vector3 p) => Boss(p, new Color(1f, 0.1f, 0.15f));

        public void Boss(Vector3 p, Color red)
        {
            var g = Group("Boss", p);
            var mat = DungeonMaterials.Lit(null, 0.55f, red * 0.8f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", red * 0.6f);

            var shadow = Prim(PrimitiveType.Cylinder, "Base", g, new Vector3(0, 0.02f, 0), new Vector3(T * 1.1f, 0.02f, T * 1.1f), GlowMat(red, 1.5f));
            shadow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var cube = Prim(PrimitiveType.Cube, "Cube", g, new Vector3(0, T * 0.6f + 0.25f, 0), Vector3.one * T * 1.2f, mat, new Vector3(0, 20f, 0));
            var m = cube.AddComponent<PropMotion>(); m.bobAmplitude = 0.12f; m.bobSpeed = 1.2f; m.spinSpeed = 8f;

            PointLight("BossLight", p + new Vector3(0, T * 1.6f, -T * 0.6f), red, 4f, T * 3.5f, false);
        }

        /// <summary>Tres drones centinela pequeños flotando. Van en un grupo "Boss", como el cubo del jefe.</summary>
        public void Drones(Vector3 p, Color glow)
        {
            var g = Group("Boss", p);
            var metal = _m.metal;
            var eye = GlowMat(glow, 6f);
            var places = new[] { new Vector3(0, 1.5f, -0.35f), new Vector3(-0.85f, 1.15f, 0.3f), new Vector3(0.85f, 1.25f, 0.35f) };
            for (int i = 0; i < places.Length; i++)
            {
                var d = DungeonBoard3D.Child(g, "Drone" + i);
                d.localPosition = places[i];
                Prim(PrimitiveType.Sphere, "Body", d, Vector3.zero, new Vector3(0.5f, 0.38f, 0.5f), metal);
                Prim(PrimitiveType.Sphere, "Eye", d, new Vector3(0, 0.02f, -0.2f), Vector3.one * 0.18f, eye);   // mira a los jugadores
                Prim(PrimitiveType.Cylinder, "Ring", d, new Vector3(0, -0.04f, 0), new Vector3(0.62f, 0.015f, 0.62f), eye);
                for (int s = -1; s <= 1; s += 2)
                {
                    Prim(PrimitiveType.Cube, "Arm", d, new Vector3(s * 0.36f, 0.1f, 0), new Vector3(0.28f, 0.05f, 0.07f), metal);
                    Prim(PrimitiveType.Cylinder, "Rotor", d, new Vector3(s * 0.5f, 0.17f, 0), new Vector3(0.34f, 0.01f, 0.34f), metal);
                }
                var m = d.gameObject.AddComponent<PropMotion>();
                m.bobAmplitude = 0.1f; m.bobSpeed = 2f + i * 0.35f;
            }
            PointLight("BossLight", p + new Vector3(0, T * 1.2f, -T * 0.6f), glow, 3f, T * 3f, false);
        }

        /// <summary>Criatura o jefe con modelo animado, mirando a los jugadores. Va en un grupo "Boss", como el cubo del jefe.</summary>
        public void Creature(Vector3 p, DungeonEnemy enemy, Color color)
        {
            var g = Group("Boss", p);
            var rig = CreatureRig.Create(g, enemy.folder, enemy.animations, enemy.fightHeight);
            if (rig == null)   // sin modelo, el cubo provisional: que el enemigo se vea siempre
            {
                Object.DestroyImmediate(g.gameObject);
                Boss(p, color);
                return;
            }
            rig.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            rig.Tint(Color.Lerp(Color.white, color, 0.35f));   // los jefes de planta comparten modelo: se distinguen por el color
            PointLight("BossLight", p + new Vector3(0, T * 1.4f, -T * 0.8f), color, 3f, T * 3f, false);
        }

        // ───────────── escaleras ─────────────

        /// <summary>Tramo de escaleras en la casilla 'Z', subiendo hacia el rellano 'M' vecino.</summary>
        public void Stairs(Vector3 p, Vector2Int c, DungeonLayout layout, float height)
        {
            Vector2Int up = Vector2Int.up;
            foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                if (layout.Get(c + d) == 'M') { up = d; break; }

            var g = Group("Stairs", p);
            g.localRotation = Quaternion.LookRotation(new Vector3(up.x, 0, up.y));
            const int steps = 7;
            float depth = T / steps;
            var edge = GlowMat(_t.neonCyan, 3.5f);
            for (int i = 0; i < steps; i++)
            {
                float h = (i + 1) * height / steps;
                float z = -T * 0.5f + (i + 0.5f) * depth;
                DungeonBoard3D.Box(g, "Step" + i, new Vector3(0, h * 0.5f, z), new Vector3(T * 0.8f, h, depth * 1.02f), _m.metal);
                var strip = Prim(PrimitiveType.Cube, "Edge" + i, g, new Vector3(0, h + 0.005f, z - depth * 0.5f + 0.03f), new Vector3(T * 0.78f, 0.02f, 0.04f), edge);
                strip.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            // Barandillas laterales inclinadas
            float len = Mathf.Sqrt(T * T + height * height);
            float ang = Mathf.Atan2(height, T) * Mathf.Rad2Deg;
            for (int s = -1; s <= 1; s += 2)
            {
                DungeonBoard3D.Box(g, "Side", new Vector3(s * T * 0.45f, height * 0.5f, 0), new Vector3(T * 0.1f, height, T), _m.wall);
                var rail = Prim(PrimitiveType.Cube, "Rail", g, new Vector3(s * T * 0.45f, height * 0.5f + 0.55f, 0), new Vector3(0.05f, 0.05f, len), GlowMat(_t.neonPurple, 3f), new Vector3(-ang, 0, 0));
                rail.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            PointLight("StairsLight", p + Vector3.up * (height + 0.8f), _t.neonCyan, 1.6f, T * 2f, false);
        }

        /// <summary>Marca holográfica en el pie (sube) o en el rellano (baja) de las escaleras.</summary>
        public void StairMarker(Vector3 p, Color color, bool goesUp)
        {
            var g = Group(goesUp ? "StairFoot" : "StairTop", p);
            var ring = Prim(PrimitiveType.Cylinder, "Ring", g, new Vector3(0, 0.02f, 0), new Vector3(T * 0.55f, 0.005f, T * 0.55f), GlowMat(color, 1.5f));
            ring.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var holo = DungeonBoard3D.Child(g, "Holo");
            holo.localPosition = new Vector3(0, 1.6f, 0);
            var m = holo.gameObject.AddComponent<PropMotion>(); m.bobAmplitude = 0.08f; m.spinSpeed = 60f; m.axis = Vector3.up;
            // flecha: punta + cuerpo (hacia arriba o hacia abajo)
            float sgn = goesUp ? 1f : -1f;
            Prim(PrimitiveType.Cube, "Tip", holo, new Vector3(0, 0.08f * sgn, 0), new Vector3(0.22f, 0.22f, 0.04f), GlowMat(color, 6f), new Vector3(0, 0, 45));
            Prim(PrimitiveType.Cube, "Shaft", holo, new Vector3(0, -0.12f * sgn, 0), new Vector3(0.08f, 0.26f, 0.04f), GlowMat(color, 6f));
        }

        // ───────────── ascensor ─────────────

        /// <summary>
        /// Ascensor cilíndrico moderno: base y techo metálicos con anillos de neón, columnas con tiras de luz,
        /// cristal tenue, haz de luz central y panel holográfico sobre la entrada (que mira a la casilla libre).
        /// </summary>
        public void Elevator(Vector3 p, Vector2Int c, DungeonLayout layout, float wallH)
        {
            Vector2Int front = Vector2Int.down;
            foreach (var d in new[] { Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up })
                if (layout.IsWalkable(c + d)) { front = d; break; }

            var g = Group("Elevator", p);
            g.localRotation = Quaternion.LookRotation(new Vector3(front.x, 0, front.y));   // +Z = entrada
            float r = T * 0.46f, h = wallH + 0.5f;
            var metal = _m.metal;
            var neon = GlowMat(_t.neonCyan, 3.5f);
            var glass = _m.glass;

            // Base y techo
            Prim(PrimitiveType.Cylinder, "Base", g, new Vector3(0, 0.04f, 0), new Vector3(r * 2.1f, 0.04f, r * 2.1f), metal);
            var ring = Prim(PrimitiveType.Cylinder, "FloorRing", g, new Vector3(0, 0.09f, 0), new Vector3(r * 1.7f, 0.005f, r * 1.7f), GlowMat(_t.neonCyan, 2f));
            ring.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Prim(PrimitiveType.Cylinder, "Roof", g, new Vector3(0, h, 0), new Vector3(r * 2.2f, 0.12f, r * 2.2f), metal);
            var roofRing = Prim(PrimitiveType.Cylinder, "RoofRing", g, new Vector3(0, h - 0.13f, 0), new Vector3(r * 2.05f, 0.02f, r * 2.05f), neon);
            roofRing.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Columnas alrededor (se deja libre el frente) + paneles de cristal entre ellas
            const int n = 10;
            for (int i = 0; i < n; i++)
            {
                float a = (i + 0.5f) / n * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                if (Vector3.Dot(dir, Vector3.forward) > 0.75f) continue;   // abertura de entrada
                var col = Prim(PrimitiveType.Cube, "Column" + i, g, dir * r + Vector3.up * h * 0.5f, new Vector3(0.09f, h, 0.09f), metal, new Vector3(0, a * Mathf.Rad2Deg, 0));
                Prim(PrimitiveType.Cube, "Strip" + i, col.transform, new Vector3(0, 0, -0.6f), new Vector3(0.35f, 0.9f, 0.3f), neon)
                    .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                float a2 = (i + 1f) / n * Mathf.PI * 2f;
                var dir2 = new Vector3(Mathf.Sin(a2), 0, Mathf.Cos(a2));
                if (Vector3.Dot(dir2, Vector3.forward) > 0.75f) continue;
                var pane = Prim(PrimitiveType.Cube, "Glass" + i, g, dir2 * r * 0.98f + Vector3.up * h * 0.5f, new Vector3(r * 0.6f, h * 0.92f, 0.02f), glass, new Vector3(0, a2 * Mathf.Rad2Deg, 0));
                pane.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // Marco de la entrada
            for (int s = -1; s <= 1; s += 2)
                Prim(PrimitiveType.Cube, "DoorFrame", g, new Vector3(s * r * 0.62f, h * 0.5f, r * 0.8f), new Vector3(0.1f, h, 0.1f), neon);
            Prim(PrimitiveType.Cube, "DoorLintel", g, new Vector3(0, h - 0.25f, r * 0.8f), new Vector3(r * 1.3f, 0.08f, 0.1f), neon);

            // Haz de luz central
            var beam = Prim(PrimitiveType.Cylinder, "Beam", g, new Vector3(0, h * 0.5f, 0), new Vector3(0.12f, h * 0.5f, 0.12f), GlowMat(_t.neonCyan, 1.2f));
            beam.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            beam.AddComponent<PropMotion>().spinSpeed = 30f;

            // Panel holográfico con flechas arriba/abajo
            var holo = DungeonBoard3D.Child(g, "Holo");
            holo.localPosition = new Vector3(0, h + 0.45f, r * 0.8f);
            holo.gameObject.AddComponent<PropMotion>().bobAmplitude = 0.05f;
            Prim(PrimitiveType.Cube, "Panel", holo, Vector3.zero, new Vector3(0.5f, 0.6f, 0.02f), GlowMat(new Color(0.05f, 0.2f, 0.35f), 1f));
            Prim(PrimitiveType.Cube, "Up", holo, new Vector3(0, 0.13f, -0.015f), new Vector3(0.16f, 0.16f, 0.01f), GlowMat(_t.neonCyan, 7f), new Vector3(0, 0, 45));
            Prim(PrimitiveType.Cube, "Down", holo, new Vector3(0, -0.13f, -0.015f), new Vector3(0.16f, 0.16f, 0.01f), GlowMat(_t.neonPurple, 7f), new Vector3(0, 0, 45));

            PointLight("ElevatorLight", p + Vector3.up * (h - 0.4f), _t.neonCyan, 3f, T * 2.2f, false);
        }

        // ───────────── salas de jefe ─────────────

        /// <summary>Pared del fondo de la nave: se ve por encima de los muros con la cámara baja de las salas de jefe.</summary>
        public void Hall(float x0, float x1, float z)
        {
            const float top = 8f;
            _mesh.Quad(new Vector3(x0, -2f, z), new Vector3(x1, -2f, z), new Vector3(x1, top, z), new Vector3(x0, top, z), Vector3.back, _m.dark);
            for (float x = x0 + 1f; x < x1; x += 3.4f)
            {
                var f = new LabFrame(new Vector3(x, 0, z), Vector3.back);
                _mesh.Box(f, new Vector3(0, top * 0.5f - 1f, 0.25f), new Vector3(0.55f, top + 2f, 0.5f), _m.metal, 0.04f);
                _mesh.Box(f, new Vector3(0, 3.7f, 0.52f), new Vector3(0.07f, 1.8f, 0.03f), Lamp(_m.main, 3f));
            }
            for (int i = 0; i < 4; i++)
                _mesh.Cylinder(new Vector3(x0, 5.1f + i * 0.45f, z - 0.8f), new Vector3(x1, 5.1f + i * 0.45f, z - 0.8f), i == 0 ? 0.15f : 0.08f, i == 1 ? _m.orange : _m.steel, 10, false);
            for (float x = x0 + 2.7f; x < x1; x += 6.8f)   // extractores a contraluz
            {
                var c = new Vector3(x, 3.7f, z - 0.12f);
                _mesh.Ring(c, Vector3.back, 1f, 0.09f, _m.metal, 28);
                _mesh.Cylinder(c + Vector3.forward * 0.05f, c, 0.95f, Lamp(_m.main, 0.22f), 28);
                for (int k = 0; k < 5; k++)
                {
                    float a = k * Mathf.PI * 0.4f + x;
                    var f = new LabFrame { o = c + Vector3.back * 0.08f, x = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0), y = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0), z = Vector3.forward };
                    _mesh.Box(f, new Vector3(0.48f, 0, 0), new Vector3(0.85f, 0.3f, 0.03f), _m.dark);
                }
                _mesh.Cylinder(c + Vector3.back * 0.2f, c, 0.17f, _m.steel, 12);
            }
            for (float x = x0 + 4f; x < x1; x += 12f) PointLight("HallLight", new Vector3(x, 4f, z - 3f), _m.main, 6f, 12f, false);
        }
    }
}
