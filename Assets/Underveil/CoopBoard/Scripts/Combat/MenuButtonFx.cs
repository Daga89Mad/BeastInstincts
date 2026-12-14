using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underveil.CoopBoard.Combat
{
    /// <summary>
    /// Animación de los botones del menú de combate: crece al pasar por encima, se hunde al pulsar,
    /// ilumina el borde y desplaza la flecha. Con 'pulse' late suavemente para llamar la atención.
    /// </summary>
    public class MenuButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public Button button;
        public Image background;
        public Image border;
        public RectTransform chevron;
        public Color accent = Color.white;
        public bool pulse;

        private bool _hover, _down;
        private float _k;
        private Vector2 _chevronPos;
        private Color _borderBase;
        private CanvasGroup _group;

        private void Start()
        {
            if (chevron) _chevronPos = chevron.anchoredPosition;
            if (border) _borderBase = border.color;
            _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
        }

        private void OnEnable() { _hover = _down = false; }

        public void OnPointerEnter(PointerEventData e) => _hover = true;
        public void OnPointerExit(PointerEventData e) { _hover = false; _down = false; }
        public void OnPointerDown(PointerEventData e) => _down = true;
        public void OnPointerUp(PointerEventData e) => _down = false;

        private void Update()
        {
            bool on = button == null || button.interactable;
            float target = !on ? 0f : _down ? -1f : _hover ? 1f : 0f;
            _k = Mathf.MoveTowards(_k, target, Time.unscaledDeltaTime * 8f);

            float scale = 1f + _k * 0.035f;
            if (pulse && !_hover && !_down) scale += Mathf.Sin(Time.unscaledTime * 4f) * 0.03f;
            transform.localScale = Vector3.one * scale;
            if (_group) _group.alpha = Mathf.MoveTowards(_group.alpha, on ? 1f : 0.45f, Time.unscaledDeltaTime * 6f);

            if (border)
            {
                float a = Mathf.Lerp(_borderBase.a, 1f, Mathf.Max(_k, 0f));
                border.color = new Color(accent.r, accent.g, accent.b, on ? a : _borderBase.a);
            }
            if (chevron) chevron.anchoredPosition = _chevronPos + Vector2.right * Mathf.Max(_k, 0f) * 8f;
        }
    }
}
