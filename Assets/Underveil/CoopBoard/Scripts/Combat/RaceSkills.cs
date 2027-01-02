using System;
using System.Collections.Generic;
using BeastInstincts.Personajes;

namespace Underveil.CoopBoard.Combat
{
    /// <summary>Lo que hace una habilidad cuando acierta. 'power' es su fuerza (RaceSkill.Power).</summary>
    public enum SkillEffect
    {
        Strike,        // power de daño
        Ambush,        // power de daño, y quien la usa no recibe daño esta ronda
        TeamDamage,    // todo el equipo: +power de daño por espada hasta el final del combate
        OwnDamage,     // quien la usa: +power de daño por espada hasta el final del combate
        TeamShields,   // todo el equipo: +power escudos en cada defensa hasta el final del combate
        TeamHeal,      // todo el equipo en pie: cura power % de su vida
        TeamGuard,     // nadie del equipo recibe daño esta ronda
        Hold,          // el enemigo no actúa esta ronda
        Revive,        // levanta al primer caído con power % de su vida
    }

    public class RaceSkill
    {
        /// <summary>Raza que la tiene (BiologicalFamily). Null = todas.</summary>
        public string family;
        public string name;
        /// <summary>Qué hace si acierta. {0} es su fuerza.</summary>
        public string description;
        public SkillEffect effect;
        public int amount;
        /// <summary>Mutágeno que gasta.</summary>
        public int cost;
        /// <summary>% de acierto. El dado tiene seis caras, así que se redondea a la cara más cercana (50 = tres garras).</summary>
        public int hitPercent = 50;

        /// <summary>Caras del dado con garras: las primeras de la tabla.</summary>
        public int HitFaces => Math.Max(0, Math.Min(6, (int)Math.Round(hitPercent * 6 / 100.0)));
        public bool Hits(int face) => face < HitFaces;

        /// <summary>'amount' es la fuerza con 2 dados de habilidad; cada dado más la sube a la mitad.</summary>
        public int Power(FichaCombate stats) => amount * Math.Max(1, stats.dadosHabilidad) / 2;
        public string Describe(FichaCombate stats) => string.Format(description, Power(stats));
    }

    /// <summary>
    /// Habilidades. Cada raza tiene las suyas y además están las comunes; el jugador elige una cada vez. Se tira un solo dado:
    /// con garras hace su efecto y con rayas falla. Los escudos del enemigo no las paran.
    /// Por la red viaja su posición en All, así que las nuevas se añaden al final.
    /// </summary>
    public static class RaceSkills
    {
        public static readonly RaceSkill[] All =
        {
            new RaceSkill { family = "Canidae", name = "Aullido", effect = SkillEffect.TeamDamage, amount = 8, cost = 80,
                            description = "El equipo hace +{0} de daño por espada todo el combate" },
            new RaceSkill { family = "Canidae", name = "Presa", effect = SkillEffect.Hold, cost = 70,
                            description = "El enemigo no actúa esta ronda" },
            new RaceSkill { family = "Felidae", name = "Emboscada", effect = SkillEffect.Ambush, amount = 100, cost = 80,
                            description = "{0} de daño y esquiva todo esta ronda" },
            new RaceSkill { family = "Felidae", name = "Garras afiladas", effect = SkillEffect.OwnDamage, amount = 16, cost = 70,
                            description = "Hace +{0} de daño por espada todo el combate" },
            new RaceSkill { family = "Hominidae", name = "Meditación", effect = SkillEffect.TeamHeal, amount = 15, cost = 80,
                            description = "El equipo recupera un {0} % de su vida" },
            new RaceSkill { family = "Hominidae", name = "Despertar", effect = SkillEffect.Revive, amount = 50, cost = 90,
                            description = "Levanta a un caído con un {0} % de su vida" },
            new RaceSkill { family = "Ursidae", name = "Muralla", effect = SkillEffect.TeamGuard, cost = 80,
                            description = "Nadie del equipo recibe daño esta ronda" },
            new RaceSkill { family = "Ursidae", name = "Piel de piedra", effect = SkillEffect.TeamShields, amount = 1, cost = 70,
                            description = "El equipo para {0} espada más al defenderse todo el combate" },
            new RaceSkill { name = "Instinto salvaje", effect = SkillEffect.Strike, amount = 120, cost = 90,
                            description = "{0} de daño al enemigo" },
        };

        public static RaceSkill Get(int index) => index >= 0 && index < All.Length ? All[index] : null;

        /// <summary>Posiciones en All de las que puede usar una raza (CharacterAppearance.family): las suyas y las comunes.</summary>
        public static IEnumerable<int> For(string family)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].family == null || All[i].family == family) yield return i;
        }

        public static bool CanUse(string family, RaceSkill s) => s != null && (s.family == null || s.family == family);
    }
}
