using UnityEngine;
using UnityEngine.Rendering;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Decorado procedural de la mazmorra con primitivas: se puede sustituir cualquier pieza
    /// por un prefab real más adelante sin tocar la lógica del tablero.
    /// </summary>
    public class DungeonProps
    {
        private readonly DungeonTheme _t;
        private readonly Transform _root, _lights;
        private readonly System.Random _rnd;
        private float T => _t.tileSize;

        public DungeonProps(DungeonTheme theme, Transform root, Transform lights, System.Random rnd)
        {
            _t = theme; _root = root; _lights = lights; _rnd = rnd;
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

        private Light PointLight(string name, Vector3 pos, Color color, float intensity, float range, bool flicker)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_lights, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            if (flicker) go.AddComponent<FlameFlicker>();
            return l;
        }

        private Material GlowMat(Color c, float k) => DungeonMaterials.Glow(c * k);

        // ───────────── piezas ─────────────

        public void Torch(Vector3 face, Vector3 outward, float wallH)
        {
            var g = Group("Torch", face + outward * 0.08f + Vector3.up * wallH * 0.62f);
            g.localRotation = Quaternion.LookRotation(outward);
            Prim(PrimitiveType.Cube, "Bracket", g, new Vector3(0, -0.05f, 0.1f), new Vector3(0.08f, 0.08f, 0.25f), _t.metal);
            Prim(PrimitiveType.Cylinder, "Stick", g, new Vector3(0, 0.05f, 0.22f), new Vector3(0.07f, 0.16f, 0.07f), _t.wood, new Vector3(-15, 0, 0));
            var flame = Prim(PrimitiveType.Sphere, "Flame", g, new Vector3(0, 0.26f, 0.27f), new Vector3(0.16f, 0.24f, 0.16f), GlowMat(_t.torchColor, 6f));
            flame.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            flame.AddComponent<FlameFlicker>().scaleOnly = true;
            PointLight("TorchLight", g.localPosition + outward * 0.5f + Vector3.up * 0.25f, _t.torchColor, 2.2f, T * 2.8f, true);
        }

        public void Banner(Vector3 face, Vector3 outward, float wallH, int emblem)
        {
            var g = Group("Banner", face + outward * 0.03f + Vector3.up * wallH * 0.55f);
            g.localRotation = Quaternion.LookRotation(outward);
            Prim(PrimitiveType.Cylinder, "Rod", g, new Vector3(0, 0.62f, 0.04f), new Vector3(0.04f, 0.38f, 0.04f), _t.metal, new Vector3(0, 0, 90));
            Prim(PrimitiveType.Cube, "Cloth", g, new Vector3(0, 0f, 0.03f), new Vector3(0.62f, 1.2f, 0.02f), _t.banner);
            Color neon = emblem == 0 ? _t.neonCyan : emblem == 1 ? _t.neonPurple : _t.neonGreen;
            var e = GlowMat(neon, 3f);
            // emblema simple: skyline / ojo / rombo
            if (emblem == 0)
                for (int i = -2; i <= 2; i++)
                    Prim(PrimitiveType.Cube, "Tower", g, new Vector3(i * 0.09f, -0.15f + (2 - Mathf.Abs(i)) * 0.06f, 0.05f), new Vector3(0.05f, 0.18f + (2 - Mathf.Abs(i)) * 0.12f, 0.01f), e);
            else if (emblem == 1)
            {
                Prim(PrimitiveType.Sphere, "Eye", g, new Vector3(0, 0.05f, 0.05f), new Vector3(0.3f, 0.14f, 0.01f), e);
                Prim(PrimitiveType.Sphere, "Pupil", g, new Vector3(0, 0.05f, 0.06f), new Vector3(0.08f, 0.08f, 0.01f), _t.banner);
            }
            else Prim(PrimitiveType.Cube, "Diamond", g, new Vector3(0, 0.05f, 0.05f), new Vector3(0.2f, 0.2f, 0.01f), e, new Vector3(0, 0, 45));
        }

        public void WaterChannel(Vector3 p, Vector2Int c, DungeonLayout layout)
        {
            float d = _t.waterDepth;
            var g = Group("Water", p);
            DungeonBoard3D.Box(g, "Basin", new Vector3(0, -d - 0.15f, 0), new Vector3(T, 0.3f, T), _t.wall);
            var water = Prim(PrimitiveType.Quad, "Surface", g, new Vector3(0, -d * 0.55f, 0), new Vector3(T, T, 1), _t.water, new Vector3(90, 0, 0));
            water.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            water.AddComponent<WaterScroll>();
            // paredes interiores del canal hacia casillas que no son agua
            foreach (var dir in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                char n = layout.Get(c + dir);
                if (n == '~' || n == '=' || n == '#') continue;
                var off = new Vector3(dir.x, 0, dir.y) * (T * 0.5f - 0.05f);
                var size = dir.x != 0 ? new Vector3(0.1f, d, T) : new Vector3(T, d, 0.1f);
                DungeonBoard3D.Box(g, "Edge", off + Vector3.down * d * 0.5f, size, _t.wall);
            }
            if ((c.x + c.y) % 3 == 0)
                PointLight("WaterGlow", p + Vector3.up * 0.2f, _t.neonGreen, 1.4f, T * 1.8f, false);
        }

        public void Bridge(Vector3 p, Vector2Int c, DungeonLayout layout, bool overWater)
        {
            var g = Group("Bridge", p);
            bool alongX = layout.IsWalkable(c + Vector2Int.left) || layout.IsWalkable(c + Vector2Int.right);
            var deck = DungeonBoard3D.Box(g, "Deck", new Vector3(0, 0.04f, 0), new Vector3(T, 0.12f, T), overWater ? _t.bridge : _t.wood);
            if (!overWater) { deck.transform.localScale = new Vector3(T * 0.8f, 0.08f, T * 0.8f); return; }
            // barandillas con farolillos
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 side = alongX ? new Vector3(0, 0, s * T * 0.45f) : new Vector3(s * T * 0.45f, 0, 0);
                Vector3 len = alongX ? new Vector3(T, 0.06f, 0.06f) : new Vector3(0.06f, 0.06f, T);
                DungeonBoard3D.Box(g, "Rail", side + Vector3.up * 0.55f, len, _t.wall);
                for (int k = -1; k <= 1; k += 2)
                {
                    Vector3 along = alongX ? new Vector3(k * T * 0.45f, 0, 0) : new Vector3(0, 0, k * T * 0.45f);
                    DungeonBoard3D.Box(g, "Post", side + along + Vector3.up * 0.3f, new Vector3(0.12f, 0.6f, 0.12f), _t.wall);
                    Prim(PrimitiveType.Sphere, "Lantern", g, side + along + Vector3.up * 0.68f, Vector3.one * 0.1f, GlowMat(_t.torchColor, 4f));
                }
            }
        }

        public void Brazier(Vector3 p)
        {
            var g = Group("Brazier", p);
            Prim(PrimitiveType.Cylinder, "Leg", g, new Vector3(0, 0.3f, 0), new Vector3(0.18f, 0.3f, 0.18f), _t.metal);
            Prim(PrimitiveType.Cylinder, "Bowl", g, new Vector3(0, 0.66f, 0), new Vector3(0.6f, 0.08f, 0.6f), _t.metal);
            var f = Prim(PrimitiveType.Sphere, "Fire", g, new Vector3(0, 0.85f, 0), new Vector3(0.42f, 0.5f, 0.42f), GlowMat(_t.torchColor, 7f));
            f.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            f.AddComponent<FlameFlicker>().scaleOnly = true;
            PointLight("BrazierLight", p + Vector3.up * 1.2f, _t.torchColor, 3f, T * 3f, true);
        }

        public void Crates(Vector3 p)
        {
            var g = Group("Crates", p);
            g.localRotation = Quaternion.Euler(0, _rnd.Next(0, 4) * 90 + (float)_rnd.NextDouble() * 15f, 0);
            DungeonBoard3D.Box(g, "Crate", new Vector3(-0.3f, 0.35f, -0.2f), Vector3.one * 0.7f, _t.wood);
            DungeonBoard3D.Box(g, "Crate2", new Vector3(-0.3f, 0.95f, -0.15f), Vector3.one * 0.5f, _t.wood).transform.localRotation = Quaternion.Euler(0, 20, 0);
            Prim(PrimitiveType.Cylinder, "Barrel", g, new Vector3(0.45f, 0.45f, 0.35f), new Vector3(0.55f, 0.45f, 0.55f), _t.wood);
            Prim(PrimitiveType.Cylinder, "Hoop", g, new Vector3(0.45f, 0.65f, 0.35f), new Vector3(0.57f, 0.03f, 0.57f), _t.metal);
        }

        public void RuneCircle(Vector3 p)
        {
            var g = Group("RuneCircle", p);
            var q = Prim(PrimitiveType.Quad, "Runes", g, new Vector3(0, 0.025f, 0), new Vector3(T * 3f, T * 3f, 1), _t.runeCircle, new Vector3(90, 0, 0));
            q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var qm = q.AddComponent<PropMotion>(); qm.spinSpeed = 6f; qm.axis = Vector3.forward;
            PointLight("RuneLight", p + Vector3.up * 1.2f, _t.neonCyan, 3.5f, T * 3.5f, false);
            // pilares con cristal morado a los lados
            for (int s = -1; s <= 1; s += 2)
            {
                var pos = new Vector3(s * T * 1.25f, 0, T * 1.25f);
                DungeonBoard3D.Box(g, "Pillar", pos + Vector3.up * 0.45f, new Vector3(0.35f, 0.9f, 0.35f), _t.wall);
                var cr = Prim(PrimitiveType.Cube, "Shard", g, pos + Vector3.up * 1.15f, new Vector3(0.15f, 0.4f, 0.15f), GlowMat(_t.neonPurple, 5f), new Vector3(0, 45, 10));
                cr.AddComponent<PropMotion>().bobAmplitude = 0.06f;
            }
        }

        public void Crystal(Vector3 p)
        {
            var g = Group("Crystal", p);
            Prim(PrimitiveType.Cylinder, "Altar", g, new Vector3(0, 0.15f, 0), new Vector3(1.2f, 0.15f, 1.2f), _t.wallTop);
            var cluster = DungeonBoard3D.Child(g, "Cluster");
            cluster.localPosition = new Vector3(0, 0.35f, 0);
            cluster.gameObject.AddComponent<PropMotion>().spinSpeed = 12f;
            var cyan = GlowMat(_t.neonCyan, 6f);
            var purple = GlowMat(_t.neonPurple, 6f);
            Prim(PrimitiveType.Cube, "Main", cluster, new Vector3(0, 0.75f, 0), new Vector3(0.35f, 1.4f, 0.35f), cyan, new Vector3(0, 45, 0));
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f;
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                Prim(PrimitiveType.Cube, "Shard" + i, cluster, dir * 0.3f + Vector3.up * 0.35f,
                     new Vector3(0.16f, 0.7f, 0.16f), i % 2 == 0 ? cyan : purple, new Vector3(Vector3.SignedAngle(Vector3.up, Vector3.up + dir, Vector3.right) * 0.4f, a, 25f));
            }
            PointLight("CrystalLight", p + Vector3.up * 1.6f, _t.neonCyan, 5f, T * 4f, false);
        }

        public void Chest(Vector3 p)
        {
            var g = Group("Chest", p);
            g.localRotation = Quaternion.Euler(0, 180, 0);
            Prim(PrimitiveType.Cube, "Rug", g, new Vector3(0, 0.01f, 0), new Vector3(T * 0.9f, 0.02f, T * 0.7f), _t.banner);
            DungeonBoard3D.Box(g, "Box", new Vector3(0, 0.3f, 0), new Vector3(0.9f, 0.55f, 0.6f), _t.wood);
            DungeonBoard3D.Box(g, "Lid", new Vector3(0, 0.66f, -0.25f), new Vector3(0.9f, 0.08f, 0.6f), _t.wood).transform.localRotation = Quaternion.Euler(-35, 0, 0);
            Prim(PrimitiveType.Sphere, "Gold", g, new Vector3(0, 0.58f, 0), new Vector3(0.8f, 0.18f, 0.5f), GlowMat(new Color(1f, 0.75f, 0.2f), 2.5f));
            PointLight("GoldLight", p + Vector3.up * 1f, new Color(1f, 0.75f, 0.3f), 2f, T * 2f, false);
        }

        /// <summary>Cofre cerrado que se puede abrir (DungeonBoard3D.ShowChestOpen usa "Lid" y "Lock").</summary>
        public void LootChest(Vector3 p, string name)
        {
            var g = Group(name, p);
            g.localRotation = Quaternion.Euler(0, 180, 0);
            Prim(PrimitiveType.Cube, "Rug", g, new Vector3(0, 0.01f, 0), new Vector3(T * 0.9f, 0.02f, T * 0.7f), _t.banner);
            DungeonBoard3D.Box(g, "Box", new Vector3(0, 0.3f, 0), new Vector3(0.9f, 0.55f, 0.6f), _t.wood);
            Prim(PrimitiveType.Cube, "Inside", g, new Vector3(0, 0.575f, 0), new Vector3(0.78f, 0.01f, 0.48f), _t.metal);
            DungeonBoard3D.Box(g, "Lid", new Vector3(0, 0.64f, 0), new Vector3(0.94f, 0.13f, 0.64f), _t.wood);
            var shine = DungeonBoard3D.Child(g, "Lock");
            Prim(PrimitiveType.Cube, "Plate", shine, new Vector3(0, 0.55f, 0.32f), new Vector3(0.18f, 0.22f, 0.04f), GlowMat(new Color(1f, 0.75f, 0.2f), 4f));
            Prim(PrimitiveType.Cube, "Band", shine, new Vector3(0, 0.71f, 0), new Vector3(0.12f, 0.02f, 0.66f), GlowMat(new Color(1f, 0.75f, 0.2f), 2.5f));
            PointLight("GoldLight", p + Vector3.up * 1f, new Color(1f, 0.75f, 0.3f), 2f, T * 2f, false);
        }

        public void HealShrine(Vector3 p)
        {
            var g = Group("Heal", p);
            Prim(PrimitiveType.Cylinder, "Basin", g, new Vector3(0, 0.2f, 0), new Vector3(0.9f, 0.2f, 0.9f), _t.wallTop);
            Prim(PrimitiveType.Cylinder, "Water", g, new Vector3(0, 0.41f, 0), new Vector3(0.75f, 0.01f, 0.75f), _t.water);
            var cross = DungeonBoard3D.Child(g, "Cross");
            cross.localPosition = new Vector3(0, 1.3f, 0);
            cross.gameObject.AddComponent<PropMotion>().spinSpeed = 40f;
            var m = GlowMat(_t.neonGreen, 5f);
            Prim(PrimitiveType.Cube, "V", cross, Vector3.zero, new Vector3(0.12f, 0.45f, 0.12f), m);
            Prim(PrimitiveType.Cube, "H", cross, Vector3.zero, new Vector3(0.45f, 0.12f, 0.12f), m);
            PointLight("HealLight", p + Vector3.up * 1.3f, _t.neonGreen, 2.5f, T * 2.2f, false);
        }

        public void AlchemyTable(Vector3 p)
        {
            var g = Group("Alchemy", p);
            DungeonBoard3D.Box(g, "Top", new Vector3(0, 0.7f, 0.3f), new Vector3(1.3f, 0.08f, 0.6f), _t.wood);
            for (int i = 0; i < 4; i++)
                DungeonBoard3D.Box(g, "Leg", new Vector3((i % 2 == 0 ? -0.58f : 0.58f), 0.35f, 0.3f + (i < 2 ? -0.24f : 0.24f)), new Vector3(0.07f, 0.7f, 0.07f), _t.wood);
            Color[] cols = { _t.neonGreen, _t.neonPurple, _t.neonCyan, new Color(1f, 0.3f, 0.6f) };
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Capsule, "Potion", g, new Vector3(-0.45f + i * 0.3f, 0.86f, 0.3f), new Vector3(0.12f, 0.12f, 0.12f), GlowMat(cols[i], 3f));
            var circle = Prim(PrimitiveType.Quad, "Sigil", g, new Vector3(0, 0.03f, -0.35f), new Vector3(1.2f, 1.2f, 1), _t.runeCircle, new Vector3(90, 0, 0));
            var cm = circle.AddComponent<PropMotion>(); cm.spinSpeed = -15f; cm.axis = Vector3.forward;
            PointLight("LabLight", p + Vector3.up * 1.2f, _t.neonPurple, 1.8f, T * 2f, false);
        }

        public void StartMarker(Vector3 p, Color c)
        {
            var g = Group("Start", p);
            var m = DungeonMaterials.Decal(DungeonTextures.TileGlow(64), c * 1.2f);
            Prim(PrimitiveType.Quad, "Mark", g, new Vector3(0, 0.02f, 0), new Vector3(T * 0.7f, T * 0.7f, 1), m, new Vector3(90, 45, 0));
        }

        public void Grate(Vector3 p)
        {
            var g = Group("Grate", p);
            Prim(PrimitiveType.Cylinder, "Grate", g, new Vector3((float)_rnd.NextDouble() * 0.5f - 0.25f, 0.005f, 0.2f), new Vector3(0.6f, 0.01f, 0.6f), _t.metal);
        }

        // ───────────── puertas y jefe ─────────────

        /// <summary>
        /// Puerta futurista encajada en el hueco del muro. Se orienta hacia la casilla transitable vecina.
        /// open = true → se abre al acercarse un personaje y lleva a la sala del jefe (marco magenta);
        /// open = false → sellada (marco cian con barra roja).
        /// </summary>
        public void Door(Vector3 p, Vector2Int c, DungeonLayout layout, float wallH, bool open)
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
            var neonMat = GlowMat(neon, 5f);
            var panelMat = DungeonMaterials.Lit(null, 0.85f, new Color(0.1f, 0.11f, 0.16f), 0.85f);
            var trimMat = DungeonMaterials.Lit(null, 0.7f, new Color(0.3f, 0.32f, 0.4f), 0.9f);

            // Jambas y dintel (mismo ladrillo que el muro, con tapa)
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (T * 0.5f - side * 0.5f);
                DungeonBoard3D.Box(g, "Jamb", new Vector3(x, wallH * 0.5f - th * 0.5f, 0), new Vector3(side, wallH + th, T), _t.wall);
                DungeonBoard3D.Box(g, "JambCap", new Vector3(x, wallH + 0.06f - th * 0.5f, 0), new Vector3(side * 1.1f, 0.14f, T * 1.04f), _t.wallTop);
                // perfil metálico interior + tira de neón vertical
                DungeonBoard3D.Box(g, "Trim", new Vector3(s * (gap * 0.5f + 0.04f), doorH * 0.5f, 0), new Vector3(0.08f, doorH, 0.5f), trimMat);
                var strip = Prim(PrimitiveType.Cube, "NeonV", g, new Vector3(s * (gap * 0.5f + 0.02f), doorH * 0.5f, T * 0.5f - 0.02f), new Vector3(0.05f, doorH, 0.04f), neonMat);
                strip.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            float lintelH = wallH - doorH;
            DungeonBoard3D.Box(g, "Lintel", new Vector3(0, doorH + lintelH * 0.5f - th * 0.5f, 0), new Vector3(gap, lintelH + th, T), _t.wall);
            DungeonBoard3D.Box(g, "LintelCap", new Vector3(0, wallH + 0.06f - th * 0.5f, 0), new Vector3(gap, 0.14f, T * 1.04f), _t.wallTop);
            var top = Prim(PrimitiveType.Cube, "NeonH", g, new Vector3(0, doorH + 0.03f, T * 0.5f - 0.02f), new Vector3(gap + 0.1f, 0.05f, 0.04f), neonMat);
            top.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Holograma sobre el dintel (rombo para el jefe, candado para sellada)
            var holo = DungeonBoard3D.Child(g, "Holo");
            holo.localPosition = new Vector3(0, doorH + lintelH * 0.5f, T * 0.5f + 0.04f);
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
                Prim(PrimitiveType.Cube, "Leaf", leaf, new Vector3(0, doorH * 0.5f, 0), new Vector3(pw - 0.02f, doorH, 0.16f), panelMat);
                for (int k = 0; k < 3; k++)   // ranuras horizontales luminosas
                    Prim(PrimitiveType.Cube, "Slot", leaf, new Vector3(0, doorH * (0.25f + k * 0.25f), 0.085f), new Vector3(pw * 0.6f, 0.025f, 0.01f), GlowMat(neon, 2.5f));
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
            var metal = DungeonMaterials.Lit(null, 0.8f, new Color(0.2f, 0.22f, 0.28f), 0.9f);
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
                DungeonBoard3D.Box(g, "Step" + i, new Vector3(0, h * 0.5f, z), new Vector3(T * 0.8f, h, depth * 1.02f), _t.wallTop);
                var strip = Prim(PrimitiveType.Cube, "Edge" + i, g, new Vector3(0, h + 0.005f, z - depth * 0.5f + 0.03f), new Vector3(T * 0.78f, 0.02f, 0.04f), edge);
                strip.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            // Barandillas laterales inclinadas
            float len = Mathf.Sqrt(T * T + height * height);
            float ang = Mathf.Atan2(height, T) * Mathf.Rad2Deg;
            for (int s = -1; s <= 1; s += 2)
            {
                DungeonBoard3D.Box(g, "Side", new Vector3(s * T * 0.45f, height * 0.5f, 0), new Vector3(T * 0.1f, height, T), _t.wall);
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
            var metal = DungeonMaterials.Lit(null, 0.85f, new Color(0.16f, 0.17f, 0.22f), 0.9f);
            var neon = GlowMat(_t.neonCyan, 5f);
            var glass = GlowMat(new Color(0.2f, 0.6f, 1f), 0.25f);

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
    }
}
