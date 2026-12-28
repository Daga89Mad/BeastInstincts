using System.Collections.Generic;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Tablero 3D de la mazmorra: genera suelo, muros, canales de agua, puentes, antorchas,
    /// braseros, círculo rúnico, cristal, cofres, puertas futuristas y jefe a partir del DungeonLayout.
    /// Casilla (x,y) → mundo (x+0.5, 0, y+0.5) * tileSize. La parte superior del suelo está en y = 0.
    /// El constructor de escena lo genera en el editor (queda guardado en la escena);
    /// si se abre vacío, se genera al arrancar.
    /// </summary>
    public class DungeonBoard3D : MonoBehaviour
    {
        public DungeonLayout layout;
        public DungeonTheme theme;
        public int decorationSeed = 89;
        [Tooltip("Cada cuántos huecos de muro junto al suelo se pone una antorcha.")]
        public int torchEvery = 4;
        [Tooltip("Color del cubo provisional del jefe ('K').")]
        public Color bossColor = new Color(1f, 0.1f, 0.15f);

        [Tooltip("Modelo del enemigo ('K'). Lo pone DungeonMap según la mazmorra.")]
        public EnemyModel enemyModel = EnemyModel.Cube;

        /// <summary>Enemigo de la emboscada o modelo del jefe (lo pone DungeonMap; null = el cubo provisional).</summary>
        [System.NonSerialized] public DungeonEnemy enemy;

        private const string BuiltName = "_Built";
        private readonly Dictionary<Vector2Int, GameObject> _hl = new Dictionary<Vector2Int, GameObject>();
        private readonly HashSet<Vector2Int> _active = new HashSet<Vector2Int>();
        private Color _hlBase;

        public float Tile => theme != null ? theme.tileSize : 2f;
        public int Width => layout.Width;
        public int Height => layout.Height;

        private void Awake()
        {
            if (layout == null) layout = ScriptableObject.CreateInstance<DungeonLayout>();
            if (theme == null) theme = ScriptableObject.CreateInstance<DungeonTheme>();
            layout.Parse();
            theme.EnsureRuntimeMaterials();
            if (transform.Find(BuiltName) == null) Build();
            CacheHighlights();
        }

        // ─────────────────────────── Coordenadas ───────────────────────────

        /// <summary>Altura de la plataforma elevada (nivel 1).</summary>
        public float UpperHeight => theme != null ? theme.wallHeight * 0.5f : 1.2f;

        public Vector3 CellToWorld(Vector2Int c) =>
            transform.TransformPoint(new Vector3((c.x + 0.5f) * Tile, layout != null ? layout.LevelOf(c) * UpperHeight : 0f, (c.y + 0.5f) * Tile));

        public bool WorldToCell(Vector3 world, out Vector2Int cell)
        {
            var l = transform.InverseTransformPoint(world);
            cell = new Vector2Int(Mathf.FloorToInt(l.x / Tile), Mathf.FloorToInt(l.z / Tile));
            return cell.x >= 0 && cell.y >= 0 && cell.x < Width && cell.y < Height;
        }

        public bool ScreenToCell(Camera cam, Vector2 screen, out Vector2Int cell)
        {
            cell = default;
            var ray = cam.ScreenPointToRay(screen);
            // Primero la plataforma elevada (si la hay): tiene prioridad sobre el suelo que tapa
            var upper = new Plane(transform.up, transform.position + transform.up * UpperHeight);
            if (layout != null && upper.Raycast(ray, out float du) && WorldToCell(ray.GetPoint(du), out var uc) && layout.LevelOf(uc) >= 1f)
            { cell = uc; return true; }
            var plane = new Plane(transform.up, transform.position);
            if (!plane.Raycast(ray, out float d)) return false;
            return WorldToCell(ray.GetPoint(d), out cell);
        }

        /// <summary>Raíz del jefe generado (null si el mapa no tiene 'K').</summary>
        public Transform BossRoot => transform.Find(BuiltName + "/Props/Boss");

        /// <summary>Animación de ataque del enemigo de la sala, si su modelo la tiene.</summary>
        public void PlayEnemyAttack()
        {
            var rig = BossRoot != null ? BossRoot.GetComponentInChildren<CreatureRig>() : null;
            if (rig != null) rig.Attack();
        }

        private static string ChestName(Vector2Int c) => $"Chest_{c.x}_{c.y}";

        /// <summary>Abre (en el dibujo) el cofre 'J' de una casilla.</summary>
        public void ShowChestOpen(Vector2Int cell)
        {
            var chest = transform.Find($"{BuiltName}/Props/{ChestName(cell)}");
            if (chest == null) return;
            var lid = chest.Find("Lid");
            lid.localPosition = new Vector3(0, 0.78f, -0.3f);
            lid.localRotation = Quaternion.Euler(-70, 0, 0);
            chest.Find("Lock").gameObject.SetActive(false);
        }

        public Vector3 Center => transform.TransformPoint(new Vector3(Width * Tile * 0.5f, 0, Height * Tile * 0.5f));
        public Vector2 SizeWorld => new Vector2(Width * Tile, Height * Tile);

        // ─────────────────────────── Resaltado ───────────────────────────

        private void CacheHighlights()
        {
            _hl.Clear();
            var root = transform.Find(BuiltName + "/Highlights");
            if (root == null) return;
            foreach (Transform t in root)
            {
                var p = t.name.Split('_');
                if (p.Length == 3 && int.TryParse(p[1], out int x) && int.TryParse(p[2], out int y))
                {
                    _hl[new Vector2Int(x, y)] = t.gameObject;
                    t.gameObject.SetActive(false);
                }
            }
            if (theme.highlight != null) _hlBase = theme.highlight.GetColor("_BaseColor");
        }

        public void Highlight(IEnumerable<Vector2Int> cells)
        {
            ClearHighlight();
            foreach (var c in cells)
                if (_hl.TryGetValue(c, out var go)) { go.SetActive(true); _active.Add(c); }
        }

        public bool IsHighlighted(Vector2Int c) => _active.Contains(c);

        public void ClearHighlight()
        {
            foreach (var c in _active) if (_hl.TryGetValue(c, out var go)) go.SetActive(false);
            _active.Clear();
        }

        private void Update()
        {
            if (_active.Count == 0 || theme.highlight == null) return;
            float k = 0.65f + Mathf.Sin(Time.time * 5f) * 0.35f;
            theme.highlight.SetColor("_BaseColor", _hlBase * k);
        }

        private void OnDisable()
        {
            if (theme != null && theme.highlight != null && _hlBase != default) theme.highlight.SetColor("_BaseColor", _hlBase);
        }

        // ─────────────────────────── Construcción ───────────────────────────

        [ContextMenu("Reconstruir tablero")]
        public void Rebuild()
        {
            var old = transform.Find(BuiltName);
            if (old != null)
            {
                old.name = "_Old";   // Destroy es diferido: que no se confunda con el nuevo
                if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject);
            }
            if (layout == null) layout = ScriptableObject.CreateInstance<DungeonLayout>();
            if (theme == null) theme = ScriptableObject.CreateInstance<DungeonTheme>();
            layout.Parse();
            theme.EnsureRuntimeMaterials();
            Build();
            CacheHighlights();
        }

        private void Build()
        {
            var rnd = new System.Random(decorationSeed);
            var root = Child(transform, BuiltName);
            var floorRoot = Child(root, "Floor");
            var wallRoot = Child(root, "Walls");
            var propRoot = Child(root, "Props");
            var lightRoot = Child(root, "Lights");
            var hlRoot = Child(root, "Highlights");
            var props = new DungeonProps(theme, propRoot, lightRoot, rnd);

            float T = Tile, H = theme.wallHeight, th = theme.floorThickness;

            // Zócalo bajo todo el tablero
            var plinth = Box(root, "Plinth", new Vector3(Width * T * 0.5f, -th - 0.6f, Height * T * 0.5f),
                             new Vector3(Width * T + 0.6f, 1.2f, Height * T + 0.6f), theme.wall);
            SetTiling(plinth, theme.wall, Width, 1);

            int torchCounter = 0;
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    var c = new Vector2Int(x, y);
                    char ch = layout.Get(c);
                    float lift = DungeonLayout.LevelOfChar(ch) >= 1f ? UpperHeight : 0f;
                    Vector3 p = new Vector3((x + 0.5f) * T, lift, (y + 0.5f) * T);
                    if (lift > 0f)   // bloque macizo bajo la plataforma
                        Box(wallRoot, $"Platform_{x}_{y}", new Vector3(p.x, lift * 0.5f - th * 0.5f, p.z), new Vector3(T, lift, T), theme.wall);

                    switch (ch)
                    {
                        case '#':
                            {
                                var w = Box(wallRoot, $"Wall_{x}_{y}", p + Vector3.up * (H * 0.5f - th * 0.5f), new Vector3(T, H + th, T), theme.wall);
                                var cap = Box(wallRoot, $"Cap_{x}_{y}", p + Vector3.up * (H + 0.06f - th * 0.5f), new Vector3(T * 1.04f, 0.14f, T * 1.04f), theme.wallTop);
                                // Antorchas y estandartes en las caras que dan a suelo transitable
                                foreach (var dir in new[] { Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up })
                                {
                                    var n = c + dir;
                                    if (DungeonLayout.IsDoorChar(layout.Get(n)) || layout.Get(n) == 'E') continue;   // ni en puertas ni junto al ascensor
                                    if (!layout.IsWalkable(n) && layout.Get(n) != 'F' && layout.Get(n) != 'C') continue;
                                    torchCounter++;
                                    var face = p + new Vector3(dir.x, 0, dir.y) * (T * 0.5f);
                                    var outward = new Vector3(dir.x, 0, dir.y);
                                    if (torchCounter % torchEvery == 0) props.Torch(face, outward, H);
                                    else if (torchCounter % torchEvery == 2 && rnd.NextDouble() < 0.5) props.Banner(face, outward, H, rnd.Next(3));
                                }
                                break;
                            }
                        case '_':
                            break;   // vacío: se deja sin muro para ver mejor el tablero
                        case '~':
                            props.WaterChannel(p, c, layout);
                            break;
                        case 'Z':
                            FloorSlab(floorRoot, x, y, new Vector3(p.x, 0, p.z), rnd);
                            props.Stairs(new Vector3(p.x, 0, p.z), c, layout, UpperHeight);
                            break;
                        case 'D':
                        case 'P':
                            FloorSlab(floorRoot, x, y, p, rnd);
                            props.Door(p, c, layout, H, ch == 'D');
                            break;
                        case '=':
                            {
                                bool overWater = layout.Get(c + Vector2Int.left) == '~' || layout.Get(c + Vector2Int.right) == '~'
                                              || layout.Get(c + Vector2Int.up) == '~' || layout.Get(c + Vector2Int.down) == '~';
                                if (overWater) props.WaterChannel(p, c, layout);
                                else FloorSlab(floorRoot, x, y, p, rnd);
                                props.Bridge(p, c, layout, overWater);
                                break;
                            }
                        default:
                            FloorSlab(floorRoot, x, y, p, rnd);
                            switch (ch)
                            {
                                case 'F': props.Brazier(p); break;
                                case 'C': props.Crates(p); break;
                                case 'R': props.RuneCircle(p); break;
                                case 'X': props.Crystal(p); break;
                                case 'T':
                                case 'Q': props.Chest(p); break;
                                case 'J': props.LootChest(p, ChestName(c)); break;
                                case 'L': props.StairMarker(p, theme.neonCyan, true); break;
                                case 'M': props.StairMarker(p, theme.neonCyan, false); break;
                                case '^': break;
                                case 'H': props.HealShrine(p); break;
                                case 'S': props.AlchemyTable(p); break;
                                case 'K':
                                    if (enemyModel == EnemyModel.Drones) props.Drones(p, bossColor);
                                    else if (enemyModel == EnemyModel.Creature && enemy != null) props.Creature(p, enemy, bossColor);
                                    else props.Boss(p, bossColor);
                                    break;
                                case 'E': props.Elevator(p, c, layout, H); break;
                                case 'A': props.StartMarker(p, theme.neonCyan); break;
                                case 'B': props.StartMarker(p, theme.neonPurple); break;
                                default:
                                    if (rnd.NextDouble() < 0.06) props.Grate(p);
                                    break;
                            }
                            break;
                    }

                    if (LayoutWalkable(ch))
                    {
                        var hl = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        hl.name = $"HL_{x}_{y}";
                        Strip(hl);
                        hl.transform.SetParent(hlRoot, false);
                        hl.transform.localPosition = p + Vector3.up * (ch == '=' ? 0.14f : 0.03f);
                        hl.transform.localRotation = Quaternion.Euler(90, 0, 0);
                        hl.transform.localScale = new Vector3(T * 0.94f, T * 0.94f, 1);
                        hl.GetComponent<Renderer>().sharedMaterial = theme.highlight;
                        hl.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        hl.SetActive(false);
                    }
                }
        }

        private static bool LayoutWalkable(char ch) => DungeonLayout.IsWalkableChar(ch);

        private void FloorSlab(Transform parent, int x, int y, Vector3 p, System.Random rnd)
        {
            float T = Tile, th = theme.floorThickness;
            var mat = ((x + y) % 2 == 0) ? theme.floor : theme.floorAlt;
            float jitter = (float)rnd.NextDouble() * 0.03f;
            Box(parent, $"Floor_{x}_{y}", p + Vector3.down * (th * 0.5f + jitter), new Vector3(T * 0.985f, th, T * 0.985f), mat);
        }

        // ─────────────────────────── Utilidades ───────────────────────────

        internal static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        internal static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Strip(go);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        internal static void Strip(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Destroy(col); else DestroyImmediate(col);
        }

        private static void SetTiling(GameObject go, Material mat, float x, float y)
        {
            // Los primitivos no repiten textura; para el zócalo basta con un MaterialPropertyBlock.
            var mpb = new MaterialPropertyBlock();
            mpb.SetVector("_BaseMap_ST", new Vector4(x, y, 0, 0));
            go.GetComponent<Renderer>().SetPropertyBlock(mpb);
        }
    }
}
