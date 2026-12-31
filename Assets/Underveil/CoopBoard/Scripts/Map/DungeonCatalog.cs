using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>Cómo se dibuja un enemigo en el tablero de combate (DungeonBoard3D, casilla 'K').</summary>
    public enum EnemyModel { Cube, Drones, Creature }

    /// <summary>Enemigo que se esconde en los cofres o que pasea por las salas.</summary>
    public class DungeonEnemy
    {
        public string id, name;
        public EnemyModel model;
        /// <summary>Con EnemyModel.Creature: carpetas de Resources con su modelo y con sus animaciones (CreatureRig).</summary>
        public string folder, animations;
        /// <summary>Altura en metros paseando por la sala y en el combate (una casilla mide 2).</summary>
        public float height, fightHeight;
        public Color color;
        public int maxHp;
        /// <summary>Daño por cada espada que saca el enemigo (los jefes, en DungeonWorld).</summary>
        public int swordDamage;
        /// <summary>Dados que lanza al atacar y al defenderse.</summary>
        public int attackDice = 2, defenseDice = 2;
    }

    /// <summary>Lo que cambia de una mazmorra a otra.</summary>
    public class DungeonDefinition
    {
        public string id, name;
        public DungeonEnemy chestEnemy;
        /// <summary>Probabilidad (0-100) de que un cofre esconda enemigos.</summary>
        public int chestEnemyPercent;

        /// <summary>Criatura que pasea por las salas (null = ninguna).</summary>
        public DungeonEnemy wanderer;
        /// <summary>Cuántas puede haber en cada sala sin jefe (se sortea; las salas pequeñas tienen una menos como máximo).</summary>
        public int minWanderers, maxWanderers;

        /// <summary>
        /// Modelo de los jefes de planta y del jefe final (null = el cubo provisional). Solo cuentan el modelo, las carpetas
        /// y la altura: nombre, color, vida, daño y dados son los de cada jefe (DungeonWorld).
        /// </summary>
        public DungeonEnemy floorBoss, finalBoss;
    }

    /// <summary>
    /// Mazmorras del juego. Para añadir otra (por ejemplo la del bosque, con hongos mutados) se define aquí con su
    /// enemigo, se añade su modelo a EnemyModel y a DungeonProps, y se elige en Current antes de empezar la partida.
    /// </summary>
    public static class DungeonCatalog
    {
        public static readonly DungeonDefinition Ruins = new DungeonDefinition
        {
            id = "ruinas", name = "Ruinas subterráneas", chestEnemyPercent = 30,
            chestEnemy = new DungeonEnemy
            {
                id = "dron_centinela", name = "Enjambre de drones", model = EnemyModel.Drones,
                color = new Color(1f, 0.45f, 0.1f), maxHp = 150, swordDamage = 15,
            },
            minWanderers = 1, maxWanderers = 3,
            wanderer = new DungeonEnemy
            {
                id = "espectro_oseo", name = "Espectro óseo", model = EnemyModel.Creature,
                folder = "Criaturas/EspectroOseo", animations = "Criaturas/EspectroOseo", height = 1.9f, fightHeight = 2.85f,
                color = new Color(0.75f, 1f, 0.85f), maxHp = 200, swordDamage = 20,
            },
            floorBoss = new DungeonEnemy
            {
                id = "coloso_dos_caras", name = "Coloso de dos caras", model = EnemyModel.Creature,
                folder = "Criaturas/ColosoDosCaras", animations = "Criaturas/EspectroOseo", fightHeight = 3.6f,
            },
            finalBoss = new DungeonEnemy
            {
                id = "archidemonio_espinal", name = "Archidemonio espinal", model = EnemyModel.Creature,
                folder = "Criaturas/ArchidemonioEspinal", animations = "Criaturas/EspectroOseo", fightHeight = 4.4f,
            },
        };

        /// <summary>Mazmorra de la partida. Los dos jugadores tienen que tener la misma.</summary>
        public static DungeonDefinition Current = Ruins;
    }
}
