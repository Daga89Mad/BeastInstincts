using System;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>Minijuegos que pueden sellar una puerta. DungeonPlanner sortea cuál lleva cada una.</summary>
    public enum DoorGame { RomanSlide, LightSequence, ChemistryMix }

    /// <summary>
    /// Minijuego de una puerta sellada. Para añadir otro: un valor en DoorGame, una clase que herede de esta
    /// y su línea en Create. La ventana, el sellado de la puerta y el aviso al compañero ya son comunes.
    /// </summary>
    public abstract class DoorPuzzle : MonoBehaviour
    {
        /// <summary>
        /// Dibuja el minijuego dentro de 'area' (960x720).
        /// Llama a 'onSolved' una sola vez. Lo que quiera conservar al cerrar la ventana va en door.progress.
        /// </summary>
        public abstract void Build(RectTransform area, SealedDoor door, Action onSolved);

        public static DoorPuzzle Create(GameObject host, DoorGame game)
        {
            switch (game)
            {
                case DoorGame.LightSequence: return host.AddComponent<LightSequencePuzzle>();
                case DoorGame.ChemistryMix: return host.AddComponent<ChemistryMixPuzzle>();
                default: return host.AddComponent<RomanSlidePuzzle>();
            }
        }
    }
}
