// Assets/Scripts/Personajes/EquipamientoPersonajes.cs
//
// Escena Equipamiento: la misma escena de selección de personajes, en modo
// equipamiento. Cada cambio de forma, color o equipamiento se guarda solo
// (al segundo de dejar de tocar) en la colección del jugador:
//   Jugadores/{uid}/Personajes/{modelo}
// y el botón ACTIVO marca los personajes que se llevan a las partidas
// (máximo 3).
//
// Va en el mismo GameObject que CharacterCreationController (con
// equipmentMode activado). Lo monta Tools > Beast Instincts > Crear escenas
// de menú y salas.

using System;
using System.Collections.Generic;
using System.Linq;
using BeastInstincts.Jugador;
using Underveil.CharacterCreation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BeastInstincts.Personajes
{
    [RequireComponent(typeof(CharacterCreationController))]
    public class EquipamientoPersonajes : MonoBehaviour, IEquipmentModeHandler
    {
        public string escenaMenu = "MenuPrincipal";
        public string escenaLogin = "Login";
        [Tooltip("Segundos sin cambios antes de guardar.")]
        public float esperaGuardado = 1f;

        public event Action Changed;
        public string Status { get; private set; } = "Cargando personajes...";
        public bool StatusIsError { get; private set; }
        public int MaxActive => PersonajeJugador.MaxActivos;
        public int ActiveCount => _coleccion.Values.Count(p => p.activo);

        CharacterCreationController _c;
        readonly Dictionary<string, PersonajeJugador> _coleccion = new Dictionary<string, PersonajeJugador>();
        readonly Dictionary<string, PersonajeJugador> _pendientes = new Dictionary<string, PersonajeJugador>();
        bool _cargado, _guardando, _saliendo;
        float _guardarEn = float.MaxValue;

        void Awake()
        {
            _c = GetComponent<CharacterCreationController>();
            _c.equipmentMode = true;
            _c.OnStateChanged += AlCambiar;
        }

        void OnDestroy()
        {
            if (_c != null) _c.OnStateChanged -= AlCambiar;
        }

        async void Start()
        {
            try
            {
                if (!await JugadorService.AsegurarSesionAsync())
                {
                    SceneManager.LoadScene(escenaLogin);
                    return;
                }
                var cargados = await PersonajesService.CargarAsync();
                if (this == null) return;
                foreach (var kv in cargados) _coleccion[kv.Key] = kv.Value;
                _cargado = true;
                PonerEstado("", false);

                // Empieza por la familia del primer personaje activo.
                var primero = _coleccion.Values.FirstOrDefault(p => p.activo);
                if (primero != null && Enum.TryParse(primero.familia, out BiologicalFamily fam) &&
                    (_c.CurrentFamily == null || _c.CurrentFamily.family != fam))
                    _c.SelectFamily(fam);
                _c.ReloadSaved();
            }
            catch (Exception e)
            {
                if (this == null) return;
                PonerEstado(Tareas.Mensaje(e), true);
            }
        }

        void Update()
        {
            if (!_guardando && _pendientes.Count > 0 && Time.unscaledTime >= _guardarEn)
                GuardarPendientes();
        }

        // ── IEquipmentModeHandler ───────────────────────────────────

        public CharacterAppearance GetSaved(string modelId) =>
            _coleccion.TryGetValue(modelId, out var p) ? p.AApariencia() : null;

        public bool IsActive(string modelId) => _coleccion.TryGetValue(modelId, out var p) && p.activo;

        public void ToggleActive(string modelId)
        {
            if (!_cargado) return;
            var p = _coleccion.TryGetValue(modelId, out var guardado) ? guardado.Clonar() : Actual(modelId);
            if (p == null) return;
            if (!p.activo && ActiveCount >= MaxActive)
            {
                PonerEstado($"Máximo {MaxActive} personajes activos. Desactiva otro primero.", true);
                return;
            }
            p.activo = !p.activo;
            Encolar(p, inmediato: true);
        }

        public async void Back()
        {
            if (_saliendo) return;
            _saliendo = true;
            // Guarda lo que quede pendiente antes de salir.
            while (_guardando) await System.Threading.Tasks.Task.Yield();
            if (_pendientes.Count > 0) await GuardarPendientesAsync();
            if (this == null) return;
            if (StatusIsError && _pendientes.Count > 0) { _saliendo = false; return; }
            if (Application.CanStreamedLevelBeLoaded(escenaMenu)) SceneManager.LoadScene(escenaMenu);
            else PonerEstado($"La escena '{escenaMenu}' no está en Build Settings.", true);
            _saliendo = false;
        }

        // ── Guardado ────────────────────────────────────────────────

        /// Estado actual del controlador como personaje de la colección.
        PersonajeJugador Actual(string modelId)
        {
            var m = _c.BaseModel;
            if (m == null || m.id != modelId) return null;
            var p = PersonajeJugador.DesdeApariencia(_c.BuildAppearance(), m.displayName);
            p.activo = IsActive(modelId);
            if (_coleccion.TryGetValue(modelId, out var guardado)) p.nivel = guardado.nivel;
            return p;
        }

        void AlCambiar()
        {
            if (!_cargado) return;
            var m = _c.BaseModel;
            if (m == null) return;
            var p = Actual(m.id);
            if (_coleccion.TryGetValue(m.id, out var guardado))
            {
                if (guardado.MismoAspecto(p)) return;
            }
            else if (PersonajeJugador.DesdeModelo(m).MismoAspecto(p))
            {
                return; // personaje sin tocar: no se crea el documento todavía
            }
            Encolar(p, inmediato: false);
        }

        void Encolar(PersonajeJugador p, bool inmediato)
        {
            _coleccion[p.modelo] = p;
            _pendientes[p.modelo] = p.Clonar();
            _guardarEn = Time.unscaledTime + (inmediato ? 0f : esperaGuardado);
            PonerEstado("Cambios sin guardar...", false);
        }

        async void GuardarPendientes() => await GuardarPendientesAsync();

        async System.Threading.Tasks.Task GuardarPendientesAsync()
        {
            if (_guardando) return;
            _guardando = true;
            PonerEstado("Guardando...", false);
            try
            {
                while (_pendientes.Count > 0)
                {
                    var p = _pendientes.Values.First();
                    await PersonajesService.GuardarAsync(p);
                    if (this == null) return;
                    // Si ha cambiado otra vez mientras se guardaba, se queda pendiente.
                    if (_pendientes.TryGetValue(p.modelo, out var ultimo) && ultimo.MismoAspecto(p) && ultimo.activo == p.activo)
                        _pendientes.Remove(p.modelo);
                }
                PonerEstado("Guardado", false);
            }
            catch (Exception e)
            {
                if (this == null) return;
                PonerEstado("No se pudo guardar: " + Tareas.Mensaje(e), true);
                _guardarEn = Time.unscaledTime + 5f; // reintento
            }
            finally { _guardando = false; }
        }

        void PonerEstado(string texto, bool error)
        {
            Status = texto;
            StatusIsError = error;
            Changed?.Invoke();
        }
    }
}
