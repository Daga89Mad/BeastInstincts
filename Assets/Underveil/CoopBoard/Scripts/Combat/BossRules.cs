using System.Collections.Generic;

namespace Underveil.CoopBoard.Combat
{
    /// <summary>
    /// Cuántos personajes caben en la sala de un jefe y qué jefes admiten ayuda a mitad de combate.
    ///
    /// En la sala de un jefe luchan como mucho MaxInRoom personajes, sumando los de todos los jugadores (3 de uno, 2 y 1...).
    /// Contra el jefe final, además, cada jugador lleva uno solo de los suyos. Las emboscadas y las criaturas no tienen límite.
    ///
    /// En cualquier jefe, quien entra solo pelea solo y quien entra a la vez que su compañero pelea con él.
    /// En un jefe normal el compañero puede entrar más tarde a ayudar (se une en la ronda siguiente).
    /// En el jefe final no: una vez empezado el combate no entra nadie más.
    ///
    /// PROVISIONAL: el jefe final es el de la planta DungeonPlanner.FinalFloor (la 3) del mapa de la partida.
    /// Para fijar jefes concretos, añade su escena a FinalBossScenes y pon FinalIsTopFloor a false.
    /// </summary>
    public static class BossRules
    {
        /// <summary>Escenas de jefe que son siempre jefe final.</summary>
        public static readonly HashSet<string> FinalBossScenes = new HashSet<string>();

        /// <summary>Si es true, el jefe de la planta DungeonPlanner.FinalFloor es el final.</summary>
        public static bool FinalIsTopFloor = true;

        public static bool IsFinal(string bossScene)
        {
            if (string.IsNullOrEmpty(bossScene)) return false;
            if (FinalBossScenes.Contains(bossScene)) return true;
            if (!FinalIsTopFloor) return false;
            var room = DungeonMap.Plan?.Find(bossScene);
            return room != null && room.floor == DungeonPlanner.FinalFloor;
        }

        /// <summary>Personajes que caben en la sala de un jefe, entre todos los jugadores.</summary>
        public const int MaxInRoom = 3;
        /// <summary>Personajes que lleva cada jugador contra el jefe final.</summary>
        public const int MaxPerPlayerInFinal = 1;

        /// <summary>Máximo de personajes en el combate de una escena, entre todos (0 = sin límite).</summary>
        public static int RoomLimit(string scene) => scene == DungeonWorld.Ambush ? 0 : MaxInRoom;

        /// <summary>Máximo de personajes de cada jugador en el combate de una escena (0 = sin límite).</summary>
        public static int PlayerLimit(string scene) =>
            scene == DungeonWorld.Ambush ? 0 : IsFinal(scene) ? MaxPerPlayerInFinal : MaxInRoom;

        /// <summary>¿Se puede entrar a ayudar cuando el combate ya ha empezado?</summary>
        public static bool AllowsLateJoin(string bossScene) => !IsFinal(bossScene);
    }
}
