using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>Escribe en el suelo de una sala trampa lo que hay en cada casilla, y dibuja las explosiones.</summary>
    public class TrapFloor : MonoBehaviour
    {
        private const float BlastSeconds = 0.7f;
        private static readonly Color Safe = new Color(0.3f, 1f, 0.45f), Mid = new Color(1f, 0.8f, 0.2f), Danger = new Color(1f, 0.2f, 0.2f),
                                      Unknown = new Color(0.65f, 0.7f, 0.8f);

        private DungeonBoard3D _board;
        private RoomTrap _trap;
        private Transform _root;
        private readonly Dictionary<Vector2Int, Tile> _tiles = new Dictionary<Vector2Int, Tile>();
        private Material _text, _blast, _glow;
        private MaterialPropertyBlock _block;

        /// <summary>Lo que se dibuja en una casilla: el texto y el resplandor del suelo.</summary>
        private class Tile
        {
            public TextMeshPro label;
            public Renderer glow;
        }
        private int _round = -1;

        public void Init(DungeonBoard3D board, RoomTrap trap)
        {
            _board = board;
            _trap = trap;
            _root = new GameObject("TrapFloor").transform;
            _root.SetParent(transform, false);
        }

        /// <summary>Pone lo que toca en una ronda.</summary>
        public void Show(int round)
        {
            if (round == _round) return;
            _round = round;
            Refresh();
        }

        /// <summary>Vuelve a escribir lo de la ronda actual (se ha descubierto una casilla, por ejemplo).</summary>
        public void Refresh()
        {
            if (_round < 0) return;
            var marks = _trap.Marks(_round);
            foreach (var old in _tiles)
            {
                if (marks.ContainsKey(old.Key)) continue;
                old.Value.label.text = "";
                old.Value.glow.enabled = false;
            }
            foreach (var mark in marks)
            {
                if (!_tiles.TryGetValue(mark.Key, out var tile)) _tiles[mark.Key] = tile = NewTile(mark.Key);
                float k = mark.Value.danger;
                var color = k < 0f ? Unknown : k < 0.5f ? Color.Lerp(Safe, Mid, k * 2f) : Color.Lerp(Mid, Danger, k * 2f - 1f);
                tile.label.text = mark.Value.text;
                tile.label.color = color;
                tile.glow.enabled = true;
                _block.SetColor("_BaseColor", color * (k < 0f ? 0.12f : 0.35f));
                tile.glow.SetPropertyBlock(_block);
            }
        }

        private Tile NewTile(Vector2Int cell)
        {
            if (_block == null) _block = new MaterialPropertyBlock();
            if (_glow == null) _glow = new Material(_board.theme.highlight);   // el mismo brillo de las casillas verdes
            var glow = NewQuad("Glow", cell, 0.02f, _board.Tile * 0.9f, _glow);
            glow.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            return new Tile { label = NewLabel(cell), glow = glow };
        }

        private Renderer NewQuad(string name, Vector2Int cell, float height, float size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_root, false);
            go.transform.position = _board.CellToWorld(cell) + Vector3.up * height;
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        private TextMeshPro NewLabel(Vector2Int cell)
        {
            var label = new GameObject($"Trap_{cell.x}_{cell.y}").AddComponent<TextMeshPro>();
            label.transform.SetParent(_root, false);
            // Tumbado y en la parte de la casilla que da a la cámara: así no lo tapa quien esté encima
            label.transform.position = _board.CellToWorld(cell) + new Vector3(0f, 0.06f, -_board.Tile * 0.24f);
            label.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            label.rectTransform.sizeDelta = new Vector2(_board.Tile, _board.Tile * 0.5f);
            label.fontSize = 7f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            if (_text == null)
            {
                _text = label.fontMaterial;   // copia propia, compartida por todas las casillas
                _text.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 20;   // sobre el resaltado verde
            }
            label.fontSharedMaterial = _text;
            return label;
        }

        public void Explode(IReadOnlyCollection<Vector2Int> cells)
        {
            if (cells.Count > 0) StartCoroutine(Blast(cells));
        }

        private IEnumerator Blast(IReadOnlyCollection<Vector2Int> cells)
        {
            var hot = _trap.BlastColor * 4f;
            if (_blast == null) _blast = DungeonMaterials.Decal(null, hot);
            var balls = new List<Transform>();
            foreach (var c in cells)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "Blast";
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(_root, false);
                go.transform.position = _board.CellToWorld(c) + Vector3.up * 0.2f;
                go.transform.localScale = Vector3.zero;
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = _blast;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                balls.Add(go.transform);
            }
            for (float t = 0f; t < 1f; t += Time.deltaTime / BlastSeconds)
            {
                float size = _board.Tile * 0.95f * (1f - (1f - t) * (1f - t));
                foreach (var b in balls) b.localScale = Vector3.one * size;
                _blast.SetColor("_BaseColor", hot * (1f - t));
                yield return null;
            }
            foreach (var b in balls) Destroy(b.gameObject);
        }

        private void OnDestroy()
        {
            if (_text != null) Destroy(_text);
            if (_blast != null) Destroy(_blast);
            if (_glow != null) Destroy(_glow);
        }
    }
}
