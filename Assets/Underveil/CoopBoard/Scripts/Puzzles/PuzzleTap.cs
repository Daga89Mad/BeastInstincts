using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Underveil.CoopBoard
{
    /// <summary>Zona que responde nada más tocarla, sin esperar a levantar el dedo.</summary>
    public class PuzzleTap : MonoBehaviour, IPointerDownHandler
    {
        private Action _onTap;

        public static void Add(GameObject target, Action onTap) => target.AddComponent<PuzzleTap>()._onTap = onTap;

        public void OnPointerDown(PointerEventData e) => _onTap();
    }
}
