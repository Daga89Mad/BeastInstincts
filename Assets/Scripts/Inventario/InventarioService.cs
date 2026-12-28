// Assets/Scripts/Inventario/InventarioService.cs
//
// Inventario del jugador fuera de la partida: ropa, armas y reliquias que encuentra en los cofres.
//   Jugadores/{uid}/Inventario/{objetoId}   { tipo, cantidad, actualizado }
// El nombre, el hueco y el valor de cada objeto están en ChestLoot. De momento solo se guardan: equiparlos,
// que suban atributos y venderlos viene después.
// Sin BEAST_FIREBASE se guarda en PlayerPrefs.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BeastInstincts.Jugador;
using Underveil.CoopBoard;
using UnityEngine;
#if BEAST_FIREBASE
using Firebase.Firestore;
#endif

namespace BeastInstincts.Inventario
{
    public static class InventarioService
    {
        public const string Subcoleccion = "Inventario";

        /// Guarda un objeto encontrado sin esperar. Si no hay red, Firestore lo envía al recuperarla.
        public static async void Guardar(ChestItem objeto)
        {
            try { await AgregarAsync(objeto); }
            catch (Exception e) { Debug.LogError($"[Inventario] No se pudo guardar {objeto.id}: {e.Message}"); }
        }

#if BEAST_FIREBASE
        static CollectionReference Coleccion()
        {
            var uid = JugadorService.Uid;
            if (string.IsNullOrEmpty(uid)) throw new BeastException("No hay sesión iniciada.");
            return JugadorService.Documento(uid).Collection(Subcoleccion);
        }

        static Task AgregarAsync(ChestItem objeto) =>
            Coleccion().Document(objeto.id).SetAsync(new Dictionary<string, object>
            {
                { "tipo", objeto.kind == LootKind.Gear ? "equipo" : "reliquia" },
                { "cantidad", FieldValue.Increment(1) },
                { "actualizado", FieldValue.ServerTimestamp },
            }, SetOptions.MergeAll);

        /// Objetos guardados: id de ChestLoot → cantidad.
        public static async Task<Dictionary<string, int>> CargarAsync()
        {
            var r = new Dictionary<string, int>();
            var snap = await Tareas.ConLimite(Coleccion().GetSnapshotAsync());
            foreach (var doc in snap.Documents) r[doc.Id] = (int)Datos.Entero(doc.ToDictionary(), "cantidad");
            return r;
        }
#else
        static string Clave(string id) => "BeastInstincts.Inventario." + id;

        static Task AgregarAsync(ChestItem objeto)
        {
            PlayerPrefs.SetInt(Clave(objeto.id), PlayerPrefs.GetInt(Clave(objeto.id)) + 1);
            PlayerPrefs.Save();
            return Task.CompletedTask;
        }

        public static Task<Dictionary<string, int>> CargarAsync()
        {
            var r = new Dictionary<string, int>();
            foreach (var o in ChestLoot.Items)
                if (PlayerPrefs.GetInt(Clave(o.id)) > 0) r[o.id] = PlayerPrefs.GetInt(Clave(o.id));
            return Task.FromResult(r);
        }
#endif
    }
}
