using System;
using System.Collections.Generic;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Bolsa de este jugador en la partida: lo que ha sacado de los cofres (id de ChestLoot → cantidad), sin las
    /// llaves, que son comunes. La ropa, las armas y las reliquias se guardan además en su inventario al encontrarlas.
    ///
    /// Red: quien lleve la partida guarda Items en cada OnChanged y llama a Load al reconectar.
    /// </summary>
    public static class LootBag
    {
        private static readonly Dictionary<string, int> _items = new Dictionary<string, int>();

        public static event Action OnChanged;
        public static IReadOnlyDictionary<string, int> Items => _items;

        public static int Count(string id) => _items.TryGetValue(id, out int n) ? n : 0;

        public static void Add(ChestItem item)
        {
            _items[item.id] = Count(item.id) + 1;
            OnChanged?.Invoke();
        }

        /// <summary>Gasta un consumible. Devuelve false si no queda ninguno.</summary>
        public static bool Use(string id)
        {
            int n = Count(id);
            var item = ChestLoot.Find(id);
            if (n == 0 || item == null || item.kind != LootKind.Consumable) return false;
            if (n == 1) _items.Remove(id); else _items[id] = n - 1;
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>Sustituye la bolsa por la guardada en la partida.</summary>
        public static void Load(IDictionary<string, int> items)
        {
            _items.Clear();
            if (items != null)
                foreach (var kv in items)
                    if (kv.Value > 0 && ChestLoot.Find(kv.Key) != null) _items[kv.Key] = kv.Value;
            OnChanged?.Invoke();
        }

        internal static void Clear()
        {
            if (_items.Count == 0) return;
            _items.Clear();
            OnChanged?.Invoke();
        }

        internal static void ResetStatics()
        {
            OnChanged = null;
            _items.Clear();
        }
    }
}
