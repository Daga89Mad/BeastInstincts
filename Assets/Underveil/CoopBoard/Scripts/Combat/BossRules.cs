using System.Collections.Generic;

namespace Underveil.CoopBoard.Combat
{
    /// <summary>
    /// Qué jefes admiten ayuda a mitad de combate.
    ///
    /// En cualquier jefe, quien entra solo pelea solo y quien entra a la vez que su compañero pelea con él.
    /// En un jefe normal el compañero puede entrar más tarde a ayudar (se une en la ronda siguiente).
    /// En el jefe final no: una vez empezado el combate no entra nadie más.
    ///
    /// PROVISIONAL: el jefe final es el que el mapa de la partida pone en la última planta.
    /// Para fijar jefes concretos, añade su escena a FinalBossScenes y pon FinalIsTopFloor a false.
    /// </summary>
    public static class BossRules
    {
        /// <summary>Escenas de jefe que son siempre jefe final.</summary>
        public static readonly HashSet<string> FinalBossScenes = new HashSet<string>();

        /// <summary>Si es true, el jefe de la última planta del mapa de la partida es el final.</summary>
        public static bool FinalIsTopFloor = true;

        public static bool IsFinal(string bossScene)
        {
            if (string.IsNullOrEmpty(bossScene)) return false;
            if (FinalBossScenes.Contains(bossScene)) return true;
            if (!FinalIsTopFloor) return false;
            var room = DungeonMap.Plan?.Find(bossScene);
            return room != null && room.floor == DungeonPlanner.Floors;
        }

        /// <summary>¿Se puede entrar a ayudar cuando el combate ya ha empezado?</summary>
        public static bool AllowsLateJoin(string bossScene) => !IsFinal(bossScene);
    }
}
