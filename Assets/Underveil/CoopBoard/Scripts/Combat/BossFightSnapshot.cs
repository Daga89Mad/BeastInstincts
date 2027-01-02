using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Underveil.CoopBoard.Combat
{
    /// <summary>
    /// Cómo queda el combate contra el jefe tras una ronda: vida del jefe y de cada luchador.
    /// Se guarda en la partida para que quien entre a ayudar a mitad de combate sepa cómo va.
    /// </summary>
    [Serializable]
    public class BossFightSnapshot
    {
        [Serializable]
        public class FighterState
        {
            public string id;
            public int hp;
            public bool fled;
            public int energy;
            public int mutagen;
            public bool evolved;
            public int bonusSwords, bonusShields, bonusDamage;   // mejoras de objetos
        }

        public int round;
        public int bossHp;
        public List<FighterState> fighters = new List<FighterState>();

        public static BossFightSnapshot Of(int round, int bossHp, IEnumerable<Fighter> fighters) => new BossFightSnapshot
        {
            round = round,
            bossHp = bossHp,
            fighters = fighters.OrderBy(f => f.id, StringComparer.Ordinal)
                               .Select(f => new FighterState
                               {
                                   id = f.id, hp = f.hp, fled = f.fled, energy = f.energy, mutagen = f.mutagen, evolved = f.evolved,
                                   bonusSwords = f.bonusSwords, bonusShields = f.bonusShields, bonusDamage = f.bonusDamage,
                               }).ToList(),
        };

        public string ToJson() => JsonUtility.ToJson(this);

        public static BossFightSnapshot FromJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<BossFightSnapshot>(json); }
            catch (Exception) { return null; }
        }
    }
}
