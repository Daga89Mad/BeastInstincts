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
        public BossInfo(string name, Color color, string returnScene) { this.name = name; this.color = color; this.returnScene = returnScene; }
    }

    /// <summary>
    /// Mapa del mundo: salas (escenas), su mapa por defecto, a qué escena lleva cada puerta 'D'
    /// según el lado del muro exterior en el que está, plantas del ascensor y jefes.
    ///
    ///  Sala inicial ─ arriba ──► Sala alargada        (abajo vuelve)
    ///               ─ derecha ─► Sala del ascensor     (izquierda vuelve)   ← planta 0
    ///               ─ izquierda► Jefe rojo             (al ganar o huir se vuelve)
    ///
    ///  Ascensor:  planta +2 Sala alargada superior ─ abajo ► planta +1 · izquierda ► Jefe verde
    ///             planta +1 Sala de la planta 1    ─ izquierda ► Jefe azul · derecha ► sala alargada superior
    ///             planta  0 Sala del ascensor
    ///             planta −1 Sala inferior
    ///
    /// Al cambiar de sala se guarda de dónde vienes (LastScene) para aparecer delante de la puerta de vuelta,
    /// o dentro del ascensor si has llegado en él (ArrivedByElevator).
    /// </summary>
    public static class DungeonWorld
    {
        public const string Main = "CoopDungeon3D";
        public const string Boss = "BossRoom3D";
        public const string Rect = "RectRoom3D";
        public const string Stairs = "StairsRoom3D";        // sala del ascensor (planta 0)
        public const string Lower = "LowerRoom3D";          // planta −1
        public const string Floor1 = "Floor1Room3D";        // planta +1
        public const string UpperRect = "UpperRectRoom3D";  // planta +2
        public const string BossBlue = "BossBlue3D";
        public const string BossGreen = "BossGreen3D";

        /// <summary>Escena de la que venimos (null al arrancar el juego).</summary>
        public static string LastScene;
        /// <summary>true si hemos llegado en ascensor (se aparece dentro de él).</summary>
        public static bool ArrivedByElevator;

        private static readonly Dictionary<string, Dictionary<DoorSide, string>> Links = new Dictionary<string, Dictionary<DoorSide, string>>
        {
            [Main] = new Dictionary<DoorSide, string> { [DoorSide.Top] = Rect, [DoorSide.Right] = Stairs, [DoorSide.Left] = Boss },
            [Rect] = new Dictionary<DoorSide, string> { [DoorSide.Bottom] = Main },
            [Stairs] = new Dictionary<DoorSide, string> { [DoorSide.Left] = Main },
            [Floor1] = new Dictionary<DoorSide, string> { [DoorSide.Left] = BossBlue, [DoorSide.Right] = UpperRect },
            [UpperRect] = new Dictionary<DoorSide, string> { [DoorSide.Bottom] = Floor1, [DoorSide.Left] = BossGreen },
        };

        /// <summary>Plantas comunicadas por el ascensor (de abajo arriba).</summary>
        public static readonly (int floor, string scene)[] ElevatorFloors =
        {
            (-1, Lower), (0, Stairs), (1, Floor1), (2, UpperRect),
        };

        private static readonly Dictionary<string, BossInfo> Bosses = new Dictionary<string, BossInfo>
        {
            [Boss] = new BossInfo("Centinela del Velo", new Color(1f, 0.1f, 0.15f), Main),
            [BossBlue] = new BossInfo("Guardián Abisal", new Color(0.15f, 0.4f, 1f), Floor1),
            [BossGreen] = new BossInfo("Coloso Esmeralda", new Color(0.15f, 0.95f, 0.35f), UpperRect),
        };

        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            [Main] = "la sala inicial",
            [Boss] = "la sala del jefe",
            [Rect] = "la sala alargada",
            [Stairs] = "la sala del ascensor",
            [Lower] = "la sala inferior",
            [Floor1] = "la sala de la planta 1",
            [UpperRect] = "la sala alargada superior",
            [BossBlue] = "la guarida del Guardián Abisal",
            [BossGreen] = "la guarida del Coloso Esmeralda",
        };

        public static string MapFor(string scene)
        {
            switch (scene)
            {
                case Main: return DungeonLayout.MainMap;
                case Boss:
                case BossBlue:
                case BossGreen: return DungeonLayout.BossRoomMap;
                case Rect: return DungeonLayout.RectRoomMap;
                case Stairs: return DungeonLayout.StairsRoomMap;
                case Lower: return DungeonLayout.LowerRoomMap;
                case Floor1: return DungeonLayout.Floor1RoomMap;
                case UpperRect: return DungeonLayout.UpperRectRoomMap;
                default: return null;
            }
        }

        public static string NameOf(string scene) => scene != null && Names.TryGetValue(scene, out var n) ? n : scene;

        public static bool TryBoss(string scene, out BossInfo info) => Bosses.TryGetValue(scene ?? "", out info);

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
            if (scene == null || !Links.TryGetValue(scene, out var sides)) return null;
            return sides.TryGetValue(SideOf(layout, cell), out var t) ? t : null;
        }

        /// <summary>Puerta de esta sala que lleva a 'otherScene' (para aparecer delante al volver).</summary>
        public static bool DoorTo(string scene, DungeonLayout layout, string otherScene, out Vector2Int door)
        {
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
