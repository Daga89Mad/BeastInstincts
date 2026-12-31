namespace Underveil.CoopBoard.Combat
{
    /// <summary>
    /// Valores del combate para ajustar. Los de cada personaje (vida, daño por espada y dados) están en la escena de
    /// administrador (FichaCombate); los dados de los jefes en DungeonWorld y los de las criaturas en DungeonCatalog.
    /// </summary>
    public static class CombatRules
    {
        /// <summary>
        /// Espadas del enemigo que llenan la barra de energía de un personaje. Cuentan las de los ataques que recibe,
        /// las pare o no; las que saca él al atacar no suman.
        /// </summary>
        public const int EnergyToEvolve = 12;

        /// <summary>% de su vida con la que se levanta un caído al que rescatan, en combate o en el tablero.</summary>
        public const int RescuePercent = 25;

        /// <summary>Al acabar un combate, quien sigue en pie recupera toda la vida (como hasta ahora). Los caídos siguen en el suelo.</summary>
        public static readonly bool HealSurvivors = true;

        public static int RescueHp(int maxHp) => System.Math.Max(1, maxHp * RescuePercent / 100);
    }
}
