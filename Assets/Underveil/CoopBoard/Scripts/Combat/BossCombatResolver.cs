using System;
using System.Collections.Generic;
using System.Linq;

namespace Underveil.CoopBoard.Combat
{
    /// <summary>Un jugador en el combate (estado + lo que ha elegido y tirado esta ronda).</summary>
    [Serializable]
    public class Fighter
    {
        public string id;
        public string name;
        public int hp;
        public int maxHp;
        public bool fled;
        public bool Alive => hp > 0 && !fled;

        // Ronda actual
        public CombatAction action;
        public int[] faces;
    }

    public enum BattleEventKind { Flee, BossMoveCount, Duel, Strike }

    /// <summary>Paso visual del combate. El BossBattleManager los reproduce en orden.</summary>
    public class BattleEvent
    {
        public BattleEventKind kind;
        public string playerId;

        public bool fleeOk;                   // Flee
        public int moveCount;                 // BossMoveCount (valor del dado numérico)

        public CombatAction bossAction;       // Duel
        public int[] bossFaces;
        public bool playerRollUsed;           // en Duel: el ataque del jugador ya se aplicó antes → solo cuenta su defensa

        public int damageToBoss;              // Duel / Strike
        public int damageToPlayer;            // Duel
        public int bossHpAfter;
        public int playerHpAfter;
    }

    public class BossRoundResult
    {
        public List<BattleEvent> events = new List<BattleEvent>();
        public int bossHp;
        public bool BossDefeated => bossHp <= 0;
    }

    /// <summary>
    /// Resolución determinista de una ronda contra el jefe: con la misma semilla y las mismas tiradas
    /// de los jugadores, todos los clientes obtienen exactamente el mismo resultado.
    ///
    /// Reglas:
    ///  1. Huir: con éxito (más "corriendo" que "tropezando") el jugador sale del combate antes de que actúe el jefe.
    ///  2. Si quedan 2+ jugadores el jefe tira 1d6 = nº de movimientos. Con 1 jugador hace 1 movimiento.
    ///     · movimientos == jugadores → uno a cada uno.
    ///     · más movimientos → uno a cada uno y el resto a jugadores al azar (repite).
    ///     · menos movimientos → a jugadores distintos elegidos al azar.
    ///  3. En cada movimiento el jefe elige al azar Atacar o Defender y tira 5 dados de combate.
    ///     · Jugador ataca / jefe defiende: cada escudo del jefe anula una espada; cada espada restante = −20 al jefe.
    ///     · Jefe ataca / jugador defiende: cada escudo del jugador anula una espada; cada espada restante = −25 al jugador.
    ///     · Ambos atacan: espadas del jugador ×20 al jefe y espadas del jefe ×25 al jugador.
    ///     · Ambos defienden: nada.
    ///     · Jugador que huyó sin éxito: no se defiende (el ataque del jefe entra entero).
    ///  4. El ataque del jugador cuenta una sola vez: si recibe varios movimientos, en los siguientes solo
    ///     se usan sus escudos (si defendió). Si atacó y el jefe no le eligió, su ataque entra sin oposición.
    /// </summary>
    public static class BossCombatResolver
    {
        public const int PlayerSwordDamage = 20;
        public const int BossSwordDamage = 25;

        public static BossRoundResult Resolve(List<Fighter> fighters, int bossHp, int seed)
        {
            var rng = new Random(seed);
            var res = new BossRoundResult { bossHp = bossHp };
            var byId = fighters.ToDictionary(f => f.id);

            // 1. Huidas
            foreach (var f in fighters.Where(f => f.Alive && f.action == CombatAction.Flee))
            {
                bool ok = CombatDice.FleeSucceeds(f.faces);
                if (ok) f.fled = true;
                res.events.Add(new BattleEvent { kind = BattleEventKind.Flee, playerId = f.id, fleeOk = ok, bossHpAfter = res.bossHp, playerHpAfter = f.hp });
            }

            var targets = fighters.Where(f => f.Alive).ToList();
            var attacked = new HashSet<string>();   // jugadores cuyo ataque ya se ha aplicado

            if (targets.Count > 0)
            {
                // 2. Nº de movimientos y orden de objetivos
                int moves = 1;
                if (targets.Count > 1)
                {
                    moves = rng.Next(1, 7);
                    res.events.Add(new BattleEvent { kind = BattleEventKind.BossMoveCount, moveCount = moves, bossHpAfter = res.bossHp });
                }

                var order = targets.OrderBy(_ => rng.Next()).ToList();
                var sequence = new List<string>();
                for (int i = 0; i < Math.Min(moves, order.Count); i++) sequence.Add(order[i].id);
                int extra = moves - order.Count;

                // 3. Movimientos
                int idx = 0;
                while (res.bossHp > 0)
                {
                    string targetId;
                    if (idx < sequence.Count) targetId = sequence[idx];
                    else if (extra-- > 0)
                    {
                        var alive = targets.Where(t => t.Alive).ToList();
                        if (alive.Count == 0) break;
                        targetId = alive[rng.Next(alive.Count)].id;
                    }
                    else break;
                    idx++;

                    var p = byId[targetId];
                    if (!p.Alive) continue;

                    var ev = new BattleEvent
                    {
                        kind = BattleEventKind.Duel,
                        playerId = p.id,
                        bossAction = rng.Next(2) == 0 ? CombatAction.Attack : CombatAction.Defend,
                        bossFaces = CombatDice.Roll(CombatAction.Attack, rng),
                    };
                    int bSw = CombatDice.Count(CombatAction.Attack, ev.bossFaces, DieFace.Sword);
                    int bSh = CombatDice.Count(CombatAction.Attack, ev.bossFaces, DieFace.Shield);

                    bool playerAttacks = p.action == CombatAction.Attack && !attacked.Contains(p.id);
                    ev.playerRollUsed = p.action == CombatAction.Attack && attacked.Contains(p.id);
                    int pSw = playerAttacks ? CombatDice.Count(p.action, p.faces, DieFace.Sword) : 0;
                    int pSh = p.action == CombatAction.Defend ? CombatDice.Count(p.action, p.faces, DieFace.Shield) : 0;

                    if (playerAttacks)
                    {
                        attacked.Add(p.id);
                        ev.damageToBoss = ev.bossAction == CombatAction.Defend
                            ? Math.Max(0, pSw - bSh) * PlayerSwordDamage
                            : pSw * PlayerSwordDamage;
                    }
                    if (ev.bossAction == CombatAction.Attack)
                        ev.damageToPlayer = Math.Max(0, bSw - pSh) * BossSwordDamage;

                    res.bossHp = Math.Max(0, res.bossHp - ev.damageToBoss);
                    p.hp = Math.Max(0, p.hp - ev.damageToPlayer);
                    ev.bossHpAfter = res.bossHp;
                    ev.playerHpAfter = p.hp;
                    res.events.Add(ev);
                }
            }

            // 4. Ataques que el jefe no ha llegado a contestar
            foreach (var f in fighters)
            {
                if (res.bossHp <= 0) break;
                if (f.hp <= 0 || f.fled || f.action != CombatAction.Attack || attacked.Contains(f.id)) continue;
                int dmg = CombatDice.Count(f.action, f.faces, DieFace.Sword) * PlayerSwordDamage;
                res.bossHp = Math.Max(0, res.bossHp - dmg);
                res.events.Add(new BattleEvent { kind = BattleEventKind.Strike, playerId = f.id, damageToBoss = dmg, bossHpAfter = res.bossHp, playerHpAfter = f.hp });
            }

            return res;
        }
    }
}
