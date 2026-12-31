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
// "luchadores" son los personajes con los que ha entrado (índices en su equipo; sin dato = todos);
// mientras alguien lucha, el tablero no le espera para cerrar las rondas.
//   vidas.{uid} = { "0": PV, ... } de sus personajes caídos o heridos fuera del combate (0 = caído).
//   Lo escribe su dueño al acabar un combate y quien le rescata en el tablero.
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
        /// Cofres del mapa abiertos por cualquiera de los jugadores (último snapshot).
        public event Action<IReadOnlyCollection<string>> OnOpenedChestsChanged;
        /// Criaturas del mapa vencidas por cualquiera de los jugadores (último snapshot).
        public event Action<IReadOnlyCollection<string>> OnDefeatedCreaturesChanged;
        /// Puertas selladas del mapa desbloqueadas por cualquiera de los jugadores (último snapshot).
        public event Action<IReadOnlyCollection<string>> OnSolvedDoorsChanged;
        /// Lo que ha pasado en las salas trampa (TrapLog) con cualquiera de los jugadores (último snapshot).
        public event Action<IReadOnlyCollection<string>> OnTrapsChanged;
        /// Bolsa de objetos de este jugador guardada en la sala (bolsas.{uid}), en cada snapshot.
        public event Action<IDictionary<string, int>> OnSavedBagChanged;

        /// Se ha entrado en el tablero de la sala (ya se escuchan los cambios). Para el mapa.
        public static event Action<SalaCoopMatchService> Conectado;
        /// El servicio deja de escuchar (cambio de escena o salida).
        public static event Action<SalaCoopMatchService> Cerrado;

        string _clave;
        string _escena;
        bool _dentro;

        /// Campo con el estado común de un combate (vida del jefe y de cada luchador).
        const string CampoEstado = "_estado";

        public bool AllowLateJoin { get; set; } = true;
        public IList<int> Fighters { get; set; }
        public int MaxFighters { get; set; }
        public JoinRejection Rejection { get; private set; }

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
                if (EsTablero) await Tareas.ConLimite(_doc.UpdateAsync(cambios));
                else
                {
                    Rejection = await EntrarEnCombateAsync(uid, cambios);
                    if (Rejection != JoinRejection.None) return;   // sin sitio, o ya ha empezado y no admite a nadie más
                }
                _dentro = true;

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
        public Task AgregarDescubiertasAsync(IEnumerable<string> escenas) => AgregarAListaAsync("salasDescubiertas", escenas);

        /// Añade cofres a los abiertos de la partida (sin repetir). Las llaves salen de ellos.
        public Task AgregarCofresAsync(IEnumerable<string> cofres) => AgregarAListaAsync("cofresAbiertos", cofres);

        /// Añade criaturas a las vencidas de la partida (sin repetir).
        public Task AgregarCriaturasVencidasAsync(IEnumerable<string> criaturas) => AgregarAListaAsync("criaturasVencidas", criaturas);

        /// Añade puertas a las desbloqueadas de la partida (sin repetir).
        public Task AgregarPuertasAsync(IEnumerable<string> puertas) => AgregarAListaAsync("puertasResueltas", puertas);

        /// Añade lo que ha pasado en las salas trampa de la partida (sin repetir).
        public Task AgregarTrampasAsync(IEnumerable<string> sucesos) => AgregarAListaAsync("trampas", sucesos);

        /// Guarda la bolsa de objetos de este jugador (id → cantidad) en bolsas.{uid}.
        public async Task GuardarBolsaAsync(IReadOnlyDictionary<string, int> bolsa)
        {
            if (_doc == null || bolsa == null) return;
            var mapa = bolsa.Where(kv => kv.Value > 0).ToDictionary(kv => kv.Key, kv => (object)kv.Value);
            try
            {
                await Tareas.ConLimite(_doc.UpdateAsync(new Dictionary<FieldPath, object>
                {
                    { new FieldPath("bolsas", LocalPlayerId), mapa },
                }));
            }
            catch (Exception e) { Debug.LogWarning("[Sala] No se pudo guardar la bolsa: " + Tareas.Mensaje(e)); }
        }

        async Task AgregarAListaAsync(string campo, IEnumerable<string> valores)
        {
            var lista = valores?.Where(e => !string.IsNullOrEmpty(e)).Distinct().Cast<object>().ToArray();
            if (_doc == null || lista == null || lista.Length == 0) return;
            try
            {
                await Tareas.ConLimite(_doc.UpdateAsync(campo, FieldValue.ArrayUnion(lista)));
            }
            catch (Exception e) { Debug.LogWarning($"[Sala] No se pudo guardar {campo}: " + Tareas.Mensaje(e)); }
        }

        /// <summary>
        /// Entra en el combate contra un jefe. En transacción, para que nadie cierre una ronda mientras
        /// tanto: si ya hay alguien luchando, entramos en la ronda siguiente a la última cerrada
        /// (desdeRonda) y el estado común (_estado) nos dice cómo va el combate.
        /// No entra si el combate ya ha empezado y AllowLateJoin es false, o si con los que ya están dentro se pasa de
        /// MaxFighters. Al comprobarlo en la transacción, dos jugadores a la vez no pueden ocupar el mismo sitio.
        /// </summary>
        async Task<JoinRejection> EntrarEnCombateAsync(string uid, Dictionary<FieldPath, object> cambios)
        {
            return await Tareas.ConLimite(BeastFirestore.Instancia.RunTransactionAsync(async tx =>
            {
                var snap = await tx.GetSnapshotAsync(_doc);
                if (!snap.Exists) throw new BeastException("La sala ya no existe.");
                var d = snap.ToDictionary();
                var sala = Sala.DesdeDiccionario(snap.Id, d);
                var combate = Datos.Mapa(Datos.Mapa(d, "partida"), _clave);

                int dentro = LuchadoresDeOtros(sala, combate, uid, out bool otros, out long ultima);
                if (otros && ultima > 0 && !AllowLateJoin) return JoinRejection.Started;
                var yo = sala.jugadores.Find(j => j.uid == uid);
                int mios = Fighters?.Count ?? yo?.personajes.Count ?? 0;
                if (MaxFighters > 0 && dentro + mios > MaxFighters) return JoinRejection.Full;

                long desde = otros ? ultima + 1 : 1;
                var c = new Dictionary<FieldPath, object>(cambios)
                {
                    [Campo(uid, "activo")] = true,
                    [Campo(uid, "desdeRonda")] = desde,
                    [Campo(uid, "lastEndedRound")] = desde - 1,
                    [Campo(uid, "lastRoll")] = 0,
                    [Campo(uid, "tiradas")] = new List<object>(),
                    [Campo(uid, "luchadores")] = (Fighters ?? new List<int>()).Select(i => (object)i).ToList(),
                    // Con cuánta vida entra, fijada aquí para que todos partan de lo mismo
                    [Campo(uid, "vidas")] = Datos.Mapa(Datos.Mapa(d, "vidas"), uid) ?? new Dictionary<string, object>(),
                    // Mientras luchamos, el compañero que sigue en la mazmorra no nos espera
                    [new FieldPath("partida", ClaveTablero, uid, "escena")] = _escena,
                };
                if (!otros) c[new FieldPath("partida", _clave, CampoEstado)] = FieldValue.Delete;   // combate nuevo
                tx.Update(_doc, c);
                return JoinRejection.None;
            }));
        }

        /// Personajes de los demás jugadores que están en un combate, y la última ronda que han cerrado.
        static int LuchadoresDeOtros(Sala sala, IDictionary<string, object> combate, string uid, out bool otros, out long ultima)
        {
            otros = false;
            ultima = 0;
            int n = 0;
            foreach (var j in sala.jugadores)
            {
                if (j.uid == uid) continue;
                var e = Datos.Mapa(combate, j.uid);
                if (e == null || !Datos.Bool(e, "activo")) continue;
                otros = true;
                ultima = Math.Max(ultima, Datos.Entero(e, "lastEndedRound"));
                int elegidos = Enteros(e, "luchadores").Count;
                n += elegidos > 0 ? elegidos : j.personajes.Count;
            }
            return n;
        }

        public async Task<FightPreview> PreviewFightAsync(string matchId)
        {
            try
            {
                if (!await JugadorService.AsegurarSesionAsync()) throw new BeastException("No hay sesión iniciada.");
                var doc = BeastFirestore.Instancia.Collection(SalasService.Coleccion).Document(SesionPartida.SalaId);
                var snap = await Tareas.ConLimite(doc.GetSnapshotAsync());
                if (!snap.Exists) throw new BeastException("La sala ya no existe.");
                var d = snap.ToDictionary();
                var sala = Sala.DesdeDiccionario(snap.Id, d);
                int otros = LuchadoresDeOtros(sala, Datos.Mapa(Datos.Mapa(d, "partida"), matchId), LocalPlayerId, out _, out long ultima);
                return new FightPreview { others = otros, started = ultima > 0, myHps = LeerVidas(Datos.Mapa(Datos.Mapa(d, "vidas"), LocalPlayerId)) };
            }
            catch (Exception e)
            {
                Debug.LogError("[Sala] Preview: " + e);
                OnError?.Invoke(Tareas.Mensaje(e));
                throw;
            }
        }

        public async Task SaveSharedAsync(string json)
        {
            if (_doc == null || EsTablero) return;
            try
            {
                await Tareas.ConLimite(_doc.UpdateAsync(new Dictionary<FieldPath, object>
                {
                    { new FieldPath("partida", _clave, CampoEstado), json },
                }));
            }
            catch (Exception e) { Debug.LogWarning("[Sala] No se pudo guardar el estado del combate: " + Tareas.Mensaje(e)); }
        }

        public async Task SaveHealthAsync(string playerId, IReadOnlyDictionary<int, int> hps)
        {
            if (_doc == null || hps == null || hps.Count == 0) return;
            try
            {
                await Tareas.ConLimite(_doc.UpdateAsync(hps.ToDictionary(
                    kv => new FieldPath("vidas", playerId, kv.Key.ToString()), kv => (object)kv.Value)));
            }
            catch (Exception e) { Debug.LogWarning("[Sala] No se pudo guardar la vida: " + Tareas.Mensaje(e)); }
        }

        static List<int> LeerVidas(IDictionary<string, object> d)
        {
            var r = new List<int>();
            if (d == null) return r;
            var cambios = new Dictionary<int, int>();
            foreach (var k in d.Keys)
                if (int.TryParse(k, out int i) && i >= 0 && i < 16) cambios[i] = (int)Datos.Entero(d, k, TeamHealth.Full);
            TeamHealth.Apply(r, cambios);
            return r;
        }

        FieldPath Campo(string uid, string nombre) => new FieldPath("partida", _clave, uid, nombre);

        bool EsTablero => _clave == ClaveTablero;

        static List<object> Pos(IList<Vector2Int> cells)
        {
            var r = new List<object>();
            foreach (var c in cells) { r.Add(c.x); r.Add(c.y); }
            return r;
        }

        static List<int> Enteros(IDictionary<string, object> p, string campo) =>
            Datos.Lista(p, campo).Select(o => { try { return Convert.ToInt32(o); } catch { return 0; } }).ToList();

        static List<Vector2Int> LeerPos(IDictionary<string, object> p)
        {
            var n = Enteros(p, "pos");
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

            // En el combate contra un jefe se lucha con quien esté dentro: nadie espera a nadie
            var estado = new CoopMatchState
            {
                matchId = sala.nombre,
                requiredPlayers = EsTablero ? sala.maxJugadores : 1,
                sharedJson = EsTablero ? null : Datos.Texto(partida, CampoEstado, null),
            };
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
                    hps = LeerVidas(EsTablero ? Datos.Mapa(Datos.Mapa(d, "vidas"), j.uid) : Datos.Mapa(p, "vidas")),
                    fromRound = (int)Datos.Entero(p, "desdeRonda", 1),
                    rolls = Enteros(p, "tiradas"),
                    fighters = EsTablero ? new List<int>() : Enteros(p, "luchadores"),
                };
            }
            // Antes que el estado: al empezar una ronda hay que saber ya todo el ruido de la anterior (SleeperTrap)
            OnTrapsChanged?.Invoke(Datos.Lista(d, "trampas").Where(o => o != null).Select(o => o.ToString()).ToList());
            OnStateChanged?.Invoke(estado);

            var descubiertas = Datos.Lista(d, "salasDescubiertas").Where(o => o != null).Select(o => o.ToString()).ToList();
            OnDiscoveredChanged?.Invoke(descubiertas);
            OnOpenedChestsChanged?.Invoke(Datos.Lista(d, "cofresAbiertos").Where(o => o != null).Select(o => o.ToString()).ToList());
            OnDefeatedCreaturesChanged?.Invoke(Datos.Lista(d, "criaturasVencidas").Where(o => o != null).Select(o => o.ToString()).ToList());
            OnSolvedDoorsChanged?.Invoke(Datos.Lista(d, "puertasResueltas").Where(o => o != null).Select(o => o.ToString()).ToList());
            var bolsa = Datos.Mapa(Datos.Mapa(d, "bolsas"), LocalPlayerId);
            OnSavedBagChanged?.Invoke(bolsa == null ? new Dictionary<string, int>()
                : bolsa.ToDictionary(kv => kv.Key, kv => (int)Datos.Entero(bolsa, kv.Key)));
        }

        public Task LeaveAsync()
        {
            Dispose();
            // Al salir del combate contra el jefe dejamos de contar en él
            if (!EsTablero && _dentro && _doc != null)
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

        public Task<FightPreview> PreviewFightAsync(string matchId) => Task.FromResult(new FightPreview());
        public Task EndTurnAsync(int round, Vector2Int position, int roll) => Task.CompletedTask;
        public Task EndTeamTurnAsync(int round, IList<Vector2Int> cells, IList<int> rolls) => Task.CompletedTask;
        public Task AgregarDescubiertasAsync(IEnumerable<string> escenas) => Task.CompletedTask;
        public Task AgregarCofresAsync(IEnumerable<string> cofres) => Task.CompletedTask;
        public Task AgregarCriaturasVencidasAsync(IEnumerable<string> criaturas) => Task.CompletedTask;
        public Task AgregarPuertasAsync(IEnumerable<string> puertas) => Task.CompletedTask;
        public Task AgregarTrampasAsync(IEnumerable<string> sucesos) => Task.CompletedTask;
        public Task GuardarBolsaAsync(IReadOnlyDictionary<string, int> bolsa) => Task.CompletedTask;
        public Task SaveSharedAsync(string json) => Task.CompletedTask;
        public Task SaveHealthAsync(string playerId, IReadOnlyDictionary<int, int> hps) => Task.CompletedTask;
        public Task LeaveAsync() => Task.CompletedTask;
        public void Dispose() { }

        void Silenciar() { Rejection = JoinRejection.None; _ = _clave; _ = _escena; _ = _dentro; OnStateChanged?.Invoke(null); OnDiscoveredChanged?.Invoke(null); OnOpenedChestsChanged?.Invoke(null); OnSavedBagChanged?.Invoke(null); OnDefeatedCreaturesChanged?.Invoke(null); OnSolvedDoorsChanged?.Invoke(null); OnTrapsChanged?.Invoke(null); Conectado?.Invoke(this); }
#endif

        void OnDestroy()
        {
            Dispose();
            Cerrado?.Invoke(this);
        }
    }
}
