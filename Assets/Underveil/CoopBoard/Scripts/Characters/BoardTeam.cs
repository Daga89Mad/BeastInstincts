using System.Collections.Generic;
using System.Linq;
using BeastInstincts.Personajes;
using BeastInstincts.Salas;
using Underveil.CharacterCreation;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Ayudas para los equipos de 3 personajes de cada jugador (tablero y sala del jefe).
    /// </summary>
    public static class BoardTeam
    {
        /// <summary>Los personajes del jugador: los 3 elegidos en el lobby o, sin sala, el último creado.</summary>
        public static List<CharacterAppearance> LoadMyTeam()
        {
            var team = new List<CharacterAppearance>();
            if (SalaCoopMatchService.HaySala && SesionPartida.Equipo != null)
                foreach (var json in SesionPartida.Equipo)
                {
                    var a = CharacterAppearance.FromJson(json);
                    if (a != null) { a.evolved = false; team.Add(a); }   // solo se evoluciona en combate
                }
            if (team.Count == 0)
            {
                CharacterCreationController.TryLoad(out var myLook);
                if (myLook != null) myLook.evolved = false;
                team.Add(myLook);
            }
            return team;
        }

        /// <summary>Equipo recibido por la partida (JSON), siempre en su forma base. Puede haber huecos null.</summary>
        public static CharacterAppearance FromJson(string json)
        {
            var a = CharacterAppearance.FromJson(json);
            if (a != null) a.evolved = false;
            return a;
        }

        /// <summary>Ficha de combate de un personaje, a su nivel. Sin datos, la de un personaje nuevo.</summary>
        public static FichaCombate StatsOf(CharacterAppearance a, bool evolved) => (a ?? new CharacterAppearance()).CombatStats(evolved);

        /// <summary>La ficha de la escena más copias hasta tener 'count' personajes en 'list'.</summary>
        public static void Build(List<BoardCharacter> list, BoardCharacter template, int count)
        {
            if (list.Count == 0) list.Add(template);
            while (list.Count < count)
            {
                var go = new GameObject($"{template.name}_{list.Count + 1}");
                go.SetActive(false);   // Awake después de copiar los ajustes
                go.transform.SetParent(template.transform.parent, false);
                var c = go.AddComponent<BoardCharacter>();
                c.board = template.board;
                c.database = template.database;
                c.controller = template.controller;
                c.avatars = template.avatars;
                c.scale = template.scale;
                c.ringColor = template.ringColor;
                c.cellOffset = template.cellOffset;
                c.secondsPerStep = template.secondsPerStep;
                c.turnSpeed = template.turnSpeed;
                go.SetActive(true);
                list.Add(c);
            }
        }

        /// <summary>Casillas de salida de un equipo: 'start' y las libres más cercanas del mismo nivel.</summary>
        public static List<Vector2Int> SpawnCells(DungeonLayout layout, Vector2Int start, int count, ICollection<Vector2Int> taken = null)
        {
            var cells = new List<Vector2Int> { start };
            if (count > 1 && layout != null)
            {
                var near = layout.Reachable(start, 4, false);
                foreach (var c in near.Keys.OrderBy(k => Mathf.Abs(k.x - start.x) + Mathf.Abs(k.y - start.y)))
                {
                    if (cells.Count >= count) break;
                    if (cells.Contains(c) || (taken != null && taken.Contains(c))) continue;
                    char ch = layout.Get(c);
                    if (ch == 'D' || ch == 'K' || layout.LevelOf(c) != layout.LevelOf(start)) continue;
                    cells.Add(c);
                }
            }
            while (cells.Count < count) cells.Add(start);
            return cells;
        }
    }
}
