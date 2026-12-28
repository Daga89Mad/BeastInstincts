using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>Cómo se dibuja un enemigo en el tablero de combate (DungeonBoard3D, casilla 'K').</summary>
    public enum EnemyModel { Cube, Drones }

    /// <summary>Enemigo que se esconde en los cofres.</summary>
    public class DungeonEnemy
    {
        public string id, name;
        public EnemyModel model;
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
        };

        /// <summary>Mazmorra de la partida. Los dos jugadores tienen que tener la misma.</summary>
        public static DungeonDefinition Current = Ruins;
    }
}
