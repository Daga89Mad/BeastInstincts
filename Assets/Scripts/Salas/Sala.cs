// Assets/Scripts/Salas/Sala.cs
//
// Modelo de una sala (lobby), como LobbyModel de WarZero.
//
// Firestore: Partidas/{salaId}
// {
//   nombre, modo ("campania" | "cooperativo" | "competitivo"), hostUid,
//   esPrivada, maxJugadores, estado ("esperando" | "en_curso" | "finalizada"),
//   creadoEn, participantes: [uid, ...],
//   jugadores: [ { uid, alias, listo, personajes: [ {modelo, familia, nombre,
//                  evolucionado, color, equipamiento{...}} x3 ] } ]
// }

using System;
using System.Collections.Generic;
using System.Linq;
using BeastInstincts.Personajes;

namespace BeastInstincts.Salas
{
    public enum ModoJuego { Campania, Cooperativo, Competitivo, Torneos }

    public static class ModoJuegoInfo
    {
        public static string Id(ModoJuego m)
        {
            switch (m)
            {
                case ModoJuego.Campania: return "campania";
                case ModoJuego.Cooperativo: return "cooperativo";
                case ModoJuego.Competitivo: return "competitivo";
                default: return "torneos";
            }
        }

        public static ModoJuego DesdeId(string id)
        {
            foreach (ModoJuego m in Enum.GetValues(typeof(ModoJuego)))
                if (Id(m) == id) return m;
            return ModoJuego.Cooperativo;
        }

        public static string Nombre(ModoJuego m)
        {
            switch (m)
            {
                case ModoJuego.Campania: return "Campaña";
                case ModoJuego.Cooperativo: return "Cooperativo";
                case ModoJuego.Competitivo: return "Competitivo";
                default: return "Torneos";
            }
        }

        public static string Descripcion(ModoJuego m)
        {
            switch (m)
            {
                case ModoJuego.Campania: return "La historia de la mazmorra";
                case ModoJuego.Cooperativo: return "3 jugadores contra la mazmorra";
                case ModoJuego.Competitivo: return "Equipos de 3 jugadores";
                default: return "Próximamente";
            }
        }

        /// Jugadores por sala. Cooperativo: un equipo de 3. Competitivo: dos
        /// equipos de 3. Campaña y competitivo se terminarán de definir más adelante.
        public static int MaxJugadores(ModoJuego m)
        {
            switch (m)
            {
                case ModoJuego.Competitivo: return 6;
                default: return 3;
            }
        }

        public static bool Disponible(ModoJuego m) => m != ModoJuego.Torneos;
    }

    public static class EstadoSala
    {
        public const string Esperando = "esperando";
        public const string EnCurso = "en_curso";
        public const string Finalizada = "finalizada";
    }

    public class JugadorSala
    {
        public string uid;
        public string alias;
        public bool listo;
        public List<PersonajeJugador> personajes = new List<PersonajeJugador>();

        public Dictionary<string, object> ADiccionario() => new Dictionary<string, object>
        {
            { "uid", uid },
            { "alias", alias ?? "Jugador" },
            { "listo", listo },
            { "personajes", personajes.Select(p => (object)p.ADiccionario(conActivo: false)).ToList() },
        };

        public static JugadorSala DesdeDiccionario(IDictionary<string, object> d)
        {
            var j = new JugadorSala
            {
                uid = Datos.Texto(d, "uid"),
                alias = Datos.Texto(d, "alias", "Jugador"),
                listo = Datos.Bool(d, "listo"),
            };
            foreach (var o in Datos.Lista(d, "personajes"))
                if (o is IDictionary<string, object> pd) j.personajes.Add(PersonajeJugador.DesdeDiccionario(pd));
            return j;
        }
    }

    public class Sala
    {
        public string id;
        public string nombre;
        public ModoJuego modo;
        public string hostUid;
        public bool esPrivada;
        public int maxJugadores;
        public string estado;
        public DateTime creadoEn;
        public List<JugadorSala> jugadores = new List<JugadorSala>();
        public List<string> participantes = new List<string>();

        public bool EstaLlena => jugadores.Count >= maxJugadores;
        public bool TodosListos => jugadores.Count > 0 && jugadores.All(j => j.listo);
        public bool PuedeEmpezar => EstaLlena && TodosListos;
        public JugadorSala Jugador(string uid) => jugadores.FirstOrDefault(j => j.uid == uid);

        public Dictionary<string, object> ADiccionario() => new Dictionary<string, object>
        {
            { "nombre", nombre ?? "" },
            { "modo", ModoJuegoInfo.Id(modo) },
            { "hostUid", hostUid ?? "" },
            { "esPrivada", esPrivada },
            { "maxJugadores", maxJugadores },
            { "estado", estado ?? EstadoSala.Esperando },
            { "jugadores", jugadores.Select(j => (object)j.ADiccionario()).ToList() },
            { "participantes", participantes.Select(u => (object)u).ToList() },
        };

        public static Sala DesdeDiccionario(string id, IDictionary<string, object> d)
        {
            var s = new Sala
            {
                id = id,
                nombre = Datos.Texto(d, "nombre", "Sala"),
                modo = ModoJuegoInfo.DesdeId(Datos.Texto(d, "modo")),
                hostUid = Datos.Texto(d, "hostUid"),
                esPrivada = Datos.Bool(d, "esPrivada"),
                maxJugadores = (int)Datos.Entero(d, "maxJugadores", 3),
                estado = Datos.Texto(d, "estado", EstadoSala.Esperando),
                creadoEn = LeerFecha(d, "creadoEn"),
            };
            foreach (var o in Datos.Lista(d, "jugadores"))
                if (o is IDictionary<string, object> jd) s.jugadores.Add(JugadorSala.DesdeDiccionario(jd));
            foreach (var o in Datos.Lista(d, "participantes"))
                if (o != null) s.participantes.Add(o.ToString());
            return s;
        }

        static DateTime LeerFecha(IDictionary<string, object> d, string clave)
        {
            if (d == null || !d.TryGetValue(clave, out var v) || v == null) return DateTime.MinValue;
#if BEAST_FIREBASE
            if (v is Firebase.Firestore.Timestamp t) return t.ToDateTime();
#endif
            if (v is DateTime dt) return dt;
            return DateTime.MinValue;
        }
    }

    /// Sala y modo elegidos en el menú, para la escena de selección de equipo.
    public static class SesionPartida
    {
        public static ModoJuego Modo = ModoJuego.Cooperativo;
        public static string SalaId;
    }
}
