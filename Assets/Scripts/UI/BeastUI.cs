// Assets/Scripts/UI/BeastUI.cs
//
// Ayudantes para construir por código las pantallas de menú (uGUI, sin TMP),
// con el mismo estilo que la pantalla de login.

using System;
using BeastInstincts.Auth;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BeastInstincts.UI
{
    public static class BeastUI
    {
        public static readonly Color Fondo = new Color(0.08f, 0.07f, 0.10f);
        public static readonly Color Panel = new Color(0.12f, 0.11f, 0.15f, 0.98f);
        public static readonly Color Campo = new Color(0.16f, 0.15f, 0.19f);
        public static readonly Color BotonGris = new Color(0.20f, 0.19f, 0.25f);
        public static readonly Color Primario = new Color(0.80f, 0.35f, 0.12f);
        public static readonly Color Dorado = new Color(0.95f, 0.72f, 0.30f);
        public static readonly Color Verde = new Color(0.25f, 0.65f, 0.35f);
        public static readonly Color TextoCol = new Color(0.93f, 0.93f, 0.93f);
        public static readonly Color Gris = new Color(0.62f, 0.62f, 0.62f);
        public static readonly Color Error = new Color(0.95f, 0.30f, 0.30f);
        public static readonly Color Velo = new Color(0f, 0f, 0f, 0.72f);

        static Font _fuente;
        public static Font Fuente
        {
            get
            {
                if (_fuente != null) return _fuente;
                try { _fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
                if (_fuente == null) try { _fuente = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { }
                return _fuente;
            }
        }

        // ── Lienzo ──────────────────────────────────────────────────

        /// Canvas a pantalla completa con fondo opcional y una zona segura
        /// (notch) donde colgar el contenido.
        public static RectTransform Lienzo(Transform padre, string nombre, int orden, bool conFondo)
        {
            AsegurarEventSystem();
            var go = new GameObject(nombre, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(padre, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = orden;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            if (conFondo) Estirar(Imagen("Fondo", go.transform, Fondo).rectTransform);

            var zona = Nodo("ZonaSegura", go.transform);
            Estirar(zona);
            zona.gameObject.AddComponent<SafeArea>();
            return zona;
        }

        public static void AsegurarEventSystem()
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
            var t = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (t != null) es.AddComponent(t);
            else es.AddComponent<StandaloneInputModule>();
        }

        // ── Piezas ──────────────────────────────────────────────────

        public static RectTransform Nodo(string nombre, Transform padre)
        {
            var go = new GameObject(nombre, typeof(RectTransform));
            go.transform.SetParent(padre, false);
            return (RectTransform)go.transform;
        }

        public static Image Imagen(string nombre, Transform padre, Color color)
        {
            var r = Nodo(nombre, padre);
            var img = r.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static Text Texto(string nombre, Transform padre, string texto, int tam, Color color,
                                 TextAnchor alineacion = TextAnchor.MiddleCenter, bool negrita = false)
        {
            var r = Nodo(nombre, padre);
            var t = r.gameObject.AddComponent<Text>();
            t.font = Fuente;
            t.text = texto;
            t.fontSize = tam;
            t.color = color;
            t.alignment = alineacion;
            t.fontStyle = negrita ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Max(14, tam / 2);
            t.resizeTextMaxSize = tam;
            t.raycastTarget = false;
            return t;
        }

        public static Button Boton(string nombre, Transform padre, string texto, Color fondo, Color colorTexto,
                                   int tam, UnityAction alPulsar)
        {
            var img = Imagen(nombre, padre, fondo);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var c = b.colors;
            c.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.5f);
            b.colors = c;
            if (alPulsar != null) b.onClick.AddListener(alPulsar);
            var t = Texto("Texto", img.transform, texto, tam, colorTexto, TextAnchor.MiddleCenter, true);
            Estirar(t.rectTransform);
            t.rectTransform.offsetMin = new Vector2(12, 6);
            t.rectTransform.offsetMax = new Vector2(-12, -6);
            return b;
        }

        public static void TextoBoton(Button b, string texto) => b.GetComponentInChildren<Text>().text = texto;

        /// Botón grande con título y subtítulo (para los menús).
        public static Button Tarjeta(string nombre, Transform padre, string titulo, string subtitulo,
                                     Color fondo, UnityAction alPulsar)
        {
            var b = Boton(nombre, padre, "", fondo, Color.white, 20, alPulsar);
            var col = Columna("Textos", b.transform, 6, TextAnchor.MiddleCenter);
            Estirar(col);
            col.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(16, 16, 12, 12);
            var t = Texto("Titulo", col, titulo, 46, Color.white, TextAnchor.MiddleCenter, true);
            Alto(t.gameObject, 64);
            if (!string.IsNullOrEmpty(subtitulo))
            {
                var s = Texto("Subtitulo", col, subtitulo, 26, new Color(1, 1, 1, 0.8f));
                Alto(s.gameObject, 40);
            }
            return b;
        }

        public static InputField CampoTexto(string nombre, Transform padre, string marcador)
        {
            var img = Imagen(nombre, padre, Campo);
            var input = img.gameObject.AddComponent<InputField>();
            var m = Texto("Marcador", img.transform, marcador, 34, Gris, TextAnchor.MiddleLeft);
            m.fontStyle = FontStyle.Italic;
            m.resizeTextForBestFit = false;
            var t = Texto("Texto", img.transform, "", 34, TextoCol, TextAnchor.MiddleLeft);
            t.supportRichText = false;
            t.resizeTextForBestFit = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            foreach (var rt in new[] { m.rectTransform, t.rectTransform })
            {
                Estirar(rt);
                rt.offsetMin = new Vector2(28, 0); rt.offsetMax = new Vector2(-28, 0);
            }
            input.targetGraphic = img;
            input.textComponent = t;
            input.placeholder = m;
            input.lineType = InputField.LineType.SingleLine;
            return input;
        }

        public static RectTransform Columna(string nombre, Transform padre, float espacio, TextAnchor alineacion = TextAnchor.UpperCenter)
        {
            var r = Nodo(nombre, padre);
            var v = r.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = espacio;
            v.childAlignment = alineacion;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            return r;
        }

        public static RectTransform Fila(string nombre, Transform padre, float espacio, TextAnchor alineacion = TextAnchor.MiddleCenter)
        {
            var r = Nodo(nombre, padre);
            var h = r.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = espacio;
            h.childAlignment = alineacion;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = true;
            return r;
        }

        /// Lista con scroll vertical. Devuelve el contenido donde añadir filas.
        public static RectTransform ListaScroll(string nombre, Transform padre, out RectTransform raiz)
        {
            raiz = Nodo(nombre, padre);
            raiz.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.25f);
            var scroll = raiz.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            var vista = Nodo("Vista", raiz);
            Estirar(vista);
            vista.gameObject.AddComponent<RectMask2D>();
            scroll.viewport = vista;
            var contenido = Columna("Contenido", vista, 12);
            contenido.anchorMin = new Vector2(0, 1); contenido.anchorMax = new Vector2(1, 1);
            contenido.pivot = new Vector2(0.5f, 1);
            contenido.offsetMin = contenido.offsetMax = Vector2.zero;
            contenido.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(16, 16, 16, 16);
            contenido.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = contenido;
            return contenido;
        }

        public static void Vaciar(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }

        /// Ventana modal: velo oscuro a pantalla completa y una caja centrada.
        /// Devuelve la columna de la caja; la raíz (para mostrar/ocultar) en [raiz].
        public static RectTransform Ventana(string nombre, Transform padre, Vector2 tamano, out GameObject raiz)
        {
            var velo = Imagen(nombre, padre, Velo);
            Estirar(velo.rectTransform);
            raiz = velo.gameObject;
            var caja = Imagen("Caja", velo.transform, Panel).rectTransform;
            caja.anchorMin = caja.anchorMax = caja.pivot = new Vector2(0.5f, 0.5f);
            caja.sizeDelta = tamano;
            var col = Columna("Columna", caja, 18);
            Estirar(col);
            col.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(40, 40, 36, 36);
            return col;
        }

        // ── Colocación ──────────────────────────────────────────────

        public static void Estirar(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public static void Anclar(RectTransform rt, Vector2 min, Vector2 max, Vector2 margenMin = default, Vector2 margenMax = default)
        {
            rt.anchorMin = min; rt.anchorMax = max;
            rt.offsetMin = margenMin; rt.offsetMax = -margenMax;
        }

        public static LayoutElement Elemento(GameObject go)
        {
            var le = go.GetComponent<LayoutElement>();
            return le != null ? le : go.AddComponent<LayoutElement>();
        }

        public static void Alto(GameObject go, float alto)
        {
            var le = Elemento(go);
            le.preferredHeight = alto; le.minHeight = alto;
        }

        public static void Ancho(GameObject go, float ancho, float flexible = -1)
        {
            var le = Elemento(go);
            if (ancho >= 0) { le.preferredWidth = ancho; le.minWidth = ancho; }
            le.flexibleWidth = flexible;
        }

        public static void Flexible(GameObject go, float ancho = 1, float alto = -1)
        {
            var le = Elemento(go);
            le.flexibleWidth = ancho;
            le.flexibleHeight = alto;
        }

        public static void Espacio(Transform padre, float alto)
        {
            var r = Nodo("Espacio", padre);
            Alto(r.gameObject, alto);
        }
    }

    /// Aviso temporal en la parte inferior de la pantalla (snackbar).
    public class Aviso : MonoBehaviour
    {
        Text _texto;
        Image _fondo;
        float _hasta;

        public static Aviso Crear(Transform lienzo)
        {
            var img = BeastUI.Imagen("Aviso", lienzo, new Color(0.22f, 0.22f, 0.25f, 0.97f));
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0); rt.anchorMax = new Vector2(0.5f, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(1100, 120);
            rt.anchoredPosition = new Vector2(0, 40);
            var a = img.gameObject.AddComponent<Aviso>();
            a._fondo = img;
            a._texto = BeastUI.Texto("Texto", rt, "", 34, BeastUI.TextoCol);
            BeastUI.Estirar(a._texto.rectTransform);
            a._texto.rectTransform.offsetMin = new Vector2(30, 10);
            a._texto.rectTransform.offsetMax = new Vector2(-30, -10);
            img.gameObject.SetActive(false);
            return a;
        }

        public void Mostrar(string texto, float segundos = 3f, bool error = false)
        {
            _texto.text = texto;
            _texto.color = error ? BeastUI.Error : BeastUI.TextoCol;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            _hasta = Time.unscaledTime + segundos;
        }

        void Update()
        {
            if (Time.unscaledTime > _hasta) gameObject.SetActive(false);
        }
    }
}
