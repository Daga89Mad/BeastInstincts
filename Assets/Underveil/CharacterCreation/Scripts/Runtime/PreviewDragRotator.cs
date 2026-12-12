using UnityEngine;
using UnityEngine.EventSystems;

namespace Underveil.CharacterCreation
{
    /// <summary>Zona de UI que gira el personaje al arrastrar el dedo o el ratón.</summary>
    public class PreviewDragRotator : MonoBehaviour, IDragHandler, IBeginDragHandler
    {
        public CharacterPreview preview;

        public void OnBeginDrag(PointerEventData eventData) { }

        public void OnDrag(PointerEventData eventData)
        {
            if (preview != null) preview.RotateBy(eventData.delta.x);
        }
    }
}
