using System;
using TMPro;
using Underveil.CoopBoard.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Piezas de interfaz moderna compartidas (mazmorra y sala del jefe): rectángulos redondeados
    /// 9-slice generados por código y botones tipo tarjeta con borde de color, subtítulo y flecha.
    /// </summary>
    public static class UiKit
    {
        private static Sprite _round, _pill;

        /// <summary>Rectángulo redondeado grande (paneles y botones).</summary>
        public static Sprite Round => _round != null ? _round : (_round = Rounded(24));
        /// <summary>Rectángulo redondeado pequeño (pastillas, líneas).</summary>
        public static Sprite Pill => _pill != null ? _pill : (_pill = Rounded(14));

        public static Sprite Rounded(int radius)
        {
            int size = radius * 2 + 4;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "UiRounded" + radius };
            var px = new Color[size * size];
            float c = size * 0.5f - 0.5f, inner = c - radius;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x - c) - inner, 0), dy = Mathf.Max(Mathf.Abs(y - c) - inner, 0);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(radius - d + 0.5f));
                }
            t.SetPixels(px); t.Apply();
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                                 new Vector4(radius + 1, radius + 1, radius + 1, radius + 1));
        }

        public static Image RoundImg(RectTransform rt, Sprite sp, float ppuMul = 1f)
        {
            var img = rt.GetComponent<Image>();
            if (img == null) img = rt.gameObject.AddComponent<Image>();
            img.sprite = sp;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppuMul;
            return img;
        }

        public static RectTransform Panel(Transform parent, string name, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = c;
            return (RectTransform)go.transform;
        }

        public static TextMeshProUGUI Label(Transform parent, string name, string text, float size, TextAlignmentOptions align, Color c, FontStyles style = FontStyles.Normal)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.text = text; t.fontSize = size; t.alignment = align; t.color = c; t.fontStyle = style;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        public static void Offsets(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = offMin; rt.offsetMax = offMax;
        }

        /// <summary>
        /// Botón tarjeta: borde de color (el propio botón), relleno oscuro teñido, título, subtítulo opcional
        /// y flecha. Anima con MenuButtonFx. El tamaño y la posición los pone quien lo llama.
        /// </summary>
        public static Button CardButton(Transform parent, string name, string title, string subtitle, Color accent,
                                        Action onClick, out TMP_Text titleText, out TMP_Text subText, bool pulse = false)
        {
            var rt = Panel(parent, name, Color.white);
            var frame = RoundImg(rt, Round, 1.3f);
            frame.color = new Color(accent.r, accent.g, accent.b, 0.45f);

            var fill = Panel(rt, "Fill", new Color(accent.r * 0.18f + 0.05f, accent.g * 0.18f + 0.04f, accent.b * 0.18f + 0.09f, 0.96f));
            Offsets(fill, Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2));
            RoundImg(fill, Round, 1.3f).raycastTarget = false;

            var bar = Panel(rt, "Accent", accent);
            Offsets(bar, new Vector2(0, 0.22f), new Vector2(0, 0.78f), new Vector2(10, 0), new Vector2(16, 0));
            RoundImg(bar, Pill, 4f).raycastTarget = false;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = frame;
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            bool hasSub = !string.IsNullOrEmpty(subtitle);
            titleText = Label(rt, "Title", title.ToUpper(), 32, hasSub ? TextAlignmentOptions.BottomLeft : TextAlignmentOptions.Left, Color.white, FontStyles.Bold);
            titleText.characterSpacing = 4;
            Offsets(titleText.rectTransform, new Vector2(0, hasSub ? 0.45f : 0), Vector2.one, new Vector2(32, 0), new Vector2(-50, hasSub ? -8 : 0));
            subText = Label(rt, "Sub", subtitle ?? "", 20, TextAlignmentOptions.TopLeft, new Color(1, 1, 1, 0.6f));
            Offsets(subText.rectTransform, Vector2.zero, new Vector2(1, 0.45f), new Vector2(32, 8), new Vector2(-50, -2));
            subText.gameObject.SetActive(hasSub);

            var chev = Label(rt, "Chevron", "›", 50, TextAlignmentOptions.Center, accent, FontStyles.Bold);
            Offsets(chev.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-48, 0), new Vector2(-10, 0));

            var fx = rt.gameObject.AddComponent<MenuButtonFx>();
            fx.button = btn; fx.border = frame; fx.chevron = chev.rectTransform; fx.accent = accent; fx.pulse = pulse;
            return btn;
        }
    }
}
