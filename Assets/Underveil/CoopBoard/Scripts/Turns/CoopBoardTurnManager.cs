using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BeastInstincts.Salas;
using TMPro;
using Underveil.CharacterCreation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Turno cooperativo tipo juego de mesa en la mazmorra 3D. Cada jugador lleva su equipo
    /// (3 personajes elegidos en el lobby) y, en cada turno, cada personaje:
    ///   1. Tira el dado  →  2. Casillas alcanzables en verde  →  3. Toca una casilla (camina)
    ///   4. "Siguiente personaje" (o "Cerrar turno" con el último)
    /// Después se espera a que el compañero cierre su turno  →  nueva ronda.
    /// Los dos juegan la misma ronda a la vez sobre la sala de Firestore (SalaCoopMatchService).
    /// Sin sala (al dar Play en la escena) se juega en solitario para probar.
    /// </summary>
    public class CoopBoardTurnManager : MonoBehaviour
    {
        public enum Phase { Connecting, WaitingPartnerJoin, ReadyToRoll, Rolling, ChoosingTile, Moving, ReadyToEnd, WaitingPartner, Error }

        [Header("Escena")]
        public DungeonBoard3D board;
        public BoardCameraRig cameraRig;
        public BoardCharacter localCharacter;
        public BoardCharacter partnerCharacter;
        public CharacterDatabase database;

        [Header("UI")]
        public Dice3D dice;
        public Button endTurnButton;
        public TMP_Text statusText;
        public TMP_Text roundText;

        [Header("Reglas")]
        [Tooltip("true: solo casillas a distancia exacta del dado. false: hasta el valor del dado.")]
        public bool exactMovement = false;
        [Tooltip("Permite cerrar turno sin moverse.")]
        public bool allowStay = true;

        [Header("Partida")]
        [Tooltip("Solo sin sala (Play directo en la escena): usar FirebaseCoopMatchService con FIREBASE_COOP.")]
        public bool useFirebase = false;
        public string matchId = "demo-coop";
        [Tooltip("Solo sin sala: simula un compañero para probar en el editor.")]
        public bool simulatePartnerWithoutRoom = false;

        [Header("Puertas")]
        [Tooltip("Escena que se carga al entrar por una puerta 'D' (vacío = no hace nada).")]
        public string bossScene = "BossRoom3D";
        public float doorTransitionDelay = 1.2f;

        /// <summary>El personaje local ha terminado de caminar hasta una casilla.</summary>
        public event Action<Vector2Int> OnLocalArrived;
        /// <summary>El turno local se ha enviado: casilla final y valor del dado.</summary>
        public event Action<Vector2Int, int> OnLocalTurnEnded;

        public Phase CurrentPhase { get; private set; } = Phase.Connecting;

        private ICoopMatchService _service;
        private int _roll;
        private int _playingRound;
        private Dictionary<Vector2Int, Vector2Int> _prev;
        private List<Vector2Int> _targets = new List<Vector2Int>();
        private Vector2Int _turnStart;
        private bool _localPlaced, _partnerPlaced;

        // Equipos: personajes propios (localCharacter es el que tiene el turno) y del compañero
        private readonly List<BoardCharacter> _mine = new List<BoardCharacter>();
        private readonly List<BoardCharacter> _partners = new List<BoardCharacter>();
        private readonly List<int> _teamRolls = new List<int>();
        private List<Vector2Int> _teamA, _teamB;
        private List<string> _partnerTeam;
        private int _active;
        private string _partnerNote = "";
        private TMP_Text _endTitle;

        private async void Start()
        {
            EnsureDoors();   // antes de crear el servicio: el compañero simulado usa este mismo mapa
            dice.OnRolled += OnDiceRolled;
            // El dado se lanza al empezar la pulsación (no al soltar), sin depender de la UI ni del arrastre
            cameraRig.pressInterceptor = screen => dice.Interactable && dice.HandleTap(screen);
            BuildActionPanel();
            endTurnButton.onClick.AddListener(EndTurn);

            // Equipo propio: los 3 personajes elegidos en el lobby (o, sin sala, el último creado)
            var team = BoardTeam.LoadMyTeam();
            BoardTeam.Build(_mine, localCharacter, team.Count);
            for (int t = 0; t < team.Count; t++) _mine[t].SetAppearance(team[t], t == 0 ? "Tú" : $"Tú {t + 1}");
            localCharacter = _mine[0];
            partnerCharacter.gameObject.SetActive(false);

            _service = CreateService();
            _service.OnStateChanged += OnState;
            _service.OnError += msg => SetPhase(Phase.Error, "Error: " + msg);

            var a = board.layout.FindFirst('A', new Vector2Int(1, 1));
            var b = board.layout.FindFirst('B', a);
            // Si venimos de otra sala, aparecemos junto a la puerta que lleva de vuelta a ella
            if (DungeonWorld.ArrivedByElevator)
            {
                // Llegada en ascensor: dentro del ascensor y el compañero delante
                DungeonWorld.ArrivedByElevator = false;
                var lift = board.layout.FindFirst('E', new Vector2Int(-1, -1));
                if (lift.x >= 0 && DungeonWorld.SpawnNear(board.layout, lift, out var ea, out var eb, includeSelf: true)) { a = ea; b = eb; }
            }
            else if (DungeonWorld.LastScene != null && DungeonWorld.DoorTo(SceneName, board.layout, DungeonWorld.LastScene, out var back)
                && DungeonWorld.SpawnNear(board.layout, back, out var na, out var nb)) { a = na; b = nb; }
            _teamA = BoardTeam.SpawnCells(board.layout, a, team.Count);
            _teamB = BoardTeam.SpawnCells(board.layout, b, team.Count, _teamA);
            SetPhase(Phase.Connecting, "Conectando…");
            try
            {
                if (_service is ICoopTeamMatchService ts)
                    await ts.JoinTeamAsync(MatchKey, localCharacter.DisplayName, team.Select(t => t?.ToJson()).ToList(), _teamA, _teamB);
                else
                    await _service.JoinAsync(MatchKey, localCharacter.DisplayName, team[0]?.ToJson(), a, b);
            }
            catch (Exception) { /* el servicio ya ha avisado por OnError */ }
        }

        /// <summary>Tablero común a todas las salas del mapa cuando se juega con sala.</summary>
        private string MatchKey => SalaCoopMatchService.HaySala ? SalaCoopMatchService.ClaveTablero : matchId;

        private ICoopMatchService CreateService()
        {
            // Partida de verdad: la sala del lobby, con el otro jugador
            if (SalaCoopMatchService.HaySala) return gameObject.AddComponent<SalaCoopMatchService>();
#if FIREBASE_COOP
            if (useFirebase) return gameObject.AddComponent<FirebaseCoopMatchService>();
#else
            if (useFirebase) Debug.LogWarning("[CoopBoard] useFirebase activo pero falta el símbolo FIREBASE_COOP. Uso modo local.");
#endif
            // Sin sala (Play directo en la escena): en solitario, o con compañero simulado si se pide
            var local = gameObject.AddComponent<LocalCoopMatchService>();
            local.layout = board.layout;
            local.simulatePartner = simulatePartnerWithoutRoom;
            local.partnerAppearanceJson = BoardCharacter.RandomAppearance(database, "Compañero")?.ToJson();
            return local;
        }

        private void OnEnable() => DungeonMap.OnChanged += OnMapChanged;
        private void OnDisable() => DungeonMap.OnChanged -= OnMapChanged;

        /// <summary>Llaves o cofres cambian (también los que abre el compañero): refrescar botones.</summary>
        private void OnMapChanged()
        {
            RefreshContextButton();
            RefreshElevatorButtons();
        }

        private void OnDestroy()
        {
            _service?.LeaveAsync();
            _service?.Dispose();
        }

        // ───────────────────────── Estado remoto ─────────────────────────

        private void OnState(CoopMatchState s)
        {
            string me = _service.LocalPlayerId;
            if (!s.players.TryGetValue(me, out var mine)) return;

            var partner = s.Partner(me);
            if (!_localPlaced)
            {
                var start = mine.slot == 0 ? _teamA : _teamB;
                for (int i = 0; i < _mine.Count; i++)
                {
                    var cell = mine.cells != null && mine.cells.Count == _mine.Count ? mine.cells[i] : start[i];
                    _mine[i].Place(cell, board.layout.FindFirst('R', cell));
                }
                cameraRig.FocusOn(localCharacter.transform.position, 0.6f);
                _localPlaced = true;
            }

            ShowPartner(partner);
            if (roundText) roundText.text = $"Ronda {s.CurrentRound}";

            if (!s.IsFull) { SetPhase(Phase.WaitingPartnerJoin, $"Esperando a un compañero…\nPartida: {s.matchId}"); return; }

            if (s.HasEndedCurrentRound(me))
            {
                SetPhase(Phase.WaitingPartner, $"Esperando a que {partner?.name ?? "tu compañero"} cierre su turno…{_partnerNote}");
                return;
            }

            if (_playingRound != s.CurrentRound)
            {
                _playingRound = s.CurrentRound;
                _teamRolls.Clear();
                string extra = partner != null && partner.lastRoll > 0
                    ? $"\n{partner.name} sacó {string.Join(", ", partner.rolls != null && partner.rolls.Count > 0 ? partner.rolls : new List<int> { partner.lastRoll })}"
                    : "";
                StartRound(_playingRound, extra);
            }
        }

        /// <summary>
        /// Ronda nueva: primero se mueven las criaturas de la sala (en la primera ronda tras entrar solo
        /// se colocan). Si alguna alcanza al equipo, se lucha contra ella en la escena de emboscada.
        /// Hasta que respondan no se puede tirar el dado.
        /// </summary>
        private void StartRound(int round, string extra)
        {
            var creatures = DungeonCreatures.Current;
            if (creatures == null) { ActivateCharacter(0, extra); return; }

            SetPhase(Phase.Moving, "Las criaturas se mueven…");
            creatures.Resolve(round, _mine.Select(c => c.Cell).ToList(), text =>
            {
                if (this == null || _playingRound != round || CurrentPhase != Phase.Moving) return;
                if (string.IsNullOrEmpty(text)) { ActivateCharacter(0, extra); return; }
                SetPhase(Phase.Moving, text);
                StartCoroutine(EnterDoor(DungeonWorld.Ambush));
            });
        }

        /// <summary>Equipo del compañero: solo se ve si está en esta misma sala del mapa.</summary>
        private void ShowPartner(CoopPlayerState partner)
        {
            bool here = partner != null && (string.IsNullOrEmpty(partner.scene) || partner.scene == SceneName);
            _partnerNote = partner != null && !here ? $"\n{partner.name} está en {DungeonWorld.NameOf(partner.scene)}." : "";
            if (!here)
            {
                foreach (var c in _partners) c.gameObject.SetActive(false);
                _partnerPlaced = false;
                return;
            }

            var team = partner.team != null && partner.team.Count > 0 ? partner.team : new List<string> { partner.appearanceJson };
            if (_partners.Count == 0) BoardTeam.Build(_partners, partnerCharacter, team.Count);
            bool changed = _partnerTeam == null || !_partnerTeam.SequenceEqual(team);
            for (int i = 0; i < _partners.Count; i++)
            {
                var c = _partners[i];
                bool used = i < team.Count;
                if (c.gameObject.activeSelf != used) c.gameObject.SetActive(used);
                if (!used) continue;
                if (changed) c.SetAppearance(CharacterAppearance.FromJson(team[i]), partner.name);
                var cell = partner.CellOf(i);
                if (!_partnerPlaced) c.Place(cell, board.layout.FindFirst('R', cell));
                else if (c.Cell != cell) c.MoveTo(cell);
            }
            _partnerTeam = team;
            _partnerPlaced = true;
        }

        /// <summary>Le da el turno al personaje 'index' del equipo.</summary>
        private void ActivateCharacter(int index, string extra = "")
        {
            _active = index;
            localCharacter = _mine[index];
            _roll = 0;
            _turnStart = localCharacter.Cell;
            cameraRig.FocusOn(localCharacter.transform.position);
            string who = _mine.Count > 1 ? $"{localCharacter.DisplayName} ({index + 1}/{_mine.Count}): " : "";
            SetPhase(Phase.ReadyToRoll, who + (OnDoor(localCharacter.Cell)
                ? "¡Estás ante la puerta! Ábrela o tira el dado."
                : "¡Tu turno! Pulsa el dado.") + extra + _partnerNote);
        }

        private bool IsLastCharacter => _active >= _mine.Count - 1;

        // ───────────────────────── Turno local ─────────────────────────

        private void OnDiceRolled(int value)
        {
            if (CurrentPhase != Phase.Rolling) return;
            _roll = value;
            _prev = board.layout.Reachable(localCharacter.Cell, value, exactMovement);
            _targets = new List<Vector2Int>(board.layout.LastTargets);
            if (_targets.Count == 0)
            {
                SetPhase(Phase.ReadyToEnd, $"Has sacado un {value}, pero no puedes moverte. Cierra turno.");
                return;
            }
            board.Highlight(_targets);
            SetPhase(Phase.ChoosingTile, $"Has sacado un {value}. Toca una casilla verde.");
        }

        private void Update()
        {
            if (CurrentPhase == Phase.ReadyToRoll && dice.IsRolling)
            {
                CurrentPhase = Phase.Rolling;   // ha preferido tirar el dado: fuera el botón de la puerta / escaleras
                RefreshContextButton();
            RefreshElevatorButtons();
            }
            if (!cameraRig.TryGetTap(out var screen)) return;
            if (CurrentPhase != Phase.ChoosingTile && CurrentPhase != Phase.ReadyToEnd) return;
            if (!board.ScreenToCell(cameraRig.Cam, screen, out var cell)) return;
            if (!board.IsHighlighted(cell)) return;
            MoveLocalTo(cell);
        }

        private void MoveLocalTo(Vector2Int cell)
        {
            // Si ya se había movido en este turno, puede rectificar desde la casilla inicial
            if (localCharacter.Cell != _turnStart) localCharacter.Place(_turnStart);
            var path = DungeonLayout.BuildPath(_prev, _turnStart, cell);
            board.ClearHighlight();
            SetPhase(Phase.Moving, "Moviendo…");
            localCharacter.MoveAlong(path, () =>
            {
                OnLocalArrived?.Invoke(cell);
                board.Highlight(_targets);
                char ch = board.layout.Get(cell);
                SetPhase(Phase.ReadyToEnd, OnDoor(cell) ? "Has llegado a la puerta. Cierra turno: en tu próximo turno podrás abrirla."
                    : ch == 'L' ? "Estás al pie de las escaleras: puedes subir o cerrar turno."
                    : ch == 'M' ? "Estás en lo alto de las escaleras: puedes bajar o cerrar turno."
                    : ch == 'E' ? "Estás en el ascensor: elige planta o cierra turno."
                    : "Pulsa «Cerrar turno» (o toca otra casilla verde).");
            });
        }

        /// <summary>"Siguiente personaje" o, con el último del equipo, "Cerrar turno".</summary>
        public async void EndTurn()
        {
            if (CurrentPhase != Phase.ReadyToEnd && !(allowStay && CurrentPhase == Phase.ChoosingTile)) return;
            board.ClearHighlight();
            while (_teamRolls.Count <= _active) _teamRolls.Add(0);
            _teamRolls[_active] = _roll;
            if (!IsLastCharacter)
            {
                ActivateCharacter(_active + 1);
                return;
            }

            SetPhase(Phase.WaitingPartner, "Enviando turno…");
            var cells = _mine.Select(c => c.Cell).ToList();
            try
            {
                if (_service is ICoopTeamMatchService ts) await ts.EndTeamTurnAsync(_playingRound, cells, _teamRolls.ToList());
                else await _service.EndTurnAsync(_playingRound, cells[0], _teamRolls.Count > 0 ? _teamRolls[0] : _roll);
                OnLocalTurnEnded?.Invoke(localCharacter.Cell, _roll);
            }
            catch (Exception) { board.Highlight(_targets); SetPhase(Phase.ReadyToEnd, "No se pudo enviar el turno. Reintenta."); }
        }

        private static string SceneName => SceneManager.GetActiveScene().name;

        /// <summary>Escena a la que lleva la puerta de 'cell' (DungeonWorld; si no está enlazada, bossScene).</summary>
        private string DoorTarget(Vector2Int cell)
        {
            if (board.layout.Get(cell) != 'D') return null;
            var t = DungeonWorld.Target(SceneName, board.layout, cell);
            return !string.IsNullOrEmpty(t) ? t : (string.IsNullOrEmpty(bossScene) ? null : bossScene);
        }

        private IEnumerator EnterDoor(string target)
        {
            cameraRig.FocusOn(localCharacter.transform.position, 0.45f);
            yield return new WaitForSeconds(doorTransitionDelay);
            if (Application.CanStreamedLevelBeLoaded(target))
            {
                DungeonWorld.LastScene = SceneName;
                SceneManager.LoadScene(target);
            }
            else
            {
                Debug.LogWarning($"[CoopBoard] La escena '{target}' no está en Build Settings. Lanza Underveil ▸ Coop Board ▸ Crear escena de mazmorra 3D.");
                SetPhase(Phase.ReadyToRoll, $"{DungeonWorld.NameOf(target)} aún no existe. Tira el dado.");
            }
        }

        /// <summary>Muestra un mensaje en la barra superior sin cambiar de fase.</summary>
        public void ShowMessage(string msg) { if (statusText) statusText.text = msg; }

        // ───────────────────────── UI ─────────────────────────

        /// <summary>
        /// Si la escena se generó con un mapa sin puertas ('D'), se reconstruye el tablero con
        /// DungeonLayout.MainMap al arrancar (sin tocar ningún asset) y se avisa para regenerarla.
        /// </summary>
        private void EnsureDoors()
        {
            var expected = DungeonWorld.MapFor(SceneName);
            if (board.layout == null || expected == null) return;
            bool needsLift = expected.Contains("E"), hasLift = board.layout.map.Contains("E");
            if (DungeonLayout.SameSize(board.layout.map, expected) && needsLift == hasLift)
            {
                // Mapa correcto, pero la geometría guardada en la escena puede ser antigua
                bool stale = (board.layout.map.Contains("D") && board.transform.Find("_Built/Props/Door_Boss") == null)
                          || (hasLift && board.transform.Find("_Built/Props/Elevator") == null);
                if (stale) board.Rebuild();
                return;
            }
            Debug.LogWarning($"[CoopBoard] El tablero de {SceneName} no tiene puertas o no es el de esta sala: uso su mapa por defecto. Regenera la escena con Underveil ▸ Coop Board.");
            var l = ScriptableObject.CreateInstance<DungeonLayout>();
            l.map = expected;
            board.layout = l;
            board.Rebuild();
        }

        private bool OnDoor(Vector2Int cell) => DoorTarget(cell) != null;

        /// <summary>Al empezar el turno sobre una puerta 'D' se puede abrir en vez de tirar el dado.</summary>
        public void OpenDoor()
        {
            if (CurrentPhase != Phase.ReadyToRoll || !OnDoor(localCharacter.Cell)) return;
            var target = DoorTarget(localCharacter.Cell);
            board.ClearHighlight();
            SetPhase(Phase.Moving, DungeonWorld.IsBoss(target) ? "Abriendo la puerta… ¡Prepárate para el jefe!"
                                                               : $"Abriendo la puerta hacia {DungeonWorld.NameOf(target)}…");
            StartCoroutine(EnterDoor(target));
        }

        // ───────────────────────── Escaleras ─────────────────────────

        /// <summary>'L' = pie (se puede subir), 'M' = rellano (se puede bajar).</summary>
        private bool CanClimb(out bool up, out Vector2Int stairs, out Vector2Int dest)
        {
            up = false; stairs = dest = default;
            var c = localCharacter.Cell;
            char here = board.layout.Get(c);
            if (here != 'L' && here != 'M') return false;
            foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                if (board.layout.Get(c + d) != 'Z') continue;
                var far = c + d * 2;
                if (board.layout.Get(far) != (here == 'L' ? 'M' : 'L')) continue;
                up = here == 'L'; stairs = c + d; dest = far;
                return true;
            }
            return false;
        }

        private bool StairsAvailable => (CurrentPhase == Phase.ReadyToRoll || CurrentPhase == Phase.ReadyToEnd) && CanClimb(out _, out _, out _);

        /// <summary>Sube o baja por las escaleras. Gasta el turno: después solo queda cerrarlo.</summary>
        public void UseStairs()
        {
            if (!StairsAvailable || !CanClimb(out bool up, out var stairs, out var dest)) return;
            board.ClearHighlight();
            _targets.Clear();
            SetPhase(Phase.Moving, up ? "Subiendo…" : "Bajando…");
            localCharacter.MoveAlong(new List<Vector2Int> { stairs, dest }, () =>
            {
                OnLocalArrived?.Invoke(dest);
                SetPhase(Phase.ReadyToEnd, up ? "Estás en la plataforma. Cierra turno." : "Has bajado. Cierra turno.");
            });
        }

        // ───────────────────────── Ascensor ─────────────────────────

        private bool ElevatorAvailable =>
            (CurrentPhase == Phase.ReadyToRoll || CurrentPhase == Phase.ReadyToEnd)
            && board.layout.Get(localCharacter.Cell) == 'E' && DungeonWorld.FloorOf(SceneName, out _);

        /// <summary>Plantas a las que se puede ir desde aquí (de la más alta a la más baja).</summary>
        private List<(int delta, string scene)> ElevatorDestinations()
        {
            var list = new List<(int delta, string scene)>();
            if (!DungeonWorld.FloorOf(SceneName, out int here)) return list;
            foreach (var f in DungeonWorld.ElevatorFloors)
                if (f.floor != here) list.Add((f.floor - here, f.scene));
            list.Sort((x, y) => y.delta.CompareTo(x.delta));
            return list;
        }

        private int FloorHere => DungeonWorld.FloorOf(SceneName, out int f) ? f : 0;

        public void UseElevator(string scene)
        {
            if (!ElevatorAvailable || string.IsNullOrEmpty(scene)) return;
            DungeonWorld.FloorOf(scene, out int there);
            if (!DungeonMap.CanReachFloor(there)) { ShowMessage(MissingKeysText); return; }   // faltan llaves
            board.ClearHighlight();
            _targets.Clear();
            bool up = there > FloorHere;
            SetPhase(Phase.Moving, up ? "El ascensor sube…" : "El ascensor baja…");
            StartCoroutine(ElevatorRide(scene, up));
        }

        private IEnumerator ElevatorRide(string scene, bool up)
        {
            cameraRig.FocusOn(localCharacter.transform.position, 0.45f);
            var t = localCharacter.transform;
            var start = t.position;
            var lights = board.GetComponentsInChildren<Light>();
            for (float a = 0; a < 1.3f; a += Time.deltaTime)
            {
                float k = a / 1.3f;
                t.position = start + Vector3.up * (up ? 1f : -1f) * k * k * 2.5f;
                foreach (var l in lights) if (l.name == "ElevatorLight") l.intensity = 3f + Mathf.Sin(a * 30f) * 2f + k * 6f;
                yield return null;
            }
            if (Application.CanStreamedLevelBeLoaded(scene))
            {
                DungeonWorld.LastScene = SceneName;
                DungeonWorld.ArrivedByElevator = true;
                SceneManager.LoadScene(scene);
            }
            else
            {
                t.position = start;
                Debug.LogWarning($"[CoopBoard] La escena '{scene}' no está en Build Settings. Lanza Underveil ▸ Coop Board ▸ Regenerar todas las salas.");
                SetPhase(Phase.ReadyToEnd, $"{DungeonWorld.NameOf(scene)} aún no existe. Cierra turno.");
            }
        }

        private void RefreshElevatorButtons()
        {
            bool show = ElevatorAvailable;
            var dest = show ? ElevatorDestinations() : null;
            for (int i = 0; i < _floorButtons.Count; i++)
            {
                bool on = show && i < dest.Count;
                _floorButtons[i].gameObject.SetActive(on);
                if (!on) continue;
                var d = dest[i];
                int n = Mathf.Abs(d.delta);
                int floor = FloorHere + d.delta;
                bool reach = DungeonMap.CanReachFloor(floor);
                _floorButtons[i].interactable = reach;
                _floorTitles[i].text = $"{(d.delta > 0 ? "SUBIR" : "BAJAR")} {n} PLANTA{(n == 1 ? "" : "S")}";
                _floorSubs[i].text = reach ? $"Planta {floor} · {DungeonWorld.NameOf(d.scene)}" : $"Planta {floor} · {MissingKeysText}";
                _floorScenes[i] = d.scene;
            }
        }

        private static string MissingKeysText
        {
            get
            {
                int n = Mathf.Max(0, DungeonMap.KeysNeeded - DungeonMap.Keys);
                return n == 1 ? "Falta 1 llave" : $"Faltan {n} llaves";
            }
        }

        // ───────────────────────── Cofres ─────────────────────────

        private string _chestId;

        /// <summary>Hay un cofre cerrado al lado del personaje que tiene el turno (antes o después de moverse).</summary>
        private bool ChestAvailable =>
            (CurrentPhase == Phase.ReadyToRoll || CurrentPhase == Phase.ReadyToEnd)
            && localCharacter != null && DungeonMap.ChestNear(board.layout, localCharacter.Cell, out _chestId);

        /// <summary>Abrir un cofre no gasta el turno: se puede seguir tirando o cerrar.</summary>
        private void OpenChest()
        {
            if (!ChestAvailable) return;
            if (DungeonMap.HasEnemy(_chestId))
            {
                // Emboscada: se lucha en otra escena, como al cruzar una puerta. Si se gana, el cofre se abre.
                board.ClearHighlight();
                _targets.Clear();
                SetPhase(Phase.Moving, "¡Una emboscada! El cofre escondía enemigos.");
                StartCoroutine(EnterDoor(DungeonMap.StartAmbush(_chestId)));
                return;
            }
            string text = DungeonMap.OpenChest(_chestId);
            if (!string.IsNullOrEmpty(text)) ShowMessage(text);
            RefreshContextButton();
            RefreshElevatorButtons();
        }

        /// <summary>Botón contextual del panel: abrir puerta, abrir cofre, subir o bajar.</summary>
        private void ContextAction()
        {
            if (CurrentPhase == Phase.ReadyToRoll && OnDoor(localCharacter.Cell)) OpenDoor();
            else if (ChestAvailable) OpenChest();
            else UseStairs();
        }

        private void RefreshContextButton()
        {
            if (_contextButton == null) return;
            bool door = CurrentPhase == Phase.ReadyToRoll && OnDoor(localCharacter.Cell);
            bool chest = !door && ChestAvailable;
            bool stairs = !door && !chest && StairsAvailable;
            _contextButton.gameObject.SetActive(door || chest || stairs);
            if (door)
            {
                var t = DoorTarget(localCharacter.Cell);
                _contextTitle.text = "ABRIR PUERTA";
                _contextSub.text = DungeonWorld.IsBoss(t) ? "Entrar a la sala del jefe" : "Ir a " + DungeonWorld.NameOf(t);
            }
            else if (chest)
            {
                _contextTitle.text = "ABRIR COFRE";
                _contextSub.text = $"Llaves: {DungeonMap.Keys}/{DungeonMap.KeysNeeded}";
            }
            else if (stairs)
            {
                CanClimb(out bool up, out _, out _);
                _contextTitle.text = up ? "SUBIR" : "BAJAR";
                _contextSub.text = up ? "Subir a la plataforma" : "Bajar al suelo de la sala";
            }
        }

        // ───────────────────────── Panel de acciones (moderno) ─────────────────────────

        private Button _contextButton;
        private TMP_Text _contextTitle, _contextSub;
        private readonly List<Button> _floorButtons = new List<Button>();
        private readonly List<TMP_Text> _floorTitles = new List<TMP_Text>();
        private readonly List<TMP_Text> _floorSubs = new List<TMP_Text>();
        private readonly List<string> _floorScenes = new List<string>();

        /// <summary>
        /// Sustituye el botón antiguo de "Cerrar turno" por un panel de tarjetas:
        /// ABRIR PUERTA (solo al empezar el turno sobre una puerta) encima de CERRAR TURNO.
        /// </summary>
        private void BuildActionPanel()
        {
            var canvas = endTurnButton != null ? endTurnButton.GetComponentInParent<Canvas>() : FindAnyObjectByType<Canvas>();
            if (canvas == null) return;
            if (endTurnButton != null) endTurnButton.gameObject.SetActive(false);

            var panel = new GameObject("ActionPanel", typeof(RectTransform)).GetComponent<RectTransform>();
            panel.SetParent(canvas.transform, false);
            panel.anchorMin = panel.anchorMax = new Vector2(1, 0);
            panel.pivot = new Vector2(1, 0);
            panel.anchoredPosition = new Vector2(-330, 50);
            panel.sizeDelta = new Vector2(400, 220);

            var neonPurple = board.theme != null ? board.theme.neonPurple : new Color(0.75f, 0.25f, 1f);
            var neonCyan = board.theme != null ? board.theme.neonCyan : new Color(0.2f, 0.85f, 1f);

            var end = UiKit.CardButton(panel, "EndTurn", "Cerrar turno", null, neonCyan, null, out _endTitle, out _);
            UiKit.Offsets((RectTransform)end.transform, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 96));
            endTurnButton = end;

            _contextButton = UiKit.CardButton(panel, "ContextAction", "Abrir puerta", "Entrar", neonPurple, ContextAction, out _contextTitle, out _contextSub, pulse: true);
            UiKit.Offsets((RectTransform)_contextButton.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 112), new Vector2(0, 220));
            _contextButton.gameObject.SetActive(false);

            // Botones de planta del ascensor (apilados encima; solo se ven dentro del ascensor)
            for (int i = 0; i < Mathf.Max(3, DungeonPlanner.Floors - 1); i++)   // un botón por cada otra planta
            {
                int idx = i;
                var fb = UiKit.CardButton(panel, "Floor" + i, "Planta", "-", neonCyan, () => UseElevator(_floorScenes[idx]), out var ft, out var fs);
                UiKit.Offsets((RectTransform)fb.transform, Vector2.zero, new Vector2(1, 0), new Vector2(0, 112 + i * 112), new Vector2(0, 208 + i * 112));
                fb.gameObject.SetActive(false);
                _floorButtons.Add(fb); _floorTitles.Add(ft); _floorSubs.Add(fs); _floorScenes.Add(null);
            }
        }

        private void SetPhase(Phase p, string msg)
        {
            CurrentPhase = p;
            if (statusText) statusText.text = msg;
            dice.Interactable = p == Phase.ReadyToRoll;
            endTurnButton.interactable = p == Phase.ReadyToEnd || (allowStay && p == Phase.ChoosingTile);
            if (_endTitle) _endTitle.text = IsLastCharacter ? "Cerrar turno" : "Siguiente personaje";
            RefreshContextButton();
            RefreshElevatorButtons();
        }
    }
}
