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
        /// <summary>Lado del muro en el que hay puerta → escena a la que lleva.</summary>
        public readonly Dictionary<DoorSide, string> links = new Dictionary<DoorSide, string>();
    }

    /// <summary>Mapa completo de una partida: 3 plantas y la del jefe final, unidas por el ascensor.</summary>
    public class DungeonPlan
    {
        public uint seed;
        public readonly List<PlacedRoom> rooms = new List<PlacedRoom>();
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
    ///  · Las puertas de cada sala se abren solo en los lados en los que hay otra sala.
    /// </summary>
    public static class DungeonPlanner
    {
        public const int Floors = 4;
        /// <summary>Planta del jefe final: la última. La partida nunca empieza en ella.</summary>
        public const int FinalFloor = Floors;

        private static readonly string[] Centrals = { DungeonWorld.Lower, DungeonWorld.Stairs, DungeonWorld.Floor1 };
        private static readonly string[] Normals = { DungeonWorld.Main, DungeonWorld.Rect, DungeonWorld.UpperRect };
        private static readonly string[] BossRooms = { DungeonWorld.Boss, DungeonWorld.BossBlue, DungeonWorld.BossGreen };
        private static readonly string[] FinalNormals = { DungeonWorld.Floor4Hall, DungeonWorld.Floor4Vault };
        private static readonly DoorSide[] Sides = { DoorSide.Top, DoorSide.Bottom, DoorSide.Left, DoorSide.Right };

        /// <summary>
        /// Generador propio (xorshift): System.Random no garantiza la misma secuencia en todas las
        /// plataformas y los dos móviles tienen que obtener exactamente el mismo mapa.
        /// </summary>
        private struct Rng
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
            return plan;
        }

        /// <summary>Pega 'room' a un lado libre, elegido al azar, de una de las salas ya colocadas en la planta.</summary>
        private static void Attach(List<PlacedRoom> onFloor, PlacedRoom room, ref Rng rng, bool awayFromElevator = false)
        {
            var options = new List<(PlacedRoom host, DoorSide side)>();
            foreach (var host in onFloor)
            {
                if (host.boss || (awayFromElevator && host.central)) continue;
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
        /// lado enlazado. Las salas de jefe no cambian (se sale de ellas al terminar el combate).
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

            var sb = new System.Text.StringBuilder(w * h + h);
            for (int y = h - 1; y >= 0; y--)
            {
                for (int x = 0; x < w; x++) sb.Append(cells[x, y]);
                if (y > 0) sb.Append('\n');
            }
            return sb.ToString();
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
