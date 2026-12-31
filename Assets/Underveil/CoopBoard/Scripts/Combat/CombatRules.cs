namespace Underveil.CoopBoard.Combat
{
    /// <summary>
    /// Valores del combate para ajustar. Los de cada personaje (vida, daño por espada y dados) están en la escena de
    /// administrador (FichaCombate); los dados de los jefes en DungeonWorld y los de las criaturas en DungeonCatalog.
    /// </summary>
    public static class CombatRules
    {
        /// <summary>Espadas que llenan la barra de energía de un personaje.</summary>
        public const int EnergyToEvolve = 6;

        /// <summary>
        /// Las espadas del enemigo siempre cargan la energía del personaje al que ataca, las pare o no.
        /// Con true cargan también las que saca él mismo al atacar.
        /// </summary>
        public static readonly bool OwnSwordsCharge = true;

        /// <summary>% de su vida con la que se levanta un caído al que rescatan, en combate o en el tablero.</summary>
        public const int RescuePercent = 25;

        /// <summary>Al acabar un combate, quien sigue en pie recupera toda la vida (como hasta ahora). Los caídos siguen en el suelo.</summary>
        public static readonly bool HealSurvivors = true;

        public static int RescueHp(int maxHp) => System.Math.Max(1, maxHp * RescuePercent / 100);
    }
}
