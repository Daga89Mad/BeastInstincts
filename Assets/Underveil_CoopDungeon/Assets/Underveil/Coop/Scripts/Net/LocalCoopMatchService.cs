using System;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Underveil.Coop
{
    /// <summary>
    /// Backend sin red para probar la demo antes de tener el proyecto de Firebase.
    /// Simula un compañero que tarda unos segundos en tirar, moverse y cerrar su turno.
    /// </summary>
    public class LocalCoopMatchService : MonoBehaviour, ICoopMatchService
    {
        public DungeonLayout layout;
        public Vector2 partnerThinkSeconds = new Vector2(2.5f, 6f);
        public bool partnerJoinsLate = true;

        public string LocalPlayerId => "local";
        public event Action<CoopMatchState> OnStateChanged;
        public event Action<string> OnError;

        private CoopMatchState _state;
        private const string PartnerId = "bot_partner";

        public Task JoinAsync(string matchId, string playerName, Vector2Int startA, Vector2Int startB)
        {
            _state = new CoopMatchState { matchId = matchId };
            _state.players[LocalPlayerId] = new CoopPlayerState
            { id = LocalPlayerId, name = playerName, slot = 0, x = startA.x, y = startA.y };
            Publish();
            StartCoroutine(PartnerJoin(startB));
            return Task.CompletedTask;
        }

        private IEnumerator PartnerJoin(Vector2Int startB)
        {
            if (partnerJoinsLate) yield return new WaitForSeconds(1.5f);
            _state.players[PartnerId] = new CoopPlayerState
            { id = PartnerId, name = "Compañero", slot = 1, x = startB.x, y = startB.y };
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
                if (p.lastEndedRound < _state.CurrentRound)
                {
                    yield return new WaitForSeconds(UnityEngine.Random.Range(partnerThinkSeconds.x, partnerThinkSeconds.y));
                    int roll = UnityEngine.Random.Range(1, 7);
                    if (layout != null)
                    {
                        layout.Reachable(p.Cell, roll, false, out _);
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
