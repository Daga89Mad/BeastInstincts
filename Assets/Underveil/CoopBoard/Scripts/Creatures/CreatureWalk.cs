using System.Collections.Generic;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Por qué casillas pasean las criaturas de una sala en cada ronda.
    ///
    /// Todo sale de la semilla de la partida y del número de ronda, así que los dos móviles ven a cada criatura en la
    /// misma casilla sin enviar nada, y quien entra más tarde en la sala la encuentra donde debe estar. Por eso no
    /// depende de dónde están los jugadores ni de qué criaturas se han vencido.
    ///
    /// Cada criatura elige un punto de la sala, va hacia él una casilla por ronda y, al llegar, elige otro.
    /// No pisa puertas, ascensor ni escaleras, y dos criaturas nunca comparten casilla.
    /// </summary>
    public class CreatureWalk
    {
        private static readonly Vector2Int[] Dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        private readonly List<Vector2Int> _zone = new List<Vector2Int>();
        private readonly HashSet<Vector2Int> _inZone;
        private readonly List<Vector2Int[]> _rounds = new List<Vector2Int[]>();   // [ronda - 1][criatura]
        private readonly Vector2Int[] _goals;
        private DungeonPlanner.Rng _rng;

        public CreatureWalk(DungeonPlan plan, string scene, DungeonLayout layout)
        {
            _rng = new DungeonPlanner.Rng(plan.seed ^ DungeonPlanner.Hash(scene + "/paseo"));
            var start = layout.FindFirst('A', new Vector2Int(1, 1));
            var reach = layout.Reachable(start, layout.Width * layout.Height, false);
            // Siempre en el mismo orden: el de las casillas, no el del diccionario
            for (int y = 0; y < layout.Height; y++)
                for (int x = 0; x < layout.Width; x++)
                {
                    var c = new Vector2Int(x, y);
                    if ((c == start || reach.ContainsKey(c)) && CanWander(layout.Get(c))) _zone.Add(c);
                }
            _inZone = new HashSet<Vector2Int>(_zone);

            // Empiezan lejos de donde aparecen los jugadores y separadas entre sí
            var avoid = new List<Vector2Int>();
            foreach (char ch in "ABDE") avoid.AddRange(layout.FindAll(ch));
            int count = plan.creatures.FindAll(c => c.scene == scene).Count;
            var first = new Vector2Int[count];
            _goals = new Vector2Int[count];
            for (int i = 0; i < count; i++)
            {
                var options = new List<Vector2Int>();
                for (int distance = 4; options.Count == 0 && distance >= 0; distance--)
                    foreach (var c in _zone)
                        if (Nearest(c, avoid) >= distance) options.Add(c);
                first[i] = options[_rng.Range(options.Count)];
                avoid.Add(first[i]);
                _goals[i] = first[i];
            }
            _rounds.Add(first);
        }

        private static bool CanWander(char ch) => ch != 'D' && ch != 'E' && ch != 'L' && ch != 'M';

        /// <summary>¿Puede pisar una criatura esta casilla?</summary>
        public bool Contains(Vector2Int cell) => _inZone.Contains(cell);

        /// <summary>Casilla de la criatura 'index' de la sala en una ronda (la primera es la 1).</summary>
        public Vector2Int CellAt(int index, int round)
        {
            while (_rounds.Count < round) Step();
            return _rounds[Mathf.Max(0, round - 1)][index];
        }

        private void Step()
        {
            var now = (Vector2Int[])_rounds[_rounds.Count - 1].Clone();
            for (int i = 0; i < now.Length; i++)
            {
                if (now[i] == _goals[i]) _goals[i] = _zone[_rng.Range(_zone.Count)];
                var next = Towards(now[i], _goals[i]);
                if (System.Array.IndexOf(now, next) >= 0) { _goals[i] = _zone[_rng.Range(_zone.Count)]; continue; }   // ocupada: espera y cambia de rumbo
                now[i] = next;
            }
            _rounds.Add(now);
        }

        /// <summary>Primer paso del camino más corto entre dos casillas de la zona.</summary>
        private Vector2Int Towards(Vector2Int from, Vector2Int goal)
        {
            if (from == goal) return from;
            // Se busca desde el destino: la primera vecina de 'from' que se alcanza es el siguiente paso
            var seen = new HashSet<Vector2Int> { goal };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(goal);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (var d in Dirs)
                {
                    var n = c + d;
                    if (n == from) return c;
                    if (_inZone.Contains(n) && seen.Add(n)) queue.Enqueue(n);
                }
            }
            return from;
        }

        private static int Nearest(Vector2Int c, List<Vector2Int> cells)
        {
            int best = int.MaxValue;
            foreach (var o in cells) best = Mathf.Min(best, Distance(c, o));
            return best;
        }

        public static int Distance(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);

        /// <summary>
        /// ¿A qué criatura de la sala se encuentra el equipo? Cuenta la misma casilla o una contigua (no en diagonal).
        /// Primero la que comparte casilla. 'alive' dice si la criatura sigue en pie. Devuelve su índice o -1.
        /// </summary>
        public int Encounter(int round, IReadOnlyList<Vector2Int> team, System.Func<int, bool> alive, out Vector2Int player)
        {
            player = default;
            int found = -1, best = 2;
            for (int i = 0; i < _goals.Length; i++)
            {
                if (!alive(i)) continue;
                foreach (var c in team)
                {
                    int d = Distance(CellAt(i, round), c);
                    if (d < best) { best = d; found = i; player = c; }
                }
            }
            return found;
        }

        /// <summary>Casilla a la que retrocede una criatura que coincide con un jugador: por donde vino, o cualquier otra libre.</summary>
        public Vector2Int StepBack(int index, int round, IReadOnlyList<Vector2Int> team, System.Func<int, bool> alive)
        {
            var at = CellAt(index, round);
            var options = new List<Vector2Int> { CellAt(index, Mathf.Max(1, round - 1)) };
            foreach (var d in Dirs) options.Add(at + d);
            foreach (var c in options)
            {
                if (c == at || !_inZone.Contains(c)) continue;
                bool free = true;
                foreach (var t in team) if (t == c) free = false;
                for (int i = 0; i < _goals.Length; i++) if (i != index && alive(i) && CellAt(i, round) == c) free = false;
                if (free) return c;
            }
            return at;   // rodeada: se queda donde está
        }
    }
}
