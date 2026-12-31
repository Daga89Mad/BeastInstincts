using System;
using System.Collections.Generic;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>Tipos de sala trampa. DungeonPlanner sortea cuáles salen en cada planta.</summary>
    public enum TrapKind { None, Mines, Numbers, Hidden, Sleeper }

    /// <summary>Valores de las salas trampa para ajustar.</summary>
    public static class TrapRules
    {
        /// <summary>Salas trampa por planta: se sortea entre estos dos valores (como mucho hay 2 escenas por planta).</summary>
        public const int MinPerFloor = 1, MaxPerFloor = 2;

        /// <summary>% de la vida máxima que quita una casilla que explota (también las minas ocultas).</summary>
        public const int MineDamagePercent = 20;
        /// <summary>% de la vida máxima que se pierde al no superar el número de una casilla.</summary>
        public const int NumberDamagePercent = 10;

        /// <summary>Suelo minado: porcentajes que pueden salir en una casilla. Los repetidos salen más.</summary>
        public static readonly int[] MineChances = { 10, 20, 20, 30, 30, 40, 50, 50, 60, 70, 80, 90 };
        /// <summary>Números que pueden salir en una casilla: hay que sacar más con el dado.</summary>
        public static readonly int[] Numbers = { 2, 3, 3, 4, 4, 5 };

        /// <summary>% de casillas con una mina oculta.</summary>
        public const int HiddenMinePercent = 20;
        /// <summary>A esta distancia de una puerta, o menos, nunca hay minas ocultas: ahí aparece el equipo.</summary>
        public const int HiddenSafeDistance = 3;

        /// <summary>% de la vida máxima que quita la criatura a cada personaje que esté en la sala cuando se despierta.</summary>
        public const int SleeperDamagePercent = 15;
        /// <summary>Ruido con el que se despierta.</summary>
        public const int SleeperWakes = 100;
        /// <summary>Lo que sube la barra sola cada ronda con alguien en la sala: el sueño se hace más ligero.</summary>
        public const int SleeperRestless = 8;
        /// <summary>Ruido de cada casilla que se avanza según lo que salga en el dado de ruido, del 1 al 6.</summary>
        public static readonly int[] SleeperStepNoise = { 0, 1, 2, 5, 10, 15 };
        /// <summary>Ruido de abrir un cofre.</summary>
        public const int SleeperChestNoise = 15;
    }

    /// <summary>Lo que se lee en una casilla y su peligro, de 0 (verde) a 1 (rojo). Negativo = no se sabe (gris).</summary>
    public struct TrapMark
    {
        public string text;
        public float danger;
        public TrapMark(string text, float danger) { this.text = text; this.danger = danger; }
    }

    /// <summary>
    /// Lo que ha pasado en las salas trampa de la partida y tienen que saber todos los jugadores: qué casillas
    /// ocultas se han pisado y cuánto ruido ha hecho cada uno junto a la criatura dormida. Son textos que solo se añaden, así que da igual en qué orden lleguen.
    /// </summary>
    public class TrapLog
    {
        private readonly HashSet<string> _all = new HashSet<string>();
        public IReadOnlyCollection<string> All => _all;
        /// <summary>Lo ha añadido este jugador (no el compañero).</summary>
        public event Action<string> OnAdded;

        public bool Has(string entry) => _all.Contains(entry);
        public void Add(string entry) { if (_all.Add(entry)) OnAdded?.Invoke(entry); }
        /// <summary>Añade lo del compañero. Devuelve true si había algo nuevo.</summary>
        public bool Merge(IEnumerable<string> entries)
        {
            int before = _all.Count;
            if (entries != null) _all.UnionWith(entries);
            return _all.Count != before;
        }
        public void Clear() => _all.Clear();
        internal void ResetListeners() => OnAdded = null;
    }

    /// <summary>
    /// Reglas de una sala trampa. Los sorteos salen de la semilla de la partida, de la sala y de la ronda, así que todos
    /// los móviles ven lo mismo sin enviarlo; lo que depende de los jugadores va en TrapLog. Las puertas nunca tienen trampa.
    ///
    /// Para añadir otro tipo: un valor en TrapKind, una clase que herede de esta y su línea en Create, en NameOf y en
    /// DungeonPlanner.TrapKinds. CoopBoardTurnManager ya llama a ToBeat y Spring al caer en una casilla y a Struck al cerrar el turno.
    /// </summary>
    public abstract class RoomTrap
    {
        protected readonly DungeonLayout Layout;
        protected readonly TrapLog Log;
        /// <summary>Casillas con trampa, siempre en el mismo orden.</summary>
        protected readonly List<Vector2Int> Cells = new List<Vector2Int>();
        protected readonly string Scene;
        private readonly uint _seed;

        protected RoomTrap(uint seed, string scene, DungeonLayout layout, TrapLog log)
        {
            _seed = seed ^ DungeonPlanner.Hash(scene + "/trampa");
            Scene = scene;
            Layout = layout;
            Log = log;
            for (int y = 0; y < layout.Height; y++)
                for (int x = 0; x < layout.Width; x++)
                {
                    var c = new Vector2Int(x, y);
                    if (layout.IsWalkable(c) && layout.Get(c) != 'D') Cells.Add(c);
                }
        }

        public static RoomTrap Create(TrapKind kind, uint seed, string scene, DungeonLayout layout, TrapLog log)
        {
            switch (kind)
            {
                case TrapKind.Mines: return new MinesTrap(seed, scene, layout, log);
                case TrapKind.Numbers: return new NumbersTrap(seed, scene, layout, log);
                case TrapKind.Hidden: return new HiddenTrap(seed, scene, layout, log);
                case TrapKind.Sleeper: return new SleeperTrap(seed, scene, layout, log);
                default: return null;
            }
        }

        /// <summary>Nombre corto para el mapa.</summary>
        public static string NameOf(TrapKind kind)
        {
            switch (kind)
            {
                case TrapKind.Mines: return "Suelo minado";
                case TrapKind.Numbers: return "Sala de los números";
                case TrapKind.Sleeper: return "Criatura dormida";
                default: return "Casillas ocultas";
            }
        }

        /// <summary>Qué hay que hacer, en una línea.</summary>
        public abstract string Hint { get; }
        /// <summary>% de la vida máxima que quita.</summary>
        public abstract int DamagePercent { get; }
        /// <summary>Lo que se lee en el suelo en una ronda. Las casillas que no salen no tienen nada escrito.</summary>
        public abstract IReadOnlyDictionary<Vector2Int, TrapMark> Marks(int round);

        /// <summary>El equipo de este jugador empieza a jugar en la sala.</summary>
        public virtual void Enter(int round, IEnumerable<Vector2Int> team) { }
        /// <summary>Al caer en la casilla hay que sacar más que este número (0 = nada que superar).</summary>
        public virtual int ToBeat(Vector2Int cell) => 0;
        /// <summary>Caer en una casilla descubre algo, así que después no se puede elegir otra.</summary>
        public virtual bool LandingReveals => false;
        /// <summary>Un personaje cae en la casilla. Devuelve true si salta la trampa.</summary>
        public virtual bool Spring(Vector2Int cell) => false;
        /// <summary>Casillas que hacen daño al cerrar el turno de una ronda.</summary>
        public virtual IReadOnlyCollection<Vector2Int> Struck(int round) => Array.Empty<Vector2Int>();
        /// <summary>Lo que se lee cuando hacen daño, y el color del destello.</summary>
        public virtual string StruckText => "¡El suelo explota!";
        public virtual Color BlastColor => new Color(1f, 0.45f, 0.1f);

        // ── Ruido (SleeperTrap) ──

        /// <summary>Antes de elegir casilla hay que tirar también el dado de ruido.</summary>
        public virtual bool NoiseDie => false;
        /// <summary>Ruido de cada casilla que se avanza si en el dado de ruido sale 'die'.</summary>
        public virtual int StepNoise(int die) => 0;
        /// <summary>El personaje puede elegir entre estas casillas, a tantos pasos cada una (null = ya ha terminado).</summary>
        public virtual void Choosing(IReadOnlyDictionary<Vector2Int, int> steps, int die) { }
        /// <summary>Un personaje propio ha terminado su turno después de andar estos pasos.</summary>
        public virtual void CharacterDone(int steps, int die) { }
        /// <summary>El equipo de este jugador ha terminado la ronda en la sala. Hay que llamarlo antes de enviar el turno.</summary>
        public virtual void TeamDone(int round, string player) { }
        /// <summary>Este jugador ha abierto un cofre.</summary>
        public virtual void ChestOpened(int round, string chest) { }
        /// <summary>Lo que añade a la barra abrir un cofre (0 = la sala no tiene barra de ruido).</summary>
        public virtual int ChestNoise => 0;
        /// <summary>Empieza una ronda: ¿golpea la criatura al equipo de este jugador? Solo devuelve true una vez por ronda.</summary>
        public virtual bool Strikes(int round, string player) => false;
        /// <summary>Ruido acumulado, de 0 a 1.</summary>
        public virtual float NoiseLevel(int round) => 0f;

        /// <summary>PV que pierde un personaje con esa vida máxima.</summary>
        public int Damage(int maxHp) => Mathf.Max(1, maxHp * DamagePercent / 100);

        private protected DungeonPlanner.Rng Random(int round) =>
            new DungeonPlanner.Rng(_seed ^ DungeonPlanner.Hash("ronda" + round));
    }

    /// <summary>Cada ronda, cada casilla enseña su probabilidad de explotar al cerrar el turno.</summary>
    public class MinesTrap : RoomTrap
    {
        private readonly Dictionary<Vector2Int, TrapMark> _marks = new Dictionary<Vector2Int, TrapMark>();
        private readonly HashSet<Vector2Int> _explode = new HashSet<Vector2Int>();
        private int _round = -1;

        public MinesTrap(uint seed, string scene, DungeonLayout layout, TrapLog log) : base(seed, scene, layout, log) { }

        public override string Hint => "Suelo minado: al cerrar el turno, cada casilla puede explotar según su porcentaje.";
        public override int DamagePercent => TrapRules.MineDamagePercent;
        public override IReadOnlyDictionary<Vector2Int, TrapMark> Marks(int round) { Roll(round); return _marks; }
        public override IReadOnlyCollection<Vector2Int> Struck(int round) { Roll(round); return _explode; }

        private void Roll(int round)
        {
            if (_round == round) return;
            _round = round;
            _marks.Clear();
            _explode.Clear();
            var rng = Random(round);
            foreach (var c in Cells)
            {
                int chance = TrapRules.MineChances[rng.Range(TrapRules.MineChances.Length)];
                _marks[c] = new TrapMark(chance + "%", (chance - 10) / 80f);
                if (rng.Range(100) < chance) _explode.Add(c);
            }
        }
    }

    /// <summary>Cada casilla tiene un número del 2 al 5, fijo toda la partida: al caer en ella hay que superarlo con el dado.</summary>
    public class NumbersTrap : RoomTrap
    {
        private readonly Dictionary<Vector2Int, int> _numbers = new Dictionary<Vector2Int, int>();
        private readonly Dictionary<Vector2Int, TrapMark> _marks = new Dictionary<Vector2Int, TrapMark>();

        public NumbersTrap(uint seed, string scene, DungeonLayout layout, TrapLog log) : base(seed, scene, layout, log)
        {
            var rng = Random(0);
            foreach (var c in Cells)
            {
                int n = TrapRules.Numbers[rng.Range(TrapRules.Numbers.Length)];
                _numbers[c] = n;
                _marks[c] = new TrapMark(n.ToString(), (n - 2) / 3f);
            }
        }

        public override string Hint => "Sala de los números: al caer en una casilla, saca más que su número o perderás vida.";
        public override int DamagePercent => TrapRules.NumberDamagePercent;
        public override IReadOnlyDictionary<Vector2Int, TrapMark> Marks(int round) => _marks;
        public override int ToBeat(Vector2Int cell) => _numbers.TryGetValue(cell, out int n) ? n : 0;
    }

    /// <summary>
    /// Buscaminas: las minas no se ven. Al caer en una casilla se descubre para todos cuántas hay en las ocho de
    /// alrededor o, si era una mina, explota y queda gastada. Las casillas por las que solo se pasa no cuentan.
    /// </summary>
    public class HiddenTrap : RoomTrap
    {
        private readonly HashSet<Vector2Int> _mines = new HashSet<Vector2Int>();

        public HiddenTrap(uint seed, string scene, DungeonLayout layout, TrapLog log) : base(seed, scene, layout, log)
        {
            var avoid = layout.FindAll('D');
            if (avoid.Count == 0) avoid = layout.FindAll('A');
            var options = new List<Vector2Int>();
            foreach (var c in Cells)
                if (!avoid.Exists(d => CreatureWalk.Distance(d, c) <= TrapRules.HiddenSafeDistance)) options.Add(c);
            var rng = Random(0);
            for (int left = Cells.Count * TrapRules.HiddenMinePercent / 100; left > 0 && options.Count > 0; left--)
            {
                int i = rng.Range(options.Count);
                _mines.Add(options[i]);
                options.RemoveAt(i);
            }
        }

        public override string Hint => "Casillas ocultas: hay minas que no se ven. El número dice cuántas hay alrededor.";
        public override int DamagePercent => TrapRules.MineDamagePercent;
        public override bool LandingReveals => true;

        private string Entry(Vector2Int c) => $"{Scene}|pisada|{c.x},{c.y}";

        public override void Enter(int round, IEnumerable<Vector2Int> team)
        {
            foreach (var c in team) if (Cells.Contains(c) && !_mines.Contains(c)) Log.Add(Entry(c));   // donde aparecen nunca explota
        }

        public override bool Spring(Vector2Int cell)
        {
            if (!Cells.Contains(cell) || Log.Has(Entry(cell))) return false;
            Log.Add(Entry(cell));
            return _mines.Contains(cell);
        }

        public override IReadOnlyDictionary<Vector2Int, TrapMark> Marks(int round)
        {
            var marks = new Dictionary<Vector2Int, TrapMark>();
            foreach (var c in Cells)
            {
                if (!Log.Has(Entry(c))) { marks[c] = new TrapMark("?", -1f); continue; }
                if (_mines.Contains(c)) { marks[c] = new TrapMark("X", 1f); continue; }   // ya ha explotado
                int around = 0;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        if (_mines.Contains(c + new Vector2Int(dx, dy))) around++;
                marks[c] = new TrapMark(around.ToString(), Mathf.Min(1f, around / 3f));
            }
            return marks;
        }
    }

    /// <summary>
    /// Una criatura duerme junto a un cofre ('N' en el mapa). La barra de ruido es común a todos los jugadores: sube sola
    /// cada ronda, con cada casilla que se anda y al abrir un cofre. Si al acabar la ronda está llena, la criatura
    /// se despierta, golpea a todos los que estén en la sala y vuelve a dormirse con la barra a cero.
    ///
    /// Antes de avanzar se tira el dado de ruido: cuanto más alto, más suena cada casilla. Ir siempre despacio deja que la
    /// barra suba sola y correr siempre la llena: conviene correr con un valor bajo y quedarse quieto con uno alto. Lo que hace cada jugador en una ronda va en TrapLog antes
    /// de cerrar su turno, así que al empezar la siguiente todos calculan la misma barra.
    /// </summary>
    public class SleeperTrap : RoomTrap
    {
        private readonly Dictionary<Vector2Int, TrapMark> _marks = new Dictionary<Vector2Int, TrapMark>();
        private int _pending;   // ruido de los personajes propios que ya han jugado esta ronda

        public SleeperTrap(uint seed, string scene, DungeonLayout layout, TrapLog log) : base(seed, scene, layout, log) { }

        public override string Hint => "Una criatura duerme junto al cofre. Si la barra de ruido se llena, golpeará a todos.";
        public override int DamagePercent => TrapRules.SleeperDamagePercent;
        public override int ChestNoise => TrapRules.SleeperChestNoise;
        public override string StruckText => "¡La criatura se despierta!";

        public override bool NoiseDie => true;
        public override int StepNoise(int die) => die < 1 ? 0 : TrapRules.SleeperStepNoise[Mathf.Min(die, TrapRules.SleeperStepNoise.Length) - 1];

        public override void Choosing(IReadOnlyDictionary<Vector2Int, int> steps, int die)
        {
            _marks.Clear();
            if (steps == null) return;
            foreach (var kv in steps)
            {
                if (!Cells.Contains(kv.Key)) continue;   // la puerta también suena, pero no lleva nada escrito
                int noise = kv.Value * StepNoise(die);
                _marks[kv.Key] = new TrapMark("+" + noise, Mathf.Min(1f, noise / 40f));
            }
        }

        /// <summary>Lo que sonaría al ir a cada casilla, mientras se elige.</summary>
        public override IReadOnlyDictionary<Vector2Int, TrapMark> Marks(int round) => _marks;

        public override void CharacterDone(int steps, int die) => _pending += steps * StepNoise(die);

        private string Prefix => Scene + "|ruido|";
        private string StrikeEntry(int round, string player) => $"{Scene}|golpe|{round}|{player}";

        public override void TeamDone(int round, string player)
        {
            Log.Add($"{Prefix}{round}|{player}|{_pending}");   // también sin ruido: así consta que estaba en la sala
            _pending = 0;
        }

        public override void ChestOpened(int round, string chest) => Log.Add($"{Prefix}{round}|cofre {chest}|{ChestNoise}");

        /// <summary>Barra al empezar una ronda, y si la criatura se despertó al acabar la anterior.</summary>
        private int LevelAt(int round, out bool woke, out int thisRound)
        {
            thisRound = 0;
            var rounds = new SortedDictionary<int, int>();
            foreach (var e in Log.All)
            {
                if (!e.StartsWith(Prefix, StringComparison.Ordinal)) continue;
                var p = e.Substring(Prefix.Length).Split('|');
                if (p.Length != 3 || !int.TryParse(p[0], out int r) || !int.TryParse(p[2], out int noise)) continue;
                rounds.TryGetValue(r, out int sum);
                rounds[r] = sum + noise;
            }
            int level = 0;
            woke = false;
            foreach (var kv in rounds)   // las rondas sin nadie en la sala no cuentan
            {
                if (kv.Key == round) thisRound = kv.Value;
                if (kv.Key >= round) break;
                level += kv.Value + TrapRules.SleeperRestless;
                if (level < TrapRules.SleeperWakes) continue;
                level = 0;
                woke = kv.Key == round - 1;
            }
            return level;
        }

        public override float NoiseLevel(int round) =>
            Mathf.Min(1f, (LevelAt(round, out _, out int now) + now + _pending) / (float)TrapRules.SleeperWakes);

        public override bool Strikes(int round, string player)
        {
            LevelAt(round, out bool woke, out _);
            if (!woke || Log.Has(StrikeEntry(round, player))) return false;
            foreach (var e in Log.All)
            {
                if (!e.StartsWith($"{Prefix}{round - 1}|{player}|", StringComparison.Ordinal)) continue;   // no estaba en la sala
                Log.Add(StrikeEntry(round, player));
                return true;
            }
            return false;
        }
    }
}
