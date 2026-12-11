using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Estado de una partida cooperativa por turnos asíncronos.
    ///
    /// Modelo de turnos (rondas simultáneas):
    ///  - Cada jugador guarda "lastEndedRound": la última ronda que ha cerrado.
    ///  - La ronda actual es min(lastEndedRound de todos) + 1.
    ///  - Un jugador puede jugar si su lastEndedRound es menor que la ronda actual.
    ///  - Cuando cierra turno, escribe lastEndedRound = ronda actual y espera.
    ///  - Cuando el compañero también cierra, la ronda avanza sola: nadie tiene que
    ///    "pasar" la ronda, así que no hay conflictos de escritura en Firestore
    ///    (cada uno solo escribe su propio campo players.{uid}).
    /// </summary>
    [Serializable]
    public class CoopPlayerState
    {
        public string id;
        public string name;
        public int slot;             // 0 = jugador A, 1 = jugador B
        public int x, y;
        public int lastEndedRound;
        public int lastRoll;
        public long updatedAt;
        public string appearanceJson;   // CharacterAppearance en JSON (modelo, color, equipo)

        public Vector2Int Cell => new Vector2Int(x, y);
    }

    [Serializable]
    public class CoopMatchState
    {
        public string matchId;
        public int requiredPlayers = 2;
        public Dictionary<string, CoopPlayerState> players = new Dictionary<string, CoopPlayerState>();

        public bool IsFull => players.Count >= requiredPlayers;

        public int CurrentRound => players.Count == 0 ? 1 : players.Values.Min(p => p.lastEndedRound) + 1;

        public bool HasEndedCurrentRound(string playerId) =>
            players.TryGetValue(playerId, out var p) && p.lastEndedRound >= CurrentRound;

        public CoopPlayerState Partner(string localId) =>
            players.Values.FirstOrDefault(p => p.id != localId);

        public CoopMatchState Clone()
        {
            var c = new CoopMatchState { matchId = matchId, requiredPlayers = requiredPlayers };
            foreach (var kv in players)
                c.players[kv.Key] = new CoopPlayerState
                {
                    id = kv.Value.id, name = kv.Value.name, slot = kv.Value.slot, x = kv.Value.x, y = kv.Value.y,
                    lastEndedRound = kv.Value.lastEndedRound, lastRoll = kv.Value.lastRoll, updatedAt = kv.Value.updatedAt,
                    appearanceJson = kv.Value.appearanceJson
                };
            return c;
        }
    }
}
