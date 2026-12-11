using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Underveil.Coop
{
    /// <summary>
    /// Ficha de un jugador en el tablero. Se mueve casilla a casilla con un pequeño salto.
    /// Si no tiene sprite asignado, genera un marcador circular del color indicado.
    /// </summary>
    public class PlayerPawn : MonoBehaviour
    {
        public DungeonBoard board;
        public Color color = Color.cyan;
        public float secondsPerStep = 0.18f;
        public float hopHeight = 0.25f;
        public Vector2 offset;                    // para que dos fichas en la misma casilla no se tapen

        public Vector2Int Cell { get; private set; }
        public bool IsMoving { get; private set; }

        private SpriteRenderer _sr;
        private Coroutine _move;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            if (_sr == null) _sr = gameObject.AddComponent<SpriteRenderer>();
            if (_sr.sprite == null)
            {
                _sr.sprite = CircleSprite();
                _sr.color = color;
                transform.localScale = Vector3.one * 0.7f;
            }
            _sr.sortingOrder = 10;
        }

        public void Place(Vector2Int cell)
        {
            if (_move != null) StopCoroutine(_move);
            IsMoving = false;
            Cell = cell;
            transform.position = Pos(cell);
        }

        public void MoveAlong(List<Vector2Int> path, Action onDone)
        {
            if (_move != null) StopCoroutine(_move);
            _move = StartCoroutine(MoveRoutine(path, onDone));
        }

        /// <summary>Movimiento del compañero: camino recto por BFS sin límite de pasos.</summary>
        public void MoveTo(Vector2Int target, Action onDone = null)
        {
            if (target == Cell) { onDone?.Invoke(); return; }
            var prev = board.layout.Reachable(Cell, 999, false, out _);
            var path = DungeonLayout.BuildPath(prev, Cell, target);
            if (path.Count == 0 || path[path.Count - 1] != target) { Place(target); onDone?.Invoke(); return; }
            MoveAlong(path, onDone);
        }

        private IEnumerator MoveRoutine(List<Vector2Int> path, Action onDone)
        {
            IsMoving = true;
            foreach (var step in path)
            {
                Vector3 a = transform.position, b = Pos(step);
                for (float t = 0; t < 1f; t += Time.deltaTime / secondsPerStep)
                {
                    var p = Vector3.Lerp(a, b, t);
                    p.y += Mathf.Sin(t * Mathf.PI) * hopHeight;
                    transform.position = p;
                    yield return null;
                }
                transform.position = b;
                Cell = step;
            }
            IsMoving = false;
            _move = null;
            onDone?.Invoke();
        }

        private Vector3 Pos(Vector2Int c) => board.CellToWorld(c) + (Vector3)offset + new Vector3(0, 0, -0.1f);

        private static Sprite _circle;
        private static Sprite CircleSprite()
        {
            if (_circle != null) return _circle;
            const int s = 64;
            var tex = new Texture2D(s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(s / 2f, s / 2f)) / (s / 2f);
                    px[y * s + x] = d > 1f ? Color.clear : (d > 0.8f ? new Color(0.1f, 0.1f, 0.1f, 1) : Color.white);
                }
            tex.SetPixels(px);
            tex.Apply();
            _circle = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
            return _circle;
        }
    }
}
