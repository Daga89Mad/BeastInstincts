using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Underveil.Coop
{
    /// <summary>
    /// Flujo de un turno cooperativo tipo juego de mesa:
    ///   1. Tirar dado  →  2. Se marcan en verde las casillas alcanzables  →  3. Tocar una casilla
    ///   4. Cerrar turno  →  5. Esperar a que el compañero cierre su turno  →  nueva ronda.
    /// Ambos jugadores juegan la misma ronda a la vez (turnos asíncronos), sin Photon.
    /// </summary>
    public class CoopTurnManager : MonoBehaviour
    {
        public enum Phase { Connecting, WaitingPartnerJoin, ReadyToRoll, Rolling, ChoosingTile, Moving, ReadyToEnd, WaitingPartner, Error }

        [Header("Escena")]
        public DungeonBoard board;
        public PlayerPawn localPawn;
        public PlayerPawn partnerPawn;
        public Camera cam;

        [Header("UI")]
        public DiceView dice;
        public Button endTurnButton;
        public TMP_Text statusText;
        public TMP_Text roundText;

        [Header("Reglas")]
        [Tooltip("true: solo casillas a distancia exacta del dado. false: hasta el valor del dado.")]
        public bool exactMovement = false;
        [Tooltip("Permite cerrar turno sin moverse (por ejemplo si te conviene quedarte).")]
        public bool allowStay = true;

        [Header("Partida")]
        public bool useFirebase = false;
        public string matchId = "demo-coop";
        public string playerName = "Jugador";

        public Phase CurrentPhase { get; private set; } = Phase.Connecting;

        private ICoopMatchService _service;
        private CoopMatchState _state;
        private int _roll;
        private int _playingRound;
        private Dictionary<Vector2Int, Vector2Int> _prev;
        private Vector2Int _turnStart;

        private async void Start()
        {
            if (cam == null) cam = Camera.main;
            dice.OnRolled += OnDiceRolled;
            endTurnButton.onClick.AddListener(EndTurn);
            FitCamera();

            _service = CreateService();
            _service.OnStateChanged += OnState;
            _service.OnError += msg => SetPhase(Phase.Error, "Error: " + msg);

            var a = board.layout.FindFirst('A', new Vector2Int(1, 1));
            var b = board.layout.FindFirst('B', a);
            SetPhase(Phase.Connecting, "Conectando…");
            try { await _service.JoinAsync(matchId, playerName, a, b); }
            catch (Exception) { /* el servicio ya ha notificado OnError */ }
        }

        private ICoopMatchService CreateService()
        {
#if FIREBASE_COOP
            if (useFirebase)
            {
                var fb = gameObject.AddComponent<FirebaseCoopMatchService>();
                return fb;
            }
#else
            if (useFirebase) Debug.LogWarning("[Coop] useFirebase activo pero falta el símbolo FIREBASE_COOP. Uso modo local.");
#endif
            var local = gameObject.AddComponent<LocalCoopMatchService>();
            local.layout = board.layout;
            return local;
        }

        private void OnDestroy()
        {
            _service?.LeaveAsync();
            _service?.Dispose();
        }

        // ───────────────────────── Estado remoto ─────────────────────────

        private bool _placed;

        private void OnState(CoopMatchState s)
        {
            _state = s;
            string me = _service.LocalPlayerId;
            if (!s.players.TryGetValue(me, out var mine)) return;

            if (!_placed) { localPawn.Place(mine.Cell); _placed = true; }

            var partner = s.Partner(me);
            partnerPawn.gameObject.SetActive(partner != null);
            if (partner != null)
            {
                if (!_partnerPlaced) { partnerPawn.Place(partner.Cell); _partnerPlaced = true; }
                else if (partnerPawn.Cell != partner.Cell) partnerPawn.MoveTo(partner.Cell);
            }

            if (roundText) roundText.text = $"Ronda {s.CurrentRound}";

            // Decidir fase en función del estado
            if (!s.IsFull) { SetPhase(Phase.WaitingPartnerJoin, $"Esperando a un compañero…\nPartida: {s.matchId}"); return; }

            bool iEnded = s.HasEndedCurrentRound(me);
            if (iEnded)
            {
                SetPhase(Phase.WaitingPartner, $"Esperando a que {partner?.name ?? "tu compañero"} cierre su turno…");
                return;
            }

            // Me toca jugar la ronda actual
            if (_playingRound != s.CurrentRound)
            {
                _playingRound = s.CurrentRound;
                _roll = 0;
                _turnStart = localPawn.Cell;
                string extra = partner != null && partner.lastRoll > 0 ? $"\n{partner.name} sacó un {partner.lastRoll}" : "";
                SetPhase(Phase.ReadyToRoll, "¡Tu turno! Pulsa el dado." + extra);
            }
        }
        private bool _partnerPlaced;

        // ───────────────────────── Turno local ─────────────────────────

        private void OnDiceRolled(int value)
        {
            if (CurrentPhase != Phase.Rolling) return;
            _roll = value;
            _prev = board.layout.Reachable(localPawn.Cell, value, exactMovement, out _);
            var targets = board.layout.LastTargets;
            if (targets.Count == 0)
            {
                SetPhase(Phase.ReadyToEnd, $"Has sacado un {value}, pero no puedes moverte. Cierra turno.");
                return;
            }
            board.Highlight(targets);
            SetPhase(Phase.ChoosingTile, $"Has sacado un {value}. Elige una casilla verde.");
        }

        private void Update()
        {
            if (CurrentPhase == Phase.ReadyToRoll && dice.IsRolling) CurrentPhase = Phase.Rolling;
            if (CurrentPhase != Phase.ChoosingTile && CurrentPhase != Phase.ReadyToEnd) return;
            if (!TryGetTap(out var screen)) return;

            var world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
            if (!board.WorldToCell(world, out var cell)) return;

            // En ReadyToEnd (ya movido) se permite rectificar: volver a elegir otra casilla verde
            if (!board.IsHighlighted(cell)) return;
            MoveLocalTo(cell);
        }

        private void MoveLocalTo(Vector2Int cell)
        {
            // Si ya se había movido, el camino se calcula desde el inicio del turno
            if (localPawn.Cell != _turnStart) localPawn.Place(_turnStart);
            var path = DungeonLayout.BuildPath(_prev, _turnStart, cell);
            var keep = new List<Vector2Int>(board.layout.LastTargets);
            board.ClearHighlight();
            SetPhase(Phase.Moving, "Moviendo…");
            localPawn.MoveAlong(path, () =>
            {
                board.Highlight(keep);   // siguen visibles por si quiere cambiar de casilla
                SetPhase(Phase.ReadyToEnd, "Pulsa «Cerrar turno» (o elige otra casilla verde).");
            });
        }

        public async void EndTurn()
        {
            if (CurrentPhase != Phase.ReadyToEnd && !(allowStay && CurrentPhase == Phase.ChoosingTile)) return;
            board.ClearHighlight();
            SetPhase(Phase.WaitingPartner, "Enviando turno…");
            try
            {
                await _service.EndTurnAsync(_playingRound, localPawn.Cell, _roll);
                // El estado nuevo llega por OnState (que pondrá "esperando" o abrirá la ronda siguiente)
            }
            catch (Exception)
            {
                SetPhase(Phase.ReadyToEnd, "No se pudo enviar el turno. Reintenta.");
            }
        }

        // ───────────────────────── UI ─────────────────────────

        private void SetPhase(Phase p, string msg)
        {
            CurrentPhase = p;
            if (statusText) statusText.text = msg;
            dice.Interactable = p == Phase.ReadyToRoll;
            endTurnButton.interactable = p == Phase.ReadyToEnd || (allowStay && p == Phase.ChoosingTile);
        }

        private void FitCamera()
        {
            if (cam == null || !cam.orthographic) return;
            var c = board.Center;
            cam.transform.position = new Vector3(c.x, c.y, -10f);
            float w = board.Width * board.tileSize, h = board.Height * board.tileSize;
            float sizeForH = h * 0.5f + 0.3f;
            float sizeForW = (w * 0.5f + 0.3f) / cam.aspect;
            cam.orthographicSize = Mathf.Max(sizeForH, sizeForW);
        }

        private static bool TryGetTap(out Vector2 pos)
        {
            pos = default;
#if ENABLE_INPUT_SYSTEM
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            {
                pos = Touchscreen.current.primaryTouch.position.ReadValue();
                return !OverUI(Touchscreen.current.primaryTouch.touchId.ReadValue());
            }
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                pos = Mouse.current.position.ReadValue();
                return !OverUI(-1);
            }
            return false;
#else
            if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
            {
                pos = Input.GetTouch(0).position;
                return !OverUI(Input.GetTouch(0).fingerId);
            }
            if (Input.GetMouseButtonDown(0)) { pos = Input.mousePosition; return !OverUI(-1); }
            return false;
#endif
        }

        private static bool OverUI(int pointerId) =>
            EventSystem.current != null &&
            (pointerId >= 0 ? EventSystem.current.IsPointerOverGameObject(pointerId) : EventSystem.current.IsPointerOverGameObject());
    }
}
