using System.Collections.Generic;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>Una sala colocada en el mapa de la partida.</summary>
    public class PlacedRoom
    {
        public string scene;
        public int floor;                 // 1..4
        public Vector2Int pos;            // celda dentro de su planta; el ascensor está en (0,0)
        public bool central, boss;
        /// <summary>Trampa de la sala (None = no es una sala trampa).</summary>
        public TrapKind trap;
        /// <summary>Lado del muro en el que hay puerta → escena a la que lleva.</summary>
        public readonly Dictionary<DoorSide, string> links = new Dictionary<DoorSide, string>();
    }

    /// <summary>Un cofre de la partida. El cofre número 'index' de una sala es la casilla 'J' número 'index' de su mapa.</summary>
    public class PlacedChest
    {
        public string id, scene;
        public int index;
        public ChestItem item;
        /// <summary>Enemigo que hay que vencer para abrirlo (null = ninguno).</summary>
        public DungeonEnemy enemy;
    }

    /// <summary>Una criatura que pasea por una sala. Por qué casillas va lo calcula CreatureWalk.</summary>
    public class PlacedCreature
    {
        public string id, scene;
        public int index;
        public DungeonEnemy enemy;
    }

    /// <summary>
    /// Puerta sellada: une dos salas y no se puede cruzar, desde ninguno de los dos lados, hasta que alguien
    /// resuelve su minijuego.
    /// </summary>
    public class SealedDoor
    {
        public string id, sceneA, sceneB;
        public DoorGame game;
        /// <summary>De aquí sale el desorden: distinto en cada partida y en cada puerta, igual para los dos jugadores.</summary>
        public uint seed;
        /// <summary>Minijuego a medias, por si se cierra la ventana. Solo en este móvil.</summary>
        public object progress;

        public bool Joins(string a, string b) => (sceneA == a && sceneB == b) || (sceneA == b && sceneB == a);
    }

    /// <summary>Mapa completo de una partida: 3 plantas y la del jefe final, unidas por el ascensor.</summary>
    public class DungeonPlan
    {
        public uint seed;
        public readonly List<PlacedRoom> rooms = new List<PlacedRoom>();
        public readonly List<PlacedChest> chests = new List<PlacedChest>();
        public readonly List<PlacedCreature> creatures = new List<PlacedCreature>();
        public readonly List<SealedDoor> sealedDoors = new List<SealedDoor>();
        /// <summary>Escena del ascensor de cada planta, de abajo arriba.</summary>
        public (int floor, string scene)[] elevatorFloors;

        public PlacedRoom Find(string scene) => rooms.Find(r => r.scene == scene);
    }

    /// <summary>
    /// Genera el mapa de la partida a partir de una semilla. Con la misma semilla sale siempre el mismo
    /// mapa, así que los dos jugadores lo calculan en su móvil sin tener que enviarlo por la red.
    ///
    ///  · Plantas 1 a 3: en el centro, una sala con ascensor; alrededor, una sala normal y un jefe. Se sortea
    ///    qué salas van en cada planta. La partida empieza en la sala inicial, que está en una de ellas.
    ///  · La sala normal se pega a un lado cualquiera del ascensor; el jefe, a un lado libre del ascensor
    ///    o de la sala normal. Los jefes no llevan a ninguna otra sala.
    ///  · Planta 4: ascensor, dos salas y el jefe final. Sus salas son siempre las mismas, colocadas al azar, y al
    ///    jefe final nunca se entra directamente desde el ascensor.
    ///  · Una o dos salas trampa en cada planta (RoomTrap), pegadas al ascensor o a una sala normal. No llevan a ninguna
    ///    otra sala, así que nunca hay que cruzarlas para llegar al jefe. No tienen criaturas ni emboscadas.
    ///  · Cofres: uno o dos en cada sala sin jefe, así que siempre hay al menos tres por planta. Las llaves están
    ///    en salas distintas de las plantas 1 a 3; el resto de cofres sortea su contenido (ChestLoot).
    ///    Algunos esconden un enemigo, que depende de la mazmorra (DungeonCatalog).
    ///  · Criaturas: unas cuantas paseando por cada sala sin jefe ni trampa, según la mazmorra.
    ///  · Una puerta de cada planta está sellada con un minijuego (DoorPuzzle).
    ///  · Las puertas de cada sala se abren solo en los lados en los que hay otra sala.
    /// </summary>
    public static class DungeonPlanner
    {
        public const int Floors = 4;
        /// <summary>Planta del jefe final: la última. La partida nunca empieza en ella.</summary>
        public const int FinalFloor = Floors;

        /// <summary>Llaves que hay que encontrar para subir a la planta del jefe final.</summary>
        public const int Keys = 5;

        private static readonly string[] Centrals = { DungeonWorld.Lower, DungeonWorld.Stairs, DungeonWorld.Floor1 };
        private static readonly string[] Normals = { DungeonWorld.Main, DungeonWorld.Rect, DungeonWorld.UpperRect };
        private static readonly string[] BossRooms = { DungeonWorld.Boss, DungeonWorld.BossBlue, DungeonWorld.BossGreen };
        private static readonly string[] FinalNormals = { DungeonWorld.Floor4Hall, DungeonWorld.Floor4Vault };
        /// <summary>Trampas que se sortean para cada sala trampa, por separado: se pueden repetir.</summary>
        private static readonly TrapKind[] TrapKinds = { TrapKind.Mines, TrapKind.Numbers, TrapKind.Hidden, TrapKind.Sleeper };
        private static readonly DoorSide[] Sides = { DoorSide.Top, DoorSide.Bottom, DoorSide.Left, DoorSide.Right };

        /// <summary>
        /// Generador propio (xorshift): System.Random no garantiza la misma secuencia en todas las
        /// plataformas y los dos móviles tienen que obtener exactamente el mismo mapa.
        /// </summary>
        internal struct Rng
        {
            private uint _s;
            public Rng(uint seed)
            {
                _s = seed == 0 ? 0x9E3779B9u : seed;
                for (int i = 0; i < 8; i++) Next();
            }
            private uint Next() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return _s; }
            public int Range(int max) => (int)(Next() % (uint)max);
        }

        /// <summary>Hash estable de un texto (FNV-1a). string.GetHashCode cambia entre plataformas.</summary>
        public static uint Hash(string text)
        {
            uint h = 2166136261u;
            foreach (char c in text ?? "")
            {
                h = unchecked((h ^ (uint)(c & 0xFF)) * 16777619u);
                h = unchecked((h ^ (uint)(c >> 8)) * 16777619u);
            }
            return h;
        }

        // ───────────── Colocación de las salas ─────────────

        public static DungeonPlan Generate(uint seed)
        {
            var rng = new Rng(seed);
            var plan = new DungeonPlan { seed = seed, elevatorFloors = new (int floor, string scene)[Floors] };
            var centrals = Shuffled(Centrals, ref rng);
            var normals = Shuffled(Normals, ref rng);
            var bosses = Shuffled(BossRooms, ref rng);

            for (int i = 0; i < FinalFloor - 1; i++)
            {
                var onFloor = new List<PlacedRoom>
                {
                    new PlacedRoom { scene = centrals[i], floor = i + 1, pos = Vector2Int.zero, central = true },
                };
                plan.elevatorFloors[i] = (i + 1, centrals[i]);
                Attach(onFloor, new PlacedRoom { scene = normals[i], floor = i + 1 }, ref rng);
                Attach(onFloor, new PlacedRoom { scene = bosses[i], floor = i + 1, boss = true }, ref rng);
                plan.rooms.AddRange(onFloor);
            }

            var final = new List<PlacedRoom> { new PlacedRoom { scene = DungeonWorld.Floor4, floor = FinalFloor, pos = Vector2Int.zero, central = true } };
            plan.elevatorFloors[FinalFloor - 1] = (FinalFloor, DungeonWorld.Floor4);
            foreach (var scene in Shuffled(FinalNormals, ref rng))
                Attach(final, new PlacedRoom { scene = scene, floor = FinalFloor }, ref rng);
            Attach(final, new PlacedRoom { scene = DungeonWorld.FinalBoss, floor = FinalFloor, boss = true }, ref rng, awayFromElevator: true);
            plan.rooms.AddRange(final);
            PlaceTraps(plan);
            PlaceChests(plan);
            PlaceCreatures(plan);
            SealDoors(plan);
            return plan;
        }

        /// <summary>Añade las salas trampa de cada planta: cuántas, de qué tipo y dónde, al azar.</summary>
        private static void PlaceTraps(DungeonPlan plan)
        {
            var rng = new Rng(plan.seed ^ Hash("trampas"));
            for (int floor = 1; floor <= Floors; floor++)
            {
                var onFloor = plan.rooms.FindAll(r => r.floor == floor);
                int count = TrapRules.MinPerFloor + rng.Range(TrapRules.MaxPerFloor - TrapRules.MinPerFloor + 1);
                for (int i = 0; i < count; i++)
                {
                    var room = new PlacedRoom { scene = DungeonWorld.TrapScene(floor, i), floor = floor, trap = TrapKinds[rng.Range(TrapKinds.Length)] };
                    Attach(onFloor, room, ref rng);
                    plan.rooms.Add(room);
                }
            }
        }

        /// <summary>
        /// Sella una puerta por planta, al azar. Nunca la que une la sala inicial con el ascensor: la partida
        /// empieza ahí y siempre se tiene que poder salir a explorar sin resolver nada.
        /// </summary>
        private static void SealDoors(DungeonPlan plan)
        {
            var rng = new Rng(plan.seed ^ Hash("puertas"));
            int games = System.Enum.GetValues(typeof(DoorGame)).Length;
            for (int floor = 1; floor <= Floors; floor++)
            {
                var options = new List<(string a, string b)>();
                foreach (var room in plan.rooms)
                {
                    if (room.floor != floor) continue;
                    foreach (var side in Sides)
                    {
                        // Cada puerta está en las dos salas: se cuenta una vez
                        if (!room.links.TryGetValue(side, out var other) || string.CompareOrdinal(room.scene, other) > 0) continue;
                        if ((room.scene == DungeonWorld.Main && plan.Find(other).central) || (other == DungeonWorld.Main && room.central)) continue;
                        options.Add((room.scene, other));
                    }
                }
                var (a, b) = options[rng.Range(options.Count)];
                string id = $"{a}-{b}";
                plan.sealedDoors.Add(new SealedDoor { id = id, sceneA = a, sceneB = b, game = (DoorGame)rng.Range(games), seed = plan.seed ^ Hash(id) });
            }
        }

        /// <summary>Casillas de suelo a partir de las que una sala cuenta como grande.</summary>
        private const int BigRoom = 70;

        private static void PlaceCreatures(DungeonPlan plan)
        {
            var dungeon = DungeonCatalog.Current;
            if (dungeon.wanderer == null) return;
            var rng = new Rng(plan.seed ^ Hash("criaturas"));
            foreach (var room in plan.rooms)
            {
                if (room.boss || room.trap != TrapKind.None) continue;
                int floor = 0;
                foreach (char c in DungeonWorld.BaseMapFor(room.scene)) if (c == '.') floor++;
                int max = floor >= BigRoom ? dungeon.maxWanderers : Mathf.Max(dungeon.minWanderers, dungeon.maxWanderers - 1);
                int count = dungeon.minWanderers + rng.Range(max - dungeon.minWanderers + 1);
                for (int i = 0; i < count; i++)
                    plan.creatures.Add(new PlacedCreature { id = $"{room.scene}_criatura_{i}", scene = room.scene, index = i, enemy = dungeon.wanderer });
            }
        }

        private static void PlaceChests(DungeonPlan plan)
        {
            var rng = new Rng(plan.seed ^ Hash("cofres"));
            var keyRooms = new List<string>();
            foreach (var room in plan.rooms)
            {
                if (room.boss) continue;
                int count = 1 + rng.Range(2);
                for (int i = 0; i < count; i++)
                    plan.chests.Add(new PlacedChest
                    {
                        id = $"{room.scene}_{i}", scene = room.scene, index = i,
                        item = ChestLoot.Pick(rng.Range(ChestLoot.TotalWeight)),
                    });
                if (room.floor != FinalFloor) keyRooms.Add(room.scene);
            }
            var shuffled = Shuffled(keyRooms.ToArray(), ref rng);
            for (int k = 0; k < Keys; k++)
            {
                var inRoom = plan.chests.FindAll(c => c.scene == shuffled[k]);
                inRoom[rng.Range(inRoom.Count)].item = ChestLoot.Key;
            }

            // También los cofres con llave: si se pierde el combate se puede repetir, así que nunca se pierde una llave
            var dungeon = DungeonCatalog.Current;
            foreach (var chest in plan.chests)
                if (plan.Find(chest.scene).trap == TrapKind.None && rng.Range(100) < dungeon.chestEnemyPercent) chest.enemy = dungeon.chestEnemy;
        }

        /// <summary>Pega 'room' a un lado libre, elegido al azar, de una de las salas ya colocadas en la planta.</summary>
        private static void Attach(List<PlacedRoom> onFloor, PlacedRoom room, ref Rng rng, bool awayFromElevator = false)
        {
            var options = new List<(PlacedRoom host, DoorSide side)>();
            foreach (var host in onFloor)
            {
                if (host.boss || host.trap != TrapKind.None || (awayFromElevator && host.central)) continue;
                foreach (var side in Sides)
                {
                    var cell = host.pos + Offset(side);
                    if (!onFloor.Exists(r => r.pos == cell)) options.Add((host, side));
                }
            }
            var pick = options[rng.Range(options.Count)];
            room.pos = pick.host.pos + Offset(pick.side);
            pick.host.links[pick.side] = room.scene;
            room.links[Opposite(pick.side)] = pick.host.scene;
            onFloor.Add(room);
        }

        private static string[] Shuffled(string[] source, ref Rng rng)
        {
            var a = (string[])source.Clone();
            for (int i = a.Length - 1; i > 0; i--)
            {
                int j = rng.Range(i + 1);
                (a[i], a[j]) = (a[j], a[i]);
            }
            return a;
        }

        public static Vector2Int Offset(DoorSide side)
        {
            switch (side)
            {
                case DoorSide.Top: return Vector2Int.up;
                case DoorSide.Bottom: return Vector2Int.down;
                case DoorSide.Left: return Vector2Int.left;
                default: return Vector2Int.right;
            }
        }

        private static DoorSide Opposite(DoorSide side)
        {
            switch (side)
            {
                case DoorSide.Top: return DoorSide.Bottom;
                case DoorSide.Bottom: return DoorSide.Top;
                case DoorSide.Left: return DoorSide.Right;
                default: return DoorSide.Left;
            }
        }

        // ───────────── Puertas de cada sala ─────────────

        /// <summary>
        /// Mapa en texto de la sala con las puertas de esta partida: cierra las que traía y abre una en cada
        /// lado enlazado. Cambia los cofres de adorno ('T') por los de la partida ('J'). Las salas de jefe no cambian (se sale de ellas al terminar el combate).
        /// </summary>
        public static string MapWithDoors(DungeonPlan plan, PlacedRoom room, string baseMap)
        {
            if (room.boss) return baseMap;

            var layout = ScriptableObject.CreateInstance<DungeonLayout>();
            layout.map = baseMap;
            layout.Parse();
            int w = layout.Width, h = layout.Height;
            var cells = new char[w, h];
            var oldDoors = new List<Vector2Int>();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = new Vector2Int(x, y);
                    char ch = layout.Get(c);
                    if (ch == 'D')
                    {
                        oldDoors.Add(c);
                        ch = y == 0 && x > 0 && layout.Get(c + Vector2Int.left) == '_' ? '_' : '#';
                    }
                    if (ch == 'T') ch = '.';
                    // Solo las salas centrales tienen ascensor
                    if (ch == 'E' && !room.central) ch = '.';
                    cells[x, y] = ch;
                }

            // Solo valen las puertas a las que se puede llegar andando desde la salida
            var start = layout.FindFirst('A', new Vector2Int(1, 1));
            var reach = new HashSet<Vector2Int>(layout.Reachable(start, w * h, false).Keys) { start };
            var rng = new Rng(plan.seed ^ Hash(room.scene));
            foreach (var side in Sides)
            {
                if (!room.links.ContainsKey(side)) continue;
                if (PickDoor(cells, w, h, side, reach, oldDoors, ref rng, out var door)) cells[door.x, door.y] = 'D';
                else Debug.LogError($"[Mapa] {room.scene} no tiene sitio para una puerta en el lado {side}.");
            }
            Object.Destroy(layout);
            PutChests(cells, w, h, start, plan.chests.FindAll(c => c.scene == room.scene).Count, room.scene, ref rng);
            if (room.trap == TrapKind.Sleeper) PutSleeper(cells, w, h, start, room.scene, ref rng);

            var sb = new System.Text.StringBuilder(w * h + h);
            for (int y = h - 1; y >= 0; y--)
            {
                for (int x = 0; x < w; x++) sb.Append(cells[x, y]);
                if (y > 0) sb.Append('\n');
            }
            return sb.ToString();
        }

        // ───────────── Casillas de los cofres ─────────────

        private static readonly Vector2Int[] Around = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        /// <summary>
        /// Coloca los cofres en suelo despejado: junto a una pared u obstáculo si se puede, nunca al lado de una
        /// puerta, del ascensor, de una salida o de otro cofre, y sin cortar el paso a ninguna casilla.
        /// </summary>
        private static void PutChests(char[,] cells, int w, int h, Vector2Int start, int count, string scene, ref Rng rng)
        {
            for (int i = 0; i < count; i++)
            {
                var reach = Flood(cells, w, h, start);
                var good = new List<Vector2Int>();
                var usable = new List<Vector2Int>();
                for (int y = 1; y < h - 1; y++)
                    for (int x = 1; x < w - 1; x++)
                    {
                        var c = new Vector2Int(x, y);
                        if (cells[x, y] != '.' || !reach.Contains(c) || ChestWithin(cells, w, h, c, 2)) continue;
                        bool free = true, wall = false;
                        foreach (var d in Around)
                        {
                            char n = cells[x + d.x, y + d.y];
                            if (n == 'D' || n == 'E' || n == 'A' || n == 'B') free = false;
                            if (!DungeonLayout.IsWalkableChar(n)) wall = true;
                        }
                        if (!free) continue;
                        cells[x, y] = 'J';
                        bool open = Flood(cells, w, h, start).Count == reach.Count - 1;
                        cells[x, y] = '.';
                        if (!open) continue;
                        usable.Add(c);
                        if (wall) good.Add(c);
                    }
                var options = good.Count > 0 ? good : usable;
                if (options.Count == 0) { Debug.LogError($"[Mapa] No cabe el cofre {i} en {scene}."); return; }
                var pick = options[rng.Range(options.Count)];
                cells[pick.x, pick.y] = 'J';
            }
        }

        /// <summary>
        /// Tumba a la criatura dormida ('N') pegada a un cofre, sin cortar el paso a ninguna casilla ni a ningún cofre.
        /// </summary>
        private static void PutSleeper(char[,] cells, int w, int h, Vector2Int start, string scene, ref Rng rng)
        {
            int reach = Flood(cells, w, h, start).Count;
            var options = new List<Vector2Int>();
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    bool chest = false, free = true;
                    foreach (var d in Around)
                    {
                        char n = cells[x + d.x, y + d.y];
                        if (n == 'J') chest = true;
                        if (n == 'D' || n == 'A' || n == 'B') free = false;
                    }
                    if (cells[x, y] != '.' || !chest || !free) continue;
                    cells[x, y] = 'N';
                    var seen = Flood(cells, w, h, start);
                    bool open = seen.Count == reach - 1;
                    for (int cy = 1; cy < h - 1; cy++)
                        for (int cx = 1; cx < w - 1; cx++)
                            if (cells[cx, cy] == 'J' && !System.Array.Exists(Around, d => seen.Contains(new Vector2Int(cx, cy) + d))) open = false;
                    cells[x, y] = '.';
                    if (open) options.Add(new Vector2Int(x, y));
                }
            if (options.Count == 0) { Debug.LogError($"[Mapa] No cabe la criatura dormida en {scene}."); return; }
            var pick = options[rng.Range(options.Count)];
            cells[pick.x, pick.y] = 'N';
        }

        private static bool ChestWithin(char[,] cells, int w, int h, Vector2Int c, int distance)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (cells[x, y] == 'J' && Mathf.Abs(x - c.x) + Mathf.Abs(y - c.y) <= distance) return true;
            return false;
        }

        /// <summary>Casillas a las que se llega andando desde 'start'.</summary>
        private static HashSet<Vector2Int> Flood(char[,] cells, int w, int h, Vector2Int start)
        {
            var seen = new HashSet<Vector2Int> { start };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (var d in Around)
                {
                    var n = c + d;
                    if (n.x < 0 || n.y < 0 || n.x >= w || n.y >= h) continue;
                    if (DungeonLayout.IsWalkableChar(cells[n.x, n.y]) && seen.Add(n)) queue.Enqueue(n);
                }
            }
            return seen;
        }

        private static bool PickDoor(char[,] cells, int w, int h, DoorSide side, HashSet<Vector2Int> reach,
                                     List<Vector2Int> oldDoors, ref Rng rng, out Vector2Int door)
        {
            bool horizontal = side == DoorSide.Top || side == DoorSide.Bottom;
            var inward = -Offset(side);
            var good = new List<Vector2Int>();     // frente a suelo despejado
            var usable = new List<Vector2Int>();   // frente a cualquier casilla transitable
            for (int i = 1; i < (horizontal ? w : h) - 1; i++)
            {
                var c = horizontal ? new Vector2Int(i, side == DoorSide.Top ? h - 1 : 0)
                                   : new Vector2Int(side == DoorSide.Left ? 0 : w - 1, i);
                var front = c + inward;
                char ch = cells[front.x, front.y];
                if (!reach.Contains(front) || ch == 'E') continue;
                if (oldDoors.Contains(c)) { door = c; return true; }   // el sitio pensado para esa sala
                usable.Add(c);
                if (ch == '.' && !NextToElevator(cells, front, horizontal)) good.Add(c);
            }
            var options = good.Count > 0 ? good : usable;
            door = options.Count > 0 ? options[rng.Range(options.Count)] : default;
            return options.Count > 0;
        }

        private static bool NextToElevator(char[,] cells, Vector2Int c, bool horizontal)
        {
            var d = horizontal ? Vector2Int.right : Vector2Int.up;
            return cells[c.x + d.x, c.y + d.y] == 'E' || cells[c.x - d.x, c.y - d.y] == 'E';
        }
    }
}
