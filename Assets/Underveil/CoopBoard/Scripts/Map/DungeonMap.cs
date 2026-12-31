using System;
using System.Collections.Generic;
using BeastInstincts.Inventario;
using BeastInstincts.Salas;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Mapa de la partida en curso: qué salas hay, dónde están y cuáles se han descubierto.
    ///
    ///  · La semilla sale del id de la sala (SesionPartida.SalaId): los dos jugadores tienen el mismo mapa.
    ///    Sin sala (al probar una escena suelta) es aleatoria.
    ///  · Al cargar una escena de la mazmorra, y antes de los Start(), pone en el tablero las puertas de esta
    ///    partida, marca la sala como descubierta y crea el botón del mapa.
    ///  · Al volver al menú se olvida la partida.
    ///
    /// También lleva los cofres abiertos, las llaves, las criaturas vencidas y las puertas desbloqueadas, comunes a los dos jugadores.
    ///
    /// Red: quien lleve la partida escucha OnRoomDiscovered, envía Discovered y llama a MergeDiscovered con
    /// lo que haya descubierto el compañero. Con los cofres, igual: OnChestOpened, OpenedChests, MergeOpenedChests.
    /// Y con las criaturas: OnCreatureDefeated, DefeatedCreatures, MergeDefeatedCreatures.
    /// Y con las puertas selladas: OnDoorSolved, SolvedDoors, MergeSolvedDoors.
    /// Y con las salas trampa: Traps.OnAdded, Traps.All, MergeTraps.
    /// </summary>
    public static class DungeonMap
    {
        private static DungeonPlan _plan;
        private static string _matchKey;
        private static readonly HashSet<string> _discovered = new HashSet<string>();

        /// <summary>Este jugador ha entrado en una sala que nadie había descubierto (nombre de la escena).</summary>
        public static event Action<string> OnRoomDiscovered;
        /// <summary>Ha cambiado algo que se ve en el mapa.</summary>
        public static event Action OnChanged;

        /// <summary>Salas descubiertas por cualquiera de los dos jugadores (nombres de escena).</summary>
        public static IReadOnlyCollection<string> Discovered => _discovered;
        public static bool IsDiscovered(string scene) => _discovered.Contains(scene);

        /// <summary>Sala en la que está el compañero (null si no hay o no se sabe).</summary>
        public static string PartnerRoom { get; private set; }

        public static DungeonPlan Plan { get { EnsureMatch(); return _plan; } }

        /// <summary>Añade las salas descubiertas por el compañero. No lanza OnRoomDiscovered.</summary>
        public static void MergeDiscovered(IEnumerable<string> scenes)
        {
            if (scenes == null) return;
            EnsureMatch();
            bool changed = false;
            foreach (var s in scenes)
                if (_plan.Find(s) != null && _discovered.Add(s)) changed = true;
            if (changed) OnChanged?.Invoke();
        }

        public static bool IsFloorDiscovered(int floor) => !Plan.rooms.Exists(r => r.floor == floor && !_discovered.Contains(r.scene));

        /// <summary>Descubre de golpe todas las salas de una planta, para los dos jugadores (Radar de Ecos).</summary>
        public static void RevealFloor(int floor)
        {
            foreach (var room in Plan.rooms)
                if (room.floor == floor && _discovered.Add(room.scene)) OnRoomDiscovered?.Invoke(room.scene);
            OnChanged?.Invoke();
        }

        public static void SetPartnerRoom(string scene)
        {
            if (scene == DungeonWorld.Ambush) return;   // sigue en la sala del cofre
            if (PartnerRoom == scene) return;
            PartnerRoom = scene;
            OnChanged?.Invoke();
        }

        // ───────────── Cofres y llaves ─────────────

        private static readonly HashSet<string> _opened = new HashSet<string>();
        private static DungeonBoard3D _board;

        public const int KeysNeeded = DungeonPlanner.Keys;

        /// <summary>Este jugador ha abierto un cofre (id del cofre).</summary>
        public static event Action<string> OnChestOpened;
        /// <summary>Cofres abiertos por cualquiera de los dos jugadores.</summary>
        public static IReadOnlyCollection<string> OpenedChests => _opened;
        public static bool IsChestOpen(string chestId) => _opened.Contains(chestId);

        /// <summary>Llaves encontradas entre los dos.</summary>
        public static int Keys
        {
            get
            {
                int n = 0;
                foreach (var c in Plan.chests) if (c.item == ChestLoot.Key && _opened.Contains(c.id)) n++;
                return n;
            }
        }

        /// <summary>A la planta del jefe final solo se sube con todas las llaves.</summary>
        public static bool CanReachFloor(int floor) => floor != DungeonPlanner.FinalFloor || Keys >= KeysNeeded;

        /// <summary>¿Hay un cofre cerrado en una casilla contigua a 'cell', en la sala actual?</summary>
        public static bool ChestNear(DungeonLayout layout, Vector2Int cell, out string chestId)
        {
            foreach (var (chest, at) in ChestsIn(SceneManager.GetActiveScene().name, layout))
                if (!_opened.Contains(chest.id) && Mathf.Abs(at.x - cell.x) + Mathf.Abs(at.y - cell.y) == 1)
                {
                    chestId = chest.id;
                    return true;
                }
            chestId = null;
            return false;
        }

        /// <summary>Abre un cofre y devuelve el texto para el jugador.</summary>
        public static string OpenChest(string chestId)
        {
            var chest = Plan.chests.Find(c => c.id == chestId);
            if (chest == null || !_opened.Add(chestId)) return "Este cofre ya está abierto.";
            ShowOpenedChests();
            OnChestOpened?.Invoke(chestId);
            OnChanged?.Invoke();
            if (chest.item != ChestLoot.Key)
            {
                LootBag.Add(chest.item);
                if (chest.item.Exported) InventarioService.Guardar(chest.item);
                return $"Has encontrado: {chest.item.name}. {chest.item.description}";
            }
            return Keys >= KeysNeeded
                ? $"¡Tenéis las {KeysNeeded} llaves! Ya podéis subir a la planta {DungeonPlanner.FinalFloor}."
                : $"¡Has encontrado una llave! Lleváis {Keys} de {KeysNeeded}.";
        }

        // ───────────── Emboscadas ─────────────

        private static PlacedChest _ambush;

        /// <summary>¿Hay un enemigo escondido en este cofre, que sigue cerrado?</summary>
        public static bool HasEnemy(string chestId) =>
            !_opened.Contains(chestId) && Plan.chests.Exists(c => c.id == chestId && c.enemy != null);

        /// <summary>Empieza el combate contra el enemigo del cofre. Devuelve la escena que hay que cargar.</summary>
        public static string StartAmbush(string chestId)
        {
            _fightCreature = null;
            _ambush = Plan.chests.Find(c => c.id == chestId);
            return DungeonWorld.Ambush;
        }

        /// <summary>
        /// Enemigo vencido. Devuelve el texto. En un cofre lo abre, así que lo llama solo quien se queda el contenido;
        /// con una criatura (IsCreatureFight) lo pueden llamar los dos.
        /// </summary>
        public static string WinAmbush()
        {
            var plan = Plan;   // puede empezar una partida nueva y borrar _fightCreature
            if (_fightCreature == null) return OpenChest(AmbushChest.id);
            if (_defeated.Add(_fightCreature.id))
            {
                OnCreatureDefeated?.Invoke(_fightCreature.id);
                OnChanged?.Invoke();
            }
            return $"{_fightCreature.enemy.name}: vencido. Ya no volverá a esta sala.";
        }

        /// <summary>Cofre de la emboscada actual (al dar Play directamente en la escena, el primero de la partida).</summary>
        public static PlacedChest AmbushChest
        {
            get
            {
                var plan = Plan;   // puede empezar una partida nueva y borrar _ambush
                return _ambush ?? plan.chests[0];
            }
        }

        /// <summary>Casilla de un cofre, si está en esa sala.</summary>
        public static bool ChestCell(PlacedChest chest, string scene, DungeonLayout layout, out Vector2Int cell)
        {
            foreach (var (c, at) in ChestsIn(scene, layout))
                if (c == chest) { cell = at; return true; }
            cell = default;
            return false;
        }

        /// <summary>Sala del mapa en la que está quien juega una escena.</summary>
        public static string RoomOf(string scene) => scene == DungeonWorld.Ambush ? FightRoom : scene;

        // ───────────── Criaturas que pasean ─────────────

        private static readonly HashSet<string> _defeated = new HashSet<string>();
        private static PlacedCreature _fightCreature;
        private static Vector2Int _fightCell;

        /// <summary>Este jugador ha vencido a una criatura (su id).</summary>
        public static event Action<string> OnCreatureDefeated;
        /// <summary>Criaturas vencidas por cualquiera de los dos jugadores.</summary>
        public static IReadOnlyCollection<string> DefeatedCreatures => _defeated;
        public static bool IsDefeated(string creatureId) => _defeated.Contains(creatureId);

        /// <summary>Añade las criaturas vencidas por el compañero. No lanza OnCreatureDefeated.</summary>
        public static void MergeDefeatedCreatures(IEnumerable<string> creatureIds)
        {
            if (creatureIds == null) return;
            var plan = Plan;
            bool changed = false;
            foreach (var id in creatureIds)
                if (plan.creatures.Exists(c => c.id == id) && _defeated.Add(id)) changed = true;
            if (changed) OnChanged?.Invoke();
        }

        /// <summary>El próximo combate de la escena Ambush es contra esta criatura, encontrada en 'cell'.</summary>
        public static void StartCreatureFight(PlacedCreature creature, Vector2Int cell)
        {
            _fightCreature = creature;
            _fightCell = cell;
        }

        /// <summary>¿El combate de la escena Ambush es contra una criatura (y no contra el enemigo de un cofre)?</summary>
        public static bool IsCreatureFight => Plan != null && _fightCreature != null;

        /// <summary>Enemigo, sala e id del combate de la escena Ambush.</summary>
        public static DungeonEnemy FightEnemy => IsCreatureFight ? _fightCreature.enemy : DungeonCatalog.Current.chestEnemy;
        public static string FightRoom => IsCreatureFight ? _fightCreature.scene : AmbushChest.scene;
        public static string AmbushId => IsCreatureFight ? _fightCreature.id : AmbushChest.id;

        /// <summary>Casilla del cofre o de la criatura del último combate, si está en esa sala.</summary>
        public static bool FightCell(string scene, DungeonLayout layout, out Vector2Int cell)
        {
            if (!IsCreatureFight) return ChestCell(AmbushChest, scene, layout, out cell);
            cell = _fightCell;
            return _fightCreature.scene == scene;
        }

        /// <summary>Añade los cofres abiertos por el compañero. No lanza OnChestOpened.</summary>
        public static void MergeOpenedChests(IEnumerable<string> chestIds)
        {
            if (chestIds == null) return;
            var plan = Plan;
            bool changed = false;
            foreach (var id in chestIds)
                if (plan.chests.Exists(c => c.id == id) && _opened.Add(id)) changed = true;
            if (!changed) return;
            ShowOpenedChests();
            OnChanged?.Invoke();
        }

        /// <summary>Cofres de una sala con su casilla.</summary>
        private static List<(PlacedChest chest, Vector2Int cell)> ChestsIn(string scene, DungeonLayout layout)
        {
            var list = new List<(PlacedChest chest, Vector2Int cell)>();
            var cells = layout.FindAll('J');
            foreach (var c in Plan.chests)
                if (c.scene == scene && c.index < cells.Count) list.Add((c, cells[c.index]));
            return list;
        }

        private static void ShowOpenedChests()
        {
            if (_board == null || _board.layout == null) return;
            foreach (var (chest, cell) in ChestsIn(_board.gameObject.scene.name, _board.layout))
                if (_opened.Contains(chest.id)) _board.ShowChestOpen(cell);
        }

        // ───────────── Puertas selladas ─────────────

        private static readonly HashSet<string> _solved = new HashSet<string>();

        /// <summary>Este jugador ha resuelto el minijuego de una puerta (id de la puerta).</summary>
        public static event Action<string> OnDoorSolved;
        /// <summary>Puertas desbloqueadas por cualquiera de los dos jugadores.</summary>
        public static IReadOnlyCollection<string> SolvedDoors => _solved;

        public static bool IsSealed(SealedDoor door) => door != null && !_solved.Contains(door.id);

        /// <summary>Puerta de 'cell' en la sala 'scene', si sigue sellada (null si se puede cruzar).</summary>
        public static SealedDoor SealedAt(string scene, DungeonLayout layout, Vector2Int cell)
        {
            if (layout.Get(cell) != 'D') return null;
            var target = DungeonWorld.Target(scene, layout, cell);
            var door = target == null ? null : Plan.sealedDoors.Find(d => d.Joins(scene, target));
            return IsSealed(door) ? door : null;
        }

        /// <summary>Minijuego resuelto: la puerta queda abierta para los dos jugadores, por sus dos lados.</summary>
        public static void SolveDoor(string doorId)
        {
            if (!Plan.sealedDoors.Exists(d => d.id == doorId) || !_solved.Add(doorId)) return;
            ShowSolvedDoors();
            OnDoorSolved?.Invoke(doorId);
            OnChanged?.Invoke();
        }

        /// <summary>Añade las puertas desbloqueadas por el compañero. No lanza OnDoorSolved.</summary>
        public static void MergeSolvedDoors(IEnumerable<string> doorIds)
        {
            if (doorIds == null) return;
            var plan = Plan;
            bool changed = false;
            foreach (var id in doorIds)
                if (plan.sealedDoors.Exists(d => d.id == id) && _solved.Add(id)) changed = true;
            if (!changed) return;
            ShowSolvedDoors();
            OnChanged?.Invoke();
        }

        private static void ShowSolvedDoors()
        {
            if (_board == null || _board.layout == null) return;
            foreach (var cell in _board.layout.FindAll('D'))
                if (SealedAt(_board.gameObject.scene.name, _board.layout, cell) == null) _board.UnlockDoor(cell);
        }

        // ───────────── Salas trampa ─────────────

        /// <summary>Lo que ha pasado en las salas trampa, común a los dos jugadores.</summary>
        public static readonly TrapLog Traps = new TrapLog();

        /// <summary>Añade lo que ha pasado en las salas trampa con el compañero. No lanza Traps.OnAdded.</summary>
        public static void MergeTraps(IEnumerable<string> entries)
        {
            EnsureMatch();
            if (Traps.Merge(entries)) OnChanged?.Invoke();
        }

        // ───────────── Partida ─────────────

        private static void EnsureMatch()
        {
            string sala = SesionPartida.SalaId;
            if (_plan != null && (string.IsNullOrEmpty(sala) || sala == _matchKey)) return;
            EndMatch();
            _matchKey = string.IsNullOrEmpty(sala) ? Guid.NewGuid().ToString() : sala;
            _plan = DungeonPlanner.Generate(DungeonPlanner.Hash(_matchKey));
            Debug.Log($"[Mapa] Mapa nuevo (semilla {_plan.seed}).");
        }

        private static void EndMatch()
        {
            _plan = null;
            _matchKey = null;
            _discovered.Clear();
            _opened.Clear();
            _ambush = null;
            _defeated.Clear();
            _solved.Clear();
            Traps.Clear();
            _fightCreature = null;
            LootBag.Clear();
            TeamHealth.Clear();
            _board = null;
            PartnerRoom = null;
            DungeonWorld.LastScene = null;
            DungeonWorld.ArrivedByElevator = false;
        }

        // ───────────── Escenas ─────────────

        // Con la recarga de dominio desactivada en el editor, los estáticos sobreviven entre un Play y el siguiente
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnRoomDiscovered = null;
            OnChestOpened = null;
            OnCreatureDefeated = null;
            OnDoorSolved = null;
            Traps.ResetListeners();
            LootBag.ResetStatics();
            OnChanged = null;
            EndMatch();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        /// <summary>Unity lo llama después de los Awake y antes de los Start de la escena.</summary>
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive) return;
            if (!DungeonWorld.IsRoom(scene.name)) { EndMatch(); return; }

            EnsureMatch();
            PrepareBoard(scene.name);
            _board = UnityEngine.Object.FindAnyObjectByType<DungeonBoard3D>();
            ShowOpenedChests();
            if (_plan.Find(scene.name) != null && _discovered.Add(scene.name))
            {
                OnRoomDiscovered?.Invoke(scene.name);
                OnChanged?.Invoke();
            }
            var view = new GameObject("DungeonMapView");
            SceneManager.MoveGameObjectToScene(view, scene);
            view.AddComponent<DungeonMapView>();
            if (DungeonWorld.IsBoss(scene.name)) return;
            view.AddComponent<LootBagView>();
            if (_board != null && _board.layout != null) view.AddComponent<DungeonCreatures>().board = _board;
        }

        private static void PrepareBoard(string scene)
        {
            var board = UnityEngine.Object.FindAnyObjectByType<DungeonBoard3D>();
            if (board == null || board.layout == null) return;
            // Se respeta el mapa guardado en la escena si es del tamaño de su sala (puede estar editado a mano)
            string original = DungeonWorld.BaseMapFor(scene);
            string current = board.layout.map;
            string saved = DungeonLayout.SameSize(current, original) ? current : original;
            var room = _plan.Find(scene);
            string map = room != null ? DungeonPlanner.MapWithDoors(_plan, room, saved) : saved;   // la emboscada no es una sala del mapa
            // La sala del jefe final es una copia de otra: su cubo se vuelve a generar con su color
            bool recolor = DungeonWorld.TryBoss(scene, out var boss) && board.bossColor != boss.color;
            var enemy = scene == DungeonWorld.Ambush ? FightEnemy
                      : room == null || !room.boss ? null
                      : room.floor == DungeonPlanner.FinalFloor ? DungeonCatalog.Current.finalBoss : DungeonCatalog.Current.floorBoss;
            var model = enemy != null ? enemy.model : EnemyModel.Cube;
            board.enemy = enemy;
            if (map == current && !recolor && board.enemyModel == model) { board.EnsureBuilt(); return; }
            board.enemyModel = model;
            if (recolor) board.bossColor = boss.color;

            var layout = ScriptableObject.CreateInstance<DungeonLayout>();   // copia: no se toca el asset
            layout.map = map;
            board.layout = layout;
            board.Rebuild();
        }
    }
}
