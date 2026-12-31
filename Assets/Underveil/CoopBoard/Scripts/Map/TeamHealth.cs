using System.Collections.Generic;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Vida de los personajes de este jugador entre combates cuando se juega sin sala (con sala se guarda en ella:
    /// vidas.{uid}). 0 = caído en el suelo; Full = todos sus PV. Se olvida al acabar la partida, como la bolsa.
    /// </summary>
    public static class TeamHealth
    {
        public const int Full = -1;
        private static readonly List<int> _hp = new List<int>();

        public static List<int> All => new List<int>(_hp);

        public static void Set(IReadOnlyDictionary<int, int> changes) => Apply(_hp, changes);

        internal static void Clear() => _hp.Clear();

        public static void Apply(List<int> list, IReadOnlyDictionary<int, int> changes)
        {
            foreach (var kv in changes)
            {
                while (list.Count <= kv.Key) list.Add(Full);
                list[kv.Key] = kv.Value;
            }
        }

        /// <summary>PV del personaje 'index' según la lista (null o sin dato = todos).</summary>
        public static int Of(IReadOnlyList<int> list, int index, int maxHp)
        {
            if (list == null || index >= list.Count || list[index] < 0) return maxHp;
            return list[index] > maxHp ? maxHp : list[index];
        }
    }
}
