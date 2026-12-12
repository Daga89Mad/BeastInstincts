using System;
using System.Collections.Generic;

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

        /// <summary>Última modificación (segundos Unix, UTC).</summary>
        public long actualizado;

        public static CharacterRecord CreateNew()
        {
            return new CharacterRecord
            {
                id = Guid.NewGuid().ToString("N"),
                nombre = "",
                raza = Raza.Felidae,
                evolucion = 0,
                fuerza = 10, defensa = 10, ataque = 10, magico = 10, defensaMagica = 10
            };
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

    /// <summary>Personajes de partida (los siete modelos actuales). Valores orientativos para ajustar en el administrador.</summary>
    public static class CharacterSeedData
    {
        public static List<CharacterRecord> Create()
        {
            return new List<CharacterRecord>
            {
                Make("ronin-pup",             "Ronin Pup",        Raza.Canidae,   0, 12, 10, 12,  6,  8),
                Make("ronin-shiba",           "Ronin Shiba",      Raza.Canidae,   1, 18, 15, 18,  9, 12),
                Make("ronin-whiskers",        "Ronin Whiskers",   Raza.Felidae,   0, 10,  8, 14,  8,  8),
                Make("ronin-whiskers-evo",    "Ronin Whiskers",   Raza.Felidae,   1, 15, 12, 21, 12, 12),
                Make("wandering-monkey-monk", "Monje Errante",    Raza.Hominidae, 0,  9,  9,  9, 13, 11),
                Make("ape-sentinel",          "Simio Centinela",  Raza.Hominidae, 1, 14, 14, 14, 19, 16),
                Make("gentle-grizzly",        "Gentle Grizzly",   Raza.Ursidae,   0, 15, 14, 11,  5,  9),
            };
        }

        private static CharacterRecord Make(string id, string nombre, Raza raza, int evo,
            int fuerza, int defensa, int ataque, int magico, int defensaMagica)
        {
            return new CharacterRecord
            {
                id = id, nombre = nombre, raza = raza, evolucion = evo,
                fuerza = fuerza, defensa = defensa, ataque = ataque, magico = magico, defensaMagica = defensaMagica
            };
        }
    }
}
