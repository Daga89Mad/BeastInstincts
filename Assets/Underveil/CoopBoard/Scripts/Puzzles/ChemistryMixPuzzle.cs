using System;
using UnityEngine;
using UnityEngine.UI;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Mezcla química (reglas en ChemistryMix): se toca un tubo y luego otro para verter el primero en el segundo.
    /// Los tubos son imágenes ya renderizadas con materiales físicos (cristal y líquidos), en capas del mismo ancho: primero
    /// las partes de líquido, de abajo arriba (cada una tapa la superficie de la anterior), y encima el cristal.
    /// </summary>
    public class ChemistryMixPuzzle : DoorPuzzle
    {
        private const float Slot = 160f, Raised = 34f, Base = 10f, PartsPerSecond = 5f;
        // Medidas de las imágenes, en unidades de la interfaz (2 píxeles por unidad)
        private const float ImageW = 140f, GlassH = 532f, BottomH = 144f, BottomY = 8f, PartImageH = 132f, SecondY = 123f, PartH = 104f;
        private const string Images = "Puzzles/MezclaQuimica/";

        // Solo si falta alguna imagen
        private static readonly Color[] Colors =
        {
            new Color(1f, 0.3f, 0.25f), new Color(0.15f, 0.55f, 1f), new Color(1f, 0.85f, 0.2f), new Color(0.2f, 0.9f, 0.45f),
        };
        private static readonly Color Green = new Color(0.35f, 1f, 0.55f);
        private static readonly Color Cyan = new Color(0.2f, 0.85f, 1f);
        private static readonly Color Gold = new Color(1f, 0.75f, 0.3f);

        private readonly RectTransform[] _tubes = new RectTransform[ChemistryMix.Tubes];
        private readonly RawImage[] _glass = new RawImage[ChemistryMix.Tubes];
        private readonly RawImage[,] _parts = new RawImage[ChemistryMix.Tubes, ChemistryMix.Capacity];
        private readonly float[] _level = new float[ChemistryMix.Tubes];   // partes que se ven: sube o baja poco a poco al verter
        private ChemistryMix _game;
        private Button _undo, _reset;
        private Action _onSolved;
        private int _selected = -1;
        private bool _solved;

        public override void Build(RectTransform area, SealedDoor door, Action onSolved)
        {
            _game = door.progress as ChemistryMix;
            if (_game == null) door.progress = _game = new ChemistryMix(door.seed);
            _onSolved = onSolved;

            for (int t = 0; t < ChemistryMix.Tubes; t++)
            {
                int tube = t;
                // La zona que se toca es toda la columna; el tubo se levanta dentro de ella
                var column = UiKit.Panel(area, "Column" + t, Color.clear);
                UiKit.Offsets(column, Vector2.zero, new Vector2(0, 1), new Vector2(t * Slot, 130), new Vector2((t + 1) * Slot, 0));
                PuzzleTap.Add(column.gameObject, () => Tap(tube));

                var rt = new GameObject("Tube", typeof(RectTransform)).GetComponent<RectTransform>();
                rt.SetParent(column, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0);
                rt.sizeDelta = new Vector2(ImageW, GlassH);
                rt.anchoredPosition = new Vector2(0, Base);
                _tubes[t] = rt;
                for (int p = 0; p < ChemistryMix.Capacity; p++)
                    _parts[t, p] = p == 0 ? Layer(rt, "Part0", BottomY, BottomH) : Layer(rt, "Part" + p, SecondY + (p - 1) * PartH, PartImageH);
                _glass[t] = Layer(rt, "Glass", 0, GlassH);
                _glass[t].texture = Resources.Load<Texture2D>(Images + "Tubo");
                if (_glass[t].texture == null) _glass[t].color = new Color(0.6f, 0.85f, 1f, 0.2f);
                _level[t] = _game.Count(t);
            }

            _undo = UiKit.CardButton(area, "Undo", "Deshacer", null, Cyan, Undo, out _, out _);
            UiKit.Offsets((RectTransform)_undo.transform, Vector2.zero, Vector2.zero, new Vector2(150, 6), new Vector2(470, 100));
            _reset = UiKit.CardButton(area, "Reset", "Reiniciar", null, Gold, ResetMix, out _, out _);
            UiKit.Offsets((RectTransform)_reset.transform, Vector2.zero, Vector2.zero, new Vector2(490, 6), new Vector2(810, 100));
            Draw();
        }

        private static RawImage Layer(RectTransform tube, string name, float y, float height)
        {
            var rt = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RectTransform>();
            rt.SetParent(tube, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(ImageW, height);
            rt.anchoredPosition = new Vector2(0, y);
            var image = rt.GetComponent<RawImage>();
            image.raycastTarget = false;
            return image;
        }

        private void Tap(int tube)
        {
            if (_solved) return;
            if (_selected < 0 || _selected == tube)
            {
                _selected = _selected == tube || _game.Count(tube) == 0 ? -1 : tube;
                return;
            }
            if (_game.Pour(_selected, tube) == 0)   // no se puede verter ahí: pasa a ser el tubo elegido
            {
                _selected = tube;
                return;
            }
            _selected = -1;
            Draw();
            if (!_game.Solved) return;
            _solved = true;
            _undo.gameObject.SetActive(false);
            _reset.gameObject.SetActive(false);
            foreach (var glass in _glass) glass.color = Green;
            _onSolved();
        }

        private void Undo()
        {
            if (_solved) return;
            _game.Undo();
            _selected = -1;
            Draw();
        }

        private void ResetMix()
        {
            if (_solved) return;
            _game.Reset();
            _selected = -1;
            Draw();
        }

        /// <summary>Pone a cada parte el líquido que le toca. Las que se acaban de quitar conservan el suyo mientras baja el nivel.</summary>
        private void Draw()
        {
            for (int t = 0; t < ChemistryMix.Tubes; t++)
                for (int p = 0; p < _game.Count(t); p++)
                {
                    int color = _game.ColorAt(t, p);
                    var image = _parts[t, p];
                    image.texture = Resources.Load<Texture2D>($"{Images}Liquido{color}{(p == 0 ? "Fondo" : "")}");
                    image.color = image.texture != null ? Color.white : Colors[color];
                }
            _undo.interactable = _reset.interactable = _game.CanUndo;
        }

        private void Update()
        {
            for (int t = 0; t < ChemistryMix.Tubes; t++)
            {
                if (_tubes[t] == null) return;   // todavía no se ha dibujado
                var at = new Vector2(0, t == _selected ? Base + Raised : Base);
                _tubes[t].anchoredPosition = Vector2.MoveTowards(_tubes[t].anchoredPosition, at, Raised * 10f * Time.unscaledDeltaTime);
                _level[t] = Mathf.MoveTowards(_level[t], _game.Count(t), PartsPerSecond * Time.unscaledDeltaTime);
                for (int p = 0; p < ChemistryMix.Capacity; p++)
                {
                    float full = Mathf.Clamp01(_level[t] - p);
                    _parts[t, p].enabled = full > 0f;
                    _parts[t, p].transform.localScale = new Vector3(1, full, 1);
                }
            }
        }
    }
}
