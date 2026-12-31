using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underveil.CoopBoard
{
    /// <summary>Puzzle de números romanos (reglas en RomanSlideBoard). Las piezas se arrastran al hueco o se tocan.</summary>
    public class RomanSlidePuzzle : DoorPuzzle
    {
        private static readonly string[] Roman = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI" };
        private const string Images = "Puzzles/NumerosRomanos/";   // en Resources: 1.png a 11.png
        private static readonly Color Green = new Color(0.35f, 1f, 0.55f);
        private const float Gap = 8f;

        private RomanSlideBoard _board;
        private RectTransform _area;
        private Image _tray;
        private float _step;
        private Action _onSolved;
        private bool _solved;

        public override void Build(RectTransform area, SealedDoor door, Action onSolved)
        {
            _board = door.progress as RomanSlideBoard;
            if (_board == null) door.progress = _board = new RomanSlideBoard(door.seed);
            _area = area;
            _onSolved = onSolved;
            _step = Mathf.Min(area.rect.width / RomanSlideBoard.Columns, area.rect.height / RomanSlideBoard.Rows);

            var bg = UiKit.Panel(area, "Tray", new Color(0f, 0f, 0f, 0.5f));
            UiKit.Offsets(bg, Vector2.zero, Vector2.one, new Vector2(-10, -10), new Vector2(10, 10));
            _tray = UiKit.RoundImg(bg, UiKit.Round);
            _tray.raycastTarget = false;
            for (int i = 0; i < RomanSlideBoard.Cells; i++)
                if (_board[i] != 0) Piece(_board[i], i).gameObject.AddComponent<RomanSlidePiece>().Init(this, i);
        }

        private RectTransform Piece(int piece, int cell)
        {
            var rt = new GameObject("Piece" + piece, typeof(RectTransform), typeof(RawImage)).GetComponent<RectTransform>();
            rt.SetParent(_area, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.one * (_step - Gap);
            rt.anchoredPosition = Center(cell);
            var image = rt.GetComponent<RawImage>();
            image.texture = Resources.Load<Texture2D>(Images + piece);
            if (image.texture != null) return rt;

            // Sin la imagen se tiene que poder jugar igual
            Debug.LogWarning($"[Puzzle] Falta Resources/{Images}{piece}.png");
            image.color = new Color(0.85f, 0.7f, 0.45f);
            var text = UiKit.Label(rt, "Text", Roman[piece], 92, TextAlignmentOptions.Center, Color.black, FontStyles.Bold);
            UiKit.Offsets(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(8, 0), new Vector2(-8, 0));
            return rt;
        }

        // ───────────── Lo que usan las piezas ─────────────

        internal RectTransform Area => _area;
        internal float Step => _step;

        /// <summary>Centro de una casilla, desde la esquina superior izquierda del tablero.</summary>
        internal Vector2 Center(int cell) =>
            new Vector2((cell % RomanSlideBoard.Columns + 0.5f) * _step, -(cell / RomanSlideBoard.Columns + 0.5f) * _step);

        internal int Hole => _board.Hole;
        internal bool CanMove(int cell) => !_solved && _board.CanMove(cell);

        /// <summary>Mueve al hueco la pieza de 'cell'. Devuelve la casilla en la que se queda.</summary>
        internal int Move(int cell)
        {
            int hole = _board.Hole;
            if (_solved || !_board.Move(cell)) return cell;
            if (_board.Solved) Finish();
            return hole;
        }

        private void Finish()
        {
            _solved = true;
            _tray.color = Green;
            _onSolved();
        }
    }

    /// <summary>Pieza del puzzle: se arrastra solo hacia el hueco y, si se suelta a medias, vuelve a su sitio.</summary>
    public class RomanSlidePiece : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        /// <summary>Parte del recorrido a partir de la cual, al soltarla, la pieza pasa al hueco.</summary>
        private const float DropAt = 0.4f;

        private RomanSlidePuzzle _puzzle;
        private RectTransform _rt;
        private int _cell, _pointer;
        private bool _dragging;

        public void Init(RomanSlidePuzzle puzzle, int cell)
        {
            _puzzle = puzzle;
            _cell = cell;
            _rt = (RectTransform)transform;
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (_dragging || !_puzzle.CanMove(_cell)) return;
            _dragging = true;
            _pointer = e.pointerId;
        }

        public void OnDrag(PointerEventData e)
        {
            if (!Mine(e)) return;
            var from = _puzzle.Center(_cell);
            _rt.anchoredPosition = from + (_puzzle.Center(_puzzle.Hole) - from) * Travel(e);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!Mine(e)) return;
            _dragging = false;
            if (Travel(e) >= DropAt) _cell = _puzzle.Move(_cell);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (!e.dragging && !_dragging) _cell = _puzzle.Move(_cell);
        }

        /// <summary>El dedo que la arrastra, y todavía puede moverse (con otro dedo se ha podido mover otra pieza).</summary>
        private bool Mine(PointerEventData e)
        {
            if (!_dragging || e.pointerId != _pointer) return false;
            if (!_puzzle.CanMove(_cell)) _dragging = false;
            return _dragging;
        }

        /// <summary>Cuánto se ha arrastrado hacia el hueco: 0 = en su casilla, 1 = en el hueco.</summary>
        private float Travel(PointerEventData e)
        {
            var area = _puzzle.Area;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.pressPosition, e.pressEventCamera, out var a);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out var b);
            var way = _puzzle.Center(_puzzle.Hole) - _puzzle.Center(_cell);
            return Mathf.Clamp01(Vector2.Dot(b - a, way.normalized) / _puzzle.Step);
        }

        private void Update()
        {
            if (!_dragging) _rt.anchoredPosition = Vector2.MoveTowards(_rt.anchoredPosition, _puzzle.Center(_cell), _puzzle.Step * 8f * Time.unscaledDeltaTime);
        }
    }
}
