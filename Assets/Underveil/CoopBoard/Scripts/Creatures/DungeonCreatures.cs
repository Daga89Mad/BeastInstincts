using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Criaturas que pasean por la sala. Lo crea DungeonMap al entrar en una sala sin jefe.
    ///
    /// Quien lleva los turnos llama a Resolve con la ronda que empieza:
    ///  · La primera vez en la sala solo las coloca donde están en esa ronda (nunca hay combate nada más entrar).
    ///  · Después, cada ronda nueva las mueve una casilla. Si una acaba en la casilla de un personaje del jugador o en
    ///    una contigua, empieza el combate; si coinciden en la misma, antes retrocede una casilla.
    /// </summary>
    public class DungeonCreatures : MonoBehaviour
    {
        /// <summary>Las de la sala actual (null en las salas de jefe).</summary>
        public static DungeonCreatures Current { get; private set; }

        [NonSerialized] public DungeonBoard3D board;

        private const float SecondsPerStep = 0.7f;

        private class Token
        {
            public PlacedCreature creature;
            public Transform root;
            public CreatureRig rig;
        }

        private readonly List<Token> _tokens = new List<Token>();
        private CreatureWalk _walk;
        private int _round;
        private bool _busy;

        private void Awake() => Current = this;
        private void OnEnable() => DungeonMap.OnChanged += HideDefeated;
        private void OnDisable() => DungeonMap.OnChanged -= HideDefeated;
        private void OnDestroy() { if (Current == this) Current = null; }

        /// <summary>
        /// Empieza la ronda 'round'. 'team' son las casillas de los personajes de este jugador. Al terminar llama a
        /// 'done' con null, o con el texto del encuentro si hay que luchar: entonces se carga DungeonWorld.Ambush.
        /// </summary>
        public void Resolve(int round, IReadOnlyList<Vector2Int> team, Action<string> done)
        {
            if (_busy) return;
            if (_walk == null)
            {
                Place(round);
                done?.Invoke(null);
                return;
            }
            if (round == _round) { done?.Invoke(null); return; }
            StartCoroutine(ResolveRoutine(round, team, done));
        }

        private void Place(int round)
        {
            string scene = gameObject.scene.name;
            _walk = new CreatureWalk(DungeonMap.Plan, scene, board.layout);
            _round = round;
            foreach (var c in DungeonMap.Plan.creatures)
            {
                if (c.scene != scene) continue;
                var root = new GameObject(c.id).transform;
                root.SetParent(transform, false);
                root.position = board.CellToWorld(_walk.CellAt(c.index, round));
                root.rotation = Quaternion.Euler(0, UnityEngine.Random.Range(0, 4) * 90f, 0);
                var t = new Token { creature = c, root = root };
                if (Alive(c)) t.rig = CreatureRig.Create(root, c.enemy.folder, c.enemy.animations, c.enemy.height);
                _tokens.Add(t);   // en el mismo orden que CreatureWalk: el del índice
            }
        }

        private static bool Alive(PlacedCreature c) => !DungeonMap.IsDefeated(c.id);
        private bool Alive(int index) => Alive(_tokens[index].creature);

        private IEnumerator ResolveRoutine(int round, IReadOnlyList<Vector2Int> team, Action<string> done)
        {
            _busy = true;
            var from = new Vector3[_tokens.Count];
            var to = new Vector3[_tokens.Count];
            for (int i = 0; i < _tokens.Count; i++)
            {
                from[i] = _tokens[i].root.position;
                to[i] = board.CellToWorld(_walk.CellAt(i, round));
            }
            _round = round;
            if (_tokens.Exists(t => Alive(t.creature))) yield return Move(from, to, turn: true);

            int found = _walk.Encounter(round, team, Alive, out var player);
            if (found < 0)
            {
                _busy = false;
                done?.Invoke(null);
                yield break;
            }

            var token = _tokens[found];
            var cell = _walk.CellAt(found, round);
            if (cell == player)
            {
                // Misma casilla: retrocede una, sin dar la espalda, para que no se pisen
                cell = _walk.StepBack(found, round, team, Alive);
                var back = (Vector3[])to.Clone();
                back[found] = board.CellToWorld(cell);
                yield return Face(token, to[found] - back[found]);
                yield return Move(to, back, turn: false);
            }
            yield return Face(token, board.CellToWorld(player) - token.root.position);
            if (token.rig != null) token.rig.Attack();
            DungeonMap.StartCreatureFight(token.creature, cell);
            _busy = false;
            done?.Invoke($"¡{token.creature.enemy.name} te ha encontrado! Empieza el combate.");
        }

        private IEnumerator Move(Vector3[] from, Vector3[] to, bool turn)
        {
            for (int i = 0; i < _tokens.Count; i++)
                if (_tokens[i].rig != null) _tokens[i].rig.Walking = from[i] != to[i];
            for (float t = 0; t < 1f;)
            {
                t += Time.deltaTime / SecondsPerStep;
                for (int i = 0; i < _tokens.Count; i++)
                {
                    _tokens[i].root.position = Vector3.Lerp(from[i], to[i], t);
                    if (turn) Turn(_tokens[i].root, to[i] - from[i]);
                }
                yield return null;
            }
            foreach (var k in _tokens) if (k.rig != null) k.rig.Walking = false;
        }

        private static IEnumerator Face(Token token, Vector3 dir)
        {
            for (float t = 0; t < 0.3f; t += Time.deltaTime)
            {
                Turn(token.root, dir);
                yield return null;
            }
        }

        private static void Turn(Transform root, Vector3 dir)
        {
            dir.y = 0;
            if (dir.sqrMagnitude < 0.0001f) return;
            root.rotation = Quaternion.RotateTowards(root.rotation, Quaternion.LookRotation(dir), 540f * Time.deltaTime);
        }

        /// <summary>El compañero ha vencido a alguna: desaparece.</summary>
        private void HideDefeated()
        {
            foreach (var t in _tokens)
                if (t.rig != null && !Alive(t.creature))
                {
                    Destroy(t.rig.gameObject);
                    t.rig = null;
                }
        }
    }
}
