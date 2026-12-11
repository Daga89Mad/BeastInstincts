#if FIREBASE_COOP
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Extensions;
using Firebase.Firestore;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Turnos asíncronos cooperativos sobre Firestore (sin Photon).
    ///
    /// Documento: coopMatches/{matchId}
    /// {
    ///   requiredPlayers: 2,
    ///   createdAt: timestamp,
    ///   players: {
    ///     "{uid}": { name, appearance, slot, x, y, lastEndedRound, lastRoll, updatedAt }
    ///   }
    /// }
    ///
    /// Cada jugador solo escribe su propio campo players.{uid}, así que los dos pueden
    /// cerrar turno a la vez sin pisarse. La ronda se deduce del estado (ver CoopMatchState).
    /// Solo el alta en la partida usa transacción, para asignar el hueco A/B sin choques.
    ///
    /// Para activarlo: importa FirebaseAuth y FirebaseFirestore del SDK de Unity y añade
    /// FIREBASE_COOP en Project Settings ▸ Player ▸ Scripting Define Symbols.
    /// </summary>
    public class FirebaseCoopMatchService : MonoBehaviour, ICoopMatchService
    {
        public string collection = "coopMatches";
        public int requiredPlayers = 2;

        public string LocalPlayerId { get; private set; }
        public event Action<CoopMatchState> OnStateChanged;
        public event Action<string> OnError;

        private FirebaseFirestore _db;
        private DocumentReference _doc;
        private ListenerRegistration _listener;

        public async Task JoinAsync(string matchId, string playerName, string appearanceJson, Vector2Int startA, Vector2Int startB)
        {
            try
            {
                var dep = await FirebaseApp.CheckAndFixDependenciesAsync();
                if (dep != DependencyStatus.Available) throw new Exception("Firebase no disponible: " + dep);

                var auth = FirebaseAuth.DefaultInstance;
                if (auth.CurrentUser == null) await auth.SignInAnonymouslyAsync();
                LocalPlayerId = auth.CurrentUser.UserId;

                _db = FirebaseFirestore.DefaultInstance;
                _doc = _db.Collection(collection).Document(matchId);

                string uid = LocalPlayerId;
                await _db.RunTransactionAsync(async tx =>
                {
                    var snap = await tx.GetSnapshotAsync(_doc);
                    var players = new Dictionary<string, object>();
                    if (snap.Exists && snap.TryGetValue("players", out Dictionary<string, object> existing))
                        players = existing;

                    if (players.ContainsKey(uid))                          // reconexión: solo refrescamos la apariencia
                    {
                        tx.Update(_doc, new Dictionary<FieldPath, object> { { new FieldPath("players", uid, "appearance"), appearanceJson ?? "" } });
                        return true;
                    }
                    if (players.Count >= requiredPlayers) throw new Exception("La partida está llena.");

                    // Hueco libre: 0 (A) o 1 (B)
                    int slot = 0;
                    foreach (var o in players.Values)
                        if (o is Dictionary<string, object> pd && pd.TryGetValue("slot", out var s) && Convert.ToInt32(s) == 0) slot = 1;
                    var start = slot == 0 ? startA : startB;

                    // La ronda en la que entra = la ronda actual del compañero, para no bloquearle
                    int lastEnded = 0;
                    foreach (var o in players.Values)
                        if (o is Dictionary<string, object> pd && pd.TryGetValue("lastEndedRound", out var r))
                            lastEnded = Math.Max(0, Convert.ToInt32(r) - 1);

                    var me = new Dictionary<string, object>
                    {
                        { "name", playerName }, { "appearance", appearanceJson ?? "" }, { "slot", slot }, { "x", start.x }, { "y", start.y },
                        { "lastEndedRound", lastEnded }, { "lastRoll", 0 }, { "updatedAt", FieldValue.ServerTimestamp }
                    };

                    if (!snap.Exists)
                        tx.Set(_doc, new Dictionary<string, object>
                        {
                            { "requiredPlayers", requiredPlayers },
                            { "createdAt", FieldValue.ServerTimestamp },
                            { "players", new Dictionary<string, object> { { uid, me } } }
                        });
                    else
                        tx.Update(_doc, new Dictionary<FieldPath, object> { { new FieldPath("players", uid), me } });
                    return true;
                });

                _listener = _doc.Listen(OnSnapshot);   // los callbacks de Listen llegan en el hilo principal
            }
            catch (Exception e)
            {
                Debug.LogError("[Coop] Join: " + e);
                OnError?.Invoke(Clean(e));
                throw;
            }
        }

        public async Task EndTurnAsync(int round, Vector2Int position, int roll)
        {
            try
            {
                // Solo escribimos nuestro propio jugador → sin conflictos con el compañero
                await _doc.UpdateAsync(new Dictionary<FieldPath, object>
                {
                    { new FieldPath("players", LocalPlayerId, "x"), position.x },
                    { new FieldPath("players", LocalPlayerId, "y"), position.y },
                    { new FieldPath("players", LocalPlayerId, "lastRoll"), roll },
                    { new FieldPath("players", LocalPlayerId, "lastEndedRound"), round },
                    { new FieldPath("players", LocalPlayerId, "updatedAt"), FieldValue.ServerTimestamp },
                });
            }
            catch (Exception e)
            {
                Debug.LogError("[Coop] EndTurn: " + e);
                OnError?.Invoke(Clean(e));
                throw;
            }
        }

        private void OnSnapshot(DocumentSnapshot snap)
        {
            if (!snap.Exists) return;
            var state = new CoopMatchState { matchId = snap.Id };
            if (snap.TryGetValue("requiredPlayers", out long req)) state.requiredPlayers = (int)req;

            if (snap.TryGetValue("players", out Dictionary<string, object> players))
            {
                foreach (var kv in players)
                {
                    if (!(kv.Value is Dictionary<string, object> d)) continue;
                    state.players[kv.Key] = new CoopPlayerState
                    {
                        id = kv.Key,
                        name = d.TryGetValue("name", out var n) ? n as string : "?",
                        slot = Int(d, "slot"),
                        x = Int(d, "x"),
                        y = Int(d, "y"),
                        lastEndedRound = Int(d, "lastEndedRound"),
                        lastRoll = Int(d, "lastRoll"),
                        appearanceJson = d.TryGetValue("appearance", out var ap) ? ap as string : null,
                    };
                }
            }
            OnStateChanged?.Invoke(state);
        }

        private static int Int(Dictionary<string, object> d, string k) =>
            d.TryGetValue(k, out var v) && v != null ? Convert.ToInt32(v) : 0;

        private static string Clean(Exception e) =>
            (e is AggregateException ae && ae.InnerException != null ? ae.InnerException : e).Message;

        public Task LeaveAsync()
        {
            _listener?.Stop();
            _listener = null;
            return Task.CompletedTask;
        }

        public void Dispose() => _listener?.Stop();
        private void OnDestroy() => Dispose();
    }
}
#endif
