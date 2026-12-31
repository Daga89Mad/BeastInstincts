using System.Collections.Generic;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Mapa lógico de la mazmorra (tablero por casillas). Fila 0 del texto = fondo del tablero (lejos de la cámara).
    ///
    ///  Transitables:                         No transitables:
    ///   '.' suelo de piedra                    '#' muro
    ///   '=' puente / umbral                    '~' canal de agua verde
    ///   'A' salida jugador 1                   'F' brasero
    ///   'B' salida jugador 2                   'C' cajas y barriles
    ///   'R' centro del círculo rúnico (neón)   '_' vacío (sin muro, para ver mejor el tablero)
    ///   'X' cámara del cristal (objetivo)      'P' puerta futurista sellada
    ///   'T' cofre del tesoro                   'K' jefe
    ///   'H' fuente de curación
    ///   'S' laboratorio / tienda
    ///   'D' puerta futurista (a dónde lleva: DungeonWorld)
    ///   '^' suelo de la plataforma elevada        'Z' tramo de escaleras (se cruza con Subir/Bajar)
    ///   'Q' cofre sobre la plataforma            'J' cofre que se abre desde una casilla contigua (los coloca DungeonPlanner)
    ///   'L' pie de las escaleras (abajo)
    ///   'M' rellano de las escaleras (arriba)      'N' criatura dormida de una sala trampa (TrapSleeper; la coloca DungeonPlanner)
    ///   'E' ascensor cilíndrico (se elige planta desde el panel)
    /// </summary>
    [CreateAssetMenu(menuName = "Underveil/Coop Board/Dungeon Layout", fileName = "DungeonLayout")]
    public class DungeonLayout : ScriptableObject
    {
        /// <summary>Mazmorra principal: tres puertas (arriba, izquierda y derecha) que llevan a la sala del jefe; fila inferior sin muro.</summary>
        public const string MainMap =
            "#########D########\n" +
            "#S..#..C..#~~#..X#\n" +
            "#...#.....#~~=...#\n" +
            "##.####=..#~~#.###\n" +
            "#T..F...R...F#.H.#\n" +
            "#...#.......#....#\n" +
            "##=##~~...~~##.#C#\n" +
            "#...#~~.=.~~#....D\n" +
            "#...#.......#.##.#\n" +
            "D.C.=...F...=....#\n" +
            "#...####.####.T..#\n" +
            "#~~.....A.B......#\n" +
            "#________________#";

        /// <summary>Sala del jefe: pequeña, sin movimiento; el jefe en el centro y los jugadores delante.</summary>
        public const string BossRoomMap =
            "#######\n" +
            "#F...F#\n" +
            "#.....#\n" +
            "#..K..#\n" +
            "#.A.B.#\n" +
            "#F...F#\n" +
            "#_____#";

        /// <summary>Sala alargada (rectangular). Su puerta de abajo vuelve a la sala inicial.</summary>
        public const string RectRoomMap =
            "################\n" +
            "#F....C..C....F#\n" +
            "#..~~~....~~~..#\n" +
            "#T.~~~.R..~~~.H#\n" +
            "#..............#\n" +
            "#F.....AB.....F#\n" +
            "#______D_______#";

        /// <summary>Sala del ascensor (planta 0): ascensor cilíndrico al fondo. Su puerta izquierda vuelve a la sala inicial.</summary>
        public const string StairsRoomMap =
            "###########\n" +
            "#F...E...F#\n" +
            "#.........#\n" +
            "#C.......C#\n" +
            "#.~~...~~.#\n" +
            "#.~~...~~.#\n" +
            "D.........#\n" +
            "#.........#\n" +
            "#.H.....T.#\n" +
            "#F..A.B..F#\n" +
            "#_________#";

        /// <summary>Planta −1: como la sala del ascensor con otra distribución. Solo se llega en ascensor.</summary>
        public const string LowerRoomMap =
            "###########\n" +
            "#T..FEF..T#\n" +
            "#.........#\n" +
            "#.~~...~~.#\n" +
            "#.~~.R.~~.#\n" +
            "#.........#\n" +
            "#C..#.#..C#\n" +
            "#...#.#...#\n" +
            "#.H.....H.#\n" +
            "#F..A.B..F#\n" +
            "#_________#";

        /// <summary>Planta +1: del tamaño de la sala inicial, otro aspecto; puerta izquierda → jefe azul, derecha → sala alargada superior.</summary>
        public const string Floor1RoomMap =
            "##################\n" +
            "#T..#..FEF..#...T#\n" +
            "#...#.......#....#\n" +
            "#.###~~...~~###..#\n" +
            "#...#~~.R.~~#..H.#\n" +
            "#C..=.......=....#\n" +
            "D...#.......#..C.D\n" +
            "##.####...####.###\n" +
            "#S..F...C...F..X.#\n" +
            "#...~~~.....~~~..#\n" +
            "#...~~~.....~~~..#\n" +
            "#T......A.B.....T#\n" +
            "#________________#";

        /// <summary>Planta +2: como la sala alargada, con ascensor al fondo; puerta de abajo → planta +1, izquierda → jefe verde.</summary>
        public const string UpperRectRoomMap =
            "################\n" +
            "#F....C..C....F#\n" +
            "#..~~~....~~~..#\n" +
            "D..~~~.R..~~~.E#\n" +
            "#..............#\n" +
            "#F.....AB.....F#\n" +
            "#______D_______#";

        /// <summary>Sala trampa: despejada, para elegir casilla. Las puertas y los cofres los coloca DungeonPlanner.</summary>
        public const string TrapRoomMap =
            "#############\n" +
            "#F.........F#\n" +
            "#...........#\n" +
            "#..C.....C..#\n" +
            "#...........#\n" +
            "#..C.....C..#\n" +
            "#...........#\n" +
            "#F...A.B...F#\n" +
            "#___________#";

        [TextArea(14, 30)]
        public string map = MainMap;

        private char[,] _cells;   // [x,y]; y = 0 es la fila más cercana a la cámara
        public int Width { get; private set; }
        public int Height { get; private set; }

        private static readonly Vector2Int[] Dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        private HashSet<Vector2Int> _lastTargets = new HashSet<Vector2Int>();
        public IReadOnlyCollection<Vector2Int> LastTargets => _lastTargets;

        public void Parse()
        {
            var clean = new List<string>();
            foreach (var r in map.Replace("\r", "").Split('\n'))
                if (!string.IsNullOrWhiteSpace(r)) clean.Add(r.TrimEnd());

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

        private void EnsureParsed() { if (_cells == null) Parse(); }

        public char Get(Vector2Int c)
        {
            EnsureParsed();
            if (c.x < 0 || c.y < 0 || c.x >= Width || c.y >= Height) return '#';
            return _cells[c.x, c.y];
        }

        public static bool IsWalkableChar(char ch) =>
            ch != '#' && ch != '~' && ch != 'F' && ch != 'C' && ch != '_' && ch != 'P' && ch != 'K' && ch != 'Z' && ch != 'J' && ch != 'N';

        /// <summary>Nivel de altura de una casilla: 0 suelo, 1 plataforma elevada. El tramo 'Z' está a medias.</summary>
        public static float LevelOfChar(char ch) => ch == '^' || ch == 'M' || ch == 'Q' ? 1f : ch == 'Z' ? 0.5f : 0f;

        public float LevelOf(Vector2Int c) => LevelOfChar(Get(c));

        /// <summary>¿Dos mapas en texto tienen el mismo ancho y alto?</summary>
        public static bool SameSize(string a, string b)
        {
            Size(a, out int wa, out int ha); Size(b, out int wb, out int hb);
            return wa == wb && ha == hb;
        }

        private static void Size(string m, out int w, out int h)
        {
            w = h = 0;
            foreach (var r in (m ?? "").Replace("\r", "").Split('\n'))
                if (!string.IsNullOrWhiteSpace(r)) { h++; w = Mathf.Max(w, r.TrimEnd().Length); }
        }

        public static bool IsDoorChar(char ch) => ch == 'D' || ch == 'P';

        public bool IsWalkable(Vector2Int c) => IsWalkableChar(Get(c));

        public Vector2Int FindFirst(char ch, Vector2Int fallback)
        {
            EnsureParsed();
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    if (_cells[x, y] == ch) return new Vector2Int(x, y);
            return fallback;
        }

        public List<Vector2Int> FindAll(char ch)
        {
            EnsureParsed();
            var list = new List<Vector2Int>();
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    if (_cells[x, y] == ch) list.Add(new Vector2Int(x, y));
            return list;
        }

        /// <summary>
        /// BFS de hasta 'steps' pasos ortogonales. Los destinos quedan en LastTargets
        /// (todos hasta 'steps', o solo los exactos si exact = true).
        /// Devuelve el mapa casilla → casilla previa para reconstruir el camino con BuildPath.
        /// </summary>
        public Dictionary<Vector2Int, Vector2Int> Reachable(Vector2Int from, int steps, bool exact)
        {
            var prev = new Dictionary<Vector2Int, Vector2Int>();
            var dist = new Dictionary<Vector2Int, int> { [from] = 0 };
            var q = new Queue<Vector2Int>();
            q.Enqueue(from);

            while (q.Count > 0)
            {
                var c = q.Dequeue();
                int d = dist[c];
                if (d >= steps) continue;
                foreach (var dir in Dirs)
                {
                    var n = c + dir;
                    if (!IsWalkable(n) || dist.ContainsKey(n)) continue;
                    if (LevelOf(n) != LevelOf(c)) continue;   // entre niveles solo por las escaleras
                    dist[n] = d + 1;
                    prev[n] = c;
                    q.Enqueue(n);
                }
            }

            _lastTargets = new HashSet<Vector2Int>();
            foreach (var kv in dist)
                if (kv.Key != from && (!exact || kv.Value == steps)) _lastTargets.Add(kv.Key);
            return prev;
        }

        public static List<Vector2Int> BuildPath(Dictionary<Vector2Int, Vector2Int> prev, Vector2Int from, Vector2Int to)
        {
            var path = new List<Vector2Int>();
            var c = to;
            int guard = 0;
            while (c != from && guard++ < 1024)
            {
                path.Add(c);
                if (!prev.TryGetValue(c, out c)) break;
            }
            path.Reverse();
            return path;
        }
    }
}
