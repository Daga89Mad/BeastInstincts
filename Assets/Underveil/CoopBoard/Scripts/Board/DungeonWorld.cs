using System.Collections.Generic;
using UnityEngine;

namespace Underveil.CoopBoard
{
    public enum DoorSide { Top, Bottom, Left, Right }

    /// <summary>Datos de una sala de jefe: nombre, color del cubo provisional y sala a la que se vuelve.</summary>
    public struct BossInfo
    {
        public string name;
        public Color color;
        public string returnScene;
        /// <summary>Vida y daño por espada. 0 = los de un jefe normal.</summary>
        public int maxHp, swordDamage;
        /// <summary>Dados que lanza al atacar y al defenderse.</summary>
        public int attackDice, defenseDice;
        public BossInfo(string name, Color color, int attackDice, int defenseDice, int swordDamage = 0)
        {
            this.name = name; this.color = color; this.attackDice = attackDice; this.defenseDice = defenseDice;
            this.swordDamage = swordDamage;
            returnScene = null; maxHp = 0;
        }
    }

    /// <summary>
    /// Salas del mundo (escenas): su mapa por defecto, su nombre y sus jefes, y a qué sala lleva cada puerta
    /// 'D' y cada planta del ascensor en la partida en curso.
    ///
    /// La colocación cambia en cada partida: la genera DungeonPlanner y la guarda DungeonMap. Cada sala sale
    /// una sola vez, así que el nombre de la escena la identifica.
    ///
    /// Al cambiar de sala se guarda de dónde vienes (LastScene) para aparecer delante de la puerta de vuelta,
    /// o dentro del ascensor si has llegado en él (ArrivedByElevator).
    /// </summary>
    public static class DungeonWorld
    {
        public const string Main = "CoopDungeon3D";
        public const string Boss = "BossRoom3D";
        public const string Rect = "RectRoom3D";
        public const string Stairs = "StairsRoom3D";        // con ascensor
        public const string Lower = "LowerRoom3D";          // con ascensor
        public const string Floor1 = "Floor1Room3D";        // con ascensor
        public const string UpperRect = "UpperRectRoom3D";
        public const string BossBlue = "BossBlue3D";
        public const string BossGreen = "BossGreen3D";
        // Planta 4 (copias de otras salas; cada escena sale una sola vez por partida)
        public const string Floor4 = "Floor4Room3D";        // con ascensor
        public const string Floor4Hall = "Floor4Hall3D";
        public const string Floor4Vault = "Floor4Vault3D";
        public const string FinalBoss = "FinalBoss3D";
        /// <summary>Combate contra los enemigos de un cofre o una criatura. No es una sala del mapa: DungeonMap sabe contra quién es.</summary>
        public const string Ambush = "Ambush3D";

        // Salas trampa: hasta dos por planta. Qué trampa tiene cada una lo sortea DungeonPlanner
        public static readonly string[] TrapRooms =
        {
            "Trap1A3D", "Trap1B3D", "Trap2A3D", "Trap2B3D", "Trap3A3D", "Trap3B3D", "Trap4A3D", "Trap4B3D",
        };
        /// <summary>Escena de la sala trampa número 'index' (0 o 1) de una planta.</summary>
        public static string TrapScene(int floor, int index) => TrapRooms[(floor - 1) * 2 + index];
        public static bool IsTrap(string scene) => System.Array.IndexOf(TrapRooms, scene) >= 0;

        /// <summary>Escena de la que venimos (null al arrancar el juego).</summary>
        public static string LastScene;
        /// <summary>true si hemos llegado en ascensor (se aparece dentro de él).</summary>
        public static bool ArrivedByElevator;

        /// <summary>Plantas comunicadas por el ascensor en esta partida (de abajo arriba).</summary>
        public static (int floor, string scene)[] ElevatorFloors => DungeonMap.Plan.elevatorFloors;

        // Nombre, color, dados de ataque, dados de defensa y daño por espada.
        // Con 600 PV y 35 de daño, usando habilidades, a un jefe de planta lo vencen 3 personajes casi siempre, 2 la mitad y
        // 1 solo con mucha suerte. El jefe final hace menos daño por espada, pero lanza 5 dados: en total pega más.
        // returnScene se rellena en TryBoss: depende de la partida
        private static readonly Dictionary<string, BossInfo> Bosses = new Dictionary<string, BossInfo>
        {
            [Boss] = new BossInfo("Centinela del Velo", new Color(1f, 0.1f, 0.15f), 3, 3, 35),
            [BossBlue] = new BossInfo("Guardián Abisal", new Color(0.15f, 0.4f, 1f), 3, 3, 35),
            [BossGreen] = new BossInfo("Coloso Esmeralda", new Color(0.15f, 0.95f, 0.35f), 3, 3, 35),
            [FinalBoss] = new BossInfo("Soberano del Velo", new Color(0.65f, 0.2f, 1f), 5, 5, 28),
            [Ambush] = new BossInfo(null, default, 2, 2),   // lo rellena TryBoss con el enemigo de la mazmorra
        };

        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            [Main] = "la sala inicial",
            [Boss] = "la sala del jefe",
            [Rect] = "la sala alargada",
            [Stairs] = "la sala del ascensor",
            [Lower] = "la sala del ascensor",
            [Floor1] = "la sala del ascensor",
            [UpperRect] = "la sala de las brasas",
            [BossBlue] = "la guarida del Guardián Abisal",
            [BossGreen] = "la guarida del Coloso Esmeralda",
            [Floor4] = "la sala del ascensor",
            [Floor4Hall] = "la antesala",
            [Floor4Vault] = "la cámara helada",
            [FinalBoss] = "la guarida del jefe final",
            [Ambush] = "la emboscada",
        };

        /// <summary>Mapa de la sala con las puertas de esta partida (null si no es una sala).</summary>
        public static string MapFor(string scene)
        {
            var room = DungeonMap.Plan.Find(scene);
            return room == null ? null : DungeonPlanner.MapWithDoors(DungeonMap.Plan, room, BaseMapFor(scene));
        }

        /// <summary>Mapa por defecto de la sala, antes de colocarle las puertas de la partida.</summary>
        public static string BaseMapFor(string scene)
        {
            switch (scene)
            {
                case Main: return DungeonLayout.MainMap;
                case Boss:
                case BossBlue:
                case BossGreen:
                case FinalBoss:
                case Ambush: return DungeonLayout.BossRoomMap;
                case Rect:
                case Floor4Hall: return DungeonLayout.RectRoomMap;
                case Stairs: return DungeonLayout.StairsRoomMap;
                case Lower:
                case Floor4: return DungeonLayout.LowerRoomMap;
                case Floor1:
                case Floor4Vault: return DungeonLayout.Floor1RoomMap;
                case UpperRect: return DungeonLayout.UpperRectRoomMap;
                default: return IsTrap(scene) ? DungeonLayout.TrapRoomMap : null;
            }
        }

        public static string NameOf(string scene) => IsTrap(scene) ? "una sala trampa" : scene != null && Names.TryGetValue(scene, out var n) ? n : scene;

        /// <summary>¿Es una escena de la mazmorra?</summary>
        public static bool IsRoom(string scene) => scene != null && (Names.ContainsKey(scene) || IsTrap(scene));

        /// <summary>Datos del jefe. returnScene es la sala vecina en esta partida (la inicial fuera de Play).</summary>
        public static bool TryBoss(string scene, out BossInfo info)
        {
            if (!Bosses.TryGetValue(scene ?? "", out info)) return false;
            info.returnScene = Main;
            if (scene == Ambush)
            {
                var enemy = Application.isPlaying ? DungeonMap.FightEnemy : DungeonCatalog.Current.chestEnemy;
                info.name = enemy.name;
                info.color = enemy.color;
                info.maxHp = enemy.maxHp;
                info.swordDamage = enemy.swordDamage;
                info.attackDice = enemy.attackDice;
                info.defenseDice = enemy.defenseDice;
                if (Application.isPlaying) info.returnScene = DungeonMap.FightRoom;
                return true;
            }
            if (Application.isPlaying)   // el constructor de escenas también lo usa, y ahí no hay partida
                foreach (var target in DungeonMap.Plan.Find(scene).links.Values) info.returnScene = target;
            return true;
        }

        /// <summary>Id del combate de una escena: la propia escena en los jefes; en una emboscada, el cofre o la criatura.</summary>
        public static string FightId(string scene) => scene == Ambush ? DungeonMap.AmbushId : scene;

        public static bool IsBoss(string scene) => scene != null && Bosses.ContainsKey(scene);

        // ───────────── Puertas ─────────────

        public static DoorSide SideOf(DungeonLayout layout, Vector2Int c)
        {
            if (c.y >= layout.Height - 1) return DoorSide.Top;
            if (c.y <= 0) return DoorSide.Bottom;
            if (c.x <= 0) return DoorSide.Left;
            return DoorSide.Right;
        }

        /// <summary>Escena a la que lleva la puerta de 'cell' en la sala 'scene' (null si no está enlazada).</summary>
        public static string Target(string scene, DungeonLayout layout, Vector2Int cell)
        {
            var room = DungeonMap.Plan.Find(scene);
            return room != null && room.links.TryGetValue(SideOf(layout, cell), out var t) ? t : null;
        }

        /// <summary>
        /// Puerta de esta sala que lleva a 'otherScene' (para aparecer delante al volver).
        /// Al volver de una emboscada es la casilla del cofre o de la criatura.
        /// </summary>
        public static bool DoorTo(string scene, DungeonLayout layout, string otherScene, out Vector2Int door)
        {
            if (otherScene == Ambush) return DungeonMap.FightCell(scene, layout, out door);
            foreach (var d in layout.FindAll('D'))
                if (Target(scene, layout, d) == otherScene) { door = d; return true; }
            door = default;
            return false;
        }

        // ───────────── Ascensor ─────────────

        public static bool FloorOf(string scene, out int floor)
        {
            foreach (var f in ElevatorFloors) if (f.scene == scene) { floor = f.floor; return true; }
            floor = 0;
            return false;
        }

        // ───────────── Aparición ─────────────

        /// <summary>
        /// Casilla de enfrente de la puerta (hacia dentro de la sala) y otra a su lado para el compañero.
        /// También sirve para el ascensor: a = la casilla del ascensor si 'includeSelf'.
        /// </summary>
        public static bool SpawnNear(DungeonLayout layout, Vector2Int door, out Vector2Int a, out Vector2Int b, bool includeSelf = false)
        {
            a = b = default;
            var dirs = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            bool found = false;
            if (includeSelf && layout.IsWalkable(door)) { a = door; found = true; }
            else
                foreach (var d in dirs)
                {
                    var n = door + d;
                    if (layout.IsWalkable(n) && layout.Get(n) != 'D') { a = n; found = true; break; }
                }
            if (!found) return false;
            b = a;
            foreach (var d in dirs)
            {
                var n = a + d;
                if (n != door && layout.IsWalkable(n) && layout.Get(n) != 'D' && layout.LevelOf(n) == layout.LevelOf(a)) { b = n; break; }
            }
            return true;
        }
    }
}
