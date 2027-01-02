using System;
using System.Collections.Generic;
using System.Linq;
using BeastInstincts.Personajes;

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

        /// <summary>Fichas de su forma base y de su evolución, a su nivel.</summary>
        public FichaCombate baseStats = FichaCombate.Base(), evolvedStats = FichaCombate.Evolucion();
        public bool evolved;
        public FichaCombate Stats => evolved ? evolvedStats : baseStats;

        /// <summary>Espadas acumuladas para evolucionar (CombatRules.EnergyToEvolve = barra llena).</summary>
        public int energy;
        public bool CanEvolve => Alive && !evolved && energy >= CombatRules.EnergyToEvolve;

        /// <summary>Raza (CharacterAppearance.family): decide qué habilidades tiene.</summary>
        public string family;

        /// <summary>Lo que le queda para magia y habilidad, hasta Stats.mutageno.</summary>
        public int mutagen = FichaCombate.MutagenoBase;
        /// <summary>El que tendría si evoluciona ahora: conserva la proporción.</summary>
        public int MutagenEvolved => (int)((long)mutagen * evolvedStats.mutageno / Math.Max(1, baseStats.mutageno));

        /// <summary>Hasta el final del combate. Conserva la proporción de vida y de mutágeno que le quedaba.</summary>
        public void Evolve()
        {
            mutagen = MutagenEvolved;
            evolved = true;
            energy = 0;
            int before = Math.Max(1, maxHp);
            maxHp = evolvedStats.vida;
            hp = Math.Max(1, (int)((long)hp * maxHp / before));
        }

        /// <summary>PV con los que vuelve a su forma base al acabar el combate.</summary>
        public int HpAfterCombat => hp <= 0 ? 0 : Math.Max(1, (int)((long)hp * baseStats.vida / Math.Max(1, maxHp)));

        public bool Alive => hp > 0 && !fled;

        // Mejoras de objetos, hasta el final del combate
        public int bonusSwords;    // +espadas en cada ataque
        public int bonusShields;   // +escudos en cada defensa
        public int bonusDamage;    // +daño por espada

        // Ronda actual
        public CombatAction action;
        public int[] faces;
        public bool evolve;          // evoluciona al empezar la ronda
        public int itemIndex = -1;   // con action == Item: índice en ChestLoot.Items
        public int skillIndex = -1;  // con action == Skill: índice en RaceSkills.All
        public RaceSkill Skill => action == CombatAction.Skill ? RaceSkills.Get(skillIndex) : null;
    }

    public enum BattleEventKind { Evolve, Rescue, Flee, BossMoveCount, Duel, Strike, Item, Stunned, Skill }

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

        public LootEffect itemEffect;         // Item
        public string itemName;
        public string targetId;               // Item (Revive) / Rescue: a quién levanta (null = no había nadie)
        public int value;                     // Item: PV curados, daño mágico, mejora… · Rescue: PV con los que se levanta

        public RaceSkill skill;               // Skill (value: su fuerza)
        public bool skillOk;                  // Skill: han salido garras
        public List<(string id, int hp)> healed;   // Skill (TeamHeal): PV con los que queda cada uno
        public bool dodged;                   // Duel: no recibe daño por una habilidad

        public int damageToBoss;              // Duel / Strike / Skill / Item (Magic)
        public int damageToPlayer;            // Duel
        public int bossHpAfter;
        public int playerHpAfter;
        public int energyAfter;               // Duel / Strike: energía del jugador tras cargar
        public int mutagenAfter;              // Evolve / Skill / Duel / Strike: mutágeno que le queda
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
    ///  -. Al empezar evolucionan los que lo han pedido con la barra de energía llena.
    ///  0. Objetos (ver abajo) y rescates: quien rescata levanta al primer caído con CombatRules.RescuePercent % de su vida.
    ///     Después, las habilidades (RaceSkills): un dado, y si salen garras hacen su efecto sin que los escudos lo paren.
    ///     Si falla gasta solo CombatRules.SkillFailPercent % del coste. Quien la usa no ataca ni se defiende esa ronda.
    ///  1. Huir: con éxito (más "corriendo" que "tropezando") el jugador sale del combate antes de que actúe el jefe.
    ///  2. Si quedan 2+ jugadores el jefe tira 1d6 = nº de movimientos. Con 1 jugador hace 1 movimiento.
    ///     · movimientos == jugadores → uno a cada uno.
    ///     · más movimientos → uno a cada uno y el resto a jugadores al azar (repite).
    ///     · menos movimientos → a jugadores distintos elegidos al azar.
    ///  3. En cada movimiento el jefe elige al azar Atacar o Defender y tira sus dados de ataque o de defensa.
    ///     · Jugador ataca / jefe defiende: cada escudo del jefe anula una espada; cada espada restante quita el daño por espada del personaje.
    ///     · Jefe ataca / jugador defiende: cada escudo del jugador anula una espada; cada espada restante le quita el daño por espada del jefe.
    ///     · La magia es un ataque: las espadas se paran igual, pero cada una quita más (CombatRules.DamagePercent) y
    ///       gasta mutágeno. Quien no tiene bastante no ataca. Al acabar la ronda se recupera CombatRules.MutagenPerRound.
    ///     · Ambos atacan: cuentan todas las espadas de los dos.
    ///     · Ambos defienden: nada.
    ///     · Jugador que huyó sin éxito: no se defiende (el ataque del jefe entra entero).
    ///  4. El ataque del jugador cuenta una sola vez: si recibe varios movimientos, en los siguientes solo
    ///     se usan sus escudos (si defendió). Si atacó y el jefe no le eligió, su ataque entra sin oposición.
    ///  5. Energía: cada dado con espada del jefe cuando ataca carga la barra del personaje atacado, aunque la pare con un
    ///     escudo. Las espadas del propio personaje no cuentan. Evolucionado no carga.
    ///  Objetos: antes de todo se usan los objetos (ChestLoot): curar, mejoras para el resto del combate, daño
    ///     mágico, aturdir al jefe (no hace movimientos esa ronda), huida segura o levantar a un K.O.
    ///     Quien usa un objeto no ataca ni se defiende esa ronda.
    /// </summary>
    public static class BossCombatResolver
    {
        public const int BossSwordDamage = 25;

        /// <param name="fighters">Los que juegan la ronda (en pie), en orden de tarjeta.</param>
        /// <param name="allies">Todos los luchadores en orden de tarjeta (para levantar a un K.O.). Null = fighters.</param>
        /// <param name="bossSwordDamage">Daño por espada del enemigo (0 = BossSwordDamage).</param>
        /// <param name="attackDice">Dados que tira el enemigo al atacar.</param>
        /// <param name="defenseDice">Dados que tira el enemigo al defenderse.</param>
        public static BossRoundResult Resolve(List<Fighter> fighters, int bossHp, int seed, int attackDice, int defenseDice,
                                              List<Fighter> allies = null, int bossSwordDamage = 0)
        {
            if (bossSwordDamage <= 0) bossSwordDamage = BossSwordDamage;
            var rng = new Random(seed);
            var res = new BossRoundResult { bossHp = bossHp };
            var byId = fighters.ToDictionary(f => f.id);
            allies = allies ?? fighters;

            foreach (var f in fighters.Where(f => f.evolve && f.CanEvolve))
            {
                f.Evolve();
                res.events.Add(new BattleEvent { kind = BattleEventKind.Evolve, playerId = f.id, bossHpAfter = res.bossHp, playerHpAfter = f.hp, mutagenAfter = f.mutagen });
            }

            // 0. Objetos
            bool stunned = false;
            foreach (var f in fighters.Where(f => f.Alive && f.action == CombatAction.Item))
            {
                var item = f.itemIndex >= 0 && f.itemIndex < ChestLoot.Items.Length ? ChestLoot.Items[f.itemIndex] : null;
                if (item == null || item.kind != LootKind.Consumable) continue;
                var ev = new BattleEvent { kind = BattleEventKind.Item, playerId = f.id, itemEffect = item.effect, itemName = item.name };
                switch (item.effect)
                {
                    case LootEffect.Heal:
                        int before = f.hp;
                        f.hp = item.amount <= 0 ? f.maxHp : Math.Min(f.maxHp, f.hp + item.amount);
                        ev.value = f.hp - before;
                        break;
                    case LootEffect.Attack: f.bonusSwords += item.amount; ev.value = item.amount; break;
                    case LootEffect.Defense: f.bonusShields += item.amount; ev.value = item.amount; break;
                    case LootEffect.Power: f.bonusDamage += item.amount; ev.value = item.amount; break;
                    case LootEffect.Magic:
                        ev.damageToBoss = Math.Min(res.bossHp, item.amount);
                        res.bossHp -= ev.damageToBoss;
                        break;
                    case LootEffect.Stun: stunned = true; break;
                    case LootEffect.Escape: f.fled = true; break;
                    case LootEffect.Revive:
                        var ko = allies.FirstOrDefault(a => a.hp <= 0 && !a.fled);
                        if (ko != null)
                        {
                            ko.hp = Math.Max(1, ko.maxHp * item.amount / 100);
                            ev.targetId = ko.id;
                            ev.value = ko.hp;
                        }
                        break;
                }
                ev.bossHpAfter = res.bossHp;
                ev.playerHpAfter = f.hp;
                res.events.Add(ev);
            }
            if (res.bossHp <= 0) return res;

            foreach (var f in fighters.Where(f => f.Alive && f.action == CombatAction.Rescue))
            {
                var ko = allies.FirstOrDefault(a => a.hp <= 0 && !a.fled);
                if (ko != null) ko.hp = CombatRules.RescueHp(ko.maxHp);
                res.events.Add(new BattleEvent
                {
                    kind = BattleEventKind.Rescue, playerId = f.id, targetId = ko?.id, value = ko?.hp ?? 0,
                    bossHpAfter = res.bossHp, playerHpAfter = f.hp,
                });
            }

            // Habilidades
            var untouchable = new HashSet<string>();   // no reciben daño esta ronda
            foreach (var f in fighters.Where(f => f.Alive && f.action == CombatAction.Skill))
            {
                var s = f.Skill;
                if (res.bossHp <= 0) break;
                if (!RaceSkills.CanUse(f.family, s) || f.mutagen < s.cost || f.faces.Length == 0) continue;
                bool ok = s.Hits(f.faces[0]);
                f.mutagen -= ok ? s.cost : s.cost * CombatRules.SkillFailPercent / 100;
                var ev = new BattleEvent { kind = BattleEventKind.Skill, playerId = f.id, skill = s, skillOk = ok, value = s.Power(f.Stats), mutagenAfter = f.mutagen };
                if (ok) Use(s, f, ev, allies.Where(a => a.Alive).ToList());
                ev.bossHpAfter = res.bossHp;
                ev.playerHpAfter = f.hp;
                res.events.Add(ev);
            }
            void Use(RaceSkill s, Fighter f, BattleEvent ev, List<Fighter> team)
            {
                switch (s.effect)
                {
                    case SkillEffect.Ambush:
                    case SkillEffect.Strike:
                        if (s.effect == SkillEffect.Ambush) untouchable.Add(f.id);
                        ev.damageToBoss = Math.Min(res.bossHp, ev.value);
                        res.bossHp -= ev.damageToBoss;
                        break;
                    case SkillEffect.TeamDamage: foreach (var a in team) a.bonusDamage += ev.value; break;
                    case SkillEffect.OwnDamage: f.bonusDamage += ev.value; break;
                    case SkillEffect.TeamShields: foreach (var a in team) a.bonusShields += ev.value; break;
                    case SkillEffect.TeamHeal:
                        foreach (var a in team) a.hp = Math.Min(a.maxHp, a.hp + a.maxHp * ev.value / 100);
                        ev.healed = team.Select(a => (a.id, a.hp)).ToList();
                        break;
                    case SkillEffect.TeamGuard: foreach (var a in team) untouchable.Add(a.id); break;
                    case SkillEffect.Hold: stunned = true; break;
                    case SkillEffect.Revive:
                        var ko = allies.FirstOrDefault(a => a.hp <= 0 && !a.fled);
                        if (ko == null) break;
                        ko.hp = Math.Max(1, Math.Min(ko.maxHp, ko.maxHp * ev.value / 100));
                        ev.targetId = ko.id;
                        ev.value = ko.hp;
                        break;
                }
            }
            if (res.bossHp <= 0) return res;

            // 1. Huidas
            foreach (var f in fighters.Where(f => f.Alive && f.action == CombatAction.Flee))
            {
                bool ok = CombatDice.FleeSucceeds(f.faces);
                if (ok) f.fled = true;
                res.events.Add(new BattleEvent { kind = BattleEventKind.Flee, playerId = f.id, fleeOk = ok, bossHpAfter = res.bossHp, playerHpAfter = f.hp });
            }

            var targets = fighters.Where(f => f.Alive).ToList();
            var attacked = new HashSet<string>();   // jugadores cuyo ataque ya se ha aplicado
            foreach (var f in targets)
                if (!Spend(f)) attacked.Add(f.id);   // sin mutágeno para la acción elegida: la pierde

            if (stunned && targets.Count > 0)
                res.events.Add(new BattleEvent { kind = BattleEventKind.Stunned, bossHpAfter = res.bossHp });
            if (targets.Count > 0 && !stunned)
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
                    };
                    ev.bossFaces = CombatDice.Roll(ev.bossAction == CombatAction.Attack ? attackDice : defenseDice, rng);
                    int bSw = CombatDice.Count(CombatAction.Attack, ev.bossFaces, DieFace.Sword);
                    int bSh = CombatDice.Count(CombatAction.Attack, ev.bossFaces, DieFace.Shield);

                    bool playerAttacks = CombatDice.IsStrike(p.action) && !attacked.Contains(p.id);
                    ev.playerRollUsed = CombatDice.IsStrike(p.action) && attacked.Contains(p.id);
                    int pSw = playerAttacks ? CombatDice.Count(p.action, p.faces, DieFace.Sword) + p.bonusSwords : 0;
                    int pSh = p.action == CombatAction.Defend ? CombatDice.Count(p.action, p.faces, DieFace.Shield) + p.bonusShields : 0;

                    if (playerAttacks)
                    {
                        attacked.Add(p.id);
                        int perSword = PerSword(p);
                        ev.damageToBoss = ev.bossAction == CombatAction.Defend
                            ? Math.Max(0, pSw - bSh) * perSword
                            : pSw * perSword;
                    }
                    if (ev.bossAction == CombatAction.Attack)
                    {
                        ev.dodged = untouchable.Contains(p.id);
                        ev.damageToPlayer = ev.dodged ? 0 : Math.Max(0, bSw - pSh) * bossSwordDamage;
                        Charge(p, bSw);
                    }
                    ev.energyAfter = p.energy;
                    ev.mutagenAfter = p.mutagen;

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
                if (f.hp <= 0 || f.fled || !CombatDice.IsStrike(f.action) || attacked.Contains(f.id)) continue;
                int dmg = (CombatDice.Count(f.action, f.faces, DieFace.Sword) + f.bonusSwords) * PerSword(f);
                res.bossHp = Math.Max(0, res.bossHp - dmg);
                res.events.Add(new BattleEvent { kind = BattleEventKind.Strike, playerId = f.id, damageToBoss = dmg, bossHpAfter = res.bossHp, playerHpAfter = f.hp, energyAfter = f.energy, mutagenAfter = f.mutagen });
            }

            foreach (var f in fighters)
                if (f.Alive) f.mutagen = Math.Min(f.Stats.mutageno, f.mutagen + CombatRules.MutagenPerRound);
            return res;
        }

        /// <summary>Lo que quita cada espada con la acción elegida.</summary>
        private static int PerSword(Fighter f) => (f.Stats.danoEspada + f.bonusDamage) * CombatRules.DamagePercent(f.action) / 100;

        /// <summary>Gasta el mutágeno de la acción elegida. False si no tiene bastante.</summary>
        private static bool Spend(Fighter f)
        {
            int cost = CombatRules.MutagenCost(f.action);
            if (f.mutagen < cost) return false;
            f.mutagen -= cost;
            return true;
        }

        private static void Charge(Fighter f, int swords)
        {
            if (!f.evolved) f.energy = Math.Min(CombatRules.EnergyToEvolve, f.energy + swords);
        }
    }
}
