using UnityEngine;

namespace Underveil.CharacterCreation
{
    /// <summary>
    /// Marca una prenda incorporada dentro del prefab del personaje (p.ej. Jacket_ArcaneVoyager
    /// colgada del hueso Chest). Empieza desactivada; el preview la activa al equiparla.
    /// Puedes moverla/escalarla en el prefab una vez y el ajuste queda guardado.
    /// </summary>
    public class EquipmentPiece : MonoBehaviour
    {
        [Tooltip("Debe coincidir con EquipmentItem.childName.")]
        public string pieceId;
        [Tooltip("Atuendo completo: oculta el cuerpo base mientras está equipado.")]
        public bool hideBaseBody;
    }
}
