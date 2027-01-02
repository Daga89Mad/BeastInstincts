using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BeastInstincts.Personajes;
using BeastInstincts.Salas;
using Underveil.CharacterCreation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underveil.CoopBoard.Combat
{
    /// <summary>
    /// Combate por turnos contra el jefe (sin casillas ni movimiento).
    ///
    /// Cooperativo: lucha quien esté dentro, con los personajes que haya elegido al entrar: en la sala de un jefe caben 3
    /// entre todos, y contra el jefe final cada jugador lleva uno (BossRules). En una emboscada luchan todos.
    /// Quien entra solo pelea solo; si entran los dos a la vez pelean juntos; y en un jefe normal el compañero puede entrar
    /// después a ayudar (se une en la ronda siguiente). En el jefe final no (BossRules).
    ///
    /// Cada ronda:
    ///  1. Cada jugador elige, para cada uno de sus personajes en pie, Atacar (sus dados de ataque), Defender (sus
    ///     dados de defensa), Huir (3 dados de huida), usar un objeto o rescatar a un caído. La magia (un ataque más
    ///     fuerte) y las habilidades (RaceSkills) gastan mutágeno. Con la barra de energía
    ///     llena puede además evolucionar, y sigue así hasta el final del combate.
    ///  2. Las acciones y dados se envían juntos por la partida (tiradas, ver CombatDice.Encode).
    ///  3. Cuando todos los luchadores activos han enviado, cada cliente resuelve la ronda con la misma
    ///     semilla (BossCombatResolver) y reproduce el combate paso a paso: dado de movimientos del jefe,
    ///     a quién elige, si ataca o defiende, sus dados, los dados anulados y la vida que pierde cada uno.
    /// Así todos ven exactamente lo mismo sin que ningún cliente tenga que ser "servidor".
    /// </summary>
    public class BossBattleManager : MonoBehaviour
    {
        [Header("Escena")]
        public DungeonBoard3D board;
        public BoardCameraRig cameraRig;
        public BoardCharacter localCharacter;
        public BoardCharacter partnerCharacter;
        public CharacterDatabase database;
        public Dice3D bossMoveDie;
        public CombatDiceTray playerTray;
        public CombatDiceTray bossTray;
        public BossBattleUI ui;

        [Header("Combate")]
        public string bossName = "Centinela del Velo";
        public int bossMaxHp = 600;
        [Tooltip("Pausa entre pasos del combate (segundos). Al final de cada movimiento se espera al botón Continuar.")]
        public float beat = 0.9f;

        [Header("Partida")]
        public bool useFirebase = false;
        public string matchId = "demo-coop-boss";
        [Tooltip("Solo sin sala (Play directo en la escena): simula un compañero para probar.")]
        public bool simulatePartnerWithoutRoom = false;
        [Tooltip("Escena a la que se vuelve al huir, ganar o perder.")]
        public string returnScene = "CoopDungeon3D";

        private ICoopMatchService _service;
        private readonly Dictionary<string, Fighter> _fighters = new Dictionary<string, Fighter>();
        private readonly Dictionary<string, int> _slots = new Dictionary<string, int>();
        private readonly Dictionary<int, Dictionary<string, int>> _rolls = new Dictionary<int, Dictionary<string, int>>();
        // Luchadores: id "uid#i" → jugador e índice en su equipo, y su ficha en la escena
        private readonly Dictionary<string, string> _ownerOf = new Dictionary<string, string>();
        private readonly Dictionary<string, BoardCharacter> _chars = new Dictionary<string, BoardCharacter>();
        private readonly List<BoardCharacter> _mine = new List<BoardCharacter>();
        private readonly List<BoardCharacter> _partners = new List<BoardCharacter>();
        private List<Vector2Int> _teamA, _teamB;
        private string _partnerId;
        // Elección de la ronda: un personaje tras otro
        private readonly List<string> _toChoose = new List<string>();
        private readonly Dictionary<string, int> _chosen = new Dictionary<string, int>();
        private readonly List<ChestItem> _usedItems = new List<ChestItem>();   // gastados esta ronda (se devuelven si falla el envío)
        // Ronda desde la que juega cada jugador (quien entra a ayudar se une más tarde)
        private readonly Dictionary<string, int> _fromRound = new Dictionary<string, int>();
        private readonly Dictionary<string, string> _entry = new Dictionary<string, string>();   // con quién ha entrado cada jugador
        private TaskCompletionSource<List<int>> _entryChoice;   // esperando a que elija quién entra
        private bool _synced;   // al unirse a un combate empezado: ya sabemos cómo va
        private int _bossHp;
        private int _resolvedRound;          // última ronda ya reproducida
        private int _submittedRound;         // última ronda enviada por el jugador local
        private bool _playing, _choosing, _over;
        private CoopMatchState _last;
        private LineRenderer _targetLine;
        private Vector2Int _bossCell;

        private string LocalId => _service?.LocalPlayerId;
        private int Round => _resolvedRound + 1;
        /// <summary>Combate de la sala: el jefe (su escena) o la emboscada (el id del cofre).</summary>
        private string MatchKey => SalaCoopMatchService.HaySala ? SalaCoopMatchService.ClaveJefe(DungeonWorld.FightId(SceneManager.GetActiveScene().name)) : matchId;
        private bool IsAmbush => SceneManager.GetActiveScene().name == DungeonWorld.Ambush;
        private int _bossSwordDamage;   // 0 = el de BossCombatResolver
        private int _bossAttackDice = 3, _bossDefenseDice = 3;
        private readonly HashSet<string> _evolving = new HashSet<string>();            // evolucionan esta ronda (aún sin enviar)
        private readonly Dictionary<string, int> _shownEnergy = new Dictionary<string, int>();   // la que se ve mientras se reproduce la ronda
        private readonly Dictionary<string, int> _shownMutagen = new Dictionary<string, int>();  // igual
        /// <summary>Cómo se nombra al enemigo en los textos: "el jefe" o el nombre de la emboscada.</summary>
        private string Foe => IsAmbush ? bossName : "el jefe";
        private string FoeUpper => Foe.ToUpper();
        /// <summary>Semilla común a los dos clientes (id de la sala + jefe).</summary>
        private string SeedKey => SalaCoopMatchService.HaySala ? SesionPartida.SalaId + "/" + MatchKey : matchId;

        private static string FighterId(string uid, int i) => $"{uid}#{i}";
        private bool IsMine(Fighter f) => _ownerOf.TryGetValue(f.id, out var o) && o == LocalId;
        private IEnumerable<Fighter> MyFighters => _fighters.Values.Where(IsMine);
        /// <summary>¿Lucha este personaje en la ronda indicada? (en pie y su jugador ya había entrado)</summary>
        private bool FightsIn(Fighter f, int round) =>
            f.Alive && (!_ownerOf.TryGetValue(f.id, out var o) || !_fromRound.TryGetValue(o, out var from) || from <= round);

        // ───────────────────────── Arranque ─────────────────────────

        private async void Start()
        {
            // Nombre, color y sala de vuelta según la escena (DungeonWorld)
            if (DungeonWorld.TryBoss(SceneManager.GetActiveScene().name, out var info))
            {
                bossName = info.name;
                returnScene = info.returnScene;
                board.bossColor = info.color;
                if (info.maxHp > 0) bossMaxHp = info.maxHp;
                _bossSwordDamage = info.swordDamage;
                _bossAttackDice = info.attackDice;
                _bossDefenseDice = info.defenseDice;
            }
            _bossHp = bossMaxHp;
            EnsureBossRoomLayout();
            _bossCell = board.layout.FindFirst('K', new Vector2Int(board.Width / 2, board.Height / 2));
            ui.Build(cameraRig.Cam);
            ui.OnActionChosen += Choose;
            ui.OnItemChosen += ChooseItem;
            ui.OnSkillChosen += ChooseSkill;
            ui.OnEntryChosen += picked => _entryChoice?.TrySetResult(picked);
            ui.SetBoss(bossName, _bossHp, bossMaxHp);
            ui.SetRound(1);
            bossMoveDie.gameObject.SetActive(false);
            BuildTargetLine();

            // Mi equipo (3 personajes del lobby o, sin sala, el último creado)
            var team = BoardTeam.LoadMyTeam();
            BoardTeam.Build(_mine, localCharacter, team.Count);
            for (int t = 0; t < team.Count; t++) _mine[t].SetAppearance(team[t], t == 0 ? "Tú" : $"Tú {t + 1}");
            partnerCharacter.gameObject.SetActive(false);

            _service = CreateService();
            _service.OnStateChanged += OnState;
            _service.OnError += msg => ui.SetStatus("Error: " + msg);

            var a = board.layout.FindFirst('A', new Vector2Int(1, 1));
            var b = board.layout.FindFirst('B', a);
            _teamA = BoardTeam.SpawnCells(board.layout, a, team.Count);
            _teamB = BoardTeam.SpawnCells(board.layout, b, team.Count, _teamA);
            ui.SetStatus("Conectando…");
            try
            {
                if (_service is ICoopTeamMatchService ts)
                {
                    string scene = SceneManager.GetActiveScene().name;
                    ts.AllowLateJoin = BossRules.AllowsLateJoin(scene);
                    ts.MaxFighters = BossRules.RoomLimit(scene);
                    var teamJson = team.Select(t => t?.ToJson()).ToList();
                    bool retry = false;
                    while (true)
                    {
                        if (ts.MaxFighters > 0 && !await ChooseWhoEnters(ts, scene, team, retry)) return;
                        await ts.JoinTeamAsync(MatchKey, localCharacter.DisplayName, teamJson, _teamA, _teamB);
                        if (this == null || ts.Rejection == JoinRejection.None) return;
                        if (ts.Rejection == JoinRejection.Started) { TurnAway(StartedText); return; }
                        retry = true;   // el compañero ha ocupado el sitio mientras elegíamos
                    }
                }
                else
                    await _service.JoinAsync(MatchKey, localCharacter.DisplayName, team[0]?.ToJson(), a, b);
            }
            catch (Exception) { /* avisado por OnError */ }
        }

        private const string StartedText = "Tu compañero ya está luchando contra el jefe final y no se puede entrar a mitad de combate.";

        /// <summary>
        /// El jugador elige qué personajes entran en la sala del jefe (ts.Fighters), según el sitio que quede.
        /// Devuelve false si no entra: no cabe nadie más, el combate no admite a nadie o prefiere volver.
        /// </summary>
        private async Task<bool> ChooseWhoEnters(ICoopTeamMatchService ts, string scene, List<CharacterAppearance> team, bool retry)
        {
            var fight = await ts.PreviewFightAsync(MatchKey);
            if (this == null) return false;
            if (fight.started && !ts.AllowLateJoin) { TurnAway(StartedText); return false; }
            int free = ts.MaxFighters - fight.others;
            if (free <= 0)
            {
                TurnAway($"La sala está completa: ya hay {fight.others} personajes luchando y no caben más de {ts.MaxFighters}.");
                return false;
            }
            if (team.Count == 1) { ts.Fighters = null; return true; }   // no hay nada que elegir

            bool final = BossRules.IsFinal(scene);
            int max = Mathf.Min(free, BossRules.PlayerLimit(scene));
            var entries = new List<BossBattleUI.EntryOption>();
            for (int i = 0; i < team.Count; i++)
            {
                int maxHp = BoardTeam.StatsOf(team[i], false).vida;
                entries.Add(new BossBattleUI.EntryOption { index = i, name = _mine[i].DisplayName, hp = TeamHealth.Of(fight.myHps, i, maxHp), maxHp = maxHp });
                _mine[i].Place(_teamA[i], _bossCell);
            }
            cameraRig.ShowWholeBoard();

            string info = final
                ? "Contra el jefe final cada jugador lucha con uno solo de sus personajes. Cuando acabe la primera ronda ya no podrá entrar nadie."
                : $"En la sala caben {ts.MaxFighters} personajes entre todos los jugadores."
                  + (fight.others > 0 ? $" Tu compañero ya ha entrado con {fight.others}: puedes llevar {max}." : " Deja sitio si quieres que tu compañero entre a ayudarte.");
            if (retry) info = "Tu compañero acaba de entrar y ha cambiado el sitio libre. " + info;
            ui.SetStatus("");
            _entryChoice = new TaskCompletionSource<List<int>>();
            // Contra el jefe final no se propone a nadie: lo decide el jugador
            ui.ShowEntry(final ? "¿Con quién luchas?" : "¿Quién entra?", info, entries, max, !final);
            var picked = await _entryChoice.Task;
            _entryChoice = null;
            if (this == null) return false;
            if (picked == null) { _over = true; Leave(); return false; }
            ts.Fighters = picked;
            ui.SetStatus("Conectando…");
            return true;
        }

        /// <summary>No se puede entrar: se explica y se vuelve a la mazmorra.</summary>
        private void TurnAway(string reason)
        {
            _over = true;
            ui.SetStatus(reason);
            StartCoroutine(LeaveAfter(3.5f));
        }

        /// <summary>
        /// La sala del jefe necesita su propio mapa (con 'K'). Si la escena se generó con otro layout
        /// (p. ej. el asset de la mazmorra), se reconstruye aquí con el mapa de la sala, sin tocar ningún asset.
        /// </summary>
        private void EnsureBossRoomLayout()
        {
            if (board.layout != null && board.layout.map.Contains("K")) return;
            Debug.LogWarning("[BossBattle] El tablero no tiene jefe ('K'): uso DungeonLayout.BossRoomMap. Regenera la escena con Underveil ▸ Coop Board ▸ Crear sala del jefe.");
            var l = ScriptableObject.CreateInstance<DungeonLayout>();
            l.map = DungeonLayout.BossRoomMap;
            board.layout = l;
            board.Rebuild();
            var a = l.FindFirst('A', Vector2Int.one);
            localCharacter.Place(a);
        }

        private ICoopMatchService CreateService()
        {
            // Partida de verdad: combate cooperativo sobre la sala del lobby
            if (SalaCoopMatchService.HaySala) return gameObject.AddComponent<SalaCoopMatchService>();
#if FIREBASE_COOP
            if (useFirebase) return gameObject.AddComponent<FirebaseCoopMatchService>();
#endif
            // Sin sala (Play directo en la escena): en solitario, o con compañero simulado si se pide
            var local = gameObject.AddComponent<LocalCoopMatchService>();
            local.simulatePartner = simulatePartnerWithoutRoom;
            local.layout = null;   // en la sala del jefe no hay movimiento
            local.partnerAppearanceJson = BoardCharacter.RandomAppearance(database, "Compañero")?.ToJson();
            local.partnerRollProvider = BotRoll;
            local.partnerCanPlay = () => !_playing;
            return local;
        }

        /// <summary>Decisión del compañero simulado (modo sin Firebase).</summary>
        private static int BotRoll()
        {
            float r = UnityEngine.Random.value;
            var a = r < 0.6f ? CombatAction.Attack : r < 0.93f ? CombatAction.Defend : CombatAction.Flee;
            var f = FichaCombate.Base();
            int dice = a == CombatAction.Attack ? f.dadosAtaque : a == CombatAction.Defend ? f.dadosDefensa : CombatDice.FleeDiceCount;
            return CombatDice.Encode(a, CombatDice.Roll(dice, new System.Random(UnityEngine.Random.Range(0, int.MaxValue))));
        }

        private void OnDestroy()
        {
            _service?.LeaveAsync();
            _service?.Dispose();
        }

        // ───────────────────────── Estado remoto ─────────────────────────

        private void OnState(CoopMatchState s)
        {
            _last = s;
            if (_over || !s.players.TryGetValue(LocalId ?? "", out var me)) return;

            // Entramos a ayudar en un combate empezado: esperamos al estado de la última ronda cerrada
            if (!_synced)
            {
                if (me.fromRound > 1)
                {
                    var snap = BossFightSnapshot.FromJson(s.sharedJson);
                    if (snap == null || snap.round < me.fromRound - 1) { ui.SetStatus("Entrando en el combate…"); return; }
                    RestoreFrom(snap, s);
                    ui.Banner("¡AL RESCATE!", new Color(0.4f, 1f, 0.5f), 1.2f);
                }
                _synced = true;
            }

            foreach (var p in s.players.Values.OrderBy(q => q.id == LocalId ? 0 : 1))
            {
                // Jugador nuevo (o que vuelve a entrar): sus personajes se unen en su ronda de entrada
                string entry = EntryKey(p);
                if (!_entry.TryGetValue(p.id, out var known) || known != entry)
                {
                    _entry[p.id] = entry;
                    _fromRound[p.id] = p.fromRound;
                    AddPlayer(p, TeamOf(p));
                    if (p.id != LocalId && _resolvedRound > 0) ui.Banner($"¡{p.name.ToUpper()} VIENE A AYUDAR!", new Color(0.4f, 1f, 0.5f), 1.2f);
                }

                // Guardamos las tiradas de cada ronda en cuanto las vemos (se sobrescriben en la siguiente)
                if (p.lastEndedRound > _resolvedRound)
                {
                    var rolls = p.rolls != null && p.rolls.Count > 0 ? p.rolls : new List<int> { p.lastRoll };
                    for (int i = 0; i < rolls.Count; i++)
                    {
                        if (rolls[i] == 0) continue;
                        if (!_rolls.TryGetValue(p.lastEndedRound, out var d)) _rolls[p.lastEndedRound] = d = new Dictionary<string, int>();
                        d[FighterId(p.id, i)] = rolls[i];
                    }
                }
            }
            // Quien se ha ido de la partida cuenta como huido
            foreach (var f in _fighters.Values)
                if (_ownerOf.TryGetValue(f.id, out var o) && !s.players.ContainsKey(o) && f.hp > 0) f.fled = true;

            if (!_playing) RefreshCards();   // durante la reproducción las barras las mueve cada paso
            Advance();
        }

        private static List<string> TeamOf(CoopPlayerState p) =>
            p.team != null && p.team.Count > 0 ? p.team : new List<string> { p.appearanceJson };

        /// <summary>Desde qué ronda y con qué personajes está un jugador: si cambia, es que ha vuelto a entrar.</summary>
        private static string EntryKey(CoopPlayerState p) => $"{p.fromRound}:{string.Join(",", p.fighters)}";

        /// <summary>Al entrar a ayudar: vida del jefe y de los que ya luchaban, según la última ronda cerrada.</summary>
        private void RestoreFrom(BossFightSnapshot snap, CoopMatchState s)
        {
            _resolvedRound = snap.round;
            _bossHp = snap.bossHp;
            ui.SetBoss(bossName, _bossHp, bossMaxHp);
            ui.SetRound(Round);
            foreach (var p in s.players.Values)
            {
                if (p.id == LocalId || p.fromRound > snap.round) continue;
                _entry[p.id] = EntryKey(p);
                _fromRound[p.id] = p.fromRound;
                AddPlayer(p, TeamOf(p));
            }
            foreach (var fs in snap.fighters)
            {
                if (!_fighters.TryGetValue(fs.id, out var f) || IsMine(f)) continue;
                f.fled = fs.fled;
                f.energy = fs.energy;
                f.mutagen = fs.mutagen;
                f.evolved = fs.evolved;
                f.maxHp = f.Stats.vida;
                f.hp = fs.hp;
                f.bonusSwords = fs.bonusSwords;
                f.bonusShields = fs.bonusShields;
                f.bonusDamage = fs.bonusDamage;
                var c = CharacterOf(f.id);
                if (c == null) continue;
                if (f.fled) { c.gameObject.SetActive(false); continue; }
                c.SetEvolved(f.evolved);
                c.SetFallen(f.hp <= 0);
            }
        }

        /// <summary>Crea los luchadores y las fichas del equipo de un jugador.</summary>
        private void AddPlayer(CoopPlayerState p, List<string> team)
        {
            bool isLocal = p.id == LocalId;
            List<BoardCharacter> list;
            if (isLocal) list = _mine;
            else
            {
                if (_partnerId != null && _partnerId != p.id) return;   // dos jugadores por sala
                _partnerId = p.id;
                BoardTeam.Build(_partners, partnerCharacter, team.Count);
                list = _partners;
            }

            // Si vuelve a entrar puede traer a otros: los de antes ya no cuentan, ni para rescatarlos
            foreach (var old in _fighters.Values)
                if (_ownerOf.TryGetValue(old.id, out var owner) && owner == p.id) old.fled = true;

            var start = p.slot == 0 ? _teamA : _teamB;
            for (int i = 0; i < team.Count && i < list.Count; i++)
            {
                var c = list[i];
                if (!p.Fights(i)) { c.gameObject.SetActive(false); continue; }   // se ha quedado fuera de la sala
                if (!isLocal)
                {
                    c.gameObject.SetActive(true);
                    c.SetEvolved(false);   // por si vuelve a entrar
                    c.SetAppearance(BoardTeam.FromJson(team[i]), p.name);
                }
                string id = FighterId(p.id, i);
                _ownerOf[id] = p.id;
                _chars[id] = c;
                _slots[id] = p.slot * 10 + i;
                var look = BoardTeam.FromJson(team[i]);
                var f = new Fighter
                {
                    id = id, name = isLocal || team.Count == 1 ? c.DisplayName : $"{c.DisplayName} ({p.name})",
                    baseStats = BoardTeam.StatsOf(look, false), evolvedStats = BoardTeam.StatsOf(look, true),
                    family = look?.family,
                };
                f.mutagen = f.baseStats.mutageno;
                f.maxHp = f.baseStats.vida;
                f.hp = TeamHealth.Of(p.hps, i, f.maxHp);   // quien cayó en otro combate y no ha sido rescatado entra tumbado
                _fighters[id] = f;
                var cell = p.cells != null && p.cells.Count == team.Count ? p.cells[i] : (start != null && i < start.Count ? start[i] : p.Cell);
                c.gameObject.SetActive(true);   // por si huyó y vuelve a entrar
                c.Place(cell, _bossCell);
                c.SetFallen(f.hp <= 0);
            }
            if (isLocal) cameraRig.ShowWholeBoard();
        }

        private BoardCharacter CharacterOf(string id) => id != null && _chars.TryGetValue(id, out var c) ? c : null;

        private void RefreshCards()
        {
            foreach (var f in _fighters.Values.OrderBy(f => _slots[f.id]))
                ShowFighter(f, f.hp, f.fled, f.energy, f.mutagen);
        }

        /// <summary>
        /// Vida, mutágeno y energía de un personaje en su tarjeta y sobre su cabeza. Mientras se reproduce la ronda se pasan las de
        /// cada paso, porque Fighter ya tiene las del final. Sin 'energy' o 'mutagen' se deja lo que se veía.
        /// </summary>
        private void ShowFighter(Fighter f, int hp, bool fled, int energy = -1, int mutagen = -1)
        {
            if (energy >= 0) _shownEnergy[f.id] = energy;
            else if (!_shownEnergy.TryGetValue(f.id, out energy)) energy = 0;
            int maxMutagen = f.Stats.mutageno;
            if (mutagen >= 0) _shownMutagen[f.id] = mutagen;
            else if (!_shownMutagen.TryGetValue(f.id, out mutagen)) mutagen = maxMutagen;
            float k = f.evolved ? 1f : (float)energy / CombatRules.EnergyToEvolve;
            ui.SetFighter(f.id, f.name, hp, f.maxHp, IsMine(f), fled, k, f.evolved, mutagen, maxMutagen);
            var c = CharacterOf(f.id);
            if (c != null) c.SetBars(hp, f.maxHp, k, maxMutagen > 0 ? (float)mutagen / maxMutagen : 0f);
        }

        /// <summary>Decide qué toca: reproducir una ronda, elegir acción o esperar.</summary>
        private void Advance()
        {
            if (_playing || _over || _last == null) return;

            // Se lucha con quien esté dentro: nadie espera a que llegue el compañero
            if (!_synced) return;
            var active = _fighters.Values.Where(f => FightsIn(f, Round)).ToList();

            _rolls.TryGetValue(Round, out var rolls);
            if (active.Count > 0 && rolls != null && active.All(f => rolls.ContainsKey(f.id)))
            {
                StartCoroutine(PlayRound(Round));
                return;
            }

            var mine = MyFighters.ToList();
            if (mine.Count == 0) return;

            if (!mine.Any(f => f.Alive))
            {
                // Todo el equipo K.O.: seguimos cerrando rondas vacías para que la partida avance
                if (_submittedRound < Round) { _submittedRound = Round; _ = SendRolls(Round, new Dictionary<string, int>()); }
                ui.SetStatus("Tu equipo está K.O. Mira cómo sigue el combate…");
                return;
            }

            if (_submittedRound < Round)
            {
                if (!_choosing)
                {
                    _choosing = true;
                    _chosen.Clear();
                    _evolving.Clear();
                    _toChoose.Clear();
                    _toChoose.AddRange(mine.Where(f => f.Alive).OrderBy(f => _slots[f.id]).Select(f => f.id));
                    AskNext();
                }
            }
            else
            {
                // Esperando a otro jugador: se dice su nombre, no el de cada personaje
                var waiting = active.Where(f => rolls == null || !rolls.ContainsKey(f.id))
                    .Select(f => _ownerOf.TryGetValue(f.id, out var o) && _last.players.TryGetValue(o, out var pl) ? pl.name : f.name)
                    .Distinct();
                ui.SetStatus("Esperando a " + string.Join(", ", waiting) + "…");
            }
        }

        // ───────────────────────── Turno local ─────────────────────────

        /// <summary>Muestra el menú para el siguiente personaje que tiene que elegir.</summary>
        private void AskNext()
        {
            var f = _fighters[_toChoose[_chosen.Count]];
            ui.HighlightFighter(f.id);
            string n = _toChoose.Count > 1 ? $" ({_chosen.Count + 1}/{_toChoose.Count})" : "";
            ui.SetStatus($"¡Tu turno! Elige una acción para {f.name}{n}.");
            ui.SetMenuOptions(StatsNow(f), f.CanEvolve && !_evolving.Contains(f.id), CanRescue, MutagenNow(f), RaceSkills.For(f.family).Min(i => RaceSkills.All[i].cost));
            ui.ShowMenu(true);
        }

        /// <summary>Ficha con la que tira esta ronda: la evolucionada si acaba de pulsar Evolucionar.</summary>
        private FichaCombate StatsNow(Fighter f) => _evolving.Contains(f.id) ? f.evolvedStats : f.Stats;

        private int MutagenNow(Fighter f) => _evolving.Contains(f.id) ? f.MutagenEvolved : f.mutagen;

        /// <summary>¿Queda algún caído al que no vaya a rescatar ya otro de mis personajes?</summary>
        private bool CanRescue
        {
            get
            {
                int going = _chosen.Values.Count(code => CombatDice.TryDecode(code, out var a, out _) && a == CombatAction.Rescue || IsRevive(code));
                return _fighters.Values.Count(f => f.hp <= 0 && !f.fled) > going;
            }
        }

        private static bool IsRevive(int code) =>
            CombatDice.TryDecodeSkill(code, out int i) && RaceSkills.Get(i)?.effect == SkillEffect.Revive;

        private void Choose(CombatAction action)
        {
            if (!_choosing || _playing || _chosen.Count >= _toChoose.Count) return;
            if (action == CombatAction.Item) { ui.ShowItems(CombatItems()); return; }
            if (action == CombatAction.Skill) { ui.ShowSkills(SkillsOf(_fighters[_toChoose[_chosen.Count]])); return; }

            var f = _fighters[_toChoose[_chosen.Count]];
            if (action == CombatAction.Evolve)
            {
                // No gasta la acción: ahora elige qué hacer, ya con los dados de la evolución
                if (!f.CanEvolve || !_evolving.Add(f.id)) return;
                ui.Banner($"¡{f.name.ToUpper()} VA A EVOLUCIONAR!", new Color(1f, 0.8f, 0.25f), 0.9f);
                AskNext();
                return;
            }
            if (action == CombatAction.Rescue && !CanRescue) return;
            if (MutagenNow(f) < CombatRules.MutagenCost(action)) return;
            ui.ShowMenu(false);
            bool evolve = _evolving.Contains(f.id);
            if (action == CombatAction.Rescue)
            {
                _chosen[f.id] = CombatDice.Encode(action, new int[0], evolve);
                ui.SetStatus($"{f.name} va a rescatar a un compañero.");
                AfterChoice(Round);
                return;
            }

            var stats = StatsNow(f);
            int dice = action == CombatAction.Attack ? stats.dadosAtaque : action == CombatAction.Defend ? stats.dadosDefensa
                     : action == CombatAction.Magic ? stats.dadosMagia : CombatDice.FleeDiceCount;
            var faces = CombatDice.Roll(dice, new System.Random(Guid.NewGuid().GetHashCode()));
            int round = Round;
            _chosen[f.id] = CombatDice.Encode(action, faces, evolve);
            ui.SetPlayerTrayLabel($"{f.name} · {ActionName(action)}");
            ui.SetStatus("Lanzando dados…");
            playerTray.Roll(action, faces, () =>
            {
                ui.SetStatus($"{f.name}: {Summary(action, faces)}");
                AfterChoice(round);
            });
        }

        /// <summary>Consumibles de la bolsa que sirven en combate (el Radar de Ecos es del tablero).</summary>
        private List<BossBattleUI.ItemEntry> CombatItems()
        {
            bool someoneKo = _fighters.Values.Any(f => f.hp <= 0 && !f.fled);
            var list = new List<BossBattleUI.ItemEntry>();
            for (int i = 0; i < ChestLoot.Items.Length; i++)
            {
                var it = ChestLoot.Items[i];
                int n = LootBag.Count(it.id);
                if (n <= 0 || it.kind != LootKind.Consumable || it.effect == LootEffect.None || it.effect == LootEffect.RevealFloor) continue;
                bool usable = it.effect != LootEffect.Revive || someoneKo;
                list.Add(new BossBattleUI.ItemEntry
                {
                    index = i, name = it.name, count = n, usable = usable,
                    description = usable ? it.description : "No hay nadie K.O.",
                });
            }
            return list;
        }

        /// <summary>Habilidades que puede elegir un personaje, con su coste, su acierto y lo que hacen.</summary>
        private List<BossBattleUI.ItemEntry> SkillsOf(Fighter f)
        {
            int mutagen = MutagenNow(f);
            var list = new List<BossBattleUI.ItemEntry>();
            foreach (int i in RaceSkills.For(f.family))
            {
                var s = RaceSkills.All[i];
                string problem = mutagen < s.cost ? $"{FichaCombate.NombreMutageno}: {mutagen} de {s.cost}"
                               : s.effect == SkillEffect.Revive && !CanRescue ? "No hay nadie K.O." : null;
                list.Add(new BossBattleUI.ItemEntry
                {
                    index = i, name = $"{s.name}  <color=#B98CFF>{s.cost}</color>", count = 1, usable = problem == null,
                    description = problem ?? $"Acierto {s.hitPercent} %. {s.Describe(StatsNow(f))}.",
                });
            }
            return list;
        }

        /// <summary>El personaje que tiene el turno usa una habilidad: tira su dado y se envía con la ronda.</summary>
        private void ChooseSkill(int index)
        {
            if (!_choosing || _playing || _chosen.Count >= _toChoose.Count) return;
            var f = _fighters[_toChoose[_chosen.Count]];
            var s = RaceSkills.Get(index);
            if (!RaceSkills.CanUse(f.family, s) || MutagenNow(f) < s.cost) { ui.ShowMenu(true); return; }

            var faces = CombatDice.Roll(1, new System.Random(Guid.NewGuid().GetHashCode()));
            int round = Round;
            _chosen[f.id] = CombatDice.EncodeSkill(index, faces[0], _evolving.Contains(f.id));
            ui.SetPlayerTrayLabel($"{f.name} · {s.name.ToUpper()}");
            ui.SetStatus("Lanzando el dado…");
            playerTray.Roll(CombatAction.Skill, faces, () =>
            {
                ui.SetStatus($"{f.name}: {SkillSummary(s, faces)}");
                AfterChoice(round);
            }, s);
        }

        private static string SkillSummary(RaceSkill s, int[] faces) =>
            s.Hits(faces[0]) ? $"garras, {s.name} acierta" : $"raya, {s.name} falla";

        /// <summary>El personaje que tiene el turno usa un objeto: se gasta de la bolsa y ocupa su acción.</summary>
        private void ChooseItem(int index)
        {
            if (!_choosing || _playing || _chosen.Count >= _toChoose.Count) return;
            var item = index >= 0 && index < ChestLoot.Items.Length ? ChestLoot.Items[index] : null;
            if (item == null || !LootBag.Use(item.id)) { ui.SetStatus("Ese objeto ya no está en la bolsa."); ui.ShowMenu(true); return; }
            _usedItems.Add(item);

            var f = _fighters[_toChoose[_chosen.Count]];
            _chosen[f.id] = CombatDice.EncodeItem(index, _evolving.Contains(f.id));
            ui.SetStatus($"{f.name} usará {item.name}.");
            AfterChoice(Round);
        }

        /// <summary>Tras elegir un personaje: el siguiente, o enviar las acciones de todo el equipo.</summary>
        private async void AfterChoice(int round)
        {
            if (_chosen.Count < _toChoose.Count) { AskNext(); return; }

            _choosing = false;
            ui.HighlightFighter(null);
            _submittedRound = round;
            try
            {
                await SendRolls(round, _chosen);
                _usedItems.Clear();
            }
            catch (Exception)
            {
                foreach (var it in _usedItems) LootBag.Add(it);   // devolver lo gastado
                _usedItems.Clear();
                _submittedRound = round - 1;
                ui.SetStatus("No se pudo enviar el turno. Elige de nuevo.");
                _choosing = true;
                _chosen.Clear();
                _evolving.Clear();
                AskNext();
            }
        }

        /// <summary>Envía la acción y los dados de cada uno de mis personajes (0 = no juega).</summary>
        private Task SendRolls(int round, Dictionary<string, int> chosen)
        {
            var codes = new List<int>();
            var cells = new List<Vector2Int>();
            for (int i = 0; i < _mine.Count; i++)
            {
                codes.Add(chosen.TryGetValue(FighterId(LocalId, i), out var code) ? code : 0);
                cells.Add(_mine[i].Cell);
            }
            if (_service is ICoopTeamMatchService ts) return ts.EndTeamTurnAsync(round, cells, codes);
            return _service.EndTurnAsync(round, cells[0], codes[0]);
        }

        // ───────────────────────── Reproducción de la ronda ─────────────────────────

        private IEnumerator PlayRound(int round)
        {
            _playing = true;
            _choosing = false;
            ui.ShowMenu(false);
            ui.SetStatus("");

            var rolls = _rolls[round];
            var order = _fighters.Values.Where(f => FightsIn(f, round)).OrderBy(f => _slots[f.id]).ThenBy(f => f.id).ToList();
            foreach (var f in order)
            {
                f.itemIndex = -1;
                f.skillIndex = CombatDice.TryDecodeSkill(rolls[f.id], out int skill) ? skill : -1;
                f.evolve = CombatDice.Evolves(rolls[f.id]);
                if (CombatDice.TryDecodeItem(rolls[f.id], out var item)) { f.action = CombatAction.Item; f.itemIndex = item; f.faces = new int[0]; }
                else if (CombatDice.TryDecode(rolls[f.id], out var a, out var faces)) { f.action = a; f.faces = faces; }
                else { f.action = CombatAction.Defend; f.faces = new int[f.Stats.dadosDefensa]; for (int i = 0; i < f.faces.Length; i++) f.faces[i] = 4; }
            }

            // La ronda se resuelve ya (es determinista) y se guarda cómo queda, para quien entre a ayudar.
            // Lo guardan todos los clientes con los mismos datos; no importa quién escriba último.
            // Para levantar a un K.O.: todos los que ya estaban en el combate, en orden de tarjeta
            var allies = _fighters.Values.Where(f => _ownerOf.TryGetValue(f.id, out var ow) && _fromRound.TryGetValue(ow, out var fr0) && fr0 <= round)
                                         .OrderBy(f => _slots[f.id]).ThenBy(f => f.id).ToList();
            var result = BossCombatResolver.Resolve(order, _bossHp, CombatDice.Seed(SeedKey, round), _bossAttackDice, _bossDefenseDice, allies, _bossSwordDamage);
            if (_service is ICoopTeamMatchService ts)
                _ = ts.SaveSharedAsync(BossFightSnapshot.Of(round, result.bossHp,
                        _fighters.Values.Where(f => _ownerOf.TryGetValue(f.id, out var o) && _fromRound.TryGetValue(o, out var fr) && fr <= round)).ToJson());

            ui.Banner($"RONDA {round}", Color.white, 0.6f);
            yield return new WaitForSeconds(beat);

            foreach (var ev in result.events.Where(e => e.kind == BattleEventKind.Evolve)) yield return EvolveStep(_fighters[ev.playerId], ev);

            // Lo que ha elegido cada jugador
            foreach (var f in order)
            {
                ui.HighlightFighter(f.id);
                ui.SetPlayerTrayLabel($"{f.name} · {ActionName(f)}");
                if (f.action == CombatAction.Item)
                {
                    playerTray.Hide();
                    var it = f.itemIndex >= 0 && f.itemIndex < ChestLoot.Items.Length ? ChestLoot.Items[f.itemIndex] : null;
                    ui.SetStatus($"{f.name} usa {it?.name ?? "un objeto"}");
                    yield return new WaitForSeconds(beat);
                    continue;
                }
                if (f.action == CombatAction.Rescue)
                {
                    playerTray.Hide();
                    ui.SetStatus($"{f.name} va a rescatar a un compañero");
                    yield return new WaitForSeconds(beat);
                    continue;
                }
                bool done = false;
                if (IsMine(f)) { playerTray.Show(f.action, f.faces, f.Skill); done = true; }
                else playerTray.Roll(f.action, f.faces, () => done = true, f.Skill);
                while (!done) yield return null;
                ui.SetStatus($"{f.name}: {(f.Skill != null ? SkillSummary(f.Skill, f.faces) : Summary(f.action, f.faces))}");
                yield return new WaitForSeconds(beat);
            }

            foreach (var ev in result.events)
            {
                _fighters.TryGetValue(ev.playerId ?? "", out var p);
                switch (ev.kind)
                {
                    case BattleEventKind.Flee: yield return FleeStep(p, ev); break;
                    case BattleEventKind.BossMoveCount: yield return MoveCountStep(ev, order.Count(f => f.Alive)); break;
                    case BattleEventKind.Duel: yield return DuelStep(p, ev); break;
                    case BattleEventKind.Strike: yield return StrikeStep(p, ev); break;
                    case BattleEventKind.Item: yield return ItemStep(p, ev); break;
                    case BattleEventKind.Skill: yield return SkillStep(p, ev); break;
                    case BattleEventKind.Rescue: yield return RescueStep(p, ev); break;
                    case BattleEventKind.Stunned: yield return StunnedStep(); break;
                }
            }

            _bossHp = result.bossHp;
            ui.SetBoss(bossName, _bossHp, bossMaxHp);
            RefreshCards();
            ui.HighlightFighter(null);
            _targetLine.enabled = false;
            playerTray.Hide();
            bossTray.Hide();
            ui.SetPlayerTrayLabel("");
            ui.SetBossTrayLabel("");
            _resolvedRound = round;
            _rolls.Remove(round);
            ui.SetRound(Round);

            // ¿Fin del combate? Si ninguno de mis personajes sigue en pie y alguno ha huido, me voy.
            var mine = MyFighters.ToList();
            if (_bossHp > 0 && mine.Count > 0 && !mine.Any(f => f.Alive) && mine.Any(f => f.fled))
            {
                _over = true;
                ui.Banner("¡HAS ESCAPADO!", new Color(0.4f, 1f, 0.5f), 1.5f);
                yield return EndCombat();
                yield return new WaitForSeconds(2f);
                Leave();
                yield break;
            }
            if (_bossHp <= 0)
            {
                _over = true;
                ui.Banner("¡VICTORIA!", new Color(1f, 0.85f, 0.3f), 2.5f);
                ui.SetStatus($"{bossName} ha caído.");
                if (IsAmbush && DungeonMap.IsCreatureFight)
                {
                    // Criatura vencida: lo apuntan los dos (no da objetos, así que no se duplica nada)
                    string done = DungeonMap.WinAmbush();
                    if (!string.IsNullOrEmpty(done)) ui.SetStatus(done);
                }
                else if (IsAmbush && OpensAmbushChest())
                {
                    // Un solo jugador abre el cofre, para que su contenido no salga dos veces
                    string loot = DungeonMap.WinAmbush();
                    if (!string.IsNullOrEmpty(loot)) ui.SetStatus(loot);
                }
                else if (IsAmbush) ui.SetStatus($"{bossName} ha caído. Tu compañero abre el cofre.");
                yield return BossDefeated();
                yield return EndCombat();
                yield return new WaitForSeconds(2f);
                Leave();
                yield break;
            }
            if (!_fighters.Values.Any(f => f.Alive))   // también cuenta quien acaba de entrar a ayudar
            {
                _over = true;
                ui.Banner("DERROTA", new Color(1f, 0.2f, 0.3f), 2.5f);
                yield return EndCombat();
                yield return new WaitForSeconds(3f);
                Leave();
                yield break;
            }

            _playing = false;
            Advance();
        }

        /// <summary>
        /// Acaba el combate para mi equipo: los evolucionados vuelven a su forma base y se guarda quién ha caído, que
        /// seguirá en el suelo en el tablero hasta que alguien lo rescate.
        /// </summary>
        private IEnumerator EndCombat()
        {
            var hps = new Dictionary<int, int>();
            for (int i = 0; i < _mine.Count; i++)
            {
                if (!_fighters.TryGetValue(FighterId(LocalId, i), out var f)) continue;
                f.hp = f.HpAfterCombat;
                f.evolved = false;
                f.energy = 0;
                f.mutagen = f.baseStats.mutageno;
                f.maxHp = f.baseStats.vida;
                hps[i] = f.hp <= 0 ? 0 : CombatRules.HealSurvivors || f.hp >= f.maxHp ? TeamHealth.Full : f.hp;
                if (f.fled || !_mine[i].Evolved) continue;
                _mine[i].SetEvolved(false);
                ShowFighter(f, f.hp, false, 0, f.mutagen);
            }
            if (!(_service is ICoopTeamMatchService ts)) yield break;
            // Se espera un poco a que se guarde: el siguiente combate empieza con esta vida
            var save = ts.SaveHealthAsync(LocalId, hps);
            for (float t = 0; t < 3f && !save.IsCompleted; t += Time.deltaTime) yield return null;
        }

        private IEnumerator EvolveStep(Fighter p, BattleEvent ev)
        {
            var gold = new Color(1f, 0.8f, 0.25f);
            var c = CharacterOf(p.id);
            ui.HighlightFighter(p.id);
            playerTray.Hide();
            ui.SetPlayerTrayLabel("");
            ui.Banner($"¡{p.name.ToUpper()} EVOLUCIONA!", gold, 1.2f);
            if (c != null)
            {
                yield return Shake(c.transform, 0.08f, 0.6f);
                c.SetEvolved(true);
                ui.Float(c.transform.position + Vector3.up * 2.4f, "¡EVOLUCIÓN!", gold, 64);
            }
            // La vida del final de la ronda ya está en Fighter; aquí se enseña la de este momento
            ShowFighter(p, ev.playerHpAfter, false, 0, ev.mutagenAfter);
            var s = p.evolvedStats;
            ui.SetStatus($"{p.name}: {s.dadosAtaque} dados de ataque, {s.dadosDefensa} de defensa y {s.danoEspada} de daño por espada hasta el final del combate.");
            yield return new WaitForSeconds(beat);
        }

        private IEnumerator RescueStep(Fighter p, BattleEvent ev)
        {
            ui.HighlightFighter(p.id);
            playerTray.Hide();
            ui.SetPlayerTrayLabel($"{p.name} · RESCATAR");
            if (ev.targetId != null && _fighters.TryGetValue(ev.targetId, out var t)) StandUp(t, ev.value, $"{p.name} rescata a {t.name}, que vuelve con {ev.value} PV.");
            else ui.SetStatus($"{p.name}: ya no había nadie a quien rescatar.");
            yield return new WaitForSeconds(0.4f);
            yield return ui.WaitForContinue();
        }

        private void StandUp(Fighter t, int hp, string status)
        {
            var green = new Color(0.3f, 0.95f, 0.45f);
            var tc = CharacterOf(t.id);
            ui.Banner($"¡{t.name.ToUpper()} SE LEVANTA!", green, 0.9f);
            if (tc != null)
            {
                tc.SetFallen(false, true);
                ui.Float(tc.transform.position + Vector3.up * 2f, $"+{hp}", green, 60);
            }
            ShowFighter(t, hp, false);
            ui.SetStatus(status);
        }

        private IEnumerator FleeStep(Fighter p, BattleEvent ev)
        {
            ui.HighlightFighter(p.id);
            ui.Banner($"{p.name.ToUpper()} INTENTA HUIR", new Color(0.4f, 1f, 0.5f), 0.8f);
            ui.SetPlayerTrayLabel($"{p.name} · HUIR");
            playerTray.Show(CombatAction.Flee, p.faces);
            HighlightFace(playerTray, p.faces, CombatAction.Flee, DieFace.Run);
            yield return new WaitForSeconds(beat * 1.3f);
            var c = CharacterOf(p.id);
            if (ev.fleeOk)
            {
                ui.Banner("¡ESCAPA!", new Color(0.4f, 1f, 0.5f), 0.8f);
                if (c != null) StartCoroutine(RunAway(c));
            }
            else
            {
                ui.Banner("¡TROPIEZA! NO PUEDE HUIR", new Color(1f, 0.7f, 0.2f), 0.8f);
                if (c != null) StartCoroutine(Shake(c.transform, 0.12f, 0.4f));
            }
            ShowFighter(p, ev.playerHpAfter, ev.fleeOk);
            yield return new WaitForSeconds(0.4f);
            yield return ui.WaitForContinue();   // el jugador avanza a su ritmo
        }

        private IEnumerator MoveCountStep(BattleEvent ev, int players)
        {
            ui.HighlightFighter(null);
            playerTray.Hide();
            ui.SetPlayerTrayLabel("");
            ui.SetBossTrayLabel($"{FoeUpper} TIRA EL DADO DE MOVIMIENTOS");
            bool done = false;
            bossMoveDie.RollTo(ev.moveCount, () => done = true);
            while (!done) yield return null;
            string extra = ev.moveCount > players ? " · repetirá ataques al azar"
                         : ev.moveCount < players ? " · no llegará a todos" : "";
            ui.Banner($"¡{ev.moveCount} MOVIMIENTO{(ev.moveCount == 1 ? "" : "S")}!", new Color(1f, 0.3f, 0.4f), 1f);
            ui.SetStatus($"{Cap(Foe)} hará {ev.moveCount} movimiento{(ev.moveCount == 1 ? "" : "s")}{extra}.");
            yield return new WaitForSeconds(0.4f);
            yield return ui.WaitForContinue();   // el jugador avanza a su ritmo
            bossMoveDie.gameObject.SetActive(false);
            ui.SetBossTrayLabel("");
        }

        private IEnumerator DuelStep(Fighter p, BattleEvent ev)
        {
            var c = CharacterOf(p.id);
            var boss = board.BossRoot;
            ui.HighlightFighter(p.id);

            // El jefe elige objetivo
            if (c != null && boss != null) StartCoroutine(AimLine(boss.position + Vector3.up * 2f, c.transform.position + Vector3.up * 1.1f));
            ui.Banner($"{FoeUpper} {(ev.bossAction == CombatAction.Attack ? "ATACA" : "SE DEFIENDE DE")} A {p.name.ToUpper()}",
                      ev.bossAction == CombatAction.Attack ? new Color(1f, 0.3f, 0.35f) : new Color(0.3f, 0.8f, 1f), 1f);
            yield return new WaitForSeconds(beat);

            if (ev.bossAction == CombatAction.Attack) board.PlayEnemyAttack();   // animación del enemigo, si tiene

            // Dados de los dos
            string pLabel = p.action == CombatAction.Flee ? "HUYÓ SIN ÉXITO (sin defensa)"
                          : p.action == CombatAction.Item ? "USÓ UN OBJETO (sin defensa)"
                          : p.action == CombatAction.Rescue ? "RESCATÓ (sin defensa)"
                          : ev.playerRollUsed ? "su ataque ya se usó" : ActionName(p);
            ui.SetPlayerTrayLabel($"{p.name} · {pLabel}");
            if (p.action == CombatAction.Item || p.action == CombatAction.Rescue) playerTray.Hide(); else playerTray.Show(p.action, p.faces, p.Skill);
            ui.SetBossTrayLabel($"{(IsAmbush ? FoeUpper : "JEFE")} · {ActionName(ev.bossAction)}");
            bool done = false;
            bossTray.Roll(ev.bossAction, ev.bossFaces, () => done = true);
            while (!done) yield return null;
            yield return new WaitForSeconds(beat * 0.5f);

            // Dados que cuentan / dados anulados
            ShowCancellation(p, ev);
            yield return new WaitForSeconds(beat);

            // Daños
            bool playerAttacked = CombatDice.IsStrike(p.action) && !ev.playerRollUsed;
            if (boss != null)
            {
                if (ev.damageToBoss > 0)
                {
                    ui.Float(boss.position + Vector3.up * 2.6f, $"-{ev.damageToBoss}", new Color(1f, 0.85f, 0.3f), 70);
                    StartCoroutine(Shake(boss, 0.15f, 0.4f));
                }
                else if (playerAttacked) ui.Float(boss.position + Vector3.up * 2.6f, "¡BLOQUEADO!", new Color(0.3f, 0.8f, 1f), 50);
            }
            if (c != null)
            {
                if (ev.damageToPlayer > 0)
                {
                    ui.Float(c.transform.position + Vector3.up * 2f, $"-{ev.damageToPlayer}", new Color(1f, 0.25f, 0.3f), 64);
                    StartCoroutine(Shake(c.transform, 0.1f, 0.35f));
                }
                else if (ev.bossAction == CombatAction.Attack) ui.Float(c.transform.position + Vector3.up * 2f, ev.dodged ? "¡SIN DAÑO!" : "¡BLOQUEADO!", new Color(0.3f, 0.8f, 1f), 46);
            }
            if (ev.damageToBoss == 0 && ev.damageToPlayer == 0 && !playerAttacked && ev.bossAction == CombatAction.Defend)
                ui.SetStatus("Los dos se defienden: no pasa nada.");
            else
                ui.SetStatus($"{p.name} −{ev.damageToPlayer} PV · {Cap(Foe)} −{ev.damageToBoss} PV");

            ui.SetBoss(bossName, ev.bossHpAfter, bossMaxHp);
            ShowEnergy(p, ev);
            if (ev.playerHpAfter <= 0 && c != null)
            {
                ui.Banner($"¡{p.name.ToUpper()} K.O.!", new Color(1f, 0.2f, 0.3f), 1f);
                c.SetFallen(true, true);
            }
            yield return new WaitForSeconds(0.4f);
            yield return ui.WaitForContinue();   // el jugador avanza a su ritmo
            _targetLine.enabled = false;
            bossTray.Hide();
            ui.SetBossTrayLabel("");
        }

        /// <summary>Vida y energía tras un duelo o un ataque; avisa cuando la barra se llena.</summary>
        private void ShowEnergy(Fighter p, BattleEvent ev)
        {
            _shownEnergy.TryGetValue(p.id, out int before);
            ShowFighter(p, ev.playerHpAfter, false, ev.energyAfter, ev.mutagenAfter);
            var c = CharacterOf(p.id);
            if (c != null && ev.playerHpAfter > 0 && before < CombatRules.EnergyToEvolve && ev.energyAfter >= CombatRules.EnergyToEvolve)
                ui.Float(c.transform.position + Vector3.up * 2.7f, "¡ENERGÍA LLENA!", new Color(1f, 0.8f, 0.25f), 46);
        }

        private IEnumerator ItemStep(Fighter p, BattleEvent ev)
        {
            var c = CharacterOf(p.id);
            var boss = board.BossRoot;
            ui.HighlightFighter(p.id);
            playerTray.Hide();
            ui.SetPlayerTrayLabel($"{p.name} · {ev.itemName?.ToUpper()}");
            var violet = new Color(0.75f, 0.5f, 1f);
            Vector3 Above(BoardCharacter ch) => ch.transform.position + Vector3.up * 2f;
            switch (ev.itemEffect)
            {
                case LootEffect.Heal:
                    ui.Banner($"{p.name.ToUpper()} SE CURA", new Color(0.3f, 0.95f, 0.45f), 0.9f);
                    if (c != null) ui.Float(Above(c), $"+{ev.value}", new Color(0.3f, 0.95f, 0.45f), 60);
                    ui.SetStatus($"{p.name} recupera {ev.value} PV.");
                    break;
                case LootEffect.Attack:
                case LootEffect.Defense:
                case LootEffect.Power:
                    string what = ev.itemEffect == LootEffect.Attack ? $"+{ev.value} espada{(ev.value == 1 ? "" : "s")} en cada ataque"
                                : ev.itemEffect == LootEffect.Defense ? $"+{ev.value} escudo{(ev.value == 1 ? "" : "s")} en cada defensa"
                                : $"+{ev.value} de daño por espada";
                    ui.Banner($"{p.name.ToUpper()} SE REFUERZA", violet, 0.9f);
                    if (c != null) ui.Float(Above(c), "▲", violet, 60);
                    ui.SetStatus($"{p.name}: {what} hasta el final del combate.");
                    break;
                case LootEffect.Magic:
                    ui.Banner("¡ATAQUE MÁGICO!", violet, 0.9f);
                    if (c != null && boss != null) StartCoroutine(AimLine(Above(c), boss.position + Vector3.up * 2f));
                    yield return new WaitForSeconds(beat * 0.5f);
                    if (boss != null)
                    {
                        ui.Float(boss.position + Vector3.up * 2.6f, $"-{ev.damageToBoss}", violet, 70);
                        StartCoroutine(Shake(boss, 0.15f, 0.4f));
                    }
                    ui.SetBoss(bossName, ev.bossHpAfter, bossMaxHp);
                    ui.SetStatus($"{ev.itemName}: {ev.damageToBoss} de daño que los escudos no paran.");
                    break;
                case LootEffect.Stun:
                    ui.Banner($"¡{FoeUpper} QUEDA ATURDIDO!", new Color(1f, 0.85f, 0.3f), 0.9f);
                    if (boss != null) StartCoroutine(Shake(boss, 0.1f, 0.6f));
                    ui.SetStatus($"{Cap(Foe)} no actuará esta ronda.");
                    break;
                case LootEffect.Escape:
                    ui.Banner($"¡{p.name.ToUpper()} ESCAPA!", new Color(0.4f, 1f, 0.5f), 0.9f);
                    if (c != null) StartCoroutine(RunAway(c));
                    ShowFighter(p, ev.playerHpAfter, true);
                    break;
                case LootEffect.Revive:
                    if (ev.targetId != null && _fighters.TryGetValue(ev.targetId, out var t))
                        StandUp(t, ev.value, $"{p.name} levanta a {t.name} con {ev.value} PV.");
                    else ui.SetStatus($"{ev.itemName}: no había nadie K.O.");
                    break;
            }
            if (ev.itemEffect != LootEffect.Escape) ShowFighter(p, ev.playerHpAfter, false);
            yield return new WaitForSeconds(0.4f);
            yield return ui.WaitForContinue();
            _targetLine.enabled = false;
        }

        /// <summary>Habilidad: enseña su dado y, si han salido garras, lo que hace.</summary>
        private IEnumerator SkillStep(Fighter p, BattleEvent ev)
        {
            var c = CharacterOf(p.id);
            var boss = board.BossRoot;
            var s = ev.skill;
            var color = new Color(0.6f, 1f, 0.2f);
            Vector3 Above(BoardCharacter ch) => ch.transform.position + Vector3.up * 2f;
            ui.HighlightFighter(p.id);
            ui.Banner($"{p.name.ToUpper()}: ¡{s.name.ToUpper()}!", color, 0.9f);
            ui.SetPlayerTrayLabel($"{p.name} · {s.name.ToUpper()}");
            playerTray.Show(p.action, p.faces, s);
            playerTray.Dim(0, !ev.skillOk);
            if (ev.skillOk) playerTray.Pop(0);
            ShowFighter(p, ev.playerHpAfter, false, -1, ev.mutagenAfter);
            yield return new WaitForSeconds(beat);

            if (!ev.skillOk)
            {
                if (c != null) ui.Float(Above(c), "¡FALLA!", new Color(0.7f, 0.7f, 0.75f), 56);
                ui.SetStatus($"{p.name} falla {s.name} y gasta solo parte del {FichaCombate.NombreMutageno.ToLower()}.");
            }
            else if (s.effect == SkillEffect.Strike || s.effect == SkillEffect.Ambush)
            {
                if (c != null && boss != null) StartCoroutine(AimLine(c.transform.position + Vector3.up * 1.1f, boss.position + Vector3.up * 2f));
                if (boss != null)
                {
                    ui.Float(boss.position + Vector3.up * 2.6f, $"-{ev.damageToBoss}", color, 70);
                    StartCoroutine(Shake(boss, 0.15f, 0.4f));
                }
                ui.SetBoss(bossName, ev.bossHpAfter, bossMaxHp);
                ui.SetStatus($"{s.name}: {ev.damageToBoss} de daño que los escudos no paran." + (s.effect == SkillEffect.Ambush ? $" {p.name} lo esquiva todo esta ronda." : ""));
            }
            else if (s.effect == SkillEffect.TeamHeal)
            {
                foreach (var h in ev.healed)
                {
                    if (!_fighters.TryGetValue(h.id, out var f)) continue;
                    ShowFighter(f, h.hp, false);
                    var fc = CharacterOf(h.id);
                    if (fc != null) ui.Float(Above(fc), $"+{ev.value} %", new Color(0.3f, 0.95f, 0.45f), 56);
                }
                ui.SetStatus($"{s.name}: el equipo recupera un {ev.value} % de su vida.");
            }
            else if (s.effect == SkillEffect.Revive)
            {
                if (ev.targetId != null && _fighters.TryGetValue(ev.targetId, out var t)) StandUp(t, ev.value, $"{p.name} levanta a {t.name} con {ev.value} PV.");
                else ui.SetStatus($"{s.name}: ya no había nadie K.O.");
            }
            else
            {
                if (s.effect == SkillEffect.Hold) { if (boss != null) StartCoroutine(Shake(boss, 0.1f, 0.6f)); }
                else
                    foreach (var f in _fighters.Values.Where(f => f.id == p.id || s.effect != SkillEffect.OwnDamage))
                    {
                        var fc = CharacterOf(f.id);
                        if (fc != null && !f.fled && !fc.Fallen) ui.Float(Above(fc), s.effect == SkillEffect.TeamGuard ? "¡PROTEGIDO!" : "▲", color, 50);
                    }
                ui.SetStatus($"{s.name}: {string.Format(s.description, ev.value)}.");
            }
            yield return new WaitForSeconds(0.4f);
            yield return ui.WaitForContinue();
            _targetLine.enabled = false;
        }

        private IEnumerator StunnedStep()
        {
            ui.HighlightFighter(null);
            playerTray.Hide();
            ui.SetPlayerTrayLabel("");
            ui.Banner($"{FoeUpper} NO PUEDE MOVERSE", new Color(1f, 0.85f, 0.3f), 1f);
            ui.SetStatus($"{Cap(Foe)} no puede moverse: esta ronda no ataca ni se defiende.");
            yield return new WaitForSeconds(0.4f);
            yield return ui.WaitForContinue();
        }

        private IEnumerator StrikeStep(Fighter p, BattleEvent ev)
        {
            ui.HighlightFighter(p.id);
            ui.Banner($"{p.name.ToUpper()} ATACA SIN OPOSICIÓN", new Color(1f, 0.85f, 0.3f), 0.9f);
            ui.SetPlayerTrayLabel($"{p.name} · {ActionName(p.action)}");
            playerTray.Show(p.action, p.faces);
            HighlightFace(playerTray, p.faces, p.action, DieFace.Sword);
            var c = CharacterOf(p.id);
            var boss = board.BossRoot;
            if (c != null && boss != null) StartCoroutine(AimLine(c.transform.position + Vector3.up * 1.1f, boss.position + Vector3.up * 2f));
            yield return new WaitForSeconds(beat);
            if (boss != null)
            {
                ui.Float(boss.position + Vector3.up * 2.6f, ev.damageToBoss > 0 ? $"-{ev.damageToBoss}" : "SIN ESPADAS", new Color(1f, 0.85f, 0.3f), 70);
                if (ev.damageToBoss > 0) StartCoroutine(Shake(boss, 0.15f, 0.4f));
            }
            ui.SetBoss(bossName, ev.bossHpAfter, bossMaxHp);
            ShowEnergy(p, ev);
            yield return new WaitForSeconds(0.4f);
            yield return ui.WaitForContinue();   // el jugador avanza a su ritmo
            _targetLine.enabled = false;
        }

        /// <summary>Apaga los guiones y los dados anulados (escudo contra espada) y resalta los que hacen daño.</summary>
        private void ShowCancellation(Fighter p, BattleEvent ev)
        {
            var pTable = CombatDice.FacesFor(p.action);
            var bTable = CombatDice.CombatFaces;

            bool pAtk = CombatDice.IsStrike(p.action) && !ev.playerRollUsed;
            bool pDef = p.action == CombatAction.Defend;
            bool bAtk = ev.bossAction == CombatAction.Attack;
            bool bDef = !bAtk;

            // Dados del jugador
            int bossShieldsLeft = bDef && pAtk ? CombatDice.Count(CombatAction.Attack, ev.bossFaces, DieFace.Shield) : 0;
            int bossSwordsToBlock = bAtk && pDef ? CombatDice.Count(CombatAction.Attack, ev.bossFaces, DieFace.Sword) : 0;
            for (int i = 0; i < p.faces.Length; i++)
            {
                var f = pTable[p.faces[i]];
                bool useful = (pAtk && f == DieFace.Sword) || (pDef && bAtk && f == DieFace.Shield);
                if (useful && f == DieFace.Sword && bossShieldsLeft > 0) { bossShieldsLeft--; useful = false; }
                if (useful && f == DieFace.Shield) { if (bossSwordsToBlock > 0) bossSwordsToBlock--; else useful = false; }
                playerTray.Dim(i, !useful);
                if (useful) playerTray.Pop(i);
            }

            // Dados del jefe
            int playerShieldsLeft = bAtk && pDef ? CombatDice.Count(CombatAction.Defend, p.faces, DieFace.Shield) : 0;
            int playerSwordsToBlock = bDef && pAtk ? CombatDice.Count(CombatAction.Attack, p.faces, DieFace.Sword) : 0;
            for (int i = 0; i < ev.bossFaces.Length; i++)
            {
                var f = bTable[ev.bossFaces[i]];
                bool useful = (bAtk && f == DieFace.Sword) || (bDef && pAtk && f == DieFace.Shield);
                if (useful && f == DieFace.Sword && playerShieldsLeft > 0) { playerShieldsLeft--; useful = false; }
                if (useful && f == DieFace.Shield) { if (playerSwordsToBlock > 0) playerSwordsToBlock--; else useful = false; }
                bossTray.Dim(i, !useful);
                if (useful) bossTray.Pop(i);
            }
        }

        private static void HighlightFace(CombatDiceTray tray, int[] faces, CombatAction a, DieFace good)
        {
            var t = CombatDice.FacesFor(a);
            for (int i = 0; i < faces.Length; i++)
            {
                bool g = t[faces[i]] == good;
                tray.Dim(i, !g);
                if (g) tray.Pop(i);
            }
        }

        // ───────────────────────── Efectos ─────────────────────────

        private void BuildTargetLine()
        {
            var go = new GameObject("TargetLine");
            go.transform.SetParent(transform, false);
            _targetLine = go.AddComponent<LineRenderer>();
            _targetLine.positionCount = 2;
            _targetLine.widthMultiplier = 0.09f;
            _targetLine.numCapVertices = 4;
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
            m.SetColor("_BaseColor", new Color(3f, 0.3f, 0.45f));
            m.color = new Color(3f, 0.3f, 0.45f);
            _targetLine.sharedMaterial = m;
            _targetLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _targetLine.enabled = false;
        }

        private IEnumerator AimLine(Vector3 from, Vector3 to)
        {
            _targetLine.enabled = true;
            for (float t = 0; t < 1f && _targetLine.enabled; t += Time.deltaTime / 0.35f)
            {
                _targetLine.SetPosition(0, from);
                _targetLine.SetPosition(1, Vector3.Lerp(from, to, t));
                yield return null;
            }
            _targetLine.SetPosition(1, to);
            while (_targetLine.enabled)
            {
                _targetLine.widthMultiplier = 0.07f + Mathf.Abs(Mathf.Sin(Time.time * 10f)) * 0.05f;
                yield return null;
            }
        }

        private static IEnumerator Shake(Transform t, float amount, float seconds)
        {
            var start = t.localPosition;
            for (float a = 0; a < seconds; a += Time.deltaTime)
            {
                t.localPosition = start + UnityEngine.Random.insideUnitSphere * amount * (1f - a / seconds);
                yield return null;
            }
            t.localPosition = start;
        }

        private IEnumerator RunAway(BoardCharacter c)
        {
            var t = c.transform;
            var start = t.position;
            var dir = Vector3.back;   // hacia la cámara / la salida
            t.rotation = Quaternion.LookRotation(dir);
            for (float a = 0; a < 1.2f; a += Time.deltaTime)
            {
                t.position = start + dir * a * 5f;
                yield return null;
            }
            c.gameObject.SetActive(false);
        }

        private IEnumerator BossDefeated()
        {
            var boss = board.BossRoot;
            if (boss == null) yield break;
            var p0 = boss.localPosition; var s0 = boss.localScale;
            for (float a = 0; a < 1f; a += Time.deltaTime / 1.8f)
            {
                boss.localPosition = p0 + Vector3.down * a * 2.5f + UnityEngine.Random.insideUnitSphere * 0.05f;
                boss.localScale = s0 * (1f - a * 0.5f);
                yield return null;
            }
            boss.gameObject.SetActive(false);
            foreach (var l in board.GetComponentsInChildren<Light>()) if (l.name.StartsWith("Boss")) l.enabled = false;
        }

        /// <summary>
        /// Quién abre el cofre al ganar una emboscada: quien empezó el combate (la ronda de entrada más baja;
        /// a la par, el hueco más bajo) entre los que siguen dentro. Todos los clientes llegan al mismo.
        /// </summary>
        private bool OpensAmbushChest()
        {
            if (_last == null) return true;
            var opener = _last.players.Values.OrderBy(p => p.fromRound).ThenBy(p => p.slot).ThenBy(p => p.id, StringComparer.Ordinal).FirstOrDefault();
            return opener == null || opener.id == LocalId;
        }

        private IEnumerator LeaveAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            Leave();
        }

        private void Leave()
        {
            _service?.LeaveAsync();
            if (!string.IsNullOrEmpty(returnScene) && Application.CanStreamedLevelBeLoaded(returnScene))
            {
                DungeonWorld.LastScene = SceneManager.GetActiveScene().name;   // aparecer junto a la puerta del jefe
                SceneManager.LoadScene(returnScene);
            }
            else ui.SetStatus("Fin del combate.");
        }

        // ───────────────────────── Textos ─────────────────────────

        private static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        private static string ActionName(Fighter f) => f.Skill != null ? f.Skill.name.ToUpper() : ActionName(f.action);

        private static string ActionName(CombatAction a) =>
            a == CombatAction.Attack ? "ATACA" : a == CombatAction.Defend ? "DEFIENDE" : a == CombatAction.Flee ? "HUYE"
            : a == CombatAction.Item ? "OBJETO" : a == CombatAction.Rescue ? "RESCATA" : a == CombatAction.Magic ? "MAGIA" : "HABILIDAD";

        private static string Summary(CombatAction a, int[] faces)
        {
            if (a == CombatAction.Flee)
                return $"{CombatDice.Count(a, faces, DieFace.Run)} corriendo · {CombatDice.Count(a, faces, DieFace.Stumble)} tropezando · {CombatDice.Count(a, faces, DieFace.Blank)} guion";
            return $"{CombatDice.Count(a, faces, DieFace.Sword)} espadas · {CombatDice.Count(a, faces, DieFace.Shield)} escudos · {CombatDice.Count(a, faces, DieFace.Blank)} guiones";
        }
    }
}
