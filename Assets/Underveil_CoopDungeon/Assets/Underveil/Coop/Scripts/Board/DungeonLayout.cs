using System.Collections.Generic;
using UnityEngine;

namespace Underveil.Coop
{
    /// <summary>
    /// Mapa lógico de la mazmorra en casillas (como un tablero).
    /// Cada carácter es una casilla. Fila 0 del texto = fila superior del tablero.
    ///   '#' muro (no transitable)
    ///   '.' suelo
    ///   'A' salida del jugador 1      'B' salida del jugador 2
    ///   'X' objetivo (cámara del cristal)
    ///   'T' tesoro    'H' curación    'S' tienda/descanso
    /// Edita el texto para ajustarlo al arte de fondo.
    /// </summary>
    [CreateAssetMenu(menuName = "Underveil/Coop/Dungeon Layout", fileName = "DungeonLayout")]
    public class DungeonLayout : ScriptableObject
    {
        [TextArea(14, 30)]
        public string map =
            "################\n" +
            "#..#...##...#.X#\n" +
            "#..#.#.##.#.#..#\n" +
            "#....#....#....#\n" +
            "#T.#.##..##.#.S#\n" +
            "#..#..#..#..#..#\n" +
            "##.##.#..#.##.##\n" +
            "#.....#..#....H#\n" +
            "#.##.##..##.##.#\n" +
            "#..#...##...#..#\n" +
            "#.....A..B.....#\n" +
            "################";

        private char[,] _cells;   // [x,y] con y=0 abajo
        public int Width { get; private set; }
        public int Height { get; private set; }

        public void Parse()
        {
            var rows = map.Replace("\r", "").Split('\n');
            var clean = new List<string>();
            foreach (var r in rows) if (!string.IsNullOrWhiteSpace(r)) clean.Add(r.TrimEnd());

            Height = clean.Count;
            Width = 0;
            foreach (var r in clean) Width = Mathf.Max(Width, r.Length);

            _cells = new char[Width, Height];
            for (int row = 0; row < Height; row++)
            {
                int y = Height - 1 - row;
                for (int x = 0; x < Width; x++)
                    _cells[x, y] = x < clean[row].Length ? clean[row][x] : '#';
            }
        }

        public char Get(Vector2Int c)
        {
            if (_cells == null) Parse();
            if (c.x < 0 || c.y < 0 || c.x >= Width || c.y >= Height) return '#';
            return _cells[c.x, c.y];
        }

        public bool IsWalkable(Vector2Int c) => Get(c) != '#';

        public Vector2Int FindFirst(char ch, Vector2Int fallback)
        {
            if (_cells == null) Parse();
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    if (_cells[x, y] == ch) return new Vector2Int(x, y);
            return fallback;
        }

        private static readonly Vector2Int[] Dirs =
            { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        /// <summary>
        /// Casillas alcanzables con hasta 'steps' pasos ortogonales (BFS).
        /// Si exact = true, solo las que están exactamente a 'steps' pasos.
        /// Las casillas destino quedan en LastTargets; devuelve el mapa de previas para el camino.
        /// </summary>
        public Dictionary<Vector2Int, Vector2Int> Reachable(Vector2Int from, int steps, bool exact,
                                                            out Dictionary<Vector2Int, int> distance)
        {
            var prev = new Dictionary<Vector2Int, Vector2Int>();
            distance = new Dictionary<Vector2Int, int> { [from] = 0 };
            var q = new Queue<Vector2Int>();
            q.Enqueue(from);

            while (q.Count > 0)
            {
                var c = q.Dequeue();
                int d = distance[c];
                if (d >= steps) continue;
                foreach (var dir in Dirs)
                {
                    var n = c + dir;
                    if (!IsWalkable(n) || distance.ContainsKey(n)) continue;
                    distance[n] = d + 1;
                    prev[n] = c;
                    q.Enqueue(n);
                }
            }

            _lastTargets = new HashSet<Vector2Int>();
            foreach (var kv in distance)
                if (kv.Key != from && (!exact || kv.Value == steps)) _lastTargets.Add(kv.Key);
            return prev;   // mapa casilla -> casilla previa (para BuildPath)
        }

        private HashSet<Vector2Int> _lastTargets = new HashSet<Vector2Int>();
        public IReadOnlyCollection<Vector2Int> LastTargets => _lastTargets;

        public static List<Vector2Int> BuildPath(Dictionary<Vector2Int, Vector2Int> prev, Vector2Int from, Vector2Int to)
        {
            var path = new List<Vector2Int>();
            var c = to;
            int guard = 0;
            while (c != from && guard++ < 512)
            {
                path.Add(c);
                if (!prev.TryGetValue(c, out c)) break;
            }
            path.Reverse();
            return path;
        }
    }
}
