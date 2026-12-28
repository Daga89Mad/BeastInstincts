// Assets/Scripts/Salas/SalaCoopMatchService.cs
//
// Partida del tablero sobre la sala de Firestore en la que se ha entrado desde
// el lobby (Partidas/{salaId}). Sustituye al compañero simulado.
//
// Cada jugador escribe solo su propio campo, así que nadie pisa a nadie:
//   partida.{clave}.{uid} = { escena, x, y, pos: [x0,y0,x1,y1,x2,y2], tiradas: [..],
//                             lastEndedRound, lastRoll, updatedAt }
// (pos y tiradas: casilla y dado de cada uno de los 3 personajes; x, y es el primero)
// "clave" separa el tablero ("tablero", común a todas las salas del mapa) de
// cada combate de jefe ("jefe-<escena>"). En un combate, "activo" dice quién está dentro;
// mientras alguien lucha, el tablero no le espera para cerrar las rondas.
// Nombre y personajes de cada jugador salen de la propia sala (jugadores[]).
// Las salas del mapa descubiertas se comparten en salasDescubiertas (array).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BeastInstincts.Jugador;
using Underveil.CoopBoard;
using UnityEngine;
using UnityEngine.SceneManagement;
#if BEAST_FIREBASE
using Firebase.Firestore;
#endif

namespace BeastInstincts.Salas
{
    public class SalaCoopMatchService : MonoBehaviour, ICoopTeamMatchService
    {
        public const string ClaveTablero = "tablero";
        public static string ClaveJefe(string escena) => "jefe-" + escena;

        /// Hay sala: el tablero debe jugarse con ella (si no, no hay compañero).
        public static bool HaySala => !string.IsNullOrEmpty(SesionPartida.SalaId);

        public string LocalPlayerId => JugadorService.Uid;
        public event Action<CoopMatchState> OnStateChanged;
        public event Action<string> OnError;

        /// Salas del mapa descubiertas por cualquiera de los jugadores (último snapshot).
        public event Action<IReadOnlyCollection<string>> OnDiscoveredChanged;

        /// Se ha entrado en el tablero de la sala (ya se escuchan los cambios). Para el mapa.
        public static event Action<SalaCoopMatchService> Conectado;
        /// El servicio deja de escuchar (cambio de escena o salida).
        public static event Action<SalaCoopMatchService> Cerrado;

        string _clave;
        string _escena;

#if BEAST_FIREBASE
        DocumentReference _doc;
        ListenerRegistration _escucha;

        public Task JoinAsync(string matchId, string playerName, string appearanceJson, Vector2Int startA, Vector2Int startB) =>
            JoinTeamAsync(matchId, playerName, null, new[] { startA }, new[] { startB });

        public async Task JoinTeamAsync(string matchId, string playerName, IList<string> teamJson,
                                        IList<Vector2Int> teamA, IList<Vector2Int> teamB)
        {
            try
            {
                if (!HaySala) throw new BeastException("No estás en ninguna sala. Entra desde Partidas.");
                if (!await JugadorService.AsegurarSesionAsync()) throw new BeastException("No hay sesión iniciada.");
                _clave = string.IsNullOrEmpty(matchId) ? ClaveTablero : matchId;
                _escena = SceneManager.GetActiveScene().name;
                _doc = BeastFirestore.Instancia.Collection(SalasService.Coleccion).Document(SesionPartida.SalaId);

                var snap = await Tareas.ConLimite(_doc.GetSnapshotAsync());
                if (!snap.Exists) throw new BeastException("La sala ya no existe.");
                var sala = Sala.DesdeDiccionario(snap.Id, snap.ToDictionary());
                var uid = LocalPlayerId;
                int slot = sala.jugadores.FindIndex(j => j.uid == uid);
                if (slot < 0) throw new BeastException("No estás en esta sala.");

                var inicio = (slot == 0 ? teamA : teamB) ?? teamA;
                var cambios = new Dictionary<FieldPath, object>
                {
                    { Campo(uid, "escena"), _escena },
                    { Campo(uid, "x"), inicio[0].x },
                    { Campo(uid, "y"), inicio[0].y },
                    { Campo(uid, "pos"), Pos(inicio) },
                    { Campo(uid, "updatedAt"), FieldValue.ServerTimestamp },
                };
                var tablero = Datos.Mapa(Datos.Mapa(snap.ToDictionary(), "partida"), ClaveTablero);
                if (EsTablero)
                {
                    // Al volver a entrar (otra sala del mapa) se conservan las rondas cerradas.
                    // Si volvemos del jefe, el compañero ha seguido jugando: nos ponemos en su ronda.
                    var mio = Datos.Mapa(tablero, uid);
                    if (mio != null && DungeonWorld.IsBoss(Datos.Texto(mio, "escena")))
                    {
                        long ronda = Datos.Entero(mio, "lastEndedRound");
                        foreach (var otro in sala.jugadores)
                            if (otro.uid != uid) ronda = Math.Max(ronda, Datos.Entero(Datos.Mapa(tablero, otro.uid), "lastEndedRound"));
                        cambios[Campo(uid, "lastEndedRound")] = ronda;
                    }
                }
                else
                {
                    // Combate nuevo contra el jefe: empezamos de cero y el tablero sabe dónde estamos
                    // (mientras luchamos no hacemos esperar al compañero que sigue en la mazmorra).
                    cambios[Campo(uid, "activo")] = true;
                    cambios[Campo(uid, "lastEndedRound")] = 0;
                    cambios[Campo(uid, "lastRoll")] = 0;
                    cambios[Campo(uid, "tiradas")] = new List<object>();
                    cambios[new FieldPath("partida", ClaveTablero, uid, "escena")] = _escena;
                }
                await Tareas.ConLimite(_doc.UpdateAsync(cambios));

                _escucha = _doc.Listen(AlCambiar);   // los avisos de Listen llegan en el hilo principal
                Conectado?.Invoke(this);
            }
            catch (Exception e)
            {
                Debug.LogError("[Sala] Join: " + e);
                OnError?.Invoke(Tareas.Mensaje(e));
                throw;
            }
        }

        public Task EndTurnAsync(int round, Vector2Int position, int roll) =>
            EndTeamTurnAsync(round, new[] { position }, new[] { roll });

        public async Task EndTeamTurnAsync(int round, IList<Vector2Int> cells, IList<int> rolls)
        {
            try
            {
                var uid = LocalPlayerId;
                await Tareas.ConLimite(_doc.UpdateAsync(new Dictionary<FieldPath, object>
                {
                    { Campo(uid, "escena"), _escena },
                    { Campo(uid, "x"), cells[0].x },
                    { Campo(uid, "y"), cells[0].y },
                    { Campo(uid, "pos"), Pos(cells) },
                    { Campo(uid, "tiradas"), rolls.Select(r => (object)r).ToList() },
                    { Campo(uid, "lastRoll"), rolls.Count > 0 ? rolls[0] : 0 },
                    { Campo(uid, "lastEndedRound"), round },
                    { Campo(uid, "updatedAt"), FieldValue.ServerTimestamp },
                }));
            }
            catch (Exception e)
            {
                Debug.LogError("[Sala] EndTurn: " + e);
                OnError?.Invoke(Tareas.Mensaje(e));
                throw;
            }
        }

        /// Añade salas del mapa a las descubiertas de la partida (sin repetir).
        public async Task AgregarDescubiertasAsync(IEnumerable<string> escenas)
        {
            var lista = escenas?.Where(e => !string.IsNullOrEmpty(e)).Distinct().Cast<object>().ToArray();
            if (_doc == null || lista == null || lista.Length == 0) return;
            try
            {
                await Tareas.ConLimite(_doc.UpdateAsync("salasDescubiertas", FieldValue.ArrayUnion(lista)));
            }
            catch (Exception e) { Debug.LogWarning("[Sala] No se pudieron guardar las salas descubiertas: " + Tareas.Mensaje(e)); }
        }

        FieldPath Campo(string uid, string nombre) => new FieldPath("partida", _clave, uid, nombre);

        bool EsTablero => _clave == ClaveTablero;

        static List<object> Pos(IList<Vector2Int> cells)
        {
            var r = new List<object>();
            foreach (var c in cells) { r.Add(c.x); r.Add(c.y); }
            return r;
        }

        static List<Vector2Int> LeerPos(IDictionary<string, object> p)
        {
            var n = Datos.Lista(p, "pos").Select(o => { try { return Convert.ToInt32(o); } catch { return 0; } }).ToList();
            var r = new List<Vector2Int>();
            for (int i = 0; i + 1 < n.Count; i += 2) r.Add(new Vector2Int(n[i], n[i + 1]));
            return r;
        }

        void AlCambiar(DocumentSnapshot snap)
        {
            if (!snap.Exists) { OnError?.Invoke("La sala se ha cerrado."); return; }
            var d = snap.ToDictionary();
            var sala = Sala.DesdeDiccionario(snap.Id, d);
            var partida = Datos.Mapa(Datos.Mapa(d, "partida"), _clave);

            var estado = new CoopMatchState { matchId = sala.nombre, requiredPlayers = sala.maxJugadores };
            for (int i = 0; i < sala.jugadores.Count; i++)
            {
                var j = sala.jugadores[i];
                var p = Datos.Mapa(partida, j.uid);
                if (p == null) continue;   // todavía no ha entrado en el tablero
                if (!EsTablero && !Datos.Bool(p, "activo")) continue;   // no está en este combate
                var escena = Datos.Texto(p, "escena");
                var equipo = j.personajes.Select(x => x.AApariencia().ToJson()).ToList();
                estado.players[j.uid] = new CoopPlayerState
                {
                    id = j.uid,
                    name = j.alias,
                    slot = i,
                    scene = escena,
                    x = (int)Datos.Entero(p, "x"),
                    y = (int)Datos.Entero(p, "y"),
                    // Quien está luchando contra un jefe no hace esperar al que sigue en la mazmorra
                    lastEndedRound = EsTablero && j.uid != LocalPlayerId && DungeonWorld.IsBoss(escena)
                        ? int.MaxValue / 2 : (int)Datos.Entero(p, "lastEndedRound"),
                    lastRoll = (int)Datos.Entero(p, "lastRoll"),
                    appearanceJson = equipo.FirstOrDefault(),
                    team = equipo,
                    cells = LeerPos(p),
                    rolls = Datos.Lista(p, "tiradas").Select(o => { try { return Convert.ToInt32(o); } catch { return 0; } }).ToList(),
                };
            }
            OnStateChanged?.Invoke(estado);

            var descubiertas = Datos.Lista(d, "salasDescubiertas").Where(o => o != null).Select(o => o.ToString()).ToList();
            OnDiscoveredChanged?.Invoke(descubiertas);
        }

        public Task LeaveAsync()
        {
            Dispose();
            // Al salir del combate contra el jefe dejamos de contar en él
            if (!EsTablero && _doc != null && !string.IsNullOrEmpty(_clave))
                return _doc.UpdateAsync(new Dictionary<FieldPath, object> { { Campo(LocalPlayerId, "activo"), false } })
                           .ContinueWith(t => { if (t.IsFaulted) Debug.LogWarning("[Sala] No se pudo salir del combate: " + t.Exception?.GetBaseException().Message); });
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            _escucha?.Stop();
            _escucha = null;
        }
#else
        const string SinFirebase =
            "La partida online necesita Firebase. Importa FirebaseAuth y FirebaseFirestore y añade el símbolo BEAST_FIREBASE.";

        public Task JoinAsync(string matchId, string playerName, string appearanceJson, Vector2Int startA, Vector2Int startB)
        {
            OnError?.Invoke(SinFirebase);
            return Task.CompletedTask;
        }

        public Task JoinTeamAsync(string matchId, string playerName, IList<string> teamJson,
                                  IList<Vector2Int> teamA, IList<Vector2Int> teamB) => JoinAsync(matchId, playerName, null, default, default);

        public Task EndTurnAsync(int round, Vector2Int position, int roll) => Task.CompletedTask;
        public Task EndTeamTurnAsync(int round, IList<Vector2Int> cells, IList<int> rolls) => Task.CompletedTask;
        public Task AgregarDescubiertasAsync(IEnumerable<string> escenas) => Task.CompletedTask;
        public Task LeaveAsync() => Task.CompletedTask;
        public void Dispose() { }

        void Silenciar() { _ = _clave; _ = _escena; OnStateChanged?.Invoke(null); OnDiscoveredChanged?.Invoke(null); Conectado?.Invoke(this); }
#endif

        void OnDestroy()
        {
            Dispose();
            Cerrado?.Invoke(this);
        }
    }
}
