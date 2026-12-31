// Assets/Scripts/Personajes/FichasPersonajes.cs
//
// Une cada modelo jugable con sus dos registros del administrador de personajes
// (forma base y evolución) y le pone sus fichas de combate.
//
// Las fichas se copian en el personaje al marcarse listo en la sala, así que los
// dos jugadores usan los mismos números aunque se edite el administrador a mitad
// de partida.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BeastInstincts.Admin;
using UnityEngine;

namespace BeastInstincts.Personajes
{
    public static class FichasPersonajes
    {
        static Dictionary<string, FichaCombate> _porRegistro = Indexar(CharacterSeedData.Create());

        /// Carga los valores del administrador. Si no se puede, se usan los de CharacterSeedData.
        public static async Task CargarAsync()
        {
            try
            {
#if BEAST_FIREBASE
                ICharacterRepository repo = new FirestoreCharacterRepository();
#else
                ICharacterRepository repo = new LocalJsonCharacterRepository();
#endif
                var registros = await Tareas.ConLimite(repo.LoadAllAsync());
                if (registros.Count == 0) registros = CharacterSeedData.Create();
                CharacterSeedData.Upgrade(registros);
                _porRegistro = Indexar(registros);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Personajes] Sin los valores del administrador; se usan los de serie: " + Tareas.Mensaje(e));
            }
        }

        public static FichaCombate De(string modelo, bool evolucionado)
        {
            var id = CharacterSeedData.RecordIdFor(modelo, evolucionado);
            if (id != null && _porRegistro.TryGetValue(id, out var f) && f.Valida) return f;
            return evolucionado ? FichaCombate.Evolucion() : FichaCombate.Base();
        }

        public static void Completar(PersonajeJugador p)
        {
            if (p == null) return;
            p.ficha = De(p.modelo, false);
            p.fichaEvolucion = De(p.modelo, true);
        }

        static Dictionary<string, FichaCombate> Indexar(List<CharacterRecord> registros)
        {
            var r = new Dictionary<string, FichaCombate>();
            foreach (var c in registros) if (!string.IsNullOrEmpty(c.id)) r[c.id] = c.Ficha();
            return r;
        }
    }
}
