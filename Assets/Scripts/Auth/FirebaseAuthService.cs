// Assets/Scripts/Auth/FirebaseAuthService.cs
//
// Servicio de autenticación contra Firebase. Es la versión Unity del
// FirebaseCrudService de WarZero (login, registro, invitado y recuperación
// de contraseña) con el mismo perfil de jugador en Firestore:
//   Jugadores/{uid} → { alias, invitado, nivel, experiencia, dinero, fechaRegistro }
//
// Requiere el Firebase Unity SDK (FirebaseAuth y FirebaseFirestore) y los
// ficheros google-services.json / GoogleService-Info.plist dentro de Assets/.
// En Firebase Console hay que activar los proveedores "Correo/contraseña" y
// "Anónimo".
//
// Todo el código de Firebase se compila solo con el símbolo de scripting
// BEAST_FIREBASE (Project Settings > Player > Scripting Define Symbols), el
// mismo que usa el administrador de personajes. Sin él se usa una versión
// vacía que avisa de que Firebase no está configurado, así el proyecto
// compila aunque todavía no se haya importado el SDK.

#if BEAST_FIREBASE
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Firestore;
using UnityEngine;

namespace BeastInstincts.Auth
{
    /// Error de autenticación ya traducido a un mensaje para el jugador.
    public class AuthException : Exception
    {
        public AuthException(string mensaje) : base(mensaje) { }
    }

    public class FirebaseAuthService
    {
        static FirebaseAuthService _instancia;
        public static FirebaseAuthService Instancia => _instancia ??= new FirebaseAuthService();

        const string ColeccionJugadores = "Jugadores";

        FirebaseAuth _auth;
        FirebaseFirestore _db;

        public bool Listo { get; private set; }
        public FirebaseUser UsuarioActual => _auth?.CurrentUser;
        public bool HaySesion => UsuarioActual != null;
        public bool EsInvitado => UsuarioActual != null && UsuarioActual.IsAnonymous;

        // ───────────────────────────────────────────────────────────
        // INICIALIZACIÓN
        // ───────────────────────────────────────────────────────────

        /// Comprueba las dependencias de Google Play Services y crea las
        /// instancias de Auth y Firestore. Hay que llamarlo antes que nada.
        public async Task InicializarAsync()
        {
            if (Listo) return;
            var estado = await FirebaseApp.CheckAndFixDependenciesAsync();
            if (estado != DependencyStatus.Available)
                throw new AuthException($"No se pudo iniciar Firebase ({estado}).");

            _auth = FirebaseAuth.DefaultInstance;
            _db = BeastFirestore.Instancia;
            Listo = true;
        }

        // ───────────────────────────────────────────────────────────
        // LOGIN
        // ───────────────────────────────────────────────────────────

        public async Task<FirebaseUser> IniciarSesionAsync(string email, string password)
        {
            try
            {
                var res = await _auth.SignInWithEmailAndPasswordAsync(email, password);
                var user = res.User;
                try
                {
                    // Cuentas cuyo registro se quedó a medias (Auth sí, perfil no).
                    var perfil = await ConLimite(Perfil(user.UserId).GetSnapshotAsync());
                    if (!perfil.Exists)
                    {
                        var alias = (user.DisplayName ?? "").Trim();
                        await CrearPerfilJugadorAsync(user, alias.Length == 0 ? "Jugador" : alias);
                    }
                }
                catch (Exception e)
                {
                    // No bloqueamos el login si falla.
                    Debug.LogWarning($"[Auth] No se pudo comprobar el perfil: {e.Message}");
                }
                return user;
            }
            catch (Exception e) { throw Traducir(e); }
        }

        // ───────────────────────────────────────────────────────────
        // REGISTRO
        // ───────────────────────────────────────────────────────────

        public async Task<FirebaseUser> RegistrarAsync(string email, string password, string alias)
        {
            var aliasFinal = string.IsNullOrWhiteSpace(alias) ? "Jugador" : alias.Trim();
            try
            {
                // INVITADO → CUENTA: se vincula el correo al usuario anónimo.
                // Mismo uid, así que conserva todo su progreso.
                var actual = _auth.CurrentUser;
                if (actual != null && actual.IsAnonymous)
                {
                    var cred = EmailAuthProvider.GetCredential(email, password);
                    var vinculado = (await actual.LinkWithCredentialAsync(cred)).User;
                    await ConLimite(Perfil(vinculado.UserId).SetAsync(new Dictionary<string, object>
                    {
                        { "alias", aliasFinal },
                        { "invitado", false },
                        { "fechaRegistro", FieldValue.ServerTimestamp },
                    }, SetOptions.MergeAll));
                    await PonerNombreAsync(vinculado, aliasFinal);
                    return vinculado;
                }

                FirebaseUser user;
                try
                {
                    user = (await _auth.CreateUserWithEmailAndPasswordAsync(email, password)).User;
                }
                catch (Exception e) when (Codigo(e) == AuthError.EmailAlreadyInUse)
                {
                    // Cuenta de Auth creada en un intento anterior cuyo perfil no
                    // se llegó a escribir: si la contraseña coincide, se completa.
                    var recuperada = await RecuperarRegistroIncompletoAsync(email, password, aliasFinal);
                    if (recuperada != null) return recuperada;
                    throw;
                }

                try
                {
                    await CrearPerfilJugadorAsync(user, aliasFinal);
                }
                catch
                {
                    // Sin perfil la cuenta queda inservible: se deshace.
                    try { await user.DeleteAsync(); } catch { _auth.SignOut(); }
                    throw;
                }
                await PonerNombreAsync(user, aliasFinal);
                return user;
            }
            catch (Exception e) { throw Traducir(e); }
        }

        async Task<FirebaseUser> RecuperarRegistroIncompletoAsync(string email, string password, string alias)
        {
            FirebaseUser user;
            try { user = (await _auth.SignInWithEmailAndPasswordAsync(email, password)).User; }
            catch { return null; }

            var snap = await ConLimite(Perfil(user.UserId).GetSnapshotAsync());
            if (snap.Exists)
            {
                // La cuenta está completa: no es un registro a medias.
                _auth.SignOut();
                return null;
            }
            await CrearPerfilJugadorAsync(user, alias);
            await PonerNombreAsync(user, alias);
            return user;
        }

        // ───────────────────────────────────────────────────────────
        // INVITADO
        // ───────────────────────────────────────────────────────────

        /// Entra sin cuenta con un usuario ANÓNIMO de Firebase. Requiere el
        /// proveedor "Anónimo" activado en Firebase Console.
        public async Task<FirebaseUser> EntrarComoInvitadoAsync()
        {
            try
            {
                var user = (await _auth.SignInAnonymouslyAsync()).User;
                var snap = await ConTokenNuevoAsync(user, () => ConLimite(Perfil(user.UserId).GetSnapshotAsync()));
                if (!snap.Exists)
                {
                    var uid = user.UserId;
                    var sufijo = uid.Length >= 4 ? uid.Substring(0, 4).ToUpperInvariant() : uid;
                    var alias = $"Invitado-{sufijo}";
                    await CrearPerfilJugadorAsync(user, alias, invitado: true);
                    await PonerNombreAsync(user, alias);
                }
                return user;
            }
            catch (Exception e) { throw Traducir(e); }
        }

        // ───────────────────────────────────────────────────────────
        // RECUPERAR CONTRASEÑA
        // ───────────────────────────────────────────────────────────

        /// Envía el correo de "crear contraseña nueva". Por seguridad NO revela
        /// si el correo existe.
        public async Task EnviarRecuperacionPasswordAsync(string email)
        {
            var e = (email ?? "").Trim();
            if (e.Length == 0) throw new AuthException("Introduce tu correo electrónico.");
            try
            {
                _auth.LanguageCode = "es";
                await _auth.SendPasswordResetEmailAsync(e);
            }
            catch (Exception ex)
            {
                if (Codigo(ex) == AuthError.UserNotFound) return;
                throw Traducir(ex);
            }
        }

        public void CerrarSesion() => _auth?.SignOut();

        // ───────────────────────────────────────────────────────────
        // PERFIL EN FIRESTORE
        // ───────────────────────────────────────────────────────────

        DocumentReference Perfil(string uid) => _db.Collection(ColeccionJugadores).Document(uid);

        /// Justo después de crear la cuenta Firestore puede ir sin el token nuevo
        /// y las reglas lo rechazan: se fuerza el token y se reintenta.
        async Task CrearPerfilJugadorAsync(FirebaseUser user, string alias, bool invitado = false)
        {
            var datos = new Dictionary<string, object>
            {
                { "alias", alias },
                { "invitado", invitado },
                { "dinero", 0 },
                { "imagenPerfil", "" },
                { "nivel", 1 },
                { "experiencia", 0 },
                { "fechaRegistro", FieldValue.ServerTimestamp },
            };
            await ConTokenNuevoAsync(user, async () => { await ConLimite(Perfil(user.UserId).SetAsync(datos)); return true; });
        }

        static async Task<T> ConTokenNuevoAsync<T>(FirebaseUser user, Func<Task<T>> op)
        {
            int[] esperas = { 0, 400, 1000, 2000 };
            Exception ultimo = null;
            foreach (var ms in esperas)
            {
                if (ms > 0) await Task.Delay(ms);
                try { await ConLimite(user.TokenAsync(true), 8); } catch { /* se reintenta igual */ }
                try { return await op(); }
                catch (AuthException) { throw; }
                catch (Exception e)
                {
                    ultimo = e;
                    var fe = Buscar<FirestoreException>(e);
                    if (fe == null || (fe.ErrorCode != FirestoreError.PermissionDenied &&
                                       fe.ErrorCode != FirestoreError.Unavailable))
                        throw;
                }
            }
            throw ultimo;
        }

        static async Task PonerNombreAsync(FirebaseUser user, string alias)
        {
            try { await user.UpdateUserProfileAsync(new UserProfile { DisplayName = alias }); }
            catch { /* no es crítico */ }
        }

        // ───────────────────────────────────────────────────────────
        // LÍMITE DE TIEMPO
        // ───────────────────────────────────────────────────────────

        const string SinFirestore =
            "No se pudo conectar con la base de datos. Comprueba que Firestore está creado " +
            "en Firebase Console (base de datos \"" + BeastFirestore.BaseDeDatos + "\") y que tienes conexión.";

        /// Firestore no falla si no puede llegar al servidor (por ejemplo, si la
        /// base de datos no existe): se queda esperando para siempre. Con esto,
        /// a los [segundos] da un error en vez de dejar la pantalla en "Cargando...".
        static async Task<T> ConLimite<T>(Task<T> tarea, int segundos = 15)
        {
            if (await Task.WhenAny(tarea, Task.Delay(segundos * 1000)) != tarea)
                throw new AuthException(SinFirestore);
            return await tarea;
        }

        static async Task ConLimite(Task tarea, int segundos = 15)
        {
            if (await Task.WhenAny(tarea, Task.Delay(segundos * 1000)) != tarea)
                throw new AuthException(SinFirestore);
            await tarea;
        }

        // ───────────────────────────────────────────────────────────
        // ERRORES (mismos textos que WarZero)
        // ───────────────────────────────────────────────────────────

        static T Buscar<T>(Exception e) where T : Exception
        {
            while (e != null)
            {
                if (e is T t) return t;
                if (e is AggregateException ag && ag.InnerExceptions.Count > 0) e = ag.InnerExceptions[0];
                else e = e.InnerException;
            }
            return null;
        }

        static AuthError? Codigo(Exception e)
        {
            var fe = Buscar<FirebaseException>(e);
            return fe == null ? (AuthError?)null : (AuthError)fe.ErrorCode;
        }

        static Exception Traducir(Exception e)
        {
            if (e is AuthException) return e;
            var codigo = Codigo(e);
            if (codigo == null)
            {
                var fs = Buscar<FirestoreException>(e);
                return new AuthException(fs != null ? fs.Message : "Ocurrió un error de autenticación.");
            }
            switch (codigo.Value)
            {
                case AuthError.InvalidEmail: return new AuthException("El correo electrónico no tiene un formato válido.");
                case AuthError.UserNotFound: return new AuthException("No existe una cuenta con ese correo.");
                case AuthError.WrongPassword: return new AuthException("La contraseña es incorrecta.");
                case AuthError.EmailAlreadyInUse: return new AuthException("Ya existe una cuenta registrada con ese correo.");
                case AuthError.WeakPassword: return new AuthException("La contraseña debe tener al menos 6 caracteres.");
                case AuthError.InvalidCredential: return new AuthException("Correo o contraseña incorrectos.");
                case AuthError.UserMismatch: return new AuthException("Las credenciales no corresponden a esta cuenta.");
                case AuthError.UserDisabled: return new AuthException("Esta cuenta está deshabilitada.");
                case AuthError.TooManyRequests: return new AuthException("Demasiados intentos. Espera unos minutos y vuelve a probar.");
                case AuthError.NetworkRequestFailed: return new AuthException("Sin conexión. Revisa tu red e inténtalo de nuevo.");
                case AuthError.MissingEmail: return new AuthException("Introduce tu correo electrónico.");
                case AuthError.CredentialAlreadyInUse: return new AuthException("Ese correo ya tiene una cuenta. Inicia sesión con ella o usa otro correo.");
                case AuthError.ProviderAlreadyLinked: return new AuthException("Esta partida de invitado ya está vinculada a una cuenta.");
                case AuthError.OperationNotAllowed: return new AuthException("Este modo de acceso no está disponible ahora mismo.");
                default:
                    var fe = Buscar<FirebaseException>(e);
                    return new AuthException(string.IsNullOrEmpty(fe?.Message) ? "Ocurrió un error de autenticación." : fe.Message);
            }
        }
    }
}
#else
using System;
using System.Threading.Tasks;

namespace BeastInstincts.Auth
{
    public class AuthException : Exception
    {
        public AuthException(string mensaje) : base(mensaje) { }
    }

    /// Versión sin Firebase: importa el SDK y añade BEAST_FIREBASE para activarlo.
    public class FirebaseAuthService
    {
        const string SinFirebase =
            "Firebase no está activado. Importa FirebaseAuth y FirebaseFirestore y añade el símbolo BEAST_FIREBASE.";

        static FirebaseAuthService _instancia;
        public static FirebaseAuthService Instancia => _instancia ??= new FirebaseAuthService();

        public bool Listo => false;
        public bool HaySesion => false;
        public bool EsInvitado => false;

        public Task InicializarAsync() => throw new AuthException(SinFirebase);
        public Task IniciarSesionAsync(string email, string password) => throw new AuthException(SinFirebase);
        public Task RegistrarAsync(string email, string password, string alias) => throw new AuthException(SinFirebase);
        public Task EntrarComoInvitadoAsync() => throw new AuthException(SinFirebase);
        public Task EnviarRecuperacionPasswordAsync(string email) => throw new AuthException(SinFirebase);
        public void CerrarSesion() { }
    }
}
#endif
