using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BeastInstincts.Salas;
using TMPro;
using Underveil.CharacterCreation;
using Underveil.CoopBoard.Combat;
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
    /// En las salas trampa (RoomTrap), la casilla puede pedir otra tirada al caer en ella o explotar al cerrar el turno, o
    /// hay que tirar también el dado de ruido antes de elegirla.
    /// Los personajes caídos en un combate siguen en el suelo y se saltan su turno hasta que otro, propio o del compañero,
    /// se pone a su lado y los rescata (gasta su turno). Si no queda nadie en pie en la partida, el primero se levanta solo.
    /// Después se espera a que el compañero cierre su turno  →  nueva ronda.
    /// Los dos juegan la misma ronda a la vez sobre la sala de Firestore (SalaCoopMatchService).
    /// Sin sala (al dar Play en la escena) se juega en solitario para probar.
    /// </summary>
    public class CoopBoardTurnManager : MonoBehaviour
    {
        public enum Phase { Connecting, WaitingPartnerJoin, ReadyToRoll, Rolling, ChoosingTile, Moving, TrapCheck, TrapRolling, NoiseCheck, NoiseRolling, ReadyToEnd, WaitingPartner, Error }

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
        // Vida: el último estado recibido, y los rescates propios que aún no ha devuelto la partida
        private CoopPlayerState _meState, _partnerState;
        private bool _gettingUp;
        private TMP_Text _endTitle;

        private async void Start()
        {
            EnsureDoors();   // antes de crear el servicio: el compañero simulado usa este mismo mapa
            PrepareTrap();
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
            if (_trapFloor != null) _trapFloor.Refresh();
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

            if (_trapFloor != null) _trapFloor.Show(s.CurrentRound);
            if (_sleeper != null) _sleeper.Show(s.CurrentRound);
            _meState = mine;
            _partnerState = partner;
            ShowPartner(partner);
            ShowHealth();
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
            // Rescatado (por el compañero) con mi equipo entero en el suelo: ya puede jugar en esta ronda
            else if (_teamDown && CurrentPhase == Phase.ReadyToEnd && NextStanding(0) >= 0) ActivateCharacter(0);
        }

        // ───────────────────────── Vida y rescates ─────────────────────────

        private bool _teamDown;   // esta ronda empezó con todo mi equipo en el suelo

        /// <summary>Barras de vida y caídos de los dos equipos, según la partida.</summary>
        private void ShowHealth()
        {
            ShowHealth(_mine, _meState);
            if (_partnerPlaced) ShowHealth(_partners, _partnerState);
        }

        private static void ShowHealth(List<BoardCharacter> team, CoopPlayerState p)
        {
            for (int i = 0; i < team.Count; i++)
            {
                if (!team[i].gameObject.activeSelf) continue;
                int max = MaxHp(p, i), hp = TeamHealth.Of(p.hps, i, max);
                team[i].SetBars(hp, max);
                team[i].SetFallen(hp <= 0, true);
            }
        }

        private static List<string> TeamOf(CoopPlayerState p) =>
            p.team != null && p.team.Count > 0 ? p.team : new List<string> { p.appearanceJson };

        private static int MaxHp(CoopPlayerState p, int index)
        {
            var team = TeamOf(p);
            return BoardTeam.StatsOf(index < team.Count ? BoardTeam.FromJson(team[index]) : null, false).vida;
        }

        /// <summary>Primer personaje propio en pie desde 'from' (-1 si no hay).</summary>
        private int NextStanding(int from)
        {
            for (int i = from; i < _mine.Count; i++) if (!_mine[i].Fallen) return i;
            return -1;
        }

        /// <summary>¿Le queda al compañero alguien en pie, esté en la sala que esté?</summary>
        private bool PartnerStanding()
        {
            if (_partnerState == null) return false;
            int n = TeamOf(_partnerState).Count;
            for (int i = 0; i < n; i++) if (TeamHealth.Of(_partnerState.hps, i, 1) > 0) return true;
            return false;
        }

        /// <summary>Mi equipo entero está en el suelo: esperar a que lo rescaten o, si no queda nadie, levantarse solo.</summary>
        private void TeamDown(string extra)
        {
            _teamDown = true;
            _active = _mine.Count - 1;
            localCharacter = _mine[_active];
            cameraRig.FocusOn(localCharacter.transform.position);
            if (PartnerStanding())
            {
                SetPhase(Phase.ReadyToEnd, $"Tu equipo está en el suelo. {_partnerState.name} tiene que venir a rescataros. Cierra turno.{extra}{_partnerNote}");
                return;
            }
            SetPhase(Phase.Moving, "No queda nadie en pie…");
            GetUpAlone(extra);
        }

        private async void GetUpAlone(string extra)
        {
            if (_gettingUp) return;
            _gettingUp = true;
            await SaveHealth(_meState.id, 0, CombatRules.RescueHp(MaxHp(_meState, 0)));
            _gettingUp = false;
            if (this == null) return;
            ApplyHealth(_meState, _mine, 0, CombatRules.RescueHp(MaxHp(_meState, 0)));
            ActivateCharacter(0, $"\n{_mine[0].DisplayName} consigue levantarse. Ponlo junto a los demás para rescatarlos." + extra);
        }

        private System.Threading.Tasks.Task SaveHealth(string playerId, int index, int hp) =>
            SaveHealth(playerId, new Dictionary<int, int> { [index] = hp });

        private System.Threading.Tasks.Task SaveHealth(string playerId, Dictionary<int, int> hps) =>
            _service is ICoopTeamMatchService ts ? ts.SaveHealthAsync(playerId, hps) : System.Threading.Tasks.Task.CompletedTask;

        /// <summary>Se ve al momento, sin esperar a que la partida lo devuelva.</summary>
        private static void ApplyHealth(CoopPlayerState p, List<BoardCharacter> team, int index, int hp)
        {
            TeamHealth.Apply(p.hps, new Dictionary<int, int> { [index] = hp });
            ShowHealth(team, p);
        }

        /// <summary>Caído (propio o del compañero) en la misma casilla o en una contigua, también en diagonal.</summary>
        private bool FallenNear(out CoopPlayerState owner, out int index)
        {
            owner = null; index = -1;
            if (CurrentPhase != Phase.ReadyToRoll && CurrentPhase != Phase.ReadyToEnd) return false;
            if (localCharacter == null || localCharacter.Fallen) return false;
            foreach (var (team, p) in new[] { (_mine, _meState), (_partners, _partnerPlaced ? _partnerState : null) })
            {
                if (p == null) continue;
                for (int i = 0; i < team.Count; i++)
                {
                    if (!team[i].Fallen || !team[i].gameObject.activeSelf) continue;
                    var d = team[i].Cell - localCharacter.Cell;
                    if (Mathf.Abs(d.x) > 1 || Mathf.Abs(d.y) > 1 || board.layout.LevelOf(team[i].Cell) != board.layout.LevelOf(localCharacter.Cell)) continue;
                    owner = p; index = i;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Levanta al caído de al lado. Gasta el turno del personaje: después solo queda cerrarlo.</summary>
        private void Rescue()
        {
            if (!FallenNear(out var owner, out int index)) return;
            var team = owner == _meState ? _mine : _partners;
            int hp = CombatRules.RescueHp(MaxHp(owner, index));
            board.ClearHighlight();
            _targets.Clear();
            ApplyHealth(owner, team, index, hp);
            _ = SaveHealth(owner.id, index, hp);
            SetPhase(Phase.ReadyToEnd, $"{localCharacter.DisplayName} rescata a {team[index].DisplayName}, que se levanta con {hp} PV.");
        }

        /// <summary>
        /// Ronda nueva: primero se mueven las criaturas de la sala (en la primera ronda tras entrar solo
        /// se colocan). Si alguna alcanza al equipo, se lucha contra ella en la escena de emboscada.
        /// Hasta que respondan no se puede tirar el dado.
        /// </summary>
        private void StartRound(int round, string extra)
        {
            if (_trap != null && !_trapEntered)
            {
                _trapEntered = true;
                extra = "\n" + _trap.Hint;
                _trap.Enter(round, _mine.Select(c => c.Cell));
                _trapFloor.Refresh();
            }
            if (_trap != null && _trap.Strikes(round, _service.LocalPlayerId)) { WakeSleeper(round, extra); return; }
            var creatures = DungeonCreatures.Current;
            if (creatures == null || _trap != null) { ActivateCharacter(0, extra); return; }

            SetPhase(Phase.Moving, "Las criaturas se mueven…");
            creatures.Resolve(round, _mine.Where(c => !c.Fallen).Select(c => c.Cell).ToList(), text =>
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

            var team = TeamOf(partner);
            if (_partners.Count == 0) BoardTeam.Build(_partners, partnerCharacter, team.Count);
            bool changed = _partnerTeam == null || !_partnerTeam.SequenceEqual(team);
            for (int i = 0; i < _partners.Count; i++)
            {
                var c = _partners[i];
                bool used = i < team.Count;
                if (c.gameObject.activeSelf != used) c.gameObject.SetActive(used);
                if (!used) continue;
                if (changed) c.SetAppearance(BoardTeam.FromJson(team[i]), partner.name);
                var cell = partner.CellOf(i);
                if (!_partnerPlaced) c.Place(cell, board.layout.FindFirst('R', cell));
                else if (c.Cell != cell)
                {
                    if (c.Fallen) c.Place(cell);   // ha caído en una trampa al llegar: no se arrastra por el suelo
                    else c.MoveTo(cell);
                }
            }
            _partnerTeam = team;
            _partnerPlaced = true;
        }

        /// <summary>Le da el turno al personaje 'index' del equipo.</summary>
        private void ActivateCharacter(int index, string extra = "")
        {
            index = NextStanding(index);   // los caídos no juegan
            if (index < 0) { TeamDown(extra); return; }
            _teamDown = false;
            _active = index;
            localCharacter = _mine[index];
            _roll = 0;
            _steps = _noiseDie = 0;
            ShowSteps(null);
            _turnStart = localCharacter.Cell;
            cameraRig.FocusOn(localCharacter.transform.position);
            string who = _mine.Count > 1 ? $"{localCharacter.DisplayName} ({index + 1}/{_mine.Count}): " : "";
            SetPhase(Phase.ReadyToRoll, who + (SealedHere(localCharacter.Cell) != null
                ? "La puerta está sellada. Resuelve su minijuego o tira el dado."
                : OnDoor(localCharacter.Cell)
                ? "¡Estás ante la puerta! Ábrela o tira el dado."
                : "¡Tu turno! Pulsa el dado.") + extra + _partnerNote);
        }

        private bool IsLastCharacter => NextStanding(_active + 1) < 0;

        // ───────────────────────── Turno local ─────────────────────────

        private void OnDiceRolled(int value)
        {
            if (CurrentPhase == Phase.TrapRolling) { ResolveTrapRoll(value); return; }
            if (CurrentPhase == Phase.NoiseRolling) { ResolveNoiseRoll(value); return; }
            if (CurrentPhase != Phase.Rolling) return;
            _roll = value;
            _prev = board.layout.Reachable(localCharacter.Cell, value, exactMovement);
            _targets = new List<Vector2Int>(board.layout.LastTargets);
            if (_targets.Count == 0)
            {
                SetPhase(Phase.ReadyToEnd, $"Has sacado un {value}, pero no puedes moverte. Cierra turno.");
                return;
            }
            if (_trap != null && _trap.NoiseDie)
            {
                SetPhase(Phase.NoiseCheck, $"Puedes avanzar hasta {value}. Ahora tira el dado de ruido: cuanto más alto, más suena cada casilla.");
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
            if (CurrentPhase == Phase.TrapCheck && dice.IsRolling)
            {
                CurrentPhase = Phase.TrapRolling;   // ya no se puede cambiar de casilla
                board.ClearHighlight();
                _targets.Clear();
            }
            if (CurrentPhase == Phase.NoiseCheck && dice.IsRolling) CurrentPhase = Phase.NoiseRolling;
            if (!cameraRig.TryGetTap(out var screen)) return;
            if (CurrentPhase != Phase.ChoosingTile && CurrentPhase != Phase.TrapCheck && CurrentPhase != Phase.ReadyToEnd) return;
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
                _steps = path.Count;
                OnLocalArrived?.Invoke(cell);
                board.Highlight(_targets);
                int toBeat = _trap != null ? _trap.ToBeat(cell) : 0;
                if (toBeat > 0)
                {
                    SetPhase(Phase.TrapCheck, $"Has caído en un {toBeat}. Tira el dado y saca más, o perderás {_trap.Damage(MaxHp(_meState, _active))} PV.");
                    return;
                }
                if (_trap != null && _trap.LandingReveals && board.layout.Get(cell) != 'D') { LandHidden(cell); return; }
                char ch = board.layout.Get(cell);
                SetPhase(Phase.ReadyToEnd, SealedHere(cell) != null ? "La puerta está sellada. Resuelve su minijuego o cierra turno."
                    : OnDoor(cell) ? "Has llegado a la puerta. Cierra turno: en tu próximo turno podrás abrirla."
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
                _trap?.CharacterDone(_steps, _noiseDie);
                ActivateCharacter(_active + 1);
                return;
            }

            if (_trap != null && _blastRound != _playingRound)
            {
                _blastRound = _playingRound;   // si falla el envío y se reintenta, no vuelve a explotar ni a sonar
                _trap.CharacterDone(_steps, _noiseDie);
                _trap.TeamDone(_playingRound, _service.LocalPlayerId);
                ShowSteps(null);
                if (_trap.ChestNoise > 0) _targets.Clear();   // el ruido ya está hecho: no se puede rectificar
                await Blast(_playingRound);
                if (this == null) return;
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

        // ───────────────────────── Salas trampa ─────────────────────────

        private RoomTrap _trap;          // null si la sala no tiene trampa
        private TrapFloor _trapFloor;
        private bool _trapEntered;
        private int _blastRound = -1;    // última ronda en la que ya han explotado las casillas
        private int _steps;              // casillas que ha andado en este turno el personaje activo
        private int _noiseDie;           // su dado de ruido (0 = no lo ha tirado)
        private TrapSleeper _sleeper;

        private void PrepareTrap()
        {
            var room = DungeonMap.Plan.Find(SceneName);
            _trap = room == null ? null : RoomTrap.Create(room.trap, DungeonMap.Plan.seed, SceneName, board.layout, DungeonMap.Traps);
            if (_trap == null) return;
            _trapFloor = board.gameObject.AddComponent<TrapFloor>();
            _trapFloor.Init(board, _trap);
            if (_trap is SleeperTrap)
            {
                _sleeper = board.gameObject.AddComponent<TrapSleeper>();
                _sleeper.Init(board, _trap);
            }
        }

        /// <summary>Le dice a la trampa a cuántos pasos está cada casilla que se puede elegir (null = ya no se elige).</summary>
        private void ShowSteps(List<Vector2Int> targets)
        {
            if (_trap == null) return;
            _trap.Choosing(targets?.ToDictionary(c => c, c => DungeonLayout.BuildPath(_prev, localCharacter.Cell, c).Count), _noiseDie);
            _trapFloor.Refresh();
        }

        /// <summary>Con el dado de ruido tirado ya se ve cuánto sonaría ir a cada casilla.</summary>
        private void ResolveNoiseRoll(int value)
        {
            _noiseDie = value;
            int noise = _trap.StepNoise(value);
            board.Highlight(_targets);
            ShowSteps(_targets);
            SetPhase(Phase.ChoosingTile, $"Dado de ruido: {value}. " + (noise == 0 ? "Puedes avanzar sin hacer ruido."
                : $"Cada casilla suma {noise} de ruido. Elige una o cierra turno sin moverte."));
        }

        /// <summary>La barra de ruido se ha llenado: la criatura golpea a todo el equipo, vuelve a dormirse y empieza la ronda.</summary>
        private async void WakeSleeper(int round, string extra)
        {
            SetPhase(Phase.Moving, _trap.StruckText);
            _sleeper.Wake();
            cameraRig.FocusOn(_sleeper.Position);
            await System.Threading.Tasks.Task.Delay(1100);
            if (this == null) return;
            var hit = new List<int>();
            for (int i = 0; i < _mine.Count; i++) if (!_mine[i].Fallen) hit.Add(i);
            if (hit.Count > 0)
            {
                _trapFloor.Explode(hit.Select(i => _mine[i].Cell).ToList());
                ShowMessage(_trap.StruckText + " " + Hurt(hit));
            }
            await System.Threading.Tasks.Task.Delay(2400);
            if (this == null || _playingRound != round || CurrentPhase != Phase.Moving) return;
            ActivateCharacter(0, "\nLa criatura vuelve a dormirse." + extra);
        }

        /// <summary>Tirada para superar el número de la casilla en la que se ha caído.</summary>
        private void ResolveTrapRoll(int value)
        {
            int toBeat = _trap.ToBeat(localCharacter.Cell);
            if (value > toBeat)
            {
                SetPhase(Phase.ReadyToEnd, $"Has sacado un {value} y superas el {toBeat}. Cierra turno.");
                return;
            }
            string text = Hurt(new List<int> { _active });
            SetPhase(Phase.ReadyToEnd, $"Has sacado un {value} y no superas el {toBeat}. {text}");
        }

        /// <summary>Se descubre la casilla en la que se ha caído. Ya no se puede elegir otra.</summary>
        private void LandHidden(Vector2Int cell)
        {
            board.ClearHighlight();
            _targets.Clear();
            bool mine = _trap.Spring(cell);
            _trapFloor.Refresh();
            if (mine) _trapFloor.Explode(new[] { cell });
            SetPhase(Phase.ReadyToEnd, mine ? "¡Había una mina! " + Hurt(new List<int> { _active })
                : "No salta ninguna mina. El número dice cuántas hay alrededor. Cierra turno.");
        }

        /// <summary>Las casillas de esta ronda hacen daño: hieren a los personajes propios que estén en ellas.</summary>
        private async System.Threading.Tasks.Task Blast(int round)
        {
            var cells = _trap.Struck(round);
            if (cells.Count == 0) return;
            board.ClearHighlight();
            _targets.Clear();
            SetPhase(Phase.WaitingPartner, _trap.StruckText);
            _trapFloor.Explode(cells);
            await System.Threading.Tasks.Task.Delay(700);
            if (this == null) return;
            var hit = new List<int>();
            for (int i = 0; i < _mine.Count; i++)
                if (!_mine[i].Fallen && cells.Contains(_mine[i].Cell)) hit.Add(i);
            ShowMessage(_trap.StruckText + " " + (hit.Count > 0 ? Hurt(hit) : "Tu equipo se libra."));
            await System.Threading.Tasks.Task.Delay(hit.Count > 0 ? 1800 : 900);
        }

        /// <summary>La trampa quita vida a estos personajes propios. Con 0 PV caen al suelo, como en un combate. Devuelve el texto.</summary>
        private string Hurt(List<int> team)
        {
            var hps = new Dictionary<int, int>();
            var text = new List<string>();
            foreach (int i in team)
            {
                int max = MaxHp(_meState, i), damage = _trap.Damage(max);
                int hp = Mathf.Max(0, TeamHealth.Of(_meState.hps, i, max) - damage);
                hps[i] = hp;
                text.Add($"{_mine[i].DisplayName} pierde {damage} PV{(hp == 0 ? " y cae al suelo" : "")}.");
            }
            foreach (var kv in hps) ApplyHealth(_meState, _mine, kv.Key, kv.Value);
            _ = SaveHealth(_meState.id, hps);
            return string.Join(" ", text);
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
            _trap?.TeamDone(_playingRound, _service.LocalPlayerId);   // lo que ya ha sonado esta ronda cuenta para el compañero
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
            if (SealedHere(localCharacter.Cell) != null) return;
            var target = DoorTarget(localCharacter.Cell);
            board.ClearHighlight();
            SetPhase(Phase.Moving, DungeonWorld.IsBoss(target) ? "Abriendo la puerta… ¡Prepárate para el jefe!"
                                                               : $"Abriendo la puerta hacia {DungeonWorld.NameOf(target)}…");
            StartCoroutine(EnterDoor(target));
        }

        // ───────────────────────── Puertas selladas ─────────────────────────

        private SealedDoor SealedHere(Vector2Int cell) => DungeonMap.SealedAt(SceneName, board.layout, cell);

        /// <summary>El personaje que tiene el turno está ante una puerta sellada (antes o después de moverse).</summary>
        private bool PuzzleAvailable =>
            (CurrentPhase == Phase.ReadyToRoll || CurrentPhase == Phase.ReadyToEnd)
            && localCharacter != null && !localCharacter.Fallen && SealedHere(localCharacter.Cell) != null;

        /// <summary>Intentar el minijuego no gasta el turno, se resuelva o no.</summary>
        private void OpenPuzzle()
        {
            if (!PuzzleAvailable) return;
            DoorPuzzleWindow.Open(SealedHere(localCharacter.Cell), cameraRig, result =>
            {
                if (this == null || result == null) return;
                ShowMessage(result + (CurrentPhase == Phase.ReadyToRoll ? " Ábrela o tira el dado."
                                    : CurrentPhase == Phase.ReadyToEnd ? " Cierra turno: en tu próximo turno podrás abrirla." : ""));
            });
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

        private bool StairsAvailable => !localCharacter.Fallen && (CurrentPhase == Phase.ReadyToRoll || CurrentPhase == Phase.ReadyToEnd) && CanClimb(out _, out _, out _);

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
            && !localCharacter.Fallen && board.layout.Get(localCharacter.Cell) == 'E' && DungeonWorld.FloorOf(SceneName, out _);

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
            && localCharacter != null && !localCharacter.Fallen && DungeonMap.ChestNear(board.layout, localCharacter.Cell, out _chestId);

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
            _trap?.ChestOpened(_playingRound, _chestId);
            if (!string.IsNullOrEmpty(text)) ShowMessage(text);
            RefreshContextButton();
            RefreshElevatorButtons();
        }

        /// <summary>Botón contextual del panel: resolver el minijuego de la puerta, abrirla, rescatar, abrir cofre, subir o bajar.</summary>
        private void ContextAction()
        {
            if (PuzzleAvailable) OpenPuzzle();
            else if (CurrentPhase == Phase.ReadyToRoll && OnDoor(localCharacter.Cell)) OpenDoor();
            else if (FallenNear(out _, out _)) Rescue();
            else if (ChestAvailable) OpenChest();
            else UseStairs();
        }

        private void RefreshContextButton()
        {
            if (_contextButton == null) return;
            bool puzzle = PuzzleAvailable;
            bool door = !puzzle && CurrentPhase == Phase.ReadyToRoll && OnDoor(localCharacter.Cell);
            bool rescue = !puzzle && !door && FallenNear(out _, out _);
            bool chest = !puzzle && !door && !rescue && ChestAvailable;
            bool stairs = !puzzle && !door && !rescue && !chest && StairsAvailable;
            _contextButton.gameObject.SetActive(puzzle || door || rescue || chest || stairs);
            if (puzzle)
            {
                _contextTitle.text = "DESBLOQUEAR";
                _contextSub.text = "Puerta sellada: resuelve el minijuego";
            }
            else if (door)
            {
                var t = DoorTarget(localCharacter.Cell);
                _contextTitle.text = "ABRIR PUERTA";
                _contextSub.text = DungeonWorld.IsBoss(t) ? (BossRules.IsFinal(t) ? $"Jefe final · {BossRules.MaxPerPlayerInFinal} por jugador" : $"Jefe · caben {BossRules.MaxInRoom} personajes") : "Ir a " + DungeonWorld.NameOf(t);
            }
            else if (rescue)
            {
                FallenNear(out var owner, out int i);
                _contextTitle.text = "RESCATAR";
                _contextSub.text = $"Levantar a {(owner == _meState ? _mine : _partners)[i].DisplayName}";
            }
            else if (chest)
            {
                _contextTitle.text = "ABRIR COFRE";
                _contextSub.text = $"Llaves: {DungeonMap.Keys}/{DungeonMap.KeysNeeded}" + (_trap != null && _trap.ChestNoise > 0 ? $" · Ruido +{_trap.ChestNoise}" : "");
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
            dice.Interactable = p == Phase.ReadyToRoll || p == Phase.TrapCheck || p == Phase.NoiseCheck;
            endTurnButton.interactable = p == Phase.ReadyToEnd || (allowStay && p == Phase.ChoosingTile);
            if (_endTitle) _endTitle.text = IsLastCharacter ? "Cerrar turno" : "Siguiente personaje";
            RefreshContextButton();
            RefreshElevatorButtons();
        }
    }
}
