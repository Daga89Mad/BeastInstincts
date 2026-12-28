using System;

namespace Underveil.CoopBoard.Combat
{
    /// <summary>Item: usar un consumible de la bolsa (ChestLoot.Items); gasta la acción de la ronda.</summary>
    public enum CombatAction { Attack = 0, Defend = 1, Flee = 2, Skill = 3, Item = 4 }

    /// <summary>Caras que pueden salir en los dados de combate y de huida.</summary>
    public enum DieFace { Sword, Shield, Blank, Run, Stumble }

    /// <summary>
    /// Reglas de los dados del combate contra el jefe.
    ///  · Dado de combate (5 dados): 2 espadas, 2 escudos, 2 guiones.
    ///  · Dado de huida (3 dados): 2 corriendo, 3 tropezando, 1 guion.
    /// Incluye la codificación de acción + caras en un entero, para mandarlo por el campo
    /// "lastRoll" de la partida (Firebase) sin cambiar el backend.
    /// </summary>
    public static class CombatDice
    {
        public const int CombatDiceCount = 5;
        public const int FleeDiceCount = 3;

        public static readonly DieFace[] CombatFaces = { DieFace.Sword, DieFace.Sword, DieFace.Shield, DieFace.Shield, DieFace.Blank, DieFace.Blank };
        public static readonly DieFace[] FleeFaces = { DieFace.Run, DieFace.Run, DieFace.Stumble, DieFace.Stumble, DieFace.Stumble, DieFace.Blank };

        public static DieFace[] FacesFor(CombatAction a) => a == CombatAction.Flee ? FleeFaces : CombatFaces;
        public static int CountFor(CombatAction a) =>
            a == CombatAction.Flee ? FleeDiceCount : a == CombatAction.Item ? 0 : CombatDiceCount;

        /// <summary>Tira los dados de una acción. Devuelve el índice de cara (0..5) de cada dado.</summary>
        public static int[] Roll(CombatAction a, Random rng)
        {
            var r = new int[CountFor(a)];
            for (int i = 0; i < r.Length; i++) r[i] = rng.Next(6);
            return r;
        }

        public static int Count(CombatAction a, int[] faces, DieFace f)
        {
            var table = FacesFor(a);
            int n = 0;
            foreach (var i in faces) if (table[i] == f) n++;
            return n;
        }

        /// <summary>Huida con éxito si salen más "corriendo" que "tropezando".</summary>
        public static bool FleeSucceeds(int[] faces) =>
            Count(CombatAction.Flee, faces, DieFace.Run) > Count(CombatAction.Flee, faces, DieFace.Stumble);

        // ───────────── Codificación para la red ─────────────
        // código = 1 + acción * 46656 + Σ cara_i * 6^i   (0 = sin tirada)

        private const int Span = 46656;   // 6^6, sobra para 5 dados

        public static int Encode(CombatAction a, int[] faces)
        {
            int code = 0, mul = 1;
            for (int i = 0; i < faces.Length; i++) { code += faces[i] * mul; mul *= 6; }
            return 1 + (int)a * Span + code;
        }

        public static bool TryDecode(int code, out CombatAction a, out int[] faces)
        {
            a = CombatAction.Attack; faces = null;
            if (code <= 0) return false;
            code -= 1;
            int act = code / Span;
            if (act < 0 || act > 4) return false;
            a = (CombatAction)act;
            int rest = code % Span;
            faces = new int[CountFor(a)];
            for (int i = 0; i < faces.Length; i++) { faces[i] = rest % 6; rest /= 6; }
            return true;
        }

        /// <summary>Usar el objeto 'itemIndex' de ChestLoot.Items (sin dados).</summary>
        public static int EncodeItem(int itemIndex) => 1 + (int)CombatAction.Item * Span + itemIndex;

        /// <summary>Si el código es usar un objeto, su índice en ChestLoot.Items.</summary>
        public static bool TryDecodeItem(int code, out int itemIndex)
        {
            itemIndex = -1;
            if (code <= 0) return false;
            code -= 1;
            if (code / Span != (int)CombatAction.Item) return false;
            itemIndex = code % Span;
            return true;
        }

        /// <summary>Semilla igual en todos los clientes para una partida y ronda.</summary>
        public static int Seed(string matchId, int round)
        {
            unchecked
            {
                int h = 17;
                foreach (char c in matchId ?? "") h = h * 31 + c;
                return h * 31 + round * 7919;
            }
        }
    }
}
