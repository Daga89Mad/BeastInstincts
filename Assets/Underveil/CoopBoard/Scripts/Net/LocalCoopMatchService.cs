using System;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Backend sin red para probar el tablero en el editor, sin sala.
    /// Con simulatePartner simula un compañero que tarda unos segundos en tirar, moverse y
    /// cerrar su turno; sin él se juega en solitario.
    /// </summary>
    public class LocalCoopMatchService : MonoBehaviour, ICoopTeamMatchService
    {
        [Tooltip("Simula un compañero. Desactivado: partida en solitario (1 jugador).")]
        public bool simulatePartner = true;
        public DungeonLayout layout;
        public Vector2 partnerThinkSeconds = new Vector2(2.5f, 6f);
        public bool partnerJoinsLate = true;
        [Tooltip("Apariencia del compañero simulado (JSON de CharacterAppearance).")]
        public string partnerAppearanceJson;
        [Tooltip("Si se asigna, genera la tirada del compañero simulado (p. ej. acción + dados en la sala del jefe).")]
        public Func<int> partnerRollProvider;
        [Tooltip("Si se asigna, el compañero simulado solo juega cuando devuelve true (p. ej. mientras se reproduce el combate).")]
        public Func<bool> partnerCanPlay;

        public string LocalPlayerId => "local";
        public bool AllowLateJoin { get; set; } = true;
        public System.Collections.Generic.IList<int> Fighters { get; set; }
        public int MaxFighters { get; set; }
        public JoinRejection Rejection => JoinRejection.None;   // siempre se entra el primero

        public Task<FightPreview> PreviewFightAsync(string matchId) => Task.FromResult(new FightPreview { myHps = TeamHealth.All });

        public Task SaveSharedAsync(string json)
        {
            if (_state != null) _state.sharedJson = json;   // no hace falta avisar: es lo que ya tiene quien lo guarda
            return Task.CompletedTask;
        }

        public Task SaveHealthAsync(string playerId, System.Collections.Generic.IReadOnlyDictionary<int, int> hps)
        {
            if (playerId == LocalPlayerId) TeamHealth.Set(hps);
            if (_state != null && _state.players.TryGetValue(playerId, out var p))
            {
                TeamHealth.Apply(p.hps, hps);
                Publish();
            }
            return Task.CompletedTask;
        }
        public event Action<CoopMatchState> OnStateChanged;
        public event Action<string> OnError;

        private CoopMatchState _state;
        private const string PartnerId = "bot_partner";

        public Task JoinAsync(string matchId, string playerName, string appearanceJson, Vector2Int startA, Vector2Int startB)
        {
            _state = new CoopMatchState { matchId = matchId, requiredPlayers = simulatePartner ? 2 : 1 };
            _state.players[LocalPlayerId] = new CoopPlayerState
            { id = LocalPlayerId, name = playerName, slot = 0, x = startA.x, y = startA.y, appearanceJson = appearanceJson, hps = TeamHealth.All,
              scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name };
            Publish();
            if (simulatePartner) StartCoroutine(PartnerJoin(startB));
            return Task.CompletedTask;
        }

        public async Task JoinTeamAsync(string matchId, string playerName, System.Collections.Generic.IList<string> teamJson,
                                        System.Collections.Generic.IList<Vector2Int> teamA, System.Collections.Generic.IList<Vector2Int> teamB)
        {
            var a = teamA != null && teamA.Count > 0 ? teamA[0] : Vector2Int.zero;
            var b = teamB != null && teamB.Count > 0 ? teamB[0] : a;
            string first = teamJson != null && teamJson.Count > 0 ? teamJson[0] : null;
            await JoinAsync(matchId, playerName, first, a, b);
            var me = _state.players[LocalPlayerId];
            me.team = teamJson != null ? teamJson.ToList() : new System.Collections.Generic.List<string>();
            me.fighters = Fighters != null ? Fighters.ToList() : new System.Collections.Generic.List<int>();
            me.cells = teamA != null ? teamA.ToList() : new System.Collections.Generic.List<Vector2Int>();
            Publish();
        }

        public Task EndTeamTurnAsync(int round, System.Collections.Generic.IList<Vector2Int> cells, System.Collections.Generic.IList<int> rolls)
        {
            var me = _state.players[LocalPlayerId];
            me.cells = cells.ToList();
            me.rolls = rolls.ToList();
            return EndTurnAsync(round, cells.Count > 0 ? cells[0] : me.Cell, rolls.Count > 0 ? rolls[0] : 0);
        }

        private IEnumerator PartnerJoin(Vector2Int startB)
        {
            if (partnerJoinsLate) yield return new WaitForSeconds(1.5f);
            // El compañero simulado lleva un personaje: si la sala del jefe está completa, no entra
            var mine = _state.players[LocalPlayerId];
            int inside = mine.fighters.Count > 0 ? mine.fighters.Count : Mathf.Max(1, mine.team.Count);
            if (MaxFighters > 0 && inside >= MaxFighters) yield break;
            // Si llega con la partida empezada, se une en la ronda siguiente a la última que cerramos
            int done = _state.players[LocalPlayerId].lastEndedRound;
            _state.players[PartnerId] = new CoopPlayerState
            { id = PartnerId, name = "Compañero", slot = 1, x = startB.x, y = startB.y, appearanceJson = partnerAppearanceJson,
              lastEndedRound = done, fromRound = done + 1 };
            Publish();
            StartCoroutine(PartnerTurn());
        }

        public Task EndTurnAsync(int round, Vector2Int position, int roll)
        {
            var me = _state.players[LocalPlayerId];
            me.x = position.x; me.y = position.y;
            me.lastRoll = roll;
            me.lastEndedRound = round;
            Publish();
            return Task.CompletedTask;
        }

        // El compañero juega su ronda cuando le toca (rondas simultáneas)
        private IEnumerator PartnerTurn()
        {
            while (_state != null)
            {
                var p = _state.players[PartnerId];
                if (p.lastEndedRound < _state.CurrentRound && (partnerCanPlay == null || partnerCanPlay()))
                {
                    yield return new WaitForSeconds(UnityEngine.Random.Range(partnerThinkSeconds.x, partnerThinkSeconds.y));
                    int roll = partnerRollProvider != null ? partnerRollProvider() : UnityEngine.Random.Range(1, 7);
                    if (layout != null)
                    {
                        layout.Reachable(p.Cell, roll, false);
                        var targets = layout.LastTargets.ToList();
                        if (targets.Count > 0)
                        {
                            var t = targets[UnityEngine.Random.Range(0, targets.Count)];
                            p.x = t.x; p.y = t.y;
                        }
                    }
                    p.lastRoll = roll;
                    p.lastEndedRound = _state.CurrentRound;
                    Publish();
                }
                yield return new WaitForSeconds(0.5f);
            }
        }

        public Task LeaveAsync()
        {
            StopAllCoroutines();
            _state = null;
            return Task.CompletedTask;
        }

        private void Publish() => OnStateChanged?.Invoke(_state.Clone());

        public void Dispose() => StopAllCoroutines();
    }
}
