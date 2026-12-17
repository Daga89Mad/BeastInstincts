using System;

namespace Underveil.CharacterCreation
{
    /// <summary>
    /// Modo "Equipamiento" de la creación de personaje: en lugar de crear un personaje
    /// nuevo con nombre, se equipa cada personaje de la colección del jugador y se marca
    /// cuáles están activos. Lo implementa un componente en el mismo GameObject que el
    /// <see cref="CharacterCreationController"/> (en Beast Instincts: EquipamientoPersonajes),
    /// que es quien guarda los datos.
    /// </summary>
    public interface IEquipmentModeHandler
    {
        /// <summary>Se lanza cuando cambia algo que muestra la UI (activos, estado...).</summary>
        event Action Changed;

        /// <summary>Texto de estado ("Guardado", "Guardando...", errores).</summary>
        string Status { get; }
        bool StatusIsError { get; }

        int ActiveCount { get; }
        int MaxActive { get; }
        bool IsActive(string modelId);
        void ToggleActive(string modelId);

        /// <summary>Apariencia guardada del personaje (modelo base) o null si no tiene.</summary>
        CharacterAppearance GetSaved(string modelId);

        /// <summary>Botón VOLVER.</summary>
        void Back();
    }
}
