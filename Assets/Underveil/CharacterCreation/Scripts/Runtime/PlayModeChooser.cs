using UnityEngine;
using UnityEngine.UI;

namespace Underveil.CharacterCreation
{
    /// <summary>
    /// Ventana que aparece al confirmar el personaje: "¿Cómo quieres jugar?"
    /// con CAMPAÑA (Gameplay), ONLINE (LobbyCoop) y VOLVER para seguir editando.
    /// Se crea sola la primera vez que se necesita.
    /// </summary>
    public class PlayModeChooser : MonoBehaviour
    {
        public Color overlayColor = new Color(0f, 0f, 0f, 0.7f);
        public Color panelColor = new Color(0.1f, 0.11f, 0.15f, 0.97f);
        public Color accentColor = new Color(0.95f, 0.72f, 0.3f);
        public Color campaignColor = new Color(0.85f, 0.55f, 0.2f);
        public Color onlineColor = new Color(0.2f, 0.45f, 0.8f);

        private static PlayModeChooser _instance;
        private CharacterCreationController _controller;
        private GameObject _root;
        private Font _font;

        public static void Show(CharacterCreationController controller)
        {
            if (_instance == null)
            {
                var go = new GameObject("PlayModeChooser");
                _instance = go.AddComponent<PlayModeChooser>();
            }
            _instance._controller = controller;
            _instance.Open();
        }

        private void Open()
        {
            if (_root == null) Build();
            _root.SetActive(true);
        }

        private void Close() => _root.SetActive(false);

        private void Build()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _root = new GameObject("PlayModeCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _root.transform.SetParent(transform, false);
            var canvas = _root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;   // por encima de la UI de creación
            var scaler = _root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var rootRect = (RectTransform)_root.transform;

            // Fondo oscuro que bloquea la UI de detrás.
            var overlay = NewRect("Overlay", rootRect);
            overlay.anchorMin = Vector2.zero; overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.gameObject.AddComponent<Image>().color = overlayColor;

            var panel = NewRect("Panel", rootRect);
            panel.sizeDelta = new Vector2(900, 560);
            panel.gameObject.AddComponent<Image>().color = panelColor;

            var title = NewText("Title", panel, "¿CÓMO QUIERES JUGAR?", 54, FontStyle.Bold);
            title.color = accentColor;
            Place(title.rectTransform, new Vector2(0, 205), new Vector2(860, 80));

            ModeButton("Campaign", panel, "CAMPAÑA", "Tu aventura en solitario por la ciudad",
                       campaignColor, new Vector2(-215, 15), () => { Close(); _controller.PlayCampaign(); });
            ModeButton("Online", panel, "ONLINE", "Cooperativo de 2 a 4 jugadores",
                       onlineColor, new Vector2(215, 15), () => { Close(); _controller.PlayOnline(); });

            var back = NewButton("Back", panel, "VOLVER", new Color(0.3f, 0.3f, 0.35f), Close);
            Place((RectTransform)back.transform, new Vector2(0, -210), new Vector2(300, 70));
        }

        private void ModeButton(string name, RectTransform parent, string label, string desc, Color color,
                                Vector2 pos, UnityEngine.Events.UnityAction action)
        {
            var b = NewButton(name, parent, "", color, action);
            var r = (RectTransform)b.transform;
            Place(r, pos, new Vector2(390, 250));

            var t = NewText("Label", r, label, 52, FontStyle.Bold);
            Place(t.rectTransform, new Vector2(0, 35), new Vector2(370, 80));
            var d = NewText("Desc", r, desc, 24, FontStyle.Italic);
            d.color = new Color(1, 1, 1, 0.85f);
            Place(d.rectTransform, new Vector2(0, -50), new Vector2(350, 80));
        }

        private Button NewButton(string name, RectTransform parent, string label, Color color, UnityEngine.Events.UnityAction action)
        {
            var r = NewRect(name, parent);
            var img = r.gameObject.AddComponent<Image>();
            img.color = color;
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(action);
            if (!string.IsNullOrEmpty(label))
            {
                var t = NewText("Text", r, label, 32, FontStyle.Bold);
                t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
                t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            }
            return b;
        }

        private Text NewText(string name, RectTransform parent, string value, int size, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = _font; t.text = value; t.fontSize = size; t.fontStyle = style;
            t.alignment = TextAnchor.MiddleCenter; t.color = Color.white; t.raycastTarget = false;
            return t;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Place(RectTransform r, Vector2 pos, Vector2 size)
        {
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }
    }
}
