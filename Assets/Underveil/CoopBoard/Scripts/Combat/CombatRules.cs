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

        /// <summary>Mutágeno que gasta la acción Magia. Cada combate se empieza con todo (FichaCombate.mutageno).</summary>
        public const int MagicCost = 30;
        /// <summary>Mutágeno que gasta la acción Habilidad.</summary>
        public const int SkillCost = 50;
        /// <summary>% del daño por espada con el que pegan la magia y la habilidad.</summary>
        public const int MagicDamagePercent = 150, SkillDamagePercent = 200;
        /// <summary>Mutágeno que recupera cada personaje en pie al acabar la ronda.</summary>
        public const int MutagenPerRound = 5;

        /// <summary>Mutágeno que gasta una acción (0 = ninguno).</summary>
        public static int MutagenCost(CombatAction a) => a == CombatAction.Magic ? MagicCost : a == CombatAction.Skill ? SkillCost : 0;
        /// <summary>% del daño por espada con el que pega una acción.</summary>
        public static int DamagePercent(CombatAction a) => a == CombatAction.Magic ? MagicDamagePercent : a == CombatAction.Skill ? SkillDamagePercent : 100;

        /// <summary>% de su vida con la que se levanta un caído al que rescatan, en combate o en el tablero.</summary>
        public const int RescuePercent = 25;

        /// <summary>Al acabar un combate, quien sigue en pie recupera toda la vida (como hasta ahora). Los caídos siguen en el suelo.</summary>
        public static readonly bool HealSurvivors = true;

        public static int RescueHp(int maxHp) => System.Math.Max(1, maxHp * RescuePercent / 100);
    }
}
