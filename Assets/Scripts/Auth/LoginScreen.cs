// Assets/Scripts/Auth/LoginScreen.cs
//
// Pantalla de login contra Firebase, igual que la de WarZero (loginBody.dart):
//   · Logo arriba
//   · Correo y contraseña (con botón para ver/ocultar)
//   · "¿Olvidaste tu contraseña?" → diálogo que envía el enlace de recuperación
//   · "Recuérdame"
//   · Mensaje de error en rojo
//   · "Iniciar sesión"
//   · "¿Nuevo usuario? Regístrate" → panel de registro (alias, correo,
//     contraseña, confirmar)
//   · "Jugar como invitado" (usuario anónimo), oculto si ya se es invitado
//
// La interfaz se construye por código al arrancar, así que basta con un
// GameObject vacío con este componente en la escena (lo crea el menú
// Tools > Beast Instincts > Crear escena de Login).

using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BeastInstincts.Auth
{
    public class LoginScreen : MonoBehaviour
    {
        [Tooltip("Escena que se carga tras iniciar sesión.")]
        public string escenaSiguiente = "CharacterCreation";

        [Tooltip("Logo opcional. Si está vacío se busca Resources/logo y, si no existe, se muestra el nombre del juego.")]
        public Sprite logo;

        [Tooltip("Si hay sesión guardada y 'Recuérdame' estaba marcado, entra directamente.")]
        public bool entrarAutomaticamente = true;

        // PlayerPrefs (como SharedPreferences en WarZero)
        const string KeyRecordar = "remember_me";
        const string KeyEmail = "saved_email";

        // Colores
        static readonly Color ColFondo = new Color(0.08f, 0.07f, 0.10f);
        static readonly Color ColCampo = new Color(0.16f, 0.15f, 0.19f);
        static readonly Color ColPrimario = new Color(0.80f, 0.35f, 0.12f);
        static readonly Color ColTexto = new Color(0.93f, 0.93f, 0.93f);
        static readonly Color ColGris = new Color(0.62f, 0.62f, 0.62f);
        static readonly Color ColError = new Color(0.95f, 0.30f, 0.30f);

        readonly FirebaseAuthService _auth = FirebaseAuthService.Instancia;
        Font _fuente;

        // Login
        GameObject _panelLogin;
        InputField _email, _pass;
        Toggle _recordar;
        Text _errorLogin;
        Button _btnEntrar, _btnOlvide, _btnRegistro, _btnInvitado;
        Text _txtBtnEntrar;
        GameObject _bloqueInvitado;

        // Registro
        GameObject _panelRegistro;
        Text _tituloRegistro, _errorRegistro, _txtBtnRegistrar;
        InputField _regAlias, _regEmail, _regPass, _regConfirmar;
        Button _btnRegistrar;

        // Diálogo recuperar
        GameObject _dialogo;
        InputField _dlgEmail;
        Text _dlgError, _txtBtnEnviar;
        Button _btnEnviar, _btnCancelar;

        // Aviso inferior (snackbar)
        GameObject _aviso;
        Text _txtAviso;
        float _avisoHasta;

        bool _cargando;

        // ───────────────────────────────────────────────────────────
        // CICLO DE VIDA
        // ───────────────────────────────────────────────────────────

        async void Start()
        {
            _fuente = CargarFuente();
            if (logo == null) logo = Resources.Load<Sprite>("logo");
            ConstruirUI();
            CargarCredencialesGuardadas();

            PonerCargando(true);
            try
            {
                await _auth.InicializarAsync();
            }
            catch (Exception e)
            {
                MostrarError(_errorLogin, e.Message);
                PonerCargando(false);
                return;
            }
            PonerCargando(false);
            _bloqueInvitado.SetActive(!_auth.EsInvitado);

            // Firebase guarda la sesión en el dispositivo: si el jugador marcó
            // "Recuérdame" y la sesión sigue viva, se entra sin pedir nada.
            if (entrarAutomaticamente && PlayerPrefs.GetInt(KeyRecordar, 0) == 1 &&
                _auth.UsuarioActual != null && !_auth.EsInvitado)
            {
                IrAlJuego();
            }
        }

        void Update()
        {
            if (_aviso != null && _aviso.activeSelf && Time.unscaledTime > _avisoHasta)
                _aviso.SetActive(false);
        }

        void CargarCredencialesGuardadas()
        {
            if (PlayerPrefs.GetInt(KeyRecordar, 0) != 1) return;
            _email.text = PlayerPrefs.GetString(KeyEmail, "");
            _recordar.isOn = true;
        }

        // ───────────────────────────────────────────────────────────
        // ACCIONES
        // ───────────────────────────────────────────────────────────

        async void IniciarSesion()
        {
            if (_cargando) return;
            MostrarError(_errorLogin, null);
            PonerCargando(true);
            try
            {
                await _auth.IniciarSesionAsync(_email.text.Trim(), _pass.text);

                // Gestión de "Recuérdame"
                if (_recordar.isOn)
                {
                    PlayerPrefs.SetInt(KeyRecordar, 1);
                    PlayerPrefs.SetString(KeyEmail, _email.text.Trim());
                }
                else
                {
                    PlayerPrefs.DeleteKey(KeyRecordar);
                    PlayerPrefs.DeleteKey(KeyEmail);
                }
                PlayerPrefs.Save();
                IrAlJuego();
            }
            catch (Exception e)
            {
                MostrarError(_errorLogin, e.Message);
            }
            finally
            {
                PonerCargando(false);
            }
        }

        /// MODO INVITADO: jugar sin registrarse.
        async void JugarComoInvitado()
        {
            if (_cargando) return;
            MostrarError(_errorLogin, null);
            PonerCargando(true);
            try
            {
                await _auth.EntrarComoInvitadoAsync();
                IrAlJuego();
            }
            catch (Exception e)
            {
                MostrarError(_errorLogin, e.Message);
            }
            finally
            {
                PonerCargando(false);
            }
        }

        async void Registrar()
        {
            if (_cargando) return;
            var alias = _regAlias.text.Trim();
            var email = _regEmail.text.Trim();
            var pass = _regPass.text;
            var confirmar = _regConfirmar.text;

            if (alias.Length == 0 || email.Length == 0 || pass.Length == 0 || confirmar.Length == 0)
            { MostrarError(_errorRegistro, "Rellena todos los campos"); return; }
            if (alias.Length < 3)
            { MostrarError(_errorRegistro, "El alias debe tener al menos 3 caracteres"); return; }
            if (pass != confirmar)
            { MostrarError(_errorRegistro, "Las contraseñas no coinciden"); return; }

            MostrarError(_errorRegistro, null);
            var eraInvitado = _auth.EsInvitado;
            PonerCargando(true);
            try
            {
                await _auth.RegistrarAsync(email, pass, alias);
                if (eraInvitado) MostrarAviso("¡Cuenta creada! Tu progreso se ha guardado.", 3f);
                IrAlJuego();
            }
            catch (Exception e)
            {
                MostrarError(_errorRegistro, e.Message);
            }
            finally
            {
                PonerCargando(false);
            }
        }

        async void EnviarRecuperacion()
        {
            var email = _dlgEmail.text.Trim();
            if (!email.Contains("@") || !email.Contains("."))
            {
                MostrarError(_dlgError, "Introduce un correo electrónico válido.");
                return;
            }
            MostrarError(_dlgError, null);
            _btnEnviar.interactable = _btnCancelar.interactable = _dlgEmail.interactable = false;
            _txtBtnEnviar.text = "Enviando...";
            try
            {
                await _auth.EnviarRecuperacionPasswordAsync(email);
                _dialogo.SetActive(false);
                MostrarAviso($"Si existe una cuenta con {email}, recibirás un correo para crear una contraseña nueva. Revisa también la carpeta de spam.", 6f);
            }
            catch (Exception e)
            {
                MostrarError(_dlgError, e.Message);
            }
            finally
            {
                _btnEnviar.interactable = _btnCancelar.interactable = _dlgEmail.interactable = true;
                _txtBtnEnviar.text = "Enviar enlace";
            }
        }

        void AbrirOlvide()
        {
            _dlgEmail.text = _email.text.Trim();
            MostrarError(_dlgError, null);
            _dialogo.SetActive(true);
            if (string.IsNullOrEmpty(_dlgEmail.text)) _dlgEmail.ActivateInputField();
        }

        void MostrarRegistro(bool mostrar)
        {
            MostrarError(_errorRegistro, null);
            MostrarError(_errorLogin, null);
            _tituloRegistro.text = _auth.EsInvitado ? "Crear cuenta" : "Registro de Usuario";
            if (mostrar && string.IsNullOrEmpty(_regEmail.text)) _regEmail.text = _email.text.Trim();
            _panelRegistro.SetActive(mostrar);
            _panelLogin.SetActive(!mostrar);
        }

        void IrAlJuego()
        {
            if (string.IsNullOrEmpty(escenaSiguiente))
            {
                Debug.LogWarning("[Login] No hay escena siguiente configurada.");
                return;
            }
            SceneManager.LoadScene(escenaSiguiente);
        }

        // ───────────────────────────────────────────────────────────
        // ESTADO DE LA UI
        // ───────────────────────────────────────────────────────────

        void PonerCargando(bool cargando)
        {
            _cargando = cargando;
            foreach (var b in new[] { _btnEntrar, _btnOlvide, _btnRegistro, _btnInvitado, _btnRegistrar })
                if (b != null) b.interactable = !cargando;
            _txtBtnEntrar.text = cargando ? "Cargando..." : "Iniciar sesión";
            _txtBtnRegistrar.text = cargando ? "Cargando..." : "Registrar";
        }

        static void MostrarError(Text t, string mensaje)
        {
            t.text = mensaje ?? "";
            t.gameObject.SetActive(!string.IsNullOrEmpty(mensaje));
        }

        void MostrarAviso(string texto, float segundos)
        {
            _txtAviso.text = texto;
            _aviso.SetActive(true);
            _avisoHasta = Time.unscaledTime + segundos;
        }

        // ───────────────────────────────────────────────────────────
        // CONSTRUCCIÓN DE LA INTERFAZ
        // ───────────────────────────────────────────────────────────

        void ConstruirUI()
        {
            AsegurarEventSystem();

            var canvasGO = new GameObject("LoginCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;

            var fondo = Imagen("Fondo", canvasGO.transform, ColFondo);
            Estirar(fondo.rectTransform);

            var zonaSegura = new GameObject("ZonaSegura", typeof(RectTransform), typeof(SafeArea));
            zonaSegura.transform.SetParent(canvasGO.transform, false);
            Estirar((RectTransform)zonaSegura.transform);

            ConstruirPanelLogin(zonaSegura.transform);
            ConstruirPanelRegistro(zonaSegura.transform);
            ConstruirDialogo(canvasGO.transform);
            ConstruirAviso(canvasGO.transform);

            _panelRegistro.SetActive(false);
            _dialogo.SetActive(false);
            _aviso.SetActive(false);
        }

        void ConstruirPanelLogin(Transform padre)
        {
            _panelLogin = Columna("PanelLogin", padre);
            var col = _panelLogin.transform;

            // Imagen superior
            if (logo != null)
            {
                var img = Imagen("Logo", col, Color.white);
                img.sprite = logo;
                img.preserveAspect = true;
                Alto(img.gameObject, 300);
            }
            else
            {
                var t = Texto("Titulo", col, "Dungeon\nBeast Instincts", 72, ColPrimario, TextAnchor.MiddleCenter);
                t.fontStyle = FontStyle.Bold;
                Alto(t.gameObject, 300);
            }
            Espacio(col, 60);

            _email = Campo("Correo", col, "Correo electrónico", InputField.ContentType.EmailAddress);
            Espacio(col, 30);

            // Contraseña + botón ver/ocultar
            var filaPass = new GameObject("FilaContrasena", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            filaPass.transform.SetParent(col, false);
            var h = filaPass.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 16; h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandHeight = true; h.childForceExpandWidth = false;
            Alto(filaPass, 130);
            _pass = Campo("Contrasena", filaPass.transform, "Contraseña", InputField.ContentType.Password);
            _pass.GetComponent<LayoutElement>().flexibleWidth = 1;
            var btnVer = Boton("Ver", filaPass.transform, "Ver", ColCampo, ColTexto, 40);
            btnVer.GetComponent<LayoutElement>().preferredWidth = 200;
            var txtVer = btnVer.GetComponentInChildren<Text>();
            btnVer.onClick.AddListener(() =>
            {
                var oculto = _pass.contentType == InputField.ContentType.Password;
                _pass.contentType = oculto ? InputField.ContentType.Standard : InputField.ContentType.Password;
                _pass.ForceLabelUpdate();
                txtVer.text = oculto ? "Ocultar" : "Ver";
            });

            // "¿Olvidaste tu contraseña?" alineado a la derecha
            _btnOlvide = Enlace("Olvide", col, "¿Olvidaste tu contraseña?", TextAnchor.MiddleRight);
            _btnOlvide.onClick.AddListener(AbrirOlvide);

            _recordar = Casilla("Recuerdame", col, "Recuérdame");

            _errorLogin = Texto("Error", col, "", 38, ColError, TextAnchor.MiddleCenter);
            Alto(_errorLogin.gameObject, 110);
            _errorLogin.gameObject.SetActive(false);
            Espacio(col, 30);

            _btnEntrar = Boton("Entrar", col, "Iniciar sesión", ColPrimario, Color.white, 48);
            Alto(_btnEntrar.gameObject, 140);
            _txtBtnEntrar = _btnEntrar.GetComponentInChildren<Text>();
            _btnEntrar.onClick.AddListener(IniciarSesion);
            Espacio(col, 20);

            _btnRegistro = Enlace("Registro", col, "¿Nuevo usuario? Regístrate", TextAnchor.MiddleCenter);
            _btnRegistro.onClick.AddListener(() => MostrarRegistro(true));

            // Modo invitado
            _bloqueInvitado = Columna("Invitado", col, centrar: false);
            var inv = _bloqueInvitado.transform;
            Espacio(inv, 16);
            var divisor = Imagen("Divisor", inv, new Color(1, 1, 1, 0.15f));
            Alto(divisor.gameObject, 3);
            Espacio(inv, 30);
            _btnInvitado = Boton("JugarInvitado", inv, "Jugar como invitado", new Color(0, 0, 0, 0), ColPrimario, 44);
            var borde = _btnInvitado.gameObject.AddComponent<Outline>();
            borde.effectColor = ColPrimario; borde.effectDistance = new Vector2(3, -3);
            Alto(_btnInvitado.gameObject, 130);
            _btnInvitado.onClick.AddListener(JugarComoInvitado);
            Espacio(inv, 12);
            var ayuda = Texto("Ayuda", inv, "Sin registro. Podrás crear una cuenta más tarde y conservar tu progreso.", 32, ColGris, TextAnchor.MiddleCenter);
            Alto(ayuda.gameObject, 90);
        }

        void ConstruirPanelRegistro(Transform padre)
        {
            _panelRegistro = Columna("PanelRegistro", padre);
            var col = _panelRegistro.transform;

            _tituloRegistro = Texto("Titulo", col, "Registro de Usuario", 64, ColTexto, TextAnchor.MiddleCenter);
            _tituloRegistro.fontStyle = FontStyle.Bold;
            Alto(_tituloRegistro.gameObject, 140);
            Espacio(col, 40);

            _regAlias = Campo("Alias", col, "Alias", InputField.ContentType.Standard);
            Espacio(col, 30);
            _regEmail = Campo("Correo", col, "Correo electrónico", InputField.ContentType.EmailAddress);
            Espacio(col, 30);
            _regPass = Campo("Contrasena", col, "Contraseña", InputField.ContentType.Password);
            Espacio(col, 30);
            _regConfirmar = Campo("Confirmar", col, "Confirmar contraseña", InputField.ContentType.Password);
            Espacio(col, 20);

            _errorRegistro = Texto("Error", col, "", 38, ColError, TextAnchor.MiddleCenter);
            Alto(_errorRegistro.gameObject, 110);
            _errorRegistro.gameObject.SetActive(false);
            Espacio(col, 30);

            _btnRegistrar = Boton("Registrar", col, "Registrar", ColPrimario, Color.white, 48);
            Alto(_btnRegistrar.gameObject, 140);
            _txtBtnRegistrar = _btnRegistrar.GetComponentInChildren<Text>();
            _btnRegistrar.onClick.AddListener(Registrar);
            Espacio(col, 20);

            var volver = Enlace("Volver", col, "¿Ya tienes cuenta? Iniciar sesión", TextAnchor.MiddleCenter);
            volver.onClick.AddListener(() => MostrarRegistro(false));
        }

        void ConstruirDialogo(Transform padre)
        {
            _dialogo = new GameObject("DialogoRecuperar", typeof(RectTransform), typeof(Image));
            _dialogo.transform.SetParent(padre, false);
            Estirar((RectTransform)_dialogo.transform);
            _dialogo.GetComponent<Image>().color = new Color(0, 0, 0, 0.7f);

            var caja = new GameObject("Caja", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            caja.transform.SetParent(_dialogo.transform, false);
            var rt = (RectTransform)caja.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(940, 0);
            caja.GetComponent<Image>().color = ColCampo;
            var v = caja.GetComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(50, 50, 50, 50);
            v.spacing = 24;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            caja.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var titulo = Texto("Titulo", caja.transform, "Recuperar contraseña", 52, ColTexto, TextAnchor.MiddleLeft);
            titulo.fontStyle = FontStyle.Bold;
            Alto(titulo.gameObject, 80);
            var texto = Texto("Texto", caja.transform, "Escribe el correo de tu cuenta y te enviaremos un enlace para crear una contraseña nueva.", 36, ColGris, TextAnchor.UpperLeft);
            Alto(texto.gameObject, 110);
            _dlgEmail = Campo("Correo", caja.transform, "Correo electrónico", InputField.ContentType.EmailAddress);
            _dlgEmail.image.color = ColFondo;
            _dlgError = Texto("Error", caja.transform, "", 34, ColError, TextAnchor.MiddleLeft);
            Alto(_dlgError.gameObject, 60);
            _dlgError.gameObject.SetActive(false);

            var fila = new GameObject("Botones", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            fila.transform.SetParent(caja.transform, false);
            var h = fila.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 24; h.childAlignment = TextAnchor.MiddleRight;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = true;
            Alto(fila, 110);
            _btnCancelar = Boton("Cancelar", fila.transform, "Cancelar", new Color(0, 0, 0, 0), ColPrimario, 40);
            _btnCancelar.GetComponent<LayoutElement>().preferredWidth = 260;
            _btnCancelar.onClick.AddListener(() => _dialogo.SetActive(false));
            _btnEnviar = Boton("Enviar", fila.transform, "Enviar enlace", ColPrimario, Color.white, 40);
            _btnEnviar.GetComponent<LayoutElement>().preferredWidth = 340;
            _txtBtnEnviar = _btnEnviar.GetComponentInChildren<Text>();
            _btnEnviar.onClick.AddListener(EnviarRecuperacion);
        }

        void ConstruirAviso(Transform padre)
        {
            _aviso = new GameObject("Aviso", typeof(RectTransform), typeof(Image));
            _aviso.transform.SetParent(padre, false);
            var rt = (RectTransform)_aviso.transform;
            rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(1, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.offsetMin = new Vector2(40, 60); rt.offsetMax = new Vector2(-40, 260);
            _aviso.GetComponent<Image>().color = new Color(0.22f, 0.22f, 0.25f, 0.97f);
            _txtAviso = Texto("Texto", _aviso.transform, "", 34, ColTexto, TextAnchor.MiddleLeft);
            var trt = _txtAviso.rectTransform;
            Estirar(trt);
            trt.offsetMin = new Vector2(36, 16); trt.offsetMax = new Vector2(-36, -16);
            _txtAviso.raycastTarget = false;
            _aviso.GetComponent<Image>().raycastTarget = false;
        }

        // ───────────────────────────────────────────────────────────
        // AYUDANTES DE UI
        // ───────────────────────────────────────────────────────────

        static Font CargarFuente()
        {
            // Unity 2022.2+ usa LegacyRuntime.ttf; las versiones anteriores Arial.ttf.
            Font f = null;
            try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
            if (f == null) try { f = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { }
            return f;
        }

        static void AsegurarEventSystem()
        {
#if UNITY_2023_1_OR_NEWER
            if (FindFirstObjectByType<EventSystem>() != null) return;
#else
            if (FindObjectOfType<EventSystem>() != null) return;
#endif
            var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        static void Estirar(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static void Alto(GameObject go, float alto)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.preferredHeight = alto;
            le.minHeight = alto;
        }

        static void Espacio(Transform padre, float alto)
        {
            var go = new GameObject("Espacio", typeof(RectTransform));
            go.transform.SetParent(padre, false);
            Alto(go, alto);
        }

        /// Columna vertical centrada (equivale al Column de Flutter).
        static GameObject Columna(string nombre, Transform padre, bool centrar = true, float ancho = 900)
        {
            var go = new GameObject(nombre, typeof(RectTransform), typeof(VerticalLayoutGroup));
            go.transform.SetParent(padre, false);
            var rt = (RectTransform)go.transform;
            if (centrar)
            {
                go.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(ancho, 0);
            }
            var v = go.GetComponent<VerticalLayoutGroup>();
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            v.childAlignment = TextAnchor.UpperCenter;
            return go;
        }

        static Image Imagen(string nombre, Transform padre, Color color)
        {
            var go = new GameObject(nombre, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(padre, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            return img;
        }

        Text Texto(string nombre, Transform padre, string texto, int tam, Color color, TextAnchor alineacion)
        {
            var go = new GameObject(nombre, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(padre, false);
            var t = go.GetComponent<Text>();
            t.font = _fuente;
            t.text = texto;
            t.fontSize = tam;
            t.color = color;
            t.alignment = alineacion;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        InputField Campo(string nombre, Transform padre, string etiqueta, InputField.ContentType tipo)
        {
            var go = new GameObject(nombre, typeof(RectTransform), typeof(Image), typeof(InputField));
            go.transform.SetParent(padre, false);
            Alto(go, 130);
            var img = go.GetComponent<Image>();
            img.color = ColCampo;

            var marcador = Texto("Marcador", go.transform, etiqueta, 42, ColGris, TextAnchor.MiddleLeft);
            marcador.fontStyle = FontStyle.Italic;
            var texto = Texto("Texto", go.transform, "", 42, ColTexto, TextAnchor.MiddleLeft);
            texto.supportRichText = false;
            texto.horizontalOverflow = HorizontalWrapMode.Overflow;
            foreach (var rt in new[] { marcador.rectTransform, texto.rectTransform })
            {
                Estirar(rt);
                rt.offsetMin = new Vector2(36, 0); rt.offsetMax = new Vector2(-36, 0);
            }

            var input = go.GetComponent<InputField>();
            input.targetGraphic = img;
            input.textComponent = texto;
            input.placeholder = marcador;
            input.contentType = tipo;
            input.lineType = InputField.LineType.SingleLine;
            input.caretColor = ColTexto;
            input.customCaretColor = true;
            input.caretWidth = 3;
            return input;
        }

        Button Boton(string nombre, Transform padre, string texto, Color fondo, Color colorTexto, int tam)
        {
            var img = Imagen(nombre, padre, fondo);
            img.gameObject.AddComponent<LayoutElement>();
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colores = b.colors;
            colores.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);
            b.colors = colores;
            var t = Texto("Texto", img.transform, texto, tam, colorTexto, TextAnchor.MiddleCenter);
            t.fontStyle = FontStyle.Bold;
            Estirar(t.rectTransform);
            return b;
        }

        Button Enlace(string nombre, Transform padre, string texto, TextAnchor alineacion)
        {
            var t = Texto(nombre, padre, texto, 38, ColPrimario, alineacion);
            Alto(t.gameObject, 90);
            var b = t.gameObject.AddComponent<Button>();
            b.targetGraphic = t;
            return b;
        }

        Toggle Casilla(string nombre, Transform padre, string texto)
        {
            var go = new GameObject(nombre, typeof(RectTransform), typeof(Toggle));
            go.transform.SetParent(padre, false);
            Alto(go, 90);

            var caja = Imagen("Caja", go.transform, ColCampo);
            var crt = caja.rectTransform;
            crt.anchorMin = crt.anchorMax = new Vector2(0, 0.5f);
            crt.pivot = new Vector2(0, 0.5f);
            crt.sizeDelta = new Vector2(64, 64);
            crt.anchoredPosition = new Vector2(10, 0);

            var marca = Imagen("Marca", caja.transform, ColPrimario);
            Estirar(marca.rectTransform);
            marca.rectTransform.offsetMin = new Vector2(12, 12);
            marca.rectTransform.offsetMax = new Vector2(-12, -12);

            var etiqueta = Texto("Etiqueta", go.transform, texto, 40, ColTexto, TextAnchor.MiddleLeft);
            Estirar(etiqueta.rectTransform);
            etiqueta.rectTransform.offsetMin = new Vector2(100, 0);

            var toggle = go.GetComponent<Toggle>();
            toggle.targetGraphic = caja;
            toggle.graphic = marca;
            toggle.isOn = false;
            return toggle;
        }
    }
}
