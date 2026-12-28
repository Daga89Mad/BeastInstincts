using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Underveil.CharacterCreation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underveil.CoopBoard.Combat
{
    /// <summary>
    /// Combate por turnos contra el jefe (sin casillas ni movimiento).
    ///
    /// Cada ronda:
    ///  1. Cada jugador elige en el menú Atacar / Defender (5 dados de combate) o Huir (3 dados de huida).
    ///  2. Su acción y sus dados se envían por la partida (campo lastRoll, ver CombatDice.Encode).
    ///  3. Cuando todos los jugadores activos han enviado, cada cliente resuelve la ronda con la misma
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
        public int playerMaxHp = 300;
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
        private readonly HashSet<string> _placed = new HashSet<string>();
        private string _partnerId, _partnerAppearance;
        private int _bossHp;
        private int _resolvedRound;          // última ronda ya reproducida
        private int _submittedRound;         // última ronda enviada por el jugador local
        private bool _playing, _choosing, _over;
        private CoopMatchState _last;
        private LineRenderer _targetLine;
        private Vector2Int _bossCell;

        private string LocalId => _service?.LocalPlayerId;
        private int Round => _resolvedRound + 1;

        // ───────────────────────── Arranque ─────────────────────────

        private async void Start()
        {
            // Nombre, color y sala de vuelta según la escena (DungeonWorld)
            if (DungeonWorld.TryBoss(SceneManager.GetActiveScene().name, out var info))
            {
                bossName = info.name;
                returnScene = info.returnScene;
                board.bossColor = info.color;
            }
            _bossHp = bossMaxHp;
            EnsureBossRoomLayout();
            _bossCell = board.layout.FindFirst('K', new Vector2Int(board.Width / 2, board.Height / 2));
            ui.Build(cameraRig.Cam);
            ui.OnActionChosen += Choose;
            ui.SetBoss(bossName, _bossHp, bossMaxHp);
            ui.SetRound(1);
            bossMoveDie.gameObject.SetActive(false);
            BuildTargetLine();

            CharacterCreationController.TryLoad(out var myLook);
            localCharacter.SetAppearance(myLook, "Tú");
            partnerCharacter.gameObject.SetActive(false);

            _service = CreateService();
            _service.OnStateChanged += OnState;
            _service.OnError += msg => ui.SetStatus("Error: " + msg);

            var a = board.layout.FindFirst('A', new Vector2Int(1, 1));
            var b = board.layout.FindFirst('B', a);
            ui.SetStatus("Conectando…");
            try { await _service.JoinAsync(matchId, localCharacter.DisplayName, myLook?.ToJson(), a, b); }
            catch (Exception) { /* avisado por OnError */ }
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
#if FIREBASE_COOP
            if (useFirebase) return gameObject.AddComponent<FirebaseCoopMatchService>();
#endif
            // Por ahora el combate contra el jefe es en solitario: sin compañero simulado.
            // (Con sala, el combate compartido con el compañero está pendiente.)
            var local = gameObject.AddComponent<LocalCoopMatchService>();
            local.simulatePartner = !BeastInstincts.Salas.SalaCoopMatchService.HaySala && simulatePartnerWithoutRoom;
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
            return CombatDice.Encode(a, CombatDice.Roll(a, new System.Random(UnityEngine.Random.Range(0, int.MaxValue))));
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
            foreach (var p in s.players.Values)
            {
                if (!_fighters.ContainsKey(p.id))
                {
                    _fighters[p.id] = new Fighter { id = p.id, name = p.id == LocalId ? localCharacter.DisplayName : p.name, hp = playerMaxHp, maxHp = playerMaxHp };
                    _slots[p.id] = p.slot;
                }
                // Guardamos la tirada de cada ronda en cuanto la vemos (lastRoll se sobrescribe en la siguiente)
                if (p.lastEndedRound > _resolvedRound && p.lastRoll != 0)
                {
                    if (!_rolls.TryGetValue(p.lastEndedRound, out var d)) _rolls[p.lastEndedRound] = d = new Dictionary<string, int>();
                    d[p.id] = p.lastRoll;
                }
                PlaceCharacter(p);
            }
            // Quien se ha ido de la partida cuenta como huido
            foreach (var f in _fighters.Values) if (!s.players.ContainsKey(f.id) && f.hp > 0) f.fled = true;

            if (!_playing) RefreshCards();   // durante la reproducción las barras las mueve cada paso
            Advance();
        }

        private void PlaceCharacter(CoopPlayerState p)
        {
            bool isLocal = p.id == LocalId;
            if (!isLocal)
            {
                if (_partnerId != null && _partnerId != p.id) return;   // la demo muestra un compañero
                _partnerId = p.id;
                if (_partnerAppearance != p.appearanceJson || !partnerCharacter.gameObject.activeSelf)
                {
                    if (_fighters[p.id].fled) return;
                    partnerCharacter.gameObject.SetActive(true);
                    _partnerAppearance = p.appearanceJson;
                    partnerCharacter.SetAppearance(CharacterAppearance.FromJson(p.appearanceJson), p.name);
                }
            }
            if (_placed.Add(p.id))
            {
                var c = isLocal ? localCharacter : partnerCharacter;
                c.Place(p.Cell, _bossCell);
                if (isLocal) cameraRig.ShowWholeBoard();
            }
        }

        private BoardCharacter CharacterOf(string id) =>
            id == LocalId ? localCharacter : id == _partnerId ? partnerCharacter : null;

        private void RefreshCards()
        {
            foreach (var f in _fighters.Values.OrderBy(f => _slots[f.id]))
                ui.SetFighter(f.id, f.name, f.hp, f.maxHp, f.id == LocalId, f.fled);
        }

        /// <summary>Decide qué toca: reproducir una ronda, elegir acción o esperar.</summary>
        private void Advance()
        {
            if (_playing || _over || _last == null) return;

            var active = _fighters.Values.Where(f => f.Alive).ToList();
            if (_last.players.Count < _last.requiredPlayers && _resolvedRound == 0)
            {
                ui.SetStatus($"Esperando a un compañero…\nPartida: {_last.matchId}");
                return;
            }

            _rolls.TryGetValue(Round, out var rolls);
            if (active.Count > 0 && rolls != null && active.All(f => rolls.ContainsKey(f.id)))
            {
                StartCoroutine(PlayRound(Round));
                return;
            }

            var me = _fighters.TryGetValue(LocalId, out var m) ? m : null;
            if (me == null) return;

            if (!me.Alive)
            {
                // K.O.: seguimos cerrando rondas vacías para que la partida avance
                if (_submittedRound < Round) { _submittedRound = Round; _ = _service.EndTurnAsync(Round, localCharacter.Cell, 0); }
                ui.SetStatus("Estás K.O. Mira cómo sigue el combate…");
                return;
            }

            if (_submittedRound < Round)
            {
                if (!_choosing)
                {
                    _choosing = true;
                    ui.SetStatus("¡Tu turno! Elige una acción.");
                    ui.ShowMenu(true);
                }
            }
            else
            {
                var waiting = active.Where(f => rolls == null || !rolls.ContainsKey(f.id)).Select(f => f.name);
                ui.SetStatus("Esperando a " + string.Join(", ", waiting) + "…");
            }
        }

        // ───────────────────────── Turno local ─────────────────────────

        private void Choose(CombatAction action)
        {
            if (!_choosing || _playing) return;
            if (action == CombatAction.Skill) return;   // aún no disponible
            _choosing = false;
            ui.ShowMenu(false);

            var faces = CombatDice.Roll(action, new System.Random(Guid.NewGuid().GetHashCode()));
            int round = Round;
            ui.SetPlayerTrayLabel($"{localCharacter.DisplayName} · {ActionName(action)}");
            ui.SetStatus("Lanzando dados…");
            playerTray.Roll(action, faces, async () =>
            {
                ui.SetStatus(Summary(action, faces));
                _submittedRound = round;
                try { await _service.EndTurnAsync(round, localCharacter.Cell, CombatDice.Encode(action, faces)); }
                catch (Exception)
                {
                    _submittedRound = round - 1;
                    ui.SetStatus("No se pudo enviar el turno. Elige de nuevo.");
                    _choosing = true;
                    ui.ShowMenu(true);
                }
            });
        }

        // ───────────────────────── Reproducción de la ronda ─────────────────────────

        private IEnumerator PlayRound(int round)
        {
            _playing = true;
            _choosing = false;
            ui.ShowMenu(false);
            ui.SetStatus("");

            var rolls = _rolls[round];
            var order = _fighters.Values.Where(f => f.Alive).OrderBy(f => _slots[f.id]).ThenBy(f => f.id).ToList();
            foreach (var f in order)
            {
                if (CombatDice.TryDecode(rolls[f.id], out var a, out var faces)) { f.action = a; f.faces = faces; }
                else { f.action = CombatAction.Defend; f.faces = new int[CombatDice.CombatDiceCount]; for (int i = 0; i < f.faces.Length; i++) f.faces[i] = 4; }
            }

            ui.Banner($"RONDA {round}", Color.white, 0.6f);
            yield return new WaitForSeconds(beat);

            // Lo que ha elegido cada jugador
            foreach (var f in order)
            {
                ui.HighlightFighter(f.id);
                ui.SetPlayerTrayLabel($"{f.name} · {ActionName(f.action)}");
                bool done = false;
                if (f.id == LocalId) { playerTray.Show(f.action, f.faces); done = true; }
                else playerTray.Roll(f.action, f.faces, () => done = true);
                while (!done) yield return null;
                ui.SetStatus($"{f.name}: {Summary(f.action, f.faces)}");
                yield return new WaitForSeconds(beat);
            }

            var result = BossCombatResolver.Resolve(order, _bossHp, CombatDice.Seed(matchId, round));

            foreach (var ev in result.events)
            {
                _fighters.TryGetValue(ev.playerId ?? "", out var p);
                switch (ev.kind)
                {
                    case BattleEventKind.Flee: yield return FleeStep(p, ev); break;
                    case BattleEventKind.BossMoveCount: yield return MoveCountStep(ev, order.Count(f => f.Alive)); break;
                    case BattleEventKind.Duel: yield return DuelStep(p, ev); break;
                    case BattleEventKind.Strike: yield return StrikeStep(p, ev); break;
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

            // ¿Fin del combate?
            if (_fighters.TryGetValue(LocalId, out var me) && me.fled)
            {
                _over = true;
                ui.Banner("¡HAS ESCAPADO!", new Color(0.4f, 1f, 0.5f), 1.5f);
                yield return new WaitForSeconds(2f);
                Leave();
                yield break;
            }
            if (_bossHp <= 0)
            {
                _over = true;
                ui.Banner("¡VICTORIA!", new Color(1f, 0.85f, 0.3f), 2.5f);
                ui.SetStatus($"{bossName} ha caído.");
                yield return BossDefeated();
                yield return new WaitForSeconds(2f);
                Leave();
                yield break;
            }
            if (!_fighters.Values.Any(f => f.Alive))
            {
                _over = true;
                ui.Banner("DERROTA", new Color(1f, 0.2f, 0.3f), 2.5f);
                yield return new WaitForSeconds(3f);
                Leave();
                yield break;
            }

            _playing = false;
            Advance();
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
            ui.SetFighter(p.id, p.name, ev.playerHpAfter, p.maxHp, p.id == LocalId, ev.fleeOk);
            yield return new WaitForSeconds(0.4f);
            yield return ui.WaitForContinue();   // el jugador avanza a su ritmo
        }

        private IEnumerator MoveCountStep(BattleEvent ev, int players)
        {
            ui.HighlightFighter(null);
            playerTray.Hide();
            ui.SetPlayerTrayLabel("");
            ui.SetBossTrayLabel("EL JEFE TIRA EL DADO DE MOVIMIENTOS");
            bool done = false;
            bossMoveDie.RollTo(ev.moveCount, () => done = true);
            while (!done) yield return null;
            string extra = ev.moveCount > players ? " · repetirá ataques al azar"
                         : ev.moveCount < players ? " · no llegará a todos" : "";
            ui.Banner($"¡{ev.moveCount} MOVIMIENTO{(ev.moveCount == 1 ? "" : "S")}!", new Color(1f, 0.3f, 0.4f), 1f);
            ui.SetStatus($"El jefe hará {ev.moveCount} movimiento{(ev.moveCount == 1 ? "" : "s")}{extra}.");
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
            ui.Banner($"EL JEFE {(ev.bossAction == CombatAction.Attack ? "ATACA" : "SE DEFIENDE DE")} A {p.name.ToUpper()}",
                      ev.bossAction == CombatAction.Attack ? new Color(1f, 0.3f, 0.35f) : new Color(0.3f, 0.8f, 1f), 1f);
            yield return new WaitForSeconds(beat);

            // Dados de los dos
            string pLabel = p.action == CombatAction.Flee ? "HUYÓ SIN ÉXITO (sin defensa)"
                          : ev.playerRollUsed ? "su ataque ya se usó" : ActionName(p.action);
            ui.SetPlayerTrayLabel($"{p.name} · {pLabel}");
            playerTray.Show(p.action, p.faces);
            ui.SetBossTrayLabel($"JEFE · {ActionName(ev.bossAction)}");
            bool done = false;
            bossTray.Roll(CombatAction.Attack, ev.bossFaces, () => done = true);
            while (!done) yield return null;
            yield return new WaitForSeconds(beat * 0.5f);

            // Dados que cuentan / dados anulados
            ShowCancellation(p, ev);
            yield return new WaitForSeconds(beat);

            // Daños
            bool playerAttacked = p.action == CombatAction.Attack && !ev.playerRollUsed;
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
                else if (ev.bossAction == CombatAction.Attack) ui.Float(c.transform.position + Vector3.up * 2f, "¡BLOQUEADO!", new Color(0.3f, 0.8f, 1f), 46);
            }
            if (ev.damageToBoss == 0 && ev.damageToPlayer == 0 && !playerAttacked && ev.bossAction == CombatAction.Defend)
                ui.SetStatus("Los dos se defienden: no pasa nada.");
            else
                ui.SetStatus($"{p.name} −{ev.damageToPlayer} PV · Jefe −{ev.damageToBoss} PV");

            ui.SetBoss(bossName, ev.bossHpAfter, bossMaxHp);
            ui.SetFighter(p.id, p.name, ev.playerHpAfter, p.maxHp, p.id == LocalId, false);
            if (ev.playerHpAfter <= 0 && c != null)
            {
                ui.Banner($"¡{p.name.ToUpper()} K.O.!", new Color(1f, 0.2f, 0.3f), 1f);
                StartCoroutine(KnockOut(c));
            }
            yield return new WaitForSeconds(0.4f);
            yield return ui.WaitForContinue();   // el jugador avanza a su ritmo
            _targetLine.enabled = false;
            bossTray.Hide();
            ui.SetBossTrayLabel("");
        }

        private IEnumerator StrikeStep(Fighter p, BattleEvent ev)
        {
            ui.HighlightFighter(p.id);
            ui.Banner($"{p.name.ToUpper()} ATACA SIN OPOSICIÓN", new Color(1f, 0.85f, 0.3f), 0.9f);
            ui.SetPlayerTrayLabel($"{p.name} · ATACAR");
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
            yield return new WaitForSeconds(0.4f);
            yield return ui.WaitForContinue();   // el jugador avanza a su ritmo
            _targetLine.enabled = false;
        }

        /// <summary>Apaga los guiones y los dados anulados (escudo contra espada) y resalta los que hacen daño.</summary>
        private void ShowCancellation(Fighter p, BattleEvent ev)
        {
            var pTable = CombatDice.FacesFor(p.action);
            var bTable = CombatDice.CombatFaces;

            bool pAtk = p.action == CombatAction.Attack && !ev.playerRollUsed;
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

        private static IEnumerator KnockOut(BoardCharacter c)
        {
            var t = c.transform;
            var r0 = t.rotation;
            var r1 = r0 * Quaternion.Euler(-80f, 0, 0);
            for (float a = 0; a < 1f; a += Time.deltaTime / 0.6f)
            {
                t.rotation = Quaternion.Slerp(r0, r1, a * a);
                yield return null;
            }
            t.rotation = r1;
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

        private static string ActionName(CombatAction a) =>
            a == CombatAction.Attack ? "ATACA" : a == CombatAction.Defend ? "DEFIENDE" : a == CombatAction.Flee ? "HUYE" : "HABILIDAD";

        private static string Summary(CombatAction a, int[] faces)
        {
            if (a == CombatAction.Flee)
                return $"{CombatDice.Count(a, faces, DieFace.Run)} corriendo · {CombatDice.Count(a, faces, DieFace.Stumble)} tropezando · {CombatDice.Count(a, faces, DieFace.Blank)} guion";
            return $"{CombatDice.Count(a, faces, DieFace.Sword)} espadas · {CombatDice.Count(a, faces, DieFace.Shield)} escudos · {CombatDice.Count(a, faces, DieFace.Blank)} guiones";
        }
    }
}
