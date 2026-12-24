// Assets/Scripts/Menu/MenuPrincipalScreen.cs
//
// Menú principal tras el login:
//   Equipamiento → escena Equipamiento (equipo de cada personaje y activos).
//   Partidas     → Campaña, Cooperativo, Competitivo, Torneos (próximamente).
//                  Cada modo lleva a SeleccionEquipo: primero se eligen los
//                  3 personajes y después se crea o se busca la sala.
//   Ranking, Amigos → próximamente.
//   Perfil       → datos de Jugadores/{uid} y cerrar sesión.
//   Ajustes      → volumen y cerrar sesión.
//
// La interfaz se construye por código: basta un GameObject con este componente
// (lo crea Tools > Beast Instincts > Crear escenas de menú y salas).

using System;
using BeastInstincts.Jugador;
using BeastInstincts.Salas;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static BeastInstincts.UI.BeastUI;

namespace BeastInstincts.UI
{
    public class MenuPrincipalScreen : MonoBehaviour
    {
        [Header("Escenas")]
        public string escenaLogin = "Login";
        public string escenaEquipamiento = "Equipamiento";
        public string escenaSeleccionEquipo = "SeleccionEquipo";

        const string KeyVolumen = "ajustes_volumen";
        const string KeyMusica = "ajustes_musica";

        RectTransform _zona;
        Text _txtJugador;
        GridLayoutGroup _rejilla;
        RectTransform _rejillaRect;
        Aviso _aviso;
        GameObject _cargando;

        GameObject _vPartidas, _vPerfil, _vAjustes;
        Text _txtPerfil;

        // ───────────────────────────────────────────────────────────
        // CICLO DE VIDA
        // ───────────────────────────────────────────────────────────

        async void Start()
        {
            AudioListener.volume = PlayerPrefs.GetFloat(KeyVolumen, 1f);
            ConstruirUI();
            Cargando(true);
            try
            {
                if (!await JugadorService.AsegurarSesionAsync())
                {
                    IrA(escenaLogin);
                    return;
                }
                await JugadorService.CargarPerfilAsync();
            }
            catch (Exception e)
            {
                _aviso.Mostrar(Tareas.Mensaje(e), 5f, true);
            }
            finally { Cargando(false); }
            PintarJugador();
        }

        void Update()
        {
            // Rejilla del menú: 3x2 en horizontal, 2x3 en vertical.
            if (_rejillaRect != null)
            {
                var r = _rejillaRect.rect;
                bool horizontal = r.width >= r.height;
                int cols = horizontal ? 3 : 2, filas = horizontal ? 2 : 3;
                var s = _rejilla.spacing;
                _rejilla.constraintCount = cols;
                _rejilla.cellSize = new Vector2(Mathf.Max(100, (r.width - s.x * (cols - 1)) / cols),
                                                Mathf.Max(80, (r.height - s.y * (filas - 1)) / filas));
            }
        }

        void PintarJugador()
        {
            var p = JugadorService.Perfil;
            _txtJugador.text = p == null ? "" : $"{p.alias}   ·   Nivel {p.nivel}   ·   Oro {p.dinero}";
        }

        // ───────────────────────────────────────────────────────────
        // CONSTRUCCIÓN
        // ───────────────────────────────────────────────────────────

        void ConstruirUI()
        {
            _zona = Lienzo(transform, "MenuCanvas", 0, conFondo: true);

            // Barra superior
            var barra = Fila("Barra", _zona, 20);
            Anclar(barra, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -130), new Vector2(40, 20));
            barra.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            var titulo = Texto("Titulo", barra, "Dungeon Beast Instincts", 54, Primario, TextAnchor.MiddleLeft, true);
            Flexible(titulo.gameObject);
            _txtJugador = Texto("Jugador", barra, "", 34, TextoCol, TextAnchor.MiddleRight);
            Flexible(_txtJugador.gameObject);

            // Rejilla de opciones
            _rejillaRect = Nodo("Opciones", _zona);
            Anclar(_rejillaRect, Vector2.zero, Vector2.one, new Vector2(60, 60), new Vector2(60, 170));
            _rejilla = _rejillaRect.gameObject.AddComponent<GridLayoutGroup>();
            _rejilla.spacing = new Vector2(30, 30);
            _rejilla.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _rejilla.childAlignment = TextAnchor.MiddleCenter;

            Tarjeta("Equipamiento", _rejillaRect, "EQUIPAMIENTO", "Equipa a tus personajes y elige 3 activos", new Color(0.55f, 0.30f, 0.12f), () => IrA(escenaEquipamiento));
            Tarjeta("Partidas", _rejillaRect, "PARTIDAS", "Campaña, cooperativo y competitivo", Primario, () => _vPartidas.SetActive(true));
            Tarjeta("Ranking", _rejillaRect, "RANKING", "Próximamente", BotonGris, () => _aviso.Mostrar("El ranking llegará pronto."));
            Tarjeta("Amigos", _rejillaRect, "AMIGOS", "Próximamente", BotonGris, () => _aviso.Mostrar("Los amigos llegarán pronto."));
            Tarjeta("Perfil", _rejillaRect, "PERFIL", "Tu cuenta y progreso", new Color(0.22f, 0.35f, 0.55f), AbrirPerfil);
            Tarjeta("Ajustes", _rejillaRect, "AJUSTES", "Sonido y sesión", new Color(0.30f, 0.30f, 0.36f), () => _vAjustes.SetActive(true));

            var lienzo = _zona.parent;
            ConstruirPartidas(lienzo);
            ConstruirPerfil(lienzo);
            ConstruirAjustes(lienzo);

            var velo = Imagen("Cargando", lienzo, Velo);
            Estirar(velo.rectTransform);
            Estirar(Texto("Texto", velo.transform, "Cargando...", 48, TextoCol).rectTransform);
            _cargando = velo.gameObject;
            _aviso = Aviso.Crear(lienzo);
        }

        void ConstruirPartidas(Transform lienzo)
        {
            var col = Ventana("VentanaPartidas", lienzo, new Vector2(1700, 720), out _vPartidas);
            var t = Texto("Titulo", col, "PARTIDAS", 56, Dorado, TextAnchor.MiddleCenter, true);
            Alto(t.gameObject, 90);

            var fila = Fila("Modos", col, 24);
            Alto(fila.gameObject, 420);
            fila.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            foreach (ModoJuego m in Enum.GetValues(typeof(ModoJuego)))
            {
                var modo = m;
                var disponible = ModoJuegoInfo.Disponible(m);
                var color = !disponible ? BotonGris
                          : m == ModoJuego.Cooperativo ? new Color(0.20f, 0.45f, 0.80f)
                          : m == ModoJuego.Competitivo ? new Color(0.70f, 0.20f, 0.25f)
                          : new Color(0.85f, 0.55f, 0.20f);
                var b = Tarjeta("Modo_" + m, fila, ModoJuegoInfo.Nombre(m).ToUpperInvariant(),
                                ModoJuegoInfo.Descripcion(m), color, () => ElegirModo(modo));
                b.interactable = disponible;
            }

            Espacio(col, 10);
            var volver = Boton("Volver", col, "VOLVER", BotonGris, TextoCol, 36, () => _vPartidas.SetActive(false));
            Alto(volver.gameObject, 100);
            _vPartidas.SetActive(false);
        }

        void ConstruirPerfil(Transform lienzo)
        {
            var col = Ventana("VentanaPerfil", lienzo, new Vector2(1000, 760), out _vPerfil);
            var t = Texto("Titulo", col, "PERFIL", 56, Dorado, TextAnchor.MiddleCenter, true);
            Alto(t.gameObject, 90);
            _txtPerfil = Texto("Datos", col, "", 38, TextoCol, TextAnchor.UpperLeft);
            _txtPerfil.resizeTextForBestFit = false;
            _txtPerfil.verticalOverflow = VerticalWrapMode.Overflow;
            Flexible(_txtPerfil.gameObject, 1, 1);
            var salir = Boton("CerrarSesion", col, "CERRAR SESIÓN", new Color(0.55f, 0.18f, 0.18f), Color.white, 36, CerrarSesion);
            Alto(salir.gameObject, 100);
            var volver = Boton("Volver", col, "VOLVER", BotonGris, TextoCol, 36, () => _vPerfil.SetActive(false));
            Alto(volver.gameObject, 100);
            _vPerfil.SetActive(false);
        }

        void ConstruirAjustes(Transform lienzo)
        {
            var col = Ventana("VentanaAjustes", lienzo, new Vector2(1000, 680), out _vAjustes);
            var t = Texto("Titulo", col, "AJUSTES", 56, Dorado, TextAnchor.MiddleCenter, true);
            Alto(t.gameObject, 90);

            Deslizador(col, "Volumen general", KeyVolumen, v => AudioListener.volume = v);
            Deslizador(col, "Música", KeyMusica, null);

            var hueco = Nodo("Hueco", col);
            Flexible(hueco.gameObject, 1, 1);
            var salir = Boton("CerrarSesion", col, "CERRAR SESIÓN", new Color(0.55f, 0.18f, 0.18f), Color.white, 36, CerrarSesion);
            Alto(salir.gameObject, 100);
            var volver = Boton("Volver", col, "VOLVER", BotonGris, TextoCol, 36, () => _vAjustes.SetActive(false));
            Alto(volver.gameObject, 100);
            _vAjustes.SetActive(false);
        }

        void Deslizador(Transform padre, string etiqueta, string clave, Action<float> alCambiar)
        {
            var fila = Fila("Ajuste_" + clave, padre, 24);
            Alto(fila.gameObject, 90);
            var t = Texto("Etiqueta", fila, etiqueta, 36, TextoCol, TextAnchor.MiddleLeft);
            Ancho(t.gameObject, 340);

            var raiz = Nodo("Slider", fila);
            Flexible(raiz.gameObject);
            var fondo = Imagen("Fondo", raiz, Campo);
            Anclar(fondo.rectTransform, new Vector2(0, 0.4f), new Vector2(1, 0.6f));
            var area = Nodo("Relleno", raiz);
            Anclar(area, new Vector2(0, 0.4f), new Vector2(1, 0.6f));
            var relleno = Imagen("Barra", area, Primario);
            Estirar(relleno.rectTransform);
            var areaAsa = Nodo("AreaAsa", raiz);
            Anclar(areaAsa, Vector2.zero, Vector2.one, new Vector2(20, 0), new Vector2(20, 0));
            var asa = Imagen("Asa", areaAsa, Color.white);
            asa.rectTransform.sizeDelta = new Vector2(40, 0);

            var s = raiz.gameObject.AddComponent<Slider>();
            s.fillRect = relleno.rectTransform;
            s.handleRect = asa.rectTransform;
            s.targetGraphic = asa;
            s.minValue = 0; s.maxValue = 1;
            s.value = PlayerPrefs.GetFloat(clave, 1f);
            s.onValueChanged.AddListener(v =>
            {
                PlayerPrefs.SetFloat(clave, v);
                alCambiar?.Invoke(v);
            });
        }

        // ───────────────────────────────────────────────────────────
        // PERFIL
        // ───────────────────────────────────────────────────────────

        void AbrirPerfil()
        {
            var p = JugadorService.Perfil;
            _txtPerfil.text = p == null
                ? "No se ha podido cargar el perfil."
                : $"Alias:  {p.alias}\n\nCuenta:  {(p.invitado ? "Invitado" : "Registrada")}\n\n" +
                  $"Nivel:  {p.nivel}\n\nExperiencia:  {p.experiencia}\n\nOro:  {p.dinero}";
            _vPerfil.SetActive(true);
        }

        void CerrarSesion()
        {
            PlayerPrefs.Save();
            JugadorService.CerrarSesion();
            IrA(escenaLogin);
        }

        // ───────────────────────────────────────────────────────────
        // PARTIDAS
        // ───────────────────────────────────────────────────────────

        /// Se eligen los personajes primero; la sala se crea o se busca después.
        void ElegirModo(ModoJuego modo)
        {
            _vPartidas.SetActive(false);
            SesionPartida.Modo = modo;
            SesionPartida.SalaId = null;
            IrA(escenaSeleccionEquipo);
        }

        // ───────────────────────────────────────────────────────────
        // AYUDANTES
        // ───────────────────────────────────────────────────────────

        void Cargando(bool si)
        {
            if (_cargando == null) return;
            _cargando.SetActive(si);
            _cargando.transform.SetAsLastSibling();
        }

        void IrA(string escena)
        {
            if (string.IsNullOrEmpty(escena) || !Application.CanStreamedLevelBeLoaded(escena))
            {
                _aviso.Mostrar($"La escena '{escena}' no está en Build Settings.", 5f, true);
                return;
            }
            SceneManager.LoadScene(escena);
        }
    }
}
