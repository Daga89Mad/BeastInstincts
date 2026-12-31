using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Backend de la partida cooperativa. Hay dos implementaciones:
    ///  - LocalCoopMatchService: sin red, simula al compañero (para la demo sin Firebase).
    ///  - FirebaseCoopMatchService: Firestore + Auth anónima (activar con el símbolo FIREBASE_COOP).
    /// Los eventos se lanzan siempre en el hilo principal de Unity.
    /// </summary>
    public interface ICoopMatchService : IDisposable
    {
        string LocalPlayerId { get; }
        event Action<CoopMatchState> OnStateChanged;
        event Action<string> OnError;

        /// <summary>Entra (o crea) la partida. startA/startB son las casillas de salida de cada hueco.
        /// appearanceJson es el CharacterAppearance del jugador, para que el compañero vea su personaje.</summary>
        Task JoinAsync(string matchId, string playerName, string appearanceJson, Vector2Int startA, Vector2Int startB);

        /// <summary>Cierra el turno de la ronda indicada guardando la posición final y la tirada.</summary>
        Task EndTurnAsync(int round, Vector2Int position, int roll);

        /// <summary>Sale de la partida y deja de escuchar.</summary>
        Task LeaveAsync();
    }

    /// <summary>
    /// Partida en la que cada jugador lleva un equipo de varios personajes (3 en Beast Instincts):
    /// se guardan la casilla y la tirada de cada uno.
    /// </summary>
    public interface ICoopTeamMatchService : ICoopMatchService
    {
        /// <summary>Entra con el equipo. teamA/teamB son las casillas de salida de cada hueco.</summary>
        Task JoinTeamAsync(string matchId, string playerName, IList<string> teamJson,
                           IList<Vector2Int> teamA, IList<Vector2Int> teamB);

        /// <summary>Cierra el turno guardando la casilla final y la tirada de cada personaje.</summary>
        Task EndTeamTurnAsync(int round, IList<Vector2Int> cells, IList<int> rolls);

        /// <summary>
        /// Si es false, no se puede entrar en una partida que ya ha empezado (p. ej. el jefe final).
        /// Se fija antes de JoinTeamAsync.
        /// </summary>
        bool AllowLateJoin { get; set; }

        /// <summary>Tras JoinTeamAsync: no se ha entrado porque la partida ya había empezado.</summary>
        bool JoinRejected { get; }

        /// <summary>Guarda un estado común de la partida (CoopMatchState.sharedJson), igual para todos.</summary>
        Task SaveSharedAsync(string json);

        /// <summary>
        /// Guarda los PV de personajes de un jugador (índice en su equipo → PV; 0 = caído, TeamHealth.Full = todos).
        /// Cada uno guarda los suyos al acabar un combate; en el tablero, quien rescata guarda los del rescatado.
        /// </summary>
        Task SaveHealthAsync(string playerId, IReadOnlyDictionary<int, int> hps);
    }
}
