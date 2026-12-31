using System.Collections.Generic;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Reglas de la mezcla química: 6 tubos de 4 partes, 4 llenos con 4 colores mezclados y 2 vacíos. Se vierte sobre
    /// el mismo color o en un tubo vacío, y pasa junto todo lo que haya de ese color arriba y quepa.
    /// Se resuelve cuando cada color está entero en un tubo.
    /// </summary>
    public class ChemistryMix
    {
        public const int Tubes = 6, Capacity = 4, Colors = 4;

        // Cada tubo es un texto con sus colores ('a' a 'd') de abajo arriba
        private readonly string[] _start;
        private string[] _tubes;
        private readonly Stack<string[]> _undo = new Stack<string[]>();

        /// <summary>Con la misma semilla sale siempre la misma mezcla, y siempre tiene solución.</summary>
        public ChemistryMix(uint seed)
        {
            var rng = new DungeonPlanner.Rng(seed);
            do _start = Shuffle(ref rng); while (!GoodStart(_start) || !CanSolve(_start));
            _tubes = (string[])_start.Clone();
        }

        public int Count(int tube) => _tubes[tube].Length;
        /// <summary>Color (0 a 3) de una parte del tubo, contando desde abajo.</summary>
        public int ColorAt(int tube, int part) => _tubes[tube][part] - 'a';

        public bool CanUndo => _undo.Count > 0;
        public bool Solved => IsSolved(_tubes);

        /// <summary>Vierte un tubo en otro. Devuelve cuántas partes han pasado (0 = no se puede).</summary>
        public int Pour(int from, int to)
        {
            int n = Amount(_tubes, from, to);
            if (n == 0) return 0;
            _undo.Push(_tubes);
            _tubes = Poured(_tubes, from, to, n);
            return n;
        }

        public void Undo() { if (CanUndo) _tubes = _undo.Pop(); }

        /// <summary>Vuelve a la mezcla del principio.</summary>
        public void Reset()
        {
            _undo.Clear();
            _tubes = (string[])_start.Clone();
        }

        // ───────────── Reglas ─────────────

        private static int Amount(string[] tubes, int from, int to)
        {
            string a = tubes[from], b = tubes[to];
            if (from == to || a.Length == 0 || b.Length == Capacity) return 0;
            char color = a[a.Length - 1];
            if (b.Length > 0 && b[b.Length - 1] != color) return 0;
            int n = 0;
            while (n < a.Length && a[a.Length - 1 - n] == color) n++;
            return System.Math.Min(n, Capacity - b.Length);
        }

        private static string[] Poured(string[] tubes, int from, int to, int n)
        {
            var next = (string[])tubes.Clone();
            next[to] += next[from].Substring(next[from].Length - n);
            next[from] = next[from].Substring(0, next[from].Length - n);
            return next;
        }

        private static bool OneColor(string tube) => tube.Length == 0 || tube.Trim(tube[0]).Length == 0;

        private static bool IsSolved(string[] tubes)
        {
            foreach (var t in tubes) if (t.Length % Capacity != 0 || !OneColor(t)) return false;
            return true;
        }

        // ───────────── Mezcla inicial ─────────────

        private static string[] Shuffle(ref DungeonPlanner.Rng rng)
        {
            var parts = new char[Colors * Capacity];
            for (int i = 0; i < parts.Length; i++) parts[i] = (char)('a' + i % Colors);
            for (int i = parts.Length - 1; i > 0; i--)
            {
                int j = rng.Range(i + 1);
                (parts[i], parts[j]) = (parts[j], parts[i]);
            }
            var tubes = new string[Tubes];
            for (int t = 0; t < Tubes; t++) tubes[t] = t < Colors ? new string(parts, t * Capacity, Capacity) : "";
            return tubes;
        }

        /// <summary>Bien mezclada: ningún tubo empieza con tres partes seguidas del mismo color.</summary>
        private static bool GoodStart(string[] tubes)
        {
            foreach (var t in tubes)
                for (int i = 2; i < t.Length; i++)
                    if (t[i] == t[i - 1] && t[i] == t[i - 2]) return false;
            return true;
        }

        /// <summary>Busca una solución probando los vertidos posibles, sin repetir estados.</summary>
        private static bool CanSolve(string[] start)
        {
            var seen = new HashSet<string>();
            var pending = new Stack<string[]>();
            pending.Push(start);
            while (pending.Count > 0)
            {
                var tubes = pending.Pop();
                if (IsSolved(tubes)) return true;
                var sorted = (string[])tubes.Clone();   // da igual en qué tubo esté cada cosa
                System.Array.Sort(sorted, string.CompareOrdinal);
                if (!seen.Add(string.Join("|", sorted))) continue;
                for (int from = 0; from < Tubes; from++)
                    for (int to = 0; to < Tubes; to++)
                    {
                        int n = Amount(tubes, from, to);
                        if (n > 0) pending.Push(Poured(tubes, from, to, n));
                    }
            }
            return false;
        }
    }
}
