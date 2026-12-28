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
        /// <summary>Con EnemyModel.Creature: carpeta de Resources con su modelo y sus animaciones (CreatureRig).</summary>
        public string folder;
        /// <summary>Altura en metros sobre el tablero (una casilla mide 2). En el combate se dibuja más grande.</summary>
        public float height;
        public Color color;
        public int maxHp;
        /// <summary>Daño por cada espada que saca el enemigo (los jefes hacen 25).</summary>
        public int swordDamage;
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
                folder = "Criaturas/EspectroOseo", height = 1.9f,
                color = new Color(0.75f, 1f, 0.85f), maxHp = 200, swordDamage = 20,
            },
        };

        /// <summary>Mazmorra de la partida. Los dos jugadores tienen que tener la misma.</summary>
        public static DungeonDefinition Current = Ruins;
    }
}
