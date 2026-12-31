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
    ///  · Igual con los cofres abiertos (cofresAbiertos): las llaves son comunes a los dos.
    ///  · Y con las criaturas vencidas (criaturasVencidas), las puertas selladas que se han desbloqueado (puertasResueltas)
    ///    y lo que ha pasado en las salas trampa (trampas).
    ///  · La bolsa de objetos de este jugador (LootBag) se guarda en bolsas.{uid} y se recupera al
    ///    reconectar si la local está vacía.
    ///  · El mapa sabe en qué sala está el compañero.
    /// No necesita nada en la escena: se engancha solo al servicio de la sala.
    /// </summary>
    public static class SalaMapaSync
    {
        static SalaCoopMatchService _servicio;
        static bool _bolsaLista;   // ya hemos visto la bolsa guardada: a partir de aquí se guarda cada cambio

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
            _bolsaLista = false;
            s.OnSavedBagChanged += AlRecibirBolsa;
            LootBag.OnChanged += GuardarBolsa;
            s.OnStateChanged += AlCambiarEstado;
            s.OnDiscoveredChanged += DungeonMap.MergeDiscovered;
            s.OnOpenedChestsChanged += DungeonMap.MergeOpenedChests;
            s.OnDefeatedCreaturesChanged += DungeonMap.MergeDefeatedCreatures;
            s.OnSolvedDoorsChanged += DungeonMap.MergeSolvedDoors;
            s.OnTrapsChanged += DungeonMap.MergeTraps;
            DungeonMap.OnRoomDiscovered += AlDescubrir;
            DungeonMap.OnChestOpened += AlAbrirCofre;
            DungeonMap.OnCreatureDefeated += AlVencerCriatura;
            DungeonMap.OnDoorSolved += AlResolverPuerta;
            DungeonMap.Traps.OnAdded += AlPasarEnTrampa;
            // Lo descubierto y abierto antes de conectar (al menos la sala en la que acabamos de entrar)
            _ = s.AgregarDescubiertasAsync(DungeonMap.Discovered.ToList());
            _ = s.AgregarCofresAsync(DungeonMap.OpenedChests.ToList());
            _ = s.AgregarCriaturasVencidasAsync(DungeonMap.DefeatedCreatures.ToList());
            _ = s.AgregarPuertasAsync(DungeonMap.SolvedDoors.ToList());
            _ = s.AgregarTrampasAsync(DungeonMap.Traps.All.ToList());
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
                _servicio.OnOpenedChestsChanged -= DungeonMap.MergeOpenedChests;
                _servicio.OnDefeatedCreaturesChanged -= DungeonMap.MergeDefeatedCreatures;
                _servicio.OnSolvedDoorsChanged -= DungeonMap.MergeSolvedDoors;
                _servicio.OnTrapsChanged -= DungeonMap.MergeTraps;
                _servicio.OnSavedBagChanged -= AlRecibirBolsa;
            }
            LootBag.OnChanged -= GuardarBolsa;   // la bolsa se vacía al salir: eso no se guarda
            DungeonMap.OnRoomDiscovered -= AlDescubrir;
            DungeonMap.OnChestOpened -= AlAbrirCofre;
            DungeonMap.OnCreatureDefeated -= AlVencerCriatura;
            DungeonMap.OnDoorSolved -= AlResolverPuerta;
            DungeonMap.Traps.OnAdded -= AlPasarEnTrampa;
            _servicio = null;
        }

        static void AlDescubrir(string escena)
        {
            if (_servicio != null) _ = _servicio.AgregarDescubiertasAsync(new[] { escena });
        }

        static void AlRecibirBolsa(IDictionary<string, int> guardada)
        {
            if (_bolsaLista || _servicio == null) return;
            _bolsaLista = true;
            if (LootBag.Items.Count == 0 && guardada != null && guardada.Count > 0) LootBag.Load(guardada);
            else if (LootBag.Items.Count > 0) GuardarBolsa();
        }

        static void GuardarBolsa()
        {
            if (_bolsaLista && _servicio != null) _ = _servicio.GuardarBolsaAsync(LootBag.Items);
        }

        static void AlVencerCriatura(string criatura)
        {
            if (_servicio != null) _ = _servicio.AgregarCriaturasVencidasAsync(new[] { criatura });
        }

        static void AlResolverPuerta(string puerta)
        {
            if (_servicio != null) _ = _servicio.AgregarPuertasAsync(new[] { puerta });
        }

        static void AlPasarEnTrampa(string suceso)
        {
            if (_servicio != null) _ = _servicio.AgregarTrampasAsync(new[] { suceso });
        }

        static void AlAbrirCofre(string cofre)
        {
            if (_servicio != null) _ = _servicio.AgregarCofresAsync(new[] { cofre });
        }

        static void AlCambiarEstado(Underveil.CoopBoard.CoopMatchState estado)
        {
            if (_servicio == null || estado == null) return;
            var compi = estado.Partner(_servicio.LocalPlayerId);
            DungeonMap.SetPartnerRoom(string.IsNullOrEmpty(compi?.scene) ? null : compi.scene);
        }
    }
}
