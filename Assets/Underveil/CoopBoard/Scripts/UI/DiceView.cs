using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Dado de movimiento (abajo a la derecha). Al pulsarlo hace la animación de tirada
    /// (caras aleatorias + giro + rebote) y devuelve el resultado.
    /// Las 9 posiciones de los puntos se generan solas si no se asignan.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class DiceView : MonoBehaviour
    {
        public int faces = 6;
        public Color pipColor = new Color(0.55f, 0.2f, 0.9f);
        public float rollDuration = 0.9f;
        public RectTransform body;           // la cara del dado (gira)
        public Image[] pips = new Image[9];  // rejilla 3x3

        public event Action<int> OnRolled;
        public bool Interactable { get => _button.interactable; set => _button.interactable = value; }
        public bool IsRolling { get; private set; }

        private Button _button;

        // Qué puntos (índices 0-8 de la rejilla 3x3) se encienden en cada cara
        private static readonly int[][] PipMap =
        {
            new[] { 4 },
            new[] { 0, 8 },
            new[] { 0, 4, 8 },
            new[] { 0, 2, 6, 8 },
            new[] { 0, 2, 4, 6, 8 },
            new[] { 0, 2, 3, 5, 6, 8 },
        };

        private void Awake()
        {
            _button = GetComponent<Button>();
            _button.onClick.AddListener(Roll);
            if (body == null) body = (RectTransform)transform;
            if (pips == null || pips.Length != 9 || pips[0] == null) CreatePips();
            ShowFace(1);
        }

        private void CreatePips()
        {
            pips = new Image[9];
            for (int i = 0; i < 9; i++)
            {
                var go = new GameObject($"Pip{i}", typeof(RectTransform), typeof(Image));
                var rt = (RectTransform)go.transform;
                rt.SetParent(body, false);
                int col = i % 3, row = i / 3;
                rt.anchorMin = rt.anchorMax = new Vector2(0.22f + col * 0.28f, 0.78f - row * 0.28f);
                rt.sizeDelta = new Vector2(22, 22);
                var img = go.GetComponent<Image>();
                img.sprite = DiceCircle();
                img.color = pipColor;
                img.raycastTarget = false;
                pips[i] = img;
            }
        }

        public void Roll()
        {
            if (IsRolling || !Interactable) return;
            StartCoroutine(RollRoutine());
        }

        private IEnumerator RollRoutine()
        {
            IsRolling = true;
            Interactable = false;
            int result = UnityEngine.Random.Range(1, faces + 1);
            float t = 0, nextFace = 0;
            var baseScale = body.localScale;

            while (t < rollDuration)
            {
                t += Time.deltaTime;
                float k = t / rollDuration;
                if (t >= nextFace)
                {
                    ShowFace(UnityEngine.Random.Range(1, Mathf.Min(faces, 6) + 1));
                    nextFace = t + Mathf.Lerp(0.04f, 0.16f, k);   // se va frenando
                }
                body.localRotation = Quaternion.Euler(0, 0, (1f - k) * 720f * k * 3f);
                float bounce = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 3f)) * (1f - k) * 0.35f;
                body.localScale = baseScale * (1f + bounce);
                yield return null;
            }

            body.localRotation = Quaternion.identity;
            ShowFace(result);

            // "punch" final
            for (float p = 0; p < 1f; p += Time.deltaTime / 0.25f)
            {
                body.localScale = baseScale * (1f + Mathf.Sin(p * Mathf.PI) * 0.25f);
                yield return null;
            }
            body.localScale = baseScale;

            IsRolling = false;
            OnRolled?.Invoke(result);
        }

        public void ShowFace(int value)
        {
            value = Mathf.Clamp(value, 1, 6);
            for (int i = 0; i < 9; i++) pips[i].enabled = false;
            foreach (var i in PipMap[value - 1]) pips[i].enabled = true;
        }

        private static Sprite _c;
        private static Sprite DiceCircle()
        {
            if (_c != null) return _c;
            const int s = 32;
            var tex = new Texture2D(s, s);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                    tex.SetPixel(x, y, Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) < 15f ? Color.white : Color.clear);
            tex.Apply();
            _c = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
            return _c;
        }
    }
}
