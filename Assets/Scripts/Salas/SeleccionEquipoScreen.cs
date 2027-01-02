// Assets/Scripts/Salas/SeleccionEquipoScreen.cs
//
// Escena SeleccionEquipo: se entra desde Partidas tras elegir el modo.
//   1) Personajes: muestra en 3D los 3 personajes activos del jugador (de su colección,
//     con el equipamiento guardado). Si tiene menos de 3 activos, completa
//     con otros personajes.
//   · "Cambiar" sustituye uno de ellos por otro personaje.
//   · "Ver evolución" enseña su evolución, pero no se puede elegir: se evoluciona en combate.
//   2) Sala: "BUSCAR SALA" abre la ventana para crear sala o entrar en una
//      pública (en campaña, "JUGAR" crea una sala privada y empieza).
//   · "EMPEZAR" guarda los 3 personajes en la sala y marca al jugador como
//     listo. Mientras está listo no se pueden cambiar (puede cancelarlo).
//   · A la derecha, la sala en tiempo real: jugadores y quién está listo.
//     Cuando la sala está llena y todos listos pasa a "en_curso" y en
//     cooperativo se carga la escena de juego.
//   · "Salir" abandona la sala y vuelve al menú.

using System;
using System.Collections.Generic;
using System.Linq;
using BeastInstincts.Jugador;
using BeastInstincts.Personajes;
using Underveil.CharacterCreation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static BeastInstincts.UI.BeastUI;
using Aviso = BeastInstincts.UI.Aviso;

namespace BeastInstincts.Salas
{
    public class SeleccionEquipoScreen : MonoBehaviour
    {
        [Header("Datos")]
        public CharacterDatabase database;

        [Header("Escenas")]
        public string escenaMenu = "MenuPrincipal";
        [Tooltip("Escena que se carga al empezar una partida cooperativa.")]
        public string escenaCooperativo = "CoopDungeon3D";
        [Tooltip("Escena de campaña (vacío = todavía no disponible).")]
        public string escenaCampania = "";
        [Tooltip("Escena de competitivo (vacío = todavía no disponible).")]
        public string escenaCompetitivo = "";

        [Header("Vista 3D")]
        [Range(15f, 50f)] public float campoVision = 30f;
        public float altoPersonaje = 2.0f;
        public float anchoPersonaje = 1.6f;

        // Reparto de la pantalla (fracciones): columna de la sala a la derecha,
        // barra arriba y tarjetas abajo. Lo que queda es la vista 3D.
        const float AnchoIzquierda = 0.70f;
        const float AltoBarra = 0.13f;
        const float AltoTarjetas = 0.42f;

        const int TamEquipo = 3;

        readonly List<PersonajeJugador> _equipo = new List<PersonajeJugador>();
        Dictionary<string, PersonajeJugador> _coleccion = new Dictionary<string, PersonajeJugador>();
        readonly CharacterPreview[] _vistas = new CharacterPreview[TamEquipo];

        // UI
        Text _titulo, _estadoSala, _txtJugadores;
        RectTransform _listaJugadores;
        Button _btnEmpezar, _btnSalir;
        readonly Text[] _nombres = new Text[TamEquipo];
        readonly Text[] _detalles = new Text[TamEquipo];
        readonly Button[] _btnCambiar = new Button[TamEquipo];
        readonly Button[] _btnEvolucion = new Button[TamEquipo];
        readonly bool[] _verEvolucion = new bool[TamEquipo];   // solo vista previa: se evoluciona en combate
        GameObject _vCambiar;
        Text _tituloCambiar;
        RectTransform _listaCambiar;
        Aviso _aviso;
        GameObject _cargando;
        VentanaSalas _ventana;

        // Sala
        IDisposable _escucha;
        Sala _sala, _salaNueva;
        bool _haySalaNueva, _salaBorrada;
        string _errorEscucha;
        readonly object _cerrojo = new object();
        bool _ocupado, _saliendo, _partidaIniciada;
        string _uid;

        bool EstoyListo => _sala?.Jugador(_uid)?.listo ?? false;
        bool EnSala => !string.IsNullOrEmpty(SesionPartida.SalaId);

        // ───────────────────────────────────────────────────────────
        // CICLO DE VIDA
        // ───────────────────────────────────────────────────────────

        async void Start()
        {
            ConstruirUI();
            ConstruirVistas();
            Cargando(true);
            try
            {
                if (!await JugadorService.AsegurarSesionAsync())
                {
                    SceneManager.LoadScene("Login");
                    return;
                }
                _uid = JugadorService.Uid;
                if (JugadorService.Perfil == null) await JugadorService.CargarPerfilAsync();
                var fichas = FichasPersonajes.CargarAsync();   // valores del administrador
                _coleccion = await PersonajesService.CargarAsync();
                await fichas;
                if (this == null) return;
                MontarEquipoInicial();
                PintarEquipo();

                if (EnSala) Escuchar(SesionPartida.SalaId);
                else PintarSinSala();
            }
            catch (Exception e)
            {
                if (this == null) return;
                _aviso.Mostrar(Tareas.Mensaje(e), 6f, true);
            }
            finally
            {
                if (this != null) Cargando(false);
            }
        }

        void OnDestroy()
        {
            _escucha?.Dispose();
            _escucha = null;
        }

        void Update()
        {
            // Los avisos de Firestore se aplican en el hilo principal.
            Sala nueva = null;
            bool hay, borrada;
            string error;
            lock (_cerrojo)
            {
                hay = _haySalaNueva; nueva = _salaNueva; borrada = _salaBorrada; error = _errorEscucha;
                _haySalaNueva = false; _salaNueva = null; _salaBorrada = false; _errorEscucha = null;
            }
            if (error != null) _aviso.Mostrar(error, 5f, true);
            if (hay) AplicarSala(nueva, borrada);
        }

        void LateUpdate() => EncuadrarVistas();

        // ───────────────────────────────────────────────────────────
        // EQUIPO
        // ───────────────────────────────────────────────────────────

        List<CharacterModelDefinition> Catalogo => CatalogoPersonajes.Modelos(database);

        void MontarEquipoInicial()
        {
            _equipo.Clear();
            var catalogo = Catalogo;
            // Primero los activos, en el orden del catálogo; luego el resto.
            foreach (var m in catalogo)
                if (_equipo.Count < TamEquipo && _coleccion.TryGetValue(m.id, out var p) && p.activo)
                    _equipo.Add(p.Clonar());
            foreach (var m in catalogo)
                if (_equipo.Count < TamEquipo && _equipo.All(e => e.modelo != m.id))
                    _equipo.Add(CatalogoPersonajes.Resolver(database, m.id, _coleccion));
        }

        void PintarEquipo()
        {
            foreach (var p in _equipo)
            {
                p.evolucionado = false;   // de cuando se podía elegir la evolución
                FichasPersonajes.Completar(p);
            }
            for (int i = 0; i < TamEquipo; i++)
            {
                var p = i < _equipo.Count ? _equipo[i] : null;
                _nombres[i].text = p != null ? p.nombre : "—";
                PintarForma(i);
            }
            RefrescarBotones();
        }

        /// Forma base o vista previa de la evolución de un hueco, con sus dados.
        void PintarForma(int i)
        {
            var p = i < _equipo.Count ? _equipo[i] : null;
            bool evo = _verEvolucion[i] && p != null;
            var f = p?.AApariencia().CombatStats(evo);   // con los bonus del equipamiento
            _detalles[i].text = p == null ? ""
                : $"{(evo ? "Evolución: se consigue en combate" : Detalle(p))}\nNivel {p.nivel} · Vida {f.vida} · Daño {f.danoEspada} · {FichaCombate.NombreMutageno} {f.mutageno}\n" +
                  $"Dados: ataque {f.dadosAtaque} · defensa {f.dadosDefensa}\nmagia {f.dadosMagia} · habilidad {f.dadosHabilidad}";
            TextoBoton(_btnEvolucion[i], evo ? "VER FORMA BASE" : "VER EVOLUCIÓN");
            MostrarEnVista(i, p, evo);
        }

        string Detalle(PersonajeJugador p)
        {
            var familia = Enum.TryParse(p.familia, out BiologicalFamily f) && database != null
                ? database.GetFamily(f)?.displayName ?? p.familia : p.familia;
            var piezas = new List<string>();
            foreach (EquipmentSlot s in Enum.GetValues(typeof(EquipmentSlot)))
            {
                var item = database != null ? database.FindItem(p.Equipo(s)) : null;
                if (item != null) piezas.Add(item.displayName);
            }
            return $"{familia}\n{(piezas.Count > 0 ? string.Join(", ", piezas) : "Sin equipamiento")}";
        }

        void AbrirCambiar(int hueco)
        {
            if (EstoyListo || _ocupado) return;
            Vaciar(_listaCambiar);
            var actual = hueco < _equipo.Count ? _equipo[hueco] : null;
            _tituloCambiar.text = actual != null ? $"CAMBIAR A {actual.nombre.ToUpperInvariant()}" : "ELEGIR PERSONAJE";

            int opciones = 0;
            foreach (var m in Catalogo)
            {
                if (_equipo.Any(e => e.modelo == m.id)) continue;
                var p = CatalogoPersonajes.Resolver(database, m.id, _coleccion);
                if (p == null) continue;
                opciones++;
                var fila = Fila("Personaje", _listaCambiar, 20);
                fila.gameObject.AddComponent<Image>().color = Campo;
                fila.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(28, 16, 10, 10);
                Alto(fila.gameObject, 130);
                var t = Texto("Nombre", fila, $"{p.nombre}{(p.activo ? "  <color=#F2B84D>(activo)</color>" : "")}\n<size=24><color=#9E9E9E>{Detalle(p).Replace("\n", " · ")}</color></size>",
                              34, TextoCol, TextAnchor.MiddleLeft, true);
                t.supportRichText = true;
                Flexible(t.gameObject);
                var elegido = p;
                var b = Boton("Elegir", fila, "ELEGIR", Verde, Color.white, 32, () =>
                {
                    _verEvolucion[hueco] = false;
                    if (hueco < _equipo.Count) _equipo[hueco] = elegido; else _equipo.Add(elegido);
                    _vCambiar.SetActive(false);
                    PintarEquipo();
                });
                Ancho(b.gameObject, 220);
            }
            if (opciones == 0)
            {
                var t = Texto("Vacio", _listaCambiar, "No tienes más personajes.", 32, Gris);
                Alto(t.gameObject, 90);
            }
            _vCambiar.SetActive(true);
        }

        // ───────────────────────────────────────────────────────────
        // SALA
        // ───────────────────────────────────────────────────────────

        void PintarSinSala()
        {
            var modo = SesionPartida.Modo;
            _titulo.text = $"{ModoJuegoInfo.Nombre(modo)}   <size=30><color=#9E9E9E>{ModoJuegoInfo.Descripcion(modo)}</color></size>";
            _txtJugadores.text = "SALA";
            Vaciar(_listaJugadores);
            _estadoSala.text = ModoJuegoInfo.EnSolitario(modo)
                ? "Elige tus 3 personajes y pulsa JUGAR."
                : "Elige tus 3 personajes y pulsa BUSCAR SALA para crear una o entrar en una pública.";
            RefrescarBotones();
        }

        void Escuchar(string salaId)
        {
            SesionPartida.SalaId = salaId;
            _escucha?.Dispose();
            _escucha = SalasService.Escuchar(salaId, AlCambiarSala, AlFallarEscucha);
            _estadoSala.text = "Entrando en la sala...";
            RefrescarBotones();
        }

        /// Sin sala: abre la ventana de salas (o, en campaña, crea la sala y empieza).
        async void BuscarSala()
        {
            var modo = SesionPartida.Modo;
            if (!ModoJuegoInfo.EnSolitario(modo))
            {
                _ventana.Abrir(modo, Escuchar);
                return;
            }
            _ocupado = true;
            RefrescarBotones();
            Cargando(true);
            try
            {
                var id = await SalasService.CrearSalaAsync(modo, "");
                if (this == null) return;
                await SalasService.MarcarListoAsync(id, _equipo);
                if (this == null) return;
                Escuchar(id);
            }
            catch (Exception e) { if (this != null) _aviso.Mostrar(Tareas.Mensaje(e), 5f, true); }
            finally
            {
                _ocupado = false;
                if (this != null) { Cargando(false); RefrescarBotones(); }
            }
        }

        // Puede llegar desde otro hilo: solo se guarda y se aplica en Update.
        void AlCambiarSala(Sala s)
        {
            lock (_cerrojo) { _salaNueva = s; _salaBorrada = s == null; _haySalaNueva = true; }
        }

        void AlFallarEscucha(string error)
        {
            lock (_cerrojo) _errorEscucha = error;
        }

        void AplicarSala(Sala s, bool borrada)
        {
            if (_saliendo || _partidaIniciada) return;
            if (borrada || s == null)
            {
                VolverAlMenu("La sala se ha cerrado.");
                return;
            }
            if (s.Jugador(_uid) == null && s.estado == EstadoSala.Esperando)
            {
                VolverAlMenu("Ya no estás en esta sala.");
                return;
            }
            _sala = s;
            _titulo.text = $"{s.nombre}   <size=30><color=#9E9E9E>{ModoJuegoInfo.Nombre(s.modo)}</color></size>";
            _txtJugadores.text = $"JUGADORES  {s.jugadores.Count}/{s.maxJugadores}";

            Vaciar(_listaJugadores);
            int equipos = ModoJuegoInfo.Equipos(s.modo);
            int porEquipo = Mathf.Max(1, s.maxJugadores / equipos);
            for (int e = 0; e < equipos; e++)
            {
                if (equipos > 1)
                {
                    var cab = Texto("Equipo", _listaJugadores, ModoJuegoInfo.NombreEquipo(e).ToUpperInvariant(), 28,
                                    e == 0 ? new Color(0.45f, 0.65f, 1f) : new Color(1f, 0.45f, 0.45f), TextAnchor.MiddleLeft, true);
                    Alto(cab.gameObject, 50);
                }
                var miembros = equipos > 1 ? s.jugadores.Where(j => j.equipo == e).ToList() : s.jugadores;
                foreach (var j in miembros) PintarJugador(s, j);
                for (int i = miembros.Count; i < porEquipo; i++)
                {
                    var hueco = Texto("Hueco", _listaJugadores, "Esperando jugador...", 28, new Color(1, 1, 1, 0.3f));
                    hueco.fontStyle = FontStyle.Italic;
                    Alto(hueco.gameObject, 84);
                }
            }

            if (s.estado == EstadoSala.EnCurso) { IniciarPartida(s); return; }

            int faltan = s.maxJugadores - s.jugadores.Count;
            _estadoSala.text = !EstoyListo
                ? "Elige tus 3 personajes y pulsa EMPEZAR."
                : faltan > 0
                    ? $"Listo. Esperando {(faltan == 1 ? "a 1 jugador más" : $"a {faltan} jugadores más")}..."
                    : "Listo. Esperando a que todos estén listos...";
            RefrescarBotones();
        }

        void PintarJugador(Sala s, JugadorSala j)
        {
            var fila = Fila("Jugador", _listaJugadores, 12);
            fila.gameObject.AddComponent<Image>().color = j.uid == _uid ? new Color(0.25f, 0.20f, 0.14f) : Campo;
            fila.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(20, 16, 6, 6);
            Alto(fila.gameObject, 84);
            var nombre = j.alias + (j.uid == s.hostUid ? "  <size=22><color=#9E9E9E>(anfitrión)</color></size>" : "");
            var t = Texto("Alias", fila, nombre, 32, TextoCol, TextAnchor.MiddleLeft, true);
            t.supportRichText = true;
            Flexible(t.gameObject);
            var estado = Texto("Estado", fila, j.listo ? "LISTO" : "Eligiendo...", 28, j.listo ? Verde : Gris, TextAnchor.MiddleRight, j.listo);
            Ancho(estado.gameObject, 170);
        }

        async void Empezar()
        {
            if (_ocupado) return;
            if (!EnSala)
            {
                if (_equipo.Count < TamEquipo) { _aviso.Mostrar($"Necesitas {TamEquipo} personajes.", 3f, true); return; }
                BuscarSala();
                return;
            }
            if (_sala == null) return;
            _ocupado = true;
            RefrescarBotones();
            try
            {
                if (EstoyListo)
                    await SalasService.CancelarListoAsync(_sala.id);
                else
                {
                    if (_equipo.Count < TamEquipo) throw new BeastException($"Necesitas {TamEquipo} personajes.");
                    await SalasService.MarcarListoAsync(_sala.id, _equipo);
                }
            }
            catch (Exception e)
            {
                if (this != null) _aviso.Mostrar(Tareas.Mensaje(e), 5f, true);
            }
            finally
            {
                _ocupado = false;
                if (this != null) RefrescarBotones();
            }
        }

        async void Salir()
        {
            if (_saliendo) return;
            _saliendo = true;
            Cargando(true);
            _escucha?.Dispose();
            _escucha = null;
            try
            {
                if (!string.IsNullOrEmpty(SesionPartida.SalaId)) await SalasService.SalirAsync(SesionPartida.SalaId);
            }
            catch (Exception e) { Debug.LogWarning("[Sala] No se pudo salir de la sala: " + Tareas.Mensaje(e)); }
            SesionPartida.SalaId = null;
            if (this != null) SceneManager.LoadScene(escenaMenu);
        }

        void VolverAlMenu(string motivo)
        {
            _saliendo = true;
            _escucha?.Dispose();
            _escucha = null;
            SesionPartida.SalaId = null;
            _aviso.Mostrar(motivo, 3f, true);
            Invoke(nameof(CargarMenu), 2f);
        }

        void CargarMenu() => SceneManager.LoadScene(escenaMenu);

        void IniciarPartida(Sala s)
        {
            _partidaIniciada = true;
            RefrescarBotones();

            // La escena de tablero usa la apariencia guardada en PlayerPrefs:
            // se deja la del primer personaje del equipo.
            var yo = s.Jugador(_uid);
            var lider = yo != null && yo.personajes.Count > 0 ? yo.personajes[0] : _equipo.FirstOrDefault();
            var equipo = yo != null && yo.personajes.Count > 0 ? yo.personajes : _equipo;
            SesionPartida.Equipo = equipo.Select(p => p.AApariencia().ToJson()).ToList();
            if (lider != null)
            {
                PlayerPrefs.SetString(CharacterCreationController.PlayerPrefsKey, lider.AApariencia().ToJson());
                PlayerPrefs.SetString(CharacterCreationController.PlayModeKey, "online");
                PlayerPrefs.Save();
            }

            string escena = s.modo == ModoJuego.Cooperativo ? escenaCooperativo
                          : s.modo == ModoJuego.Campania ? escenaCampania
                          : escenaCompetitivo;
            if (!string.IsNullOrEmpty(escena) && Application.CanStreamedLevelBeLoaded(escena))
            {
                _estadoSala.text = "¡Todos listos! Empezando partida...";
                _escucha?.Dispose();
                _escucha = null;
                SceneManager.LoadScene(escena);
            }
            else
            {
                _estadoSala.text = string.IsNullOrEmpty(escena)
                    ? $"¡Todos listos! El modo {ModoJuegoInfo.Nombre(s.modo)} estará disponible pronto."
                    : $"¡Todos listos! Falta la escena '{escena}' en Build Settings.";
            }
        }

        void RefrescarBotones()
        {
            bool listo = EstoyListo;
            bool bloqueado = _ocupado || _saliendo || _partidaIniciada;
            bool esperandoSala = EnSala && _sala == null;
            for (int i = 0; i < TamEquipo; i++)
                if (_btnCambiar[i] != null) _btnCambiar[i].interactable = !listo && !bloqueado;
            _btnEmpezar.interactable = !bloqueado && !esperandoSala && _equipo.Count >= TamEquipo;
            string texto = _ocupado ? "..."
                         : !EnSala ? (ModoJuegoInfo.EnSolitario(SesionPartida.Modo) ? "JUGAR" : "BUSCAR SALA")
                         : listo ? "CANCELAR LISTO" : "EMPEZAR";
            TextoBoton(_btnEmpezar, texto);
            _btnEmpezar.GetComponent<Image>().color = listo ? BotonGris : Verde;
            _btnSalir.interactable = !_saliendo && !_partidaIniciada;
        }

        // ───────────────────────────────────────────────────────────
        // VISTA 3D
        // ───────────────────────────────────────────────────────────

        void ConstruirVistas()
        {
            // Si la escena no trae luz, se pone una de frente y desde arriba.
            if (FindAnyObjectByType<Light>() == null)
            {
                var luz = new GameObject("Luz").AddComponent<Light>();
                luz.type = LightType.Directional;
                luz.intensity = 1.2f;
                luz.shadows = LightShadows.Soft;
                luz.transform.rotation = Quaternion.Euler(35f, 200f, 0f);
            }
            for (int i = 0; i < TamEquipo; i++)
            {
                var go = new GameObject("Personaje_" + (i + 1));
                go.transform.SetParent(transform, false);
                var v = go.AddComponent<CharacterPreview>();
                v.idleSpinSpeed = 0f;
                _vistas[i] = v;
            }
        }

        void MostrarEnVista(int i, PersonajeJugador p, bool evolucion)
        {
            var v = _vistas[i];
            if (v == null) return;
            var baseModel = p != null && database != null ? database.FindModel(p.modelo) : null;
            if (baseModel == null) { v.Clear(); return; }
            var modelo = evolucion && baseModel.evolution != null ? baseModel.evolution : baseModel;
            int color = Mathf.Max(0, modelo.colorVariants.FindIndex(c => c.id == p.color));
            v.Clear();
            v.ShowModel(modelo, color);
            v.ResetRotation();
            foreach (EquipmentSlot s in Enum.GetValues(typeof(EquipmentSlot)))
            {
                var item = database.FindItem(p.Equipo(s));
                if (item != null && (item.stage < 0 || item.stage == (modelo == baseModel ? 0 : 1)))
                    v.Equip(s, item);
            }
        }

        /// Coloca la cámara en la franja libre y reparte los 3 personajes en
        /// tercios, alineados con sus tarjetas.
        void EncuadrarVistas()
        {
            var cam = Camera.main;
            if (cam == null) return;
            cam.rect = new UnityEngine.Rect(0f, AltoTarjetas, AnchoIzquierda, 1f - AltoBarra - AltoTarjetas);
            cam.fieldOfView = campoVision;
            float tanV = Mathf.Tan(campoVision * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * Mathf.Max(0.1f, cam.aspect);
            float distancia = Mathf.Max(altoPersonaje * 0.5f / tanV, anchoPersonaje * TamEquipo * 0.5f / tanH);
            float separacion = distancia * tanH * 2f / 3f;

            // Los modelos miran a +Z: la cámara se pone delante, mirando a -Z.
            cam.transform.position = new Vector3(0f, altoPersonaje * 0.45f, distancia);
            cam.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            for (int i = 0; i < TamEquipo; i++)
                if (_vistas[i] != null)
                    _vistas[i].transform.position = new Vector3((1 - i) * separacion, 0f, 0f);
        }

        // ───────────────────────────────────────────────────────────
        // CONSTRUCCIÓN DE LA UI
        // ───────────────────────────────────────────────────────────

        void ConstruirUI()
        {
            var zona = Lienzo(transform, "EquipoCanvas", 0, conFondo: false);
            var lienzo = zona.parent;

            // Fondos opacos fuera de la vista 3D (la cámara solo pinta su franja).
            var fondoBarra = Imagen("FondoBarra", lienzo, Panel);
            Anclar(fondoBarra.rectTransform, new Vector2(0, 1f - AltoBarra), Vector2.one);
            var fondoTarjetas = Imagen("FondoTarjetas", lienzo, Fondo);
            Anclar(fondoTarjetas.rectTransform, Vector2.zero, new Vector2(AnchoIzquierda, AltoTarjetas));
            var fondoSala = Imagen("FondoSala", lienzo, Panel);
            Anclar(fondoSala.rectTransform, new Vector2(AnchoIzquierda, 0), new Vector2(1, 1f - AltoBarra));
            foreach (var f in new[] { fondoBarra, fondoTarjetas, fondoSala }) f.transform.SetAsFirstSibling();

            // Barra superior
            var barra = Fila("Barra", zona, 20);
            Anclar(barra, new Vector2(0, 1f - AltoBarra), Vector2.one, new Vector2(30, 12), new Vector2(30, 12));
            _btnSalir = Boton("Salir", barra, "SALIR", new Color(0.55f, 0.18f, 0.18f), Color.white, 32, Salir);
            Ancho(_btnSalir.gameObject, 200);
            _titulo = Texto("Titulo", barra, "Cargando sala...", 44, Dorado, TextAnchor.MiddleLeft, true);
            _titulo.supportRichText = true;
            Flexible(_titulo.gameObject);
            var sub = Texto("Elige", barra, "ELIGE TUS 3 PERSONAJES", 32, TextoCol, TextAnchor.MiddleRight, true);
            Ancho(sub.gameObject, 520);

            // Tarjetas de los 3 personajes
            var tarjetas = Fila("Tarjetas", zona, 20);
            Anclar(tarjetas, Vector2.zero, new Vector2(AnchoIzquierda, AltoTarjetas), new Vector2(20, 20), new Vector2(10, 16));
            tarjetas.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            for (int i = 0; i < TamEquipo; i++)
            {
                int hueco = i;
                var tarjeta = Columna("Tarjeta_" + (i + 1), tarjetas, 8);
                tarjeta.gameObject.AddComponent<Image>().color = Campo;
                tarjeta.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(18, 18, 14, 14);
                Flexible(tarjeta.gameObject);
                _nombres[i] = Texto("Nombre", tarjeta, "", 38, TextoCol, TextAnchor.MiddleCenter, true);
                Alto(_nombres[i].gameObject, 56);
                _detalles[i] = Texto("Detalle", tarjeta, "", 24, Gris, TextAnchor.UpperCenter);
                Flexible(_detalles[i].gameObject, 1, 1);
                _btnEvolucion[i] = Boton("Evolucion", tarjeta, "VER EVOLUCIÓN", BotonGris, TextoCol, 26, () =>
                {
                    _verEvolucion[hueco] = !_verEvolucion[hueco];
                    PintarForma(hueco);
                });
                Alto(_btnEvolucion[i].gameObject, 58);
                _btnCambiar[i] = Boton("Cambiar", tarjeta, "CAMBIAR", BotonGris, TextoCol, 30, () => AbrirCambiar(hueco));
                Alto(_btnCambiar[i].gameObject, 64);
            }

            // Columna de la sala
            var sala = Columna("Sala", zona, 14);
            Anclar(sala, new Vector2(AnchoIzquierda, 0), new Vector2(1, 1f - AltoBarra), new Vector2(20, 20), new Vector2(20, 20));
            _txtJugadores = Texto("Jugadores", sala, "JUGADORES", 34, Dorado, TextAnchor.MiddleLeft, true);
            Alto(_txtJugadores.gameObject, 60);
            _listaJugadores = ListaScroll("Lista", sala, out var raiz);
            Flexible(raiz.gameObject, 1, 1);
            _estadoSala = Texto("Estado", sala, "", 28, TextoCol);
            Alto(_estadoSala.gameObject, 100);
            _btnEmpezar = Boton("Empezar", sala, "EMPEZAR", Verde, Color.white, 42, Empezar);
            Alto(_btnEmpezar.gameObject, 130);

            // Ventana para cambiar un personaje
            var col = Ventana("VentanaCambiar", lienzo, new Vector2(1300, 900), out _vCambiar);
            _tituloCambiar = Texto("Titulo", col, "", 46, Dorado, TextAnchor.MiddleCenter, true);
            Alto(_tituloCambiar.gameObject, 80);
            _listaCambiar = ListaScroll("Lista", col, out var raizCambiar);
            Flexible(raizCambiar.gameObject, 1, 1);
            var volver = Boton("Volver", col, "VOLVER", BotonGris, TextoCol, 36, () => _vCambiar.SetActive(false));
            Alto(volver.gameObject, 100);
            _vCambiar.SetActive(false);

            var velo = Imagen("Cargando", lienzo, Velo);
            Estirar(velo.rectTransform);
            Estirar(Texto("Texto", velo.transform, "Cargando...", 48, TextoCol).rectTransform);
            _cargando = velo.gameObject;
            _aviso = Aviso.Crear(lienzo);
            _ventana = VentanaSalas.Crear(lienzo, _aviso);
            _cargando.transform.SetAsLastSibling();
            _aviso.transform.SetAsLastSibling();
            RefrescarBotones();
        }

        void Cargando(bool si)
        {
            if (_cargando == null) return;
            _cargando.SetActive(si);
            _cargando.transform.SetAsLastSibling();
        }
    }
}
