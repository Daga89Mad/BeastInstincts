using System;

namespace Underveil.CoopBoard.Combat
{
    /// <summary>
    /// Item: usar un consumible de la bolsa (ChestLoot.Items). Rescue: levantar a un compañero caído. Los dos gastan la
    /// acción de la ronda. Magic es un ataque más fuerte que gasta
    /// mutágeno (CombatRules) y Skill, una habilidad (RaceSkills). Evolve no gasta la acción: es solo el botón del menú, y
    /// viaja junto a la acción elegida.
    /// </summary>
    public enum CombatAction { Attack = 0, Defend = 1, Flee = 2, Skill = 3, Item = 4, Rescue = 5, Evolve = 6, Magic = 7 }

    /// <summary>Caras que pueden salir en los dados de combate y de huida.</summary>
    public enum DieFace { Sword, Shield, Blank, Run, Stumble, Claw }

    /// <summary>
    /// Reglas de los dados del combate contra el jefe.
    ///  · Dado de combate: 2 espadas, 2 escudos, 2 guiones. Cuántos se lanzan depende de cada uno: los personajes usan
    ///    sus dados de ataque o de defensa (FichaCombate, según su nivel) y los enemigos los suyos.
    ///  · Dado de huida (3 dados): 2 corriendo, 3 tropezando, 1 guion.
    /// Incluye la codificación de acción + caras en un entero, para mandarlo por el campo
    /// "lastRoll" de la partida (Firebase) sin cambiar el backend.
    /// </summary>
    public static class CombatDice
    {
        public const int MaxDice = BeastInstincts.Personajes.FichaCombate.MaxDados;
        public const int FleeDiceCount = 3;

        public static readonly DieFace[] CombatFaces = { DieFace.Sword, DieFace.Sword, DieFace.Shield, DieFace.Shield, DieFace.Blank, DieFace.Blank };
        public static readonly DieFace[] FleeFaces = { DieFace.Run, DieFace.Run, DieFace.Stumble, DieFace.Stumble, DieFace.Stumble, DieFace.Blank };

        private static readonly DieFace[][] SkillTables = new DieFace[7][];

        public static DieFace[] FacesFor(CombatAction a) => a == CombatAction.Flee ? FleeFaces : CombatFaces;

        /// <summary>Dado de una habilidad: tantas caras con garras como diga su acierto y el resto, rayas.</summary>
        public static DieFace[] FacesFor(RaceSkill s)
        {
            int n = s.HitFaces;
            if (SkillTables[n] != null) return SkillTables[n];
            var t = new DieFace[6];
            for (int i = 0; i < 6; i++) t[i] = i < n ? DieFace.Claw : DieFace.Blank;
            return SkillTables[n] = t;
        }

        /// <summary>Tira 'count' dados. Devuelve el índice de cara (0..5) de cada uno.</summary>
        public static int[] Roll(int count, Random rng)
        {
            var r = new int[Math.Max(0, Math.Min(MaxDice, count))];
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

        /// <summary>Atacar y magia: las espadas hacen daño y los escudos las paran.</summary>
        public static bool IsStrike(CombatAction a) => a == CombatAction.Attack || a == CombatAction.Magic;

        /// <summary>Huida con éxito si salen más "corriendo" que "tropezando".</summary>
        public static bool FleeSucceeds(int[] faces) =>
            Count(CombatAction.Flee, faces, DieFace.Run) > Count(CombatAction.Flee, faces, DieFace.Stumble);

        // ───────────── Codificación para la red ─────────────
        // código = 1 + ((evoluciona * 8 + acción) * 16 + nº de dados) * 6^8 + Σ cara_i * 6^i   (0 = sin tirada)

        private const int Span = 1679616;   // 6^MaxDice

        private static int Pack(CombatAction a, int dice, int rest, bool evolve) =>
            1 + (((evolve ? 8 : 0) + (int)a) * 16 + dice) * Span + rest;

        /// <summary>'evolve': el personaje evoluciona al empezar la ronda, antes de la acción.</summary>
        public static int Encode(CombatAction a, int[] faces, bool evolve = false)
        {
            int code = 0, mul = 1;
            for (int i = 0; i < faces.Length; i++) { code += faces[i] * mul; mul *= 6; }
            return Pack(a, faces.Length, code, evolve);
        }

        public static bool TryDecode(int code, out CombatAction a, out int[] faces)
        {
            a = CombatAction.Attack; faces = null;
            if (code <= 0) return false;
            code -= 1;
            int head = code / Span, dice = head % 16, act = head / 16 % 8;
            if (act == (int)CombatAction.Evolve || dice > MaxDice) return false;
            a = (CombatAction)act;
            int rest = code % Span;
            faces = new int[dice];
            for (int i = 0; i < faces.Length; i++) { faces[i] = rest % 6; rest /= 6; }
            return true;
        }

        public static bool Evolves(int code) => code > 0 && (code - 1) / Span / 16 >= 8;

        /// <summary>Usar el objeto 'itemIndex' de ChestLoot.Items (sin dados).</summary>
        public static int EncodeItem(int itemIndex, bool evolve = false) => Pack(CombatAction.Item, 0, itemIndex, evolve);

        /// <summary>Si el código es usar un objeto, su índice en ChestLoot.Items.</summary>
        public static bool TryDecodeItem(int code, out int itemIndex)
        {
            itemIndex = -1;
            if (code <= 0) return false;
            code -= 1;
            if (code / Span / 16 % 8 != (int)CombatAction.Item) return false;
            itemIndex = code % Span;
            return true;
        }

        /// <summary>Usar la habilidad 'skillIndex' de RaceSkills.All con la cara que ha salido en su dado.</summary>
        public static int EncodeSkill(int skillIndex, int face, bool evolve = false) => Pack(CombatAction.Skill, 1, skillIndex * 6 + face, evolve);

        /// <summary>Si el código es una habilidad, su índice en RaceSkills.All (la cara la da TryDecode).</summary>
        public static bool TryDecodeSkill(int code, out int skillIndex)
        {
            skillIndex = -1;
            if (code <= 0) return false;
            code -= 1;
            if (code / Span / 16 % 8 != (int)CombatAction.Skill) return false;
            skillIndex = code % Span / 6;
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
