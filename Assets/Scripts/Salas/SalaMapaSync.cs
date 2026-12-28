using System.Collections.Generic;
using System.Linq;
using Underveil.CoopBoard;
using UnityEngine;

namespace BeastInstincts.Salas
{
    /// <summary>
    /// Une el mapa de la partida (DungeonMap) con la sala de Firestore:
    ///  · Las salas que descubre este jugador se guardan en Partidas/{salaId}.salasDescubiertas.
    ///  · Las que descubre el compañero se añaden al mapa local.
    ///  · El mapa sabe en qué sala está el compañero.
    /// No necesita nada en la escena: se engancha solo al servicio de la sala.
    /// </summary>
    public static class SalaMapaSync
    {
        static SalaCoopMatchService _servicio;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Iniciar()
        {
            _servicio = null;
            SalaCoopMatchService.Conectado -= AlConectar;
            SalaCoopMatchService.Conectado += AlConectar;
            SalaCoopMatchService.Cerrado -= AlCerrar;
            SalaCoopMatchService.Cerrado += AlCerrar;
        }

        static void AlConectar(SalaCoopMatchService s)
        {
            if (_servicio != null) Soltar();
            _servicio = s;
            s.OnStateChanged += AlCambiarEstado;
            s.OnDiscoveredChanged += DungeonMap.MergeDiscovered;
            DungeonMap.OnRoomDiscovered += AlDescubrir;
            // Lo descubierto antes de conectar (al menos la sala en la que acabamos de entrar)
            _ = s.AgregarDescubiertasAsync(DungeonMap.Discovered.ToList());
        }

        static void AlCerrar(SalaCoopMatchService s)
        {
            if (s == _servicio) Soltar();
        }

        static void Soltar()
        {
            if (_servicio != null)
            {
                _servicio.OnStateChanged -= AlCambiarEstado;
                _servicio.OnDiscoveredChanged -= DungeonMap.MergeDiscovered;
            }
            DungeonMap.OnRoomDiscovered -= AlDescubrir;
            _servicio = null;
        }

        static void AlDescubrir(string escena)
        {
            if (_servicio != null) _ = _servicio.AgregarDescubiertasAsync(new[] { escena });
        }

        static void AlCambiarEstado(Underveil.CoopBoard.CoopMatchState estado)
        {
            if (_servicio == null || estado == null) return;
            var compi = estado.Partner(_servicio.LocalPlayerId);
            DungeonMap.SetPartnerRoom(string.IsNullOrEmpty(compi?.scene) ? null : compi.scene);
        }
    }
}
