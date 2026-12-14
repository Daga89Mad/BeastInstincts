using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Underveil.Coop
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

        /// <summary>Entra (o crea) la partida. startA/startB son las casillas de salida de cada hueco.</summary>
        Task JoinAsync(string matchId, string playerName, Vector2Int startA, Vector2Int startB);

        /// <summary>Cierra el turno de la ronda indicada guardando la posición final y la tirada.</summary>
        Task EndTurnAsync(int round, Vector2Int position, int roll);

        /// <summary>Sale de la partida y deja de escuchar.</summary>
        Task LeaveAsync();
    }
}
