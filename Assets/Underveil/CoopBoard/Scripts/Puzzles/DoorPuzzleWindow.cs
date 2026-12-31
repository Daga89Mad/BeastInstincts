using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Ventana del minijuego de una puerta sellada. Al resolverlo, la puerta queda abierta para todos
    /// (DungeonMap.SolveDoor). Si mientras tanto la resuelve el compañero, se cierra sola.
    /// </summary>
    public class DoorPuzzleWindow : MonoBehaviour
    {
        private const float BoardW = 960f, BoardH = 720f, SolvedPause = 1.4f;

        private static readonly Color Purple = new Color(0.75f, 0.25f, 1f);
        private static readonly Color Green = new Color(0.35f, 1f, 0.55f);

        private SealedDoor _door;
        private BoardCameraRig _rig;
        private Action<string> _onClosed;
        private TMP_Text _result;
        private Button _close;
        private bool _won;

        /// <summary>'onClosed' recibe qué ha pasado con la puerta (null si sigue sellada).</summary>
        public static void Open(SealedDoor door, BoardCameraRig rig, Action<string> onClosed)
        {
            var w = new GameObject("DoorPuzzleWindow").AddComponent<DoorPuzzleWindow>();
            w._door = door;
            w._rig = rig;
            w._onClosed = onClosed;
            w.Build();
        }

        private void OnEnable() => DungeonMap.OnChanged += OnMapChanged;
        private void OnDisable() => DungeonMap.OnChanged -= OnMapChanged;

        private void Build()
        {
            if (_rig != null) _rig.enabled = false;   // igual que el mapa: que no se lance el dado a través
            var canvas = DungeonMapView.NewCanvas(transform, "PuzzleCanvas", out _);
            canvas.GetComponent<Canvas>().sortingOrder = 70;   // sobre los botones del mapa y de la bolsa

            var dim = UiKit.Panel(canvas, "Dim", new Color(0, 0, 0, 0.75f));
            UiKit.Offsets(dim, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var mid = new Vector2(0.5f, 0.5f);
            var panel = UiKit.Panel(dim, "Panel", new Color(0.04f, 0.03f, 0.09f, 0.97f));
            UiKit.Offsets(panel, mid, mid, new Vector2(-520, -440), new Vector2(520, 440));
            UiKit.RoundImg(panel, UiKit.Round);

            var top = new Vector2(0, 1);
            var puzzle = DoorPuzzle.Create(gameObject, _door.game);
            _result = UiKit.Label(panel, "Result", "", 44, TextAlignmentOptions.Left, Green, FontStyles.Bold);
            UiKit.Offsets(_result.rectTransform, top, top, new Vector2(40, -108), new Vector2(740, -24));
            var close = UiKit.CardButton(panel, "Close", "Dejarlo", null, Purple, () => Close(null), out _, out _);
            UiKit.Offsets((RectTransform)close.transform, Vector2.one, Vector2.one, new Vector2(-280, -108), new Vector2(-28, -24));
            _close = close;

            var board = new GameObject("Board", typeof(RectTransform)).GetComponent<RectTransform>();
            board.SetParent(panel, false);
            var bottom = new Vector2(0.5f, 0);
            UiKit.Offsets(board, bottom, bottom, new Vector2(-BoardW / 2, 30), new Vector2(BoardW / 2, 30 + BoardH));
            puzzle.Build(board, _door, OnSolved);
        }

        private void OnSolved()
        {
            _won = true;
            _result.text = "¡RESUELTO!";
            _close.gameObject.SetActive(false);
            DungeonMap.SolveDoor(_door.id);
            StartCoroutine(CloseSolved());
        }

        private IEnumerator CloseSolved()
        {
            yield return new WaitForSecondsRealtime(SolvedPause);
            Close("¡Puerta desbloqueada para todos!");
        }

        /// <summary>El compañero puede resolverla desde el otro lado, o desde este, antes que nosotros.</summary>
        private void OnMapChanged()
        {
            if (!_won && _door != null && !DungeonMap.IsSealed(_door)) Close("Tu compañero ha desbloqueado la puerta.");
        }

        private void Close(string result)
        {
            if (_rig != null) _rig.enabled = true;
            enabled = false;
            Destroy(gameObject);
            _onClosed?.Invoke(result);
        }
    }
}
