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

    /// <summary>Motivo por el que no se ha podido entrar en un combate.</summary>
    public enum JoinRejection
    {
        None,
        /// <summary>Ya ha empezado y no admite a nadie más (AllowLateJoin).</summary>
        Started,
        /// <summary>No caben tantos personajes (MaxFighters).</summary>
        Full,
    }

    /// <summary>Cómo está un combate antes de entrar.</summary>
    public class FightPreview
    {
        /// <summary>Personajes de otros jugadores que ya están dentro. Los caídos también ocupan sitio.</summary>
        public int others;
        /// <summary>Ya se ha cerrado alguna ronda.</summary>
        public bool started;
        /// <summary>PV de los personajes propios (TeamHealth.Of para leerla).</summary>
        public List<int> myHps = new List<int>();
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

        /// <summary>
        /// Personajes (índices en el equipo) con los que se entra en un combate; null = todos. Se fija antes de JoinTeamAsync.
        /// </summary>
        IList<int> Fighters { get; set; }

        /// <summary>Máximo de personajes en el combate, entre todos los jugadores (0 = sin límite). Se fija antes de JoinTeamAsync.</summary>
        int MaxFighters { get; set; }

        /// <summary>Tras JoinTeamAsync: por qué no se ha entrado (None = se ha entrado).</summary>
        JoinRejection Rejection { get; }

        /// <summary>Mira cómo está un combate sin entrar en él: sitio ocupado y vida de los personajes propios.</summary>
        Task<FightPreview> PreviewFightAsync(string matchId);

        /// <summary>Guarda un estado común de la partida (CoopMatchState.sharedJson), igual para todos.</summary>
        Task SaveSharedAsync(string json);

        /// <summary>
        /// Guarda los PV de personajes de un jugador (índice en su equipo → PV; 0 = caído, TeamHealth.Full = todos).
        /// Cada uno guarda los suyos al acabar un combate; en el tablero, quien rescata guarda los del rescatado.
        /// </summary>
        Task SaveHealthAsync(string playerId, IReadOnlyDictionary<int, int> hps);
    }
}
