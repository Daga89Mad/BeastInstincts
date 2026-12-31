// Assets/Scripts/Personajes/PersonajeJugador.cs
//
// Un personaje de la colección del jugador: qué modelo es, su forma, su color,
// el equipamiento que lleva y si está activo (máximo 3 activos).
//
// Firestore: Jugadores/{uid}/Personajes/{modelo}
//   { modelo, familia, nombre, nivel, evolucionado, color,
//     equipamiento: { cuerpo, cabeza, pies, armas }, activo, actualizado }
//
// En las salas se guarda la misma estructura, sin "activo" ni "actualizado" y con
// "combate": { base, evolucion } (FichaCombate), que pone FichasPersonajes.
//
// "evolucionado" es siempre false: solo se evoluciona durante un combate.

using System;
using System.Collections.Generic;
using Underveil.CharacterCreation;

namespace BeastInstincts.Personajes
{
    [Serializable]
    public class PersonajeJugador
    {
        public const int MaxActivos = 3;

        public string modelo;
        public string familia;
        public string nombre;
        public bool evolucionado;
        /// Determina cuántos dados lanza (FichaCombate.ConNivel).
        public int nivel = 1;
        /// Fichas de combate de la forma base y de la evolución. Null si no se han puesto (FichasPersonajes.Completar).
        public FichaCombate ficha, fichaEvolucion;
        public string color;
        public string cuerpo, cabeza, pies, armas;
        public bool activo;

        public PersonajeJugador Clonar() => (PersonajeJugador)MemberwiseClone();

        public string Equipo(EquipmentSlot s)
        {
            switch (s)
            {
                case EquipmentSlot.Cuerpo: return cuerpo;
                case EquipmentSlot.Cabeza: return cabeza;
                case EquipmentSlot.Pies: return pies;
                default: return armas;
            }
        }

        /// Mismo aspecto (modelo, forma, color y equipamiento), sin mirar "activo".
        public bool MismoAspecto(PersonajeJugador o) =>
            o != null && modelo == o.modelo && evolucionado == o.evolucionado && (color ?? "") == (o.color ?? "") &&
            (cuerpo ?? "") == (o.cuerpo ?? "") && (cabeza ?? "") == (o.cabeza ?? "") &&
            (pies ?? "") == (o.pies ?? "") && (armas ?? "") == (o.armas ?? "");

        // ── Conversión con la creación de personaje ─────────────────

        public static PersonajeJugador DesdeApariencia(CharacterAppearance a, string nombre)
        {
            return new PersonajeJugador
            {
                modelo = a.modelId,
                familia = a.family,
                nombre = nombre,
                evolucionado = a.evolved,
                color = a.colorId ?? "",
                cuerpo = a.bodyItemId ?? "",
                cabeza = a.headItemId ?? "",
                pies = a.feetItemId ?? "",
                armas = a.weaponItemId ?? "",
            };
        }

        public CharacterAppearance AApariencia()
        {
            return new CharacterAppearance
            {
                characterName = nombre,
                family = familia,
                modelId = modelo,
                evolved = evolucionado,
                colorId = color,
                bodyItemId = cuerpo,
                headItemId = cabeza,
                feetItemId = pies,
                weaponItemId = armas,
                level = Math.Max(1, nivel),
                stats = ficha,
                evolvedStats = fichaEvolucion,
                createdAtUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            };
        }

        /// Personaje sin equipar a partir de un modelo base del catálogo.
        public static PersonajeJugador DesdeModelo(CharacterModelDefinition m)
        {
            return new PersonajeJugador
            {
                modelo = m.id,
                familia = m.family.ToString(),
                nombre = m.displayName,
                color = m.colorVariants != null && m.colorVariants.Count > 0 ? m.colorVariants[0].id : "",
                cuerpo = "", cabeza = "", pies = "", armas = "",
            };
        }

        // ── Firestore ───────────────────────────────────────────────

        public Dictionary<string, object> ADiccionario(bool conActivo)
        {
            var d = new Dictionary<string, object>
            {
                { "modelo", modelo ?? "" },
                { "familia", familia ?? "" },
                { "nombre", nombre ?? "" },
                { "nivel", Math.Max(1, nivel) },
                { "evolucionado", evolucionado },
                { "color", color ?? "" },
                { "equipamiento", new Dictionary<string, object>
                    {
                        { "cuerpo", cuerpo ?? "" },
                        { "cabeza", cabeza ?? "" },
                        { "pies", pies ?? "" },
                        { "armas", armas ?? "" },
                    }
                },
            };
            if (conActivo) d["activo"] = activo;
            else if (ficha != null && fichaEvolucion != null)
                d["combate"] = new Dictionary<string, object> { { "base", ficha.ADiccionario() }, { "evolucion", fichaEvolucion.ADiccionario() } };
            return d;
        }

        public static PersonajeJugador DesdeDiccionario(IDictionary<string, object> d, string idPorDefecto = "")
        {
            var eq = Datos.Mapa(d, "equipamiento");
            var combate = Datos.Mapa(d, "combate");
            return new PersonajeJugador
            {
                modelo = Datos.Texto(d, "modelo", idPorDefecto),
                familia = Datos.Texto(d, "familia"),
                nombre = Datos.Texto(d, "nombre"),
                evolucionado = Datos.Bool(d, "evolucionado"),
                nivel = Math.Max(1, (int)Datos.Entero(d, "nivel", 1)),
                ficha = FichaCombate.DesdeDiccionario(Datos.Mapa(combate, "base")),
                fichaEvolucion = FichaCombate.DesdeDiccionario(Datos.Mapa(combate, "evolucion")),
                color = Datos.Texto(d, "color"),
                cuerpo = Datos.Texto(eq, "cuerpo"),
                cabeza = Datos.Texto(eq, "cabeza"),
                pies = Datos.Texto(eq, "pies"),
                armas = Datos.Texto(eq, "armas"),
                activo = Datos.Bool(d, "activo"),
            };
        }
    }

    /// Catálogo de personajes jugables: los modelos base de la base de datos de
    /// creación de personaje (las evoluciones son una forma del mismo personaje).
    public static class CatalogoPersonajes
    {
        public static List<CharacterModelDefinition> Modelos(CharacterDatabase db)
        {
            var r = new List<CharacterModelDefinition>();
            if (db == null) return r;
            foreach (var f in db.families)
            {
                if (f == null || f.models == null) continue;
                foreach (var m in f.models)
                    if (m != null && !m.isEvolution && !string.IsNullOrEmpty(m.id)) r.Add(m);
            }
            return r;
        }

        /// Personaje guardado del jugador o, si no lo tiene, el modelo sin equipar.
        public static PersonajeJugador Resolver(CharacterDatabase db, string modelo,
                                                IDictionary<string, PersonajeJugador> coleccion)
        {
            if (coleccion != null && coleccion.TryGetValue(modelo, out var p)) return p.Clonar();
            var m = db != null ? db.FindModel(modelo) : null;
            return m != null ? PersonajeJugador.DesdeModelo(m) : null;
        }
    }
}
