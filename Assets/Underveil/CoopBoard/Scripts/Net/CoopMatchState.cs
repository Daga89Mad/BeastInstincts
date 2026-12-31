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
        /// <summary>Los personajes del jugador (CharacterAppearance en JSON). El primero es appearanceJson.</summary>
        public List<string> team = new List<string>();
        /// <summary>Escena (sala del mapa) en la que está el jugador. Vacío = desconocida.</summary>
        public string scene;

        /// <summary>Casilla de cada personaje del equipo (la primera es x, y).</summary>
        public List<Vector2Int> cells = new List<Vector2Int>();
        /// <summary>Tirada de cada personaje en su último turno.</summary>
        public List<int> rolls = new List<int>();
        /// <summary>Primera ronda en la que juega (al unirse a una partida ya empezada es mayor que 1).</summary>
        public int fromRound = 1;

        /// <summary>PV de cada personaje del equipo fuera del combate (o al entrar en él). TeamHealth.Of para leerla.</summary>
        public List<int> hps = new List<int>();

        /// <summary>Personajes (índices en su equipo) con los que lucha contra un jefe. Vacía = todos.</summary>
        public List<int> fighters = new List<int>();
        public bool Fights(int i) => fighters == null || fighters.Count == 0 || fighters.Contains(i);

        public Vector2Int Cell => new Vector2Int(x, y);

        /// <summary>Casilla del personaje i del equipo (si no hay datos, la del primero).</summary>
        public Vector2Int CellOf(int i) => cells != null && i < cells.Count ? cells[i] : Cell;
    }

    [Serializable]
    public class CoopMatchState
    {
        public string matchId;
        public int requiredPlayers = 2;
        public Dictionary<string, CoopPlayerState> players = new Dictionary<string, CoopPlayerState>();
        /// <summary>Estado común guardado con SaveSharedAsync (p. ej. vida del jefe y de cada luchador).</summary>
        public string sharedJson;

        public bool IsFull => players.Count >= requiredPlayers;

        public int CurrentRound => players.Count == 0 ? 1 : players.Values.Min(p => p.lastEndedRound) + 1;

        public bool HasEndedCurrentRound(string playerId) =>
            players.TryGetValue(playerId, out var p) && p.lastEndedRound >= CurrentRound;

        public CoopPlayerState Partner(string localId) =>
            players.Values.FirstOrDefault(p => p.id != localId);

        public CoopMatchState Clone()
        {
            var c = new CoopMatchState { matchId = matchId, requiredPlayers = requiredPlayers, sharedJson = sharedJson };
            foreach (var kv in players)
                c.players[kv.Key] = new CoopPlayerState
                {
                    id = kv.Value.id, name = kv.Value.name, slot = kv.Value.slot, x = kv.Value.x, y = kv.Value.y,
                    lastEndedRound = kv.Value.lastEndedRound, lastRoll = kv.Value.lastRoll, updatedAt = kv.Value.updatedAt,
                    appearanceJson = kv.Value.appearanceJson,
                    team = new List<string>(kv.Value.team ?? new List<string>()), scene = kv.Value.scene,
                    cells = new List<Vector2Int>(kv.Value.cells ?? new List<Vector2Int>()),
                    rolls = new List<int>(kv.Value.rolls ?? new List<int>()),
                    hps = new List<int>(kv.Value.hps ?? new List<int>()),
                    fromRound = kv.Value.fromRound,
                    fighters = new List<int>(kv.Value.fighters ?? new List<int>())
                };
            return c;
        }
    }
}
