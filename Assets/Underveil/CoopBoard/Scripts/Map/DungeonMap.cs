using System;
using System.Collections.Generic;
using BeastInstincts.Salas;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Mapa de la partida en curso: qué salas hay, dónde están y cuáles se han descubierto.
    ///
    ///  · La semilla sale del id de la sala (SesionPartida.SalaId): los dos jugadores tienen el mismo mapa.
    ///    Sin sala (al probar una escena suelta) es aleatoria.
    ///  · Al cargar una escena de la mazmorra, y antes de los Start(), pone en el tablero las puertas de esta
    ///    partida, marca la sala como descubierta y crea el botón del mapa.
    ///  · Al volver al menú se olvida la partida.
    ///
    /// Red: quien lleve la partida escucha OnRoomDiscovered, envía Discovered y llama a MergeDiscovered con
    /// lo que haya descubierto el compañero.
    /// </summary>
    public static class DungeonMap
    {
        private static DungeonPlan _plan;
        private static string _matchKey;
        private static readonly HashSet<string> _discovered = new HashSet<string>();

        /// <summary>Este jugador ha entrado en una sala que nadie había descubierto (nombre de la escena).</summary>
        public static event Action<string> OnRoomDiscovered;
        /// <summary>Ha cambiado algo que se ve en el mapa.</summary>
        public static event Action OnChanged;

        /// <summary>Salas descubiertas por cualquiera de los dos jugadores (nombres de escena).</summary>
        public static IReadOnlyCollection<string> Discovered => _discovered;
        public static bool IsDiscovered(string scene) => _discovered.Contains(scene);

        /// <summary>Sala en la que está el compañero (null si no hay o no se sabe).</summary>
        public static string PartnerRoom { get; private set; }

        public static DungeonPlan Plan { get { EnsureMatch(); return _plan; } }

        /// <summary>Añade las salas descubiertas por el compañero. No lanza OnRoomDiscovered.</summary>
        public static void MergeDiscovered(IEnumerable<string> scenes)
        {
            if (scenes == null) return;
            EnsureMatch();
            bool changed = false;
            foreach (var s in scenes)
                if (_plan.Find(s) != null && _discovered.Add(s)) changed = true;
            if (changed) OnChanged?.Invoke();
        }

        public static void SetPartnerRoom(string scene)
        {
            if (PartnerRoom == scene) return;
            PartnerRoom = scene;
            OnChanged?.Invoke();
        }

        // ───────────── Partida ─────────────

        private static void EnsureMatch()
        {
            string sala = SesionPartida.SalaId;
            if (_plan != null && (string.IsNullOrEmpty(sala) || sala == _matchKey)) return;
            EndMatch();
            _matchKey = string.IsNullOrEmpty(sala) ? Guid.NewGuid().ToString() : sala;
            _plan = DungeonPlanner.Generate(DungeonPlanner.Hash(_matchKey));
            Debug.Log($"[Mapa] Mapa nuevo (semilla {_plan.seed}).");
        }

        private static void EndMatch()
        {
            _plan = null;
            _matchKey = null;
            _discovered.Clear();
            PartnerRoom = null;
            DungeonWorld.LastScene = null;
            DungeonWorld.ArrivedByElevator = false;
        }

        // ───────────── Escenas ─────────────

        // Con la recarga de dominio desactivada en el editor, los estáticos sobreviven entre un Play y el siguiente
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnRoomDiscovered = null;
            OnChanged = null;
            EndMatch();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        /// <summary>Unity lo llama después de los Awake y antes de los Start de la escena.</summary>
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive) return;
            if (!DungeonWorld.IsRoom(scene.name)) { EndMatch(); return; }

            EnsureMatch();
            PrepareBoard(scene.name);
            if (_discovered.Add(scene.name))
            {
                OnRoomDiscovered?.Invoke(scene.name);
                OnChanged?.Invoke();
            }
            var view = new GameObject("DungeonMapView");
            SceneManager.MoveGameObjectToScene(view, scene);
            view.AddComponent<DungeonMapView>();
        }

        private static void PrepareBoard(string scene)
        {
            var board = UnityEngine.Object.FindAnyObjectByType<DungeonBoard3D>();
            if (board == null || board.layout == null) return;
            // Se respeta el mapa guardado en la escena si es del tamaño de su sala (puede estar editado a mano)
            string original = DungeonWorld.BaseMapFor(scene);
            string current = board.layout.map;
            string map = DungeonPlanner.MapWithDoors(_plan, _plan.Find(scene), DungeonLayout.SameSize(current, original) ? current : original);
            // La sala del jefe final es una copia de otra: su cubo se vuelve a generar con su color
            bool recolor = DungeonWorld.TryBoss(scene, out var boss) && board.bossColor != boss.color;
            if (map == current && !recolor) return;
            if (recolor) board.bossColor = boss.color;

            var layout = ScriptableObject.CreateInstance<DungeonLayout>();   // copia: no se toca el asset
            layout.map = map;
            board.layout = layout;
            board.Rebuild();
        }
    }
}
