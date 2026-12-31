using System;
using UnityEngine;
using UnityEngine.UI;

namespace Underveil.CoopBoard
{
    /// <summary>Mezcla química (reglas en ChemistryMix): se toca un tubo y luego otro para verter el primero en el segundo.</summary>
    public class ChemistryMixPuzzle : DoorPuzzle
    {
        private const float TubeW = 116f, PartH = 112f, Border = 10f, Slot = 160f, Raised = 34f, PourSeconds = 0.22f;

        private static readonly Color[] Colors =
        {
            new Color(1f, 0.3f, 0.25f), new Color(0.15f, 0.55f, 1f), new Color(1f, 0.85f, 0.2f), new Color(0.2f, 0.9f, 0.45f),
        };
        private static readonly Color Glass = new Color(0.6f, 0.85f, 1f, 0.45f);
        private static readonly Color Green = new Color(0.35f, 1f, 0.55f);
        private static readonly Color Cyan = new Color(0.2f, 0.85f, 1f);
        private static readonly Color Gold = new Color(1f, 0.75f, 0.3f);

        private readonly RectTransform[] _tubes = new RectTransform[ChemistryMix.Tubes];
        private readonly Image[] _glass = new Image[ChemistryMix.Tubes];
        private readonly Image[,] _parts = new Image[ChemistryMix.Tubes, ChemistryMix.Capacity];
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

                var rt = UiKit.Panel(column, "Tube", Glass);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0);
                rt.sizeDelta = new Vector2(TubeW, ChemistryMix.Capacity * PartH + Border * 2 + 24);
                rt.anchoredPosition = new Vector2(0, 30);
                _tubes[t] = rt;
                _glass[t] = UiKit.RoundImg(rt, UiKit.Round);
                _glass[t].raycastTarget = false;
                var inside = UiKit.Panel(rt, "Inside", new Color(0.03f, 0.04f, 0.09f, 1f));
                UiKit.Offsets(inside, Vector2.zero, Vector2.one, new Vector2(4, 4), new Vector2(-4, -4));
                UiKit.RoundImg(inside, UiKit.Round).raycastTarget = false;

                for (int p = 0; p < ChemistryMix.Capacity; p++)
                {
                    var part = UiKit.Panel(rt, "Part" + p, Color.white);
                    part.anchorMin = part.anchorMax = part.pivot = new Vector2(0.5f, 0);
                    part.sizeDelta = new Vector2(TubeW - Border * 2, PartH - 4);
                    part.anchoredPosition = new Vector2(0, Border + p * PartH);
                    _parts[t, p] = UiKit.RoundImg(part, UiKit.Pill);
                    _parts[t, p].raycastTarget = false;
                }
            }

            _undo = UiKit.CardButton(area, "Undo", "Deshacer", null, Cyan, Undo, out _, out _);
            UiKit.Offsets((RectTransform)_undo.transform, Vector2.zero, Vector2.zero, new Vector2(150, 6), new Vector2(470, 100));
            _reset = UiKit.CardButton(area, "Reset", "Reiniciar", null, Gold, ResetMix, out _, out _);
            UiKit.Offsets((RectTransform)_reset.transform, Vector2.zero, Vector2.zero, new Vector2(490, 6), new Vector2(810, 100));
            Draw();
        }

        private void Tap(int tube)
        {
            if (_solved) return;
            if (_selected < 0 || _selected == tube)
            {
                _selected = _selected == tube || _game.Count(tube) == 0 ? -1 : tube;
                return;
            }
            int had = _game.Count(tube), n = _game.Pour(_selected, tube);
            if (n == 0)   // no se puede verter ahí: pasa a ser el tubo elegido
            {
                _selected = tube;
                return;
            }
            _selected = -1;
            Draw();
            for (int p = had; p < had + n; p++) _parts[tube, p].transform.localScale = new Vector3(1, 0, 1);   // lo vertido sube poco a poco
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

        private void Draw()
        {
            for (int t = 0; t < ChemistryMix.Tubes; t++)
                for (int p = 0; p < ChemistryMix.Capacity; p++)
                {
                    bool full = p < _game.Count(t);
                    _parts[t, p].gameObject.SetActive(full);
                    _parts[t, p].transform.localScale = Vector3.one;
                    if (full) _parts[t, p].color = Colors[_game.ColorAt(t, p)];
                }
            _undo.interactable = _reset.interactable = _game.CanUndo;
        }

        private void Update()
        {
            for (int t = 0; t < ChemistryMix.Tubes; t++)
            {
                if (_tubes[t] == null) return;   // todavía no se ha dibujado
                var at = new Vector2(0, t == _selected ? 30 + Raised : 30);
                _tubes[t].anchoredPosition = Vector2.MoveTowards(_tubes[t].anchoredPosition, at, Raised * 10f * Time.unscaledDeltaTime);
                for (int p = 0; p < ChemistryMix.Capacity; p++)
                {
                    var scale = _parts[t, p].transform.localScale;
                    if (scale.y < 1f) _parts[t, p].transform.localScale = new Vector3(1, Mathf.Min(1f, scale.y + Time.unscaledDeltaTime / PourSeconds), 1);
                }
            }
        }
    }
}
