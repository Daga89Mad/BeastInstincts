using System.Collections.Generic;
using UnityEngine;

namespace Underveil.Coop
{
    /// <summary>
    /// Dibuja el tablero de casillas sobre el arte de la mazmorra y gestiona el resaltado verde.
    /// Cada casilla mide 'tileSize' unidades. El origen (0,0) es la esquina inferior izquierda.
    /// </summary>
    public class DungeonBoard : MonoBehaviour
    {
        [Header("Datos")]
        public DungeonLayout layout;

        [Header("Visual")]
        public SpriteRenderer background;          // arte de la mazmorra (opcional)
        public float tileSize = 1f;
        public bool showGrid = true;
        public Color gridColor = new Color(1f, 1f, 1f, 0.06f);
        public Color highlightColor = new Color(0.2f, 1f, 0.35f, 0.45f);
        public Color highlightPulseColor = new Color(0.45f, 1f, 0.55f, 0.75f);

        private SpriteRenderer[,] _tiles;
        private readonly HashSet<Vector2Int> _highlighted = new HashSet<Vector2Int>();
        private static Sprite _white;

        public int Width => layout.Width;
        public int Height => layout.Height;

        private void Awake()
        {
            if (layout == null) layout = ScriptableObject.CreateInstance<DungeonLayout>();
            layout.Parse();
            Build();
        }

        public static Sprite WhiteSprite
        {
            get
            {
                if (_white != null) return _white;
                var tex = new Texture2D(8, 8) { filterMode = FilterMode.Point };
                var px = new Color[64];
                for (int i = 0; i < 64; i++)
                {
                    int x = i % 8, y = i / 8;
                    bool border = x == 0 || y == 0 || x == 7 || y == 7;
                    px[i] = border ? new Color(1, 1, 1, 0.55f) : Color.white;
                }
                tex.SetPixels(px);
                tex.Apply();
                _white = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 8);
                return _white;
            }
        }

        private void Build()
        {
            _tiles = new SpriteRenderer[Width, Height];
            var root = new GameObject("Tiles").transform;
            root.SetParent(transform, false);

            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                {
                    var c = new Vector2Int(x, y);
                    if (!layout.IsWalkable(c)) continue;
                    var go = new GameObject($"Tile_{x}_{y}");
                    go.transform.SetParent(root, false);
                    go.transform.localPosition = CellToLocal(c);
                    go.transform.localScale = Vector3.one * tileSize * 0.96f;
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = WhiteSprite;
                    sr.sortingOrder = 1;
                    sr.color = showGrid ? gridColor : Color.clear;
                    _tiles[x, y] = sr;
                }

            FitBackground();
        }

        private void FitBackground()
        {
            if (background == null || background.sprite == null) return;
            var size = background.sprite.bounds.size;
            background.transform.localPosition = new Vector3(Width * tileSize * 0.5f, Height * tileSize * 0.5f, 1f);
            background.transform.localScale = new Vector3(Width * tileSize / size.x, Height * tileSize / size.y, 1f);
            background.sortingOrder = 0;
        }

        public Vector3 CellToLocal(Vector2Int c) =>
            new Vector3((c.x + 0.5f) * tileSize, (c.y + 0.5f) * tileSize, 0f);

        public Vector3 CellToWorld(Vector2Int c) => transform.TransformPoint(CellToLocal(c));

        public bool WorldToCell(Vector3 world, out Vector2Int cell)
        {
            var l = transform.InverseTransformPoint(world);
            cell = new Vector2Int(Mathf.FloorToInt(l.x / tileSize), Mathf.FloorToInt(l.y / tileSize));
            return cell.x >= 0 && cell.y >= 0 && cell.x < Width && cell.y < Height;
        }

        public Vector3 Center => transform.TransformPoint(new Vector3(Width * tileSize * 0.5f, Height * tileSize * 0.5f, 0));

        public void Highlight(IEnumerable<Vector2Int> cells)
        {
            ClearHighlight();
            foreach (var c in cells)
                if (_tiles[c.x, c.y] != null) _highlighted.Add(c);
        }

        public bool IsHighlighted(Vector2Int c) => _highlighted.Contains(c);

        public void ClearHighlight()
        {
            foreach (var c in _highlighted)
                if (_tiles[c.x, c.y] != null) _tiles[c.x, c.y].color = showGrid ? gridColor : Color.clear;
            _highlighted.Clear();
        }

        private void Update()
        {
            if (_highlighted.Count == 0) return;
            float t = (Mathf.Sin(Time.time * 4f) + 1f) * 0.5f;
            var col = Color.Lerp(highlightColor, highlightPulseColor, t);
            foreach (var c in _highlighted) _tiles[c.x, c.y].color = col;
        }
    }
}
