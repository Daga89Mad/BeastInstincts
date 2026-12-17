// Assets/Scripts/Personajes/PersonajesService.cs
//
// Colección de personajes del jugador en Firestore:
//   Jugadores/{uid}/Personajes/{modelo}
// Sin BEAST_FIREBASE se guarda en PlayerPrefs, para poder probar la escena de
// Equipamiento en el editor.

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BeastInstincts.Jugador;
using UnityEngine;
#if BEAST_FIREBASE
using Firebase.Firestore;
#endif

namespace BeastInstincts.Personajes
{
    public static class PersonajesService
    {
        public const string Subcoleccion = "Personajes";

        /// Carga todos los personajes guardados del jugador, por id de modelo.
        public static async Task<Dictionary<string, PersonajeJugador>> CargarAsync()
        {
            var r = new Dictionary<string, PersonajeJugador>();
#if BEAST_FIREBASE
            var uid = JugadorService.Uid;
            if (string.IsNullOrEmpty(uid)) throw new BeastException("No hay sesión iniciada.");
            var snap = await Tareas.ConLimite(Coleccion(uid).GetSnapshotAsync());
            foreach (var doc in snap.Documents)
            {
                var p = PersonajeJugador.DesdeDiccionario(doc.ToDictionary(), doc.Id);
                if (!string.IsNullOrEmpty(p.modelo)) r[p.modelo] = p;
            }
#else
            await Task.Yield();
            var json = PlayerPrefs.GetString(ClaveLocal, "");
            var lista = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<ListaLocal>(json);
            if (lista?.personajes != null)
                foreach (var p in lista.personajes) if (!string.IsNullOrEmpty(p.modelo)) r[p.modelo] = p;
#endif
            return r;
        }

        /// Guarda (crea o sobrescribe) un personaje de la colección.
        public static async Task GuardarAsync(PersonajeJugador p)
        {
#if BEAST_FIREBASE
            var uid = JugadorService.Uid;
            if (string.IsNullOrEmpty(uid)) throw new BeastException("No hay sesión iniciada.");
            var datos = p.ADiccionario(conActivo: true);
            datos["actualizado"] = FieldValue.ServerTimestamp;
            await Tareas.ConLimite(Coleccion(uid).Document(p.modelo).SetAsync(datos));
#else
            var todos = await CargarAsync();
            todos[p.modelo] = p.Clonar();
            PlayerPrefs.SetString(ClaveLocal, JsonUtility.ToJson(new ListaLocal { personajes = todos.Values.ToList() }));
            PlayerPrefs.Save();
#endif
        }

        public static List<PersonajeJugador> Activos(IDictionary<string, PersonajeJugador> coleccion) =>
            coleccion.Values.Where(p => p.activo).Take(PersonajeJugador.MaxActivos).ToList();

#if BEAST_FIREBASE
        static CollectionReference Coleccion(string uid) =>
            JugadorService.Documento(uid).Collection(Subcoleccion);
#else
        const string ClaveLocal = "BeastInstincts.Personajes";

        [System.Serializable]
        class ListaLocal { public List<PersonajeJugador> personajes = new List<PersonajeJugador>(); }
#endif
    }
}
