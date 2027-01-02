using System;
using System.Collections.Generic;
using BeastInstincts.Personajes;

namespace BeastInstincts.Admin
{
    /// <summary>
    /// Razas jugables. Los valores coinciden con BiologicalFamily de la creación de personaje
    /// (Felidae = 0, Canidae = 1, ...), así se pueden convertir con un simple cast.
    /// </summary>
    public enum Raza
    {
        Felidae = 0,
        Canidae = 1,
        Ursidae = 2,
        Mustelidae = 3,
        Hominidae = 4,
        Falconidae = 5
    }

    public static class RazaInfo
    {
        public static readonly Raza[] All = (Raza[])Enum.GetValues(typeof(Raza));

        public static string DisplayName(Raza raza)
        {
            switch (raza)
            {
                case Raza.Felidae: return "Felinos";
                case Raza.Canidae: return "Cánidos";
                case Raza.Ursidae: return "Úrsidos";
                case Raza.Mustelidae: return "Mustélidos";
                case Raza.Hominidae: return "Homínidos";
                case Raza.Falconidae: return "Falcónidos";
                default: return raza.ToString();
            }
        }
    }

    /// <summary>
    /// Atributos genéricos que llevan todos los personajes.
    /// Serializable con JsonUtility (guardado local) y convertible a diccionario (Firestore).
    /// </summary>
    [Serializable]
    public class CharacterRecord
    {
        public const int MinStat = 0;
        public const int MaxStat = 999;
        public const int MaxEvolucion = 5;

        public string id;
        public string nombre;
        public Raza raza;
        /// <summary>Etapa de evolución: 0 = forma base, 1 = primera evolución, ...</summary>
        public int evolucion;

        public int fuerza;
        public int defensa;
        public int ataque;
        public int magico;
        public int defensaMagica;

        // Combate (FichaCombate). 0 = registro guardado antes de que existieran: lo completa CharacterSeedData.Upgrade.
        public int vida;
        /// <summary>Vida que quita cada espada.</summary>
        public int danoEspada;
        /// <summary>Máximo del recurso que gastan la magia y la habilidad.</summary>
        public int mutageno;
        public int dadosAtaque, dadosDefensa, dadosMagia, dadosHabilidad;

        /// <summary>Última modificación (segundos Unix, UTC).</summary>
        public long actualizado;

        public bool HasCombatData => dadosAtaque > 0;

        public FichaCombate Ficha() => new FichaCombate
        {
            vida = vida, danoEspada = danoEspada, mutageno = mutageno,
            dadosAtaque = dadosAtaque, dadosDefensa = dadosDefensa, dadosMagia = dadosMagia, dadosHabilidad = dadosHabilidad
        };

        public void SetFicha(FichaCombate f)
        {
            vida = f.vida; danoEspada = f.danoEspada; mutageno = f.mutageno;
            dadosAtaque = f.dadosAtaque; dadosDefensa = f.dadosDefensa; dadosMagia = f.dadosMagia; dadosHabilidad = f.dadosHabilidad;
        }

        public static CharacterRecord CreateNew()
        {
            var r = new CharacterRecord
            {
                id = Guid.NewGuid().ToString("N"),
                nombre = "",
                raza = Raza.Felidae,
                evolucion = 0,
                fuerza = 10, defensa = 10, ataque = 10, magico = 10, defensaMagica = 10
            };
            r.SetFicha(FichaCombate.Base());
            return r;
        }

        public CharacterRecord Clone()
        {
            return (CharacterRecord)MemberwiseClone();
        }

        /// <summary>Recorta los valores a los rangos válidos.</summary>
        public void Clamp()
        {
            if (nombre != null) nombre = nombre.Trim();
            evolucion = Math.Max(0, Math.Min(MaxEvolucion, evolucion));
            fuerza = ClampStat(fuerza);
            defensa = ClampStat(defensa);
            ataque = ClampStat(ataque);
            magico = ClampStat(magico);
            defensaMagica = ClampStat(defensaMagica);
            vida = Math.Max(1, ClampStat(vida));
            danoEspada = Math.Max(1, ClampStat(danoEspada));
            mutageno = Math.Max(1, ClampStat(mutageno));
            dadosAtaque = FichaCombate.Dados(dadosAtaque);
            dadosDefensa = FichaCombate.Dados(dadosDefensa);
            dadosMagia = FichaCombate.Dados(dadosMagia);
            dadosHabilidad = FichaCombate.Dados(dadosHabilidad);
        }

        private static int ClampStat(int v) => Math.Max(MinStat, Math.Min(MaxStat, v));

        public string Validate()
        {
            if (string.IsNullOrWhiteSpace(nombre)) return "El nombre no puede estar vacío.";
            if (string.IsNullOrEmpty(id)) return "Falta el identificador.";
            return null;
        }

        public Dictionary<string, object> ToDictionary()
        {
            return new Dictionary<string, object>
            {
                { "id", id },
                { "nombre", nombre },
                { "raza", raza.ToString() },
                { "evolucion", evolucion },
                { "fuerza", fuerza },
                { "defensa", defensa },
                { "ataque", ataque },
                { "magico", magico },
                { "defensaMagica", defensaMagica },
                { "vida", vida },
                { "danoEspada", danoEspada },
                { "mutageno", mutageno },
                { "dadosAtaque", dadosAtaque },
                { "dadosDefensa", dadosDefensa },
                { "dadosMagia", dadosMagia },
                { "dadosHabilidad", dadosHabilidad },
                { "actualizado", actualizado }
            };
        }

        public static CharacterRecord FromDictionary(string docId, IDictionary<string, object> d)
        {
            var r = new CharacterRecord { id = docId };
            r.nombre = GetString(d, "nombre");
            Enum.TryParse(GetString(d, "raza"), out r.raza);
            r.evolucion = GetInt(d, "evolucion");
            r.fuerza = GetInt(d, "fuerza");
            r.defensa = GetInt(d, "defensa");
            r.ataque = GetInt(d, "ataque");
            r.magico = GetInt(d, "magico");
            r.defensaMagica = GetInt(d, "defensaMagica");
            r.vida = GetInt(d, "vida");
            r.danoEspada = GetInt(d, "danoEspada");
            r.mutageno = GetInt(d, "mutageno");
            r.dadosAtaque = GetInt(d, "dadosAtaque");
            r.dadosDefensa = GetInt(d, "dadosDefensa");
            r.dadosMagia = GetInt(d, "dadosMagia");
            r.dadosHabilidad = GetInt(d, "dadosHabilidad");
            r.actualizado = GetLong(d, "actualizado");
            return r;
        }

        private static string GetString(IDictionary<string, object> d, string key)
            => d != null && d.TryGetValue(key, out var v) && v != null ? v.ToString() : "";

        private static long GetLong(IDictionary<string, object> d, string key)
        {
            if (d == null || !d.TryGetValue(key, out var v) || v == null) return 0;
            try { return Convert.ToInt64(v); } catch { return 0; }
        }

        private static int GetInt(IDictionary<string, object> d, string key) => (int)GetLong(d, key);
    }

    /// <summary>
    /// Personajes de partida: los cuatro jugables y sus evoluciones. Valores orientativos para ajustar en el administrador.
    /// Cada evolución lleva escrito el doble que su forma base y un dado más de cada tipo; nada se multiplica al jugar.
    /// </summary>
    public static class CharacterSeedData
    {
        public static List<CharacterRecord> Create()
        {
            return new List<CharacterRecord>
            {
                Make("ronin-pup",             "Ronin Pup",        Raza.Canidae,   0, 12, 10, 12,  6,  8),
                Make("ronin-shiba",           "Ronin Shiba",      Raza.Canidae,   1, 24, 20, 24, 12, 16),
                Make("ronin-whiskers",        "Ronin Whiskers",   Raza.Felidae,   0, 10,  8, 14,  8,  8),
                Make("ronin-whiskers-evo",    "Ronin Whiskers",   Raza.Felidae,   1, 20, 16, 28, 16, 16),
                Make("wandering-monkey-monk", "Monje Errante",    Raza.Hominidae, 0,  9,  9,  9, 13, 11),
                Make("ape-sentinel",          "Simio Centinela",  Raza.Hominidae, 1, 18, 18, 18, 26, 22),
                Make("gentle-grizzly",        "Gentle Grizzly",   Raza.Ursidae,   0, 15, 14, 11,  5,  9),
                Make("gentle-grizzly-evo",    "Gentle Grizzly",   Raza.Ursidae,   1, 30, 28, 22, 10, 18),
            };
        }

        /// <summary>Modelo jugable (CharacterModelDefinition.id) → registro de su forma base y de su evolución.</summary>
        private static readonly (string model, string baseId, string evoId)[] Pairs =
        {
            ("canidae.roninpup",              "ronin-pup",             "ronin-shiba"),
            ("felidae.roninwhiskers",         "ronin-whiskers",        "ronin-whiskers-evo"),
            ("hominidae.wanderingmonkeymonk", "wandering-monkey-monk", "ape-sentinel"),
            ("ursidae.gentlegrizzly",         "gentle-grizzly",        "gentle-grizzly-evo"),
        };

        /// <summary>Registro de un modelo jugable (null si es un modelo nuevo que no está en la tabla).</summary>
        public static string RecordIdFor(string modelId, bool evolved)
        {
            foreach (var p in Pairs) if (p.model == modelId) return evolved ? p.evoId : p.baseId;
            return null;
        }

        /// <summary>
        /// Completa los registros guardados antes de que existieran los dados: les pone su ficha de combate y deja escrito
        /// en cada evolución el doble de lo que tiene ahora su forma base. Solo toca registros sin dados o sin mutágeno, así
        /// que no pisa lo que se ajuste después. Devuelve los que hay que guardar.
        /// </summary>
        public static List<CharacterRecord> Upgrade(List<CharacterRecord> records)
        {
            // Registros con dados pero de antes de que existiera el mutágeno: solo se les pone ese valor
            var changed = records.FindAll(r => r.HasCombatData && r.mutageno <= 0);
            foreach (var r in changed) r.mutageno = r.evolucion > 0 ? FichaCombate.MutagenoEvolucion : FichaCombate.MutagenoBase;

            var old = records.FindAll(r => !r.HasCombatData);
            foreach (var r in old) r.SetFicha(r.evolucion > 0 ? FichaCombate.Evolucion() : FichaCombate.Base());
            foreach (var p in Pairs)
            {
                var from = records.Find(r => r.id == p.baseId);
                if (from == null || !old.Contains(from)) continue;
                var evo = records.Find(r => r.id == p.evoId);
                if (evo == null)
                {
                    evo = from.Clone();
                    evo.id = p.evoId;
                    evo.evolucion = 1;
                    evo.SetFicha(FichaCombate.Evolucion());
                    records.Add(evo);
                    old.Add(evo);
                }
                else if (!old.Contains(evo)) continue;
                evo.fuerza = from.fuerza * 2;
                evo.defensa = from.defensa * 2;
                evo.ataque = from.ataque * 2;
                evo.magico = from.magico * 2;
                evo.defensaMagica = from.defensaMagica * 2;
                evo.Clamp();
            }
            old.AddRange(changed);
            return old;
        }

        private static CharacterRecord Make(string id, string nombre, Raza raza, int evo,
            int fuerza, int defensa, int ataque, int magico, int defensaMagica)
        {
            var r = new CharacterRecord
            {
                id = id, nombre = nombre, raza = raza, evolucion = evo,
                fuerza = fuerza, defensa = defensa, ataque = ataque, magico = magico, defensaMagica = defensaMagica
            };
            r.SetFicha(evo > 0 ? FichaCombate.Evolucion() : FichaCombate.Base());
            return r;
        }
    }
}
