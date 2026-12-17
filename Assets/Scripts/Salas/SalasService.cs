// Assets/Scripts/Salas/SalasService.cs
//
// Salas (lobbies) sobre Firestore, como LobbyService de WarZero:
//   · Lista de salas públicas en espera de un modo.
//   · Crear sala (el creador es el anfitrión).
//   · Unirse a una sala pública.
//   · Elegir los 3 personajes y marcarse como listo.
//   · Escuchar los cambios de la sala en tiempo real.
//   · Salir (si se queda vacía se borra; si sale el anfitrión, pasa al siguiente).
//
// Las escrituras sobre "jugadores" van en transacción, igual que
// seleccionarEjercito en WarZero, para que dos jugadores que entran o se marcan
// listos a la vez no se pisen. Cuando la sala está llena y todos están listos,
// la misma transacción la pasa a "en_curso".

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BeastInstincts.Jugador;
using BeastInstincts.Personajes;
#if BEAST_FIREBASE
using Firebase.Firestore;
#endif

namespace BeastInstincts.Salas
{
    public static class SalasService
    {
        public const string Coleccion = "Partidas";

#if BEAST_FIREBASE
        static CollectionReference Salas => BeastFirestore.Instancia.Collection(Coleccion);

        static string UidObligatorio()
        {
            var uid = JugadorService.Uid;
            if (string.IsNullOrEmpty(uid)) throw new BeastException("No hay sesión iniciada.");
            return uid;
        }

        // ── Lista de salas públicas ─────────────────────────────────

        /// Salas públicas en espera del modo, con hueco libre, de la más nueva a
        /// la más antigua. Solo filtros de igualdad: no necesita índice compuesto.
        public static async Task<List<Sala>> SalasPublicasAsync(ModoJuego modo)
        {
            var snap = await Tareas.ConLimite(Salas
                .WhereEqualTo("modo", ModoJuegoInfo.Id(modo))
                .WhereEqualTo("estado", EstadoSala.Esperando)
                .WhereEqualTo("esPrivada", false)
                .Limit(50)
                .GetSnapshotAsync());

            var lista = new List<Sala>();
            foreach (var doc in snap.Documents)
            {
                try
                {
                    var s = Sala.DesdeDiccionario(doc.Id, doc.ToDictionary());
                    if (!s.EstaLlena && s.jugadores.Count > 0) lista.Add(s);
                }
                catch { /* documento mal formado: se ignora */ }
            }
            return lista.OrderByDescending(s => s.creadoEn).ToList();
        }

        // ── Crear ───────────────────────────────────────────────────

        /// En campaña la sala es privada y de un solo jugador.
        public static async Task<string> CrearSalaAsync(ModoJuego modo, string nombre)
        {
            var uid = UidObligatorio();
            var alias = JugadorService.Alias;
            var sala = new Sala
            {
                nombre = string.IsNullOrWhiteSpace(nombre) ? $"Sala de {alias}" : nombre.Trim(),
                modo = modo,
                hostUid = uid,
                esPrivada = ModoJuegoInfo.EnSolitario(modo),
                maxJugadores = ModoJuegoInfo.MaxJugadores(modo),
                estado = EstadoSala.Esperando,
                jugadores = { new JugadorSala { uid = uid, alias = alias } },
                participantes = { uid },
            };
            var datos = sala.ADiccionario();
            datos["creadoEn"] = FieldValue.ServerTimestamp;
            var referencia = await Tareas.ConLimite(Salas.AddAsync(datos));
            return referencia.Id;
        }

        // ── Unirse ──────────────────────────────────────────────────

        public static async Task UnirseAsync(string salaId)
        {
            var uid = UidObligatorio();
            var alias = JugadorService.Alias;
            var referencia = Salas.Document(salaId);
            await Tareas.ConLimite(BeastFirestore.Instancia.RunTransactionAsync(async tx =>
            {
                var snap = await tx.GetSnapshotAsync(referencia);
                if (!snap.Exists) throw new BeastException("La sala ya no existe.");
                var sala = Sala.DesdeDiccionario(snap.Id, snap.ToDictionary());
                if (sala.Jugador(uid) != null) return;               // ya estaba dentro
                if (sala.estado != EstadoSala.Esperando) throw new BeastException("La partida ya ha comenzado.");
                if (sala.EstaLlena) throw new BeastException("La sala está llena.");

                sala.jugadores.Add(new JugadorSala { uid = uid, alias = alias, equipo = sala.EquipoLibre() });
                if (!sala.participantes.Contains(uid)) sala.participantes.Add(uid);
                tx.Update(referencia, new Dictionary<string, object>
                {
                    { "jugadores", sala.jugadores.Select(j => (object)j.ADiccionario()).ToList() },
                    { "participantes", sala.participantes.Select(u => (object)u).ToList() },
                });
            }));
        }

        // ── Listo ───────────────────────────────────────────────────

        /// Guarda los 3 personajes del jugador y lo marca como listo. Si con esto
        /// la sala queda llena y todos listos, la pasa a "en_curso".
        public static Task MarcarListoAsync(string salaId, List<PersonajeJugador> equipo) =>
            CambiarJugadorAsync(salaId, j => { j.personajes = equipo.Select(p => p.Clonar()).ToList(); j.listo = true; });

        /// Quita el "listo" para poder cambiar de personajes.
        public static Task CancelarListoAsync(string salaId) =>
            CambiarJugadorAsync(salaId, j => j.listo = false);

        static async Task CambiarJugadorAsync(string salaId, Action<JugadorSala> cambio)
        {
            var uid = UidObligatorio();
            var referencia = Salas.Document(salaId);
            await Tareas.ConLimite(BeastFirestore.Instancia.RunTransactionAsync(async tx =>
            {
                var snap = await tx.GetSnapshotAsync(referencia);
                if (!snap.Exists) throw new BeastException("La sala ya no existe.");
                var sala = Sala.DesdeDiccionario(snap.Id, snap.ToDictionary());
                // Una vez empezada, el equipo queda fijado.
                if (sala.estado != EstadoSala.Esperando) return;
                var yo = sala.Jugador(uid);
                if (yo == null) throw new BeastException("Ya no estás en esta sala.");

                cambio(yo);
                var cambios = new Dictionary<string, object>
                {
                    { "jugadores", sala.jugadores.Select(j => (object)j.ADiccionario()).ToList() },
                };
                if (sala.PuedeEmpezar)
                {
                    cambios["estado"] = EstadoSala.EnCurso;
                    cambios["iniciadaEn"] = FieldValue.ServerTimestamp;
                }
                tx.Update(referencia, cambios);
            }));
        }

        // ── Salir ───────────────────────────────────────────────────

        public static async Task SalirAsync(string salaId)
        {
            var uid = UidObligatorio();
            var referencia = Salas.Document(salaId);
            await Tareas.ConLimite(BeastFirestore.Instancia.RunTransactionAsync(async tx =>
            {
                var snap = await tx.GetSnapshotAsync(referencia);
                if (!snap.Exists) return;
                var sala = Sala.DesdeDiccionario(snap.Id, snap.ToDictionary());
                if (sala.estado != EstadoSala.Esperando) return;     // partida en marcha: no se toca
                if (sala.Jugador(uid) == null) return;

                sala.jugadores.RemoveAll(j => j.uid == uid);
                sala.participantes.Remove(uid);
                if (sala.jugadores.Count == 0)
                {
                    tx.Delete(referencia);
                    return;
                }
                var cambios = new Dictionary<string, object>
                {
                    { "jugadores", sala.jugadores.Select(j => (object)j.ADiccionario()).ToList() },
                    { "participantes", sala.participantes.Select(u => (object)u).ToList() },
                };
                if (sala.hostUid == uid) cambios["hostUid"] = sala.jugadores[0].uid;
                tx.Update(referencia, cambios);
            }));
        }

        // ── Escuchar ────────────────────────────────────────────────

        /// Avisa en cada cambio de la sala (null si se ha borrado). Llama a
        /// Dispose() del resultado para dejar de escuchar.
        public static IDisposable Escuchar(string salaId, Action<Sala> alCambiar, Action<string> alFallar)
        {
            var registro = Salas.Document(salaId).Listen(snap =>
            {
                try { alCambiar(snap.Exists ? Sala.DesdeDiccionario(snap.Id, snap.ToDictionary()) : null); }
                catch (Exception e) { alFallar?.Invoke(Tareas.Mensaje(e)); }
            });
            return new Escucha(registro);
        }

        class Escucha : IDisposable
        {
            ListenerRegistration _r;
            public Escucha(ListenerRegistration r) { _r = r; }
            public void Dispose() { _r?.Stop(); _r = null; }
        }
#else
        const string SinFirebase =
            "Las salas online necesitan Firebase. Importa FirebaseAuth y FirebaseFirestore y añade el símbolo BEAST_FIREBASE.";

        public static Task<List<Sala>> SalasPublicasAsync(ModoJuego modo) => throw new BeastException(SinFirebase);
        public static Task<string> CrearSalaAsync(ModoJuego modo, string nombre) => throw new BeastException(SinFirebase);
        public static Task UnirseAsync(string salaId) => throw new BeastException(SinFirebase);
        public static Task MarcarListoAsync(string salaId, List<PersonajeJugador> equipo) => throw new BeastException(SinFirebase);
        public static Task CancelarListoAsync(string salaId) => throw new BeastException(SinFirebase);
        public static Task SalirAsync(string salaId) => Task.CompletedTask;
        public static IDisposable Escuchar(string salaId, Action<Sala> alCambiar, Action<string> alFallar)
        {
            alFallar?.Invoke(SinFirebase);
            return null;
        }
#endif
    }
}
