// Assets/Scripts/Jugador/JugadorService.cs
//
// Datos del jugador con sesión iniciada: uid, alias y su perfil en
// Firestore (Jugadores/{uid}), el mismo que crea el login.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BeastInstincts.Auth;
#if BEAST_FIREBASE
using Firebase.Firestore;
#endif

namespace BeastInstincts.Jugador
{
    [Serializable]
    public class PerfilJugador
    {
        public string uid;
        public string alias = "Jugador";
        public bool invitado;
        public long nivel = 1;
        public long experiencia;
        public long dinero;
    }

    public static class JugadorService
    {
        public const string ColeccionJugadores = "Jugadores";

        /// Último perfil cargado (para no pedirlo en cada escena).
        public static PerfilJugador Perfil { get; private set; }

#if BEAST_FIREBASE
        public static string Uid => FirebaseAuthService.Instancia.UsuarioActual?.UserId;

        /// Inicializa Firebase si hace falta (por ejemplo, al dar Play
        /// directamente en una escena que no es la de login) y dice si hay sesión.
        public static async Task<bool> AsegurarSesionAsync()
        {
            await FirebaseAuthService.Instancia.InicializarAsync();
            return FirebaseAuthService.Instancia.HaySesion;
        }

        public static DocumentReference Documento(string uid) =>
            BeastFirestore.Instancia.Collection(ColeccionJugadores).Document(uid);

        public static async Task<PerfilJugador> CargarPerfilAsync()
        {
            var uid = Uid;
            if (string.IsNullOrEmpty(uid)) throw new BeastException("No hay sesión iniciada.");
            var snap = await Tareas.ConLimite(Documento(uid).GetSnapshotAsync());
            var d = snap.Exists ? snap.ToDictionary() : new Dictionary<string, object>();
            var user = FirebaseAuthService.Instancia.UsuarioActual;
            Perfil = new PerfilJugador
            {
                uid = uid,
                alias = Datos.Texto(d, "alias", string.IsNullOrEmpty(user?.DisplayName) ? "Jugador" : user.DisplayName),
                invitado = Datos.Bool(d, "invitado", user != null && user.IsAnonymous),
                nivel = Datos.Entero(d, "nivel", 1),
                experiencia = Datos.Entero(d, "experiencia"),
                dinero = Datos.Entero(d, "dinero"),
            };
            return Perfil;
        }
#else
        // Sin Firebase: un jugador local para poder probar las escenas en el editor.
        public static string Uid => "local";

        public static Task<bool> AsegurarSesionAsync() => Task.FromResult(true);

        public static Task<PerfilJugador> CargarPerfilAsync()
        {
            Perfil = new PerfilJugador { uid = Uid, alias = "Jugador local" };
            return Task.FromResult(Perfil);
        }
#endif

        public static string Alias => Perfil != null ? Perfil.alias : "Jugador";

        public static void CerrarSesion()
        {
            Perfil = null;
            FirebaseAuthService.Instancia.CerrarSesion();
        }
    }
}
