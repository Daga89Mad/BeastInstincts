// Assets/Scripts/Firebase/Datos.cs
//
// Lectura segura de los diccionarios que devuelve Firestore (snapshot.ToDictionary()).
// Los números llegan como long o double, las listas como List<object> y los
// mapas como Dictionary<string, object>. No depende del SDK, así que compila
// también sin BEAST_FIREBASE.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BeastInstincts
{
    public static class Datos
    {
        public static string Texto(IDictionary<string, object> d, string clave, string porDefecto = "")
            => d != null && d.TryGetValue(clave, out var v) && v != null ? v.ToString() : porDefecto;

        public static long Entero(IDictionary<string, object> d, string clave, long porDefecto = 0)
        {
            if (d == null || !d.TryGetValue(clave, out var v) || v == null) return porDefecto;
            try { return Convert.ToInt64(v); } catch { return porDefecto; }
        }

        public static bool Bool(IDictionary<string, object> d, string clave, bool porDefecto = false)
            => d != null && d.TryGetValue(clave, out var v) && v is bool b ? b : porDefecto;

        public static IDictionary<string, object> Mapa(IDictionary<string, object> d, string clave)
            => d != null && d.TryGetValue(clave, out var v) ? v as IDictionary<string, object> : null;

        public static List<object> Lista(IDictionary<string, object> d, string clave)
        {
            if (d == null || !d.TryGetValue(clave, out var v) || v == null) return new List<object>();
            if (v is List<object> l) return l;
            if (v is System.Collections.IEnumerable e && !(v is string))
            {
                var r = new List<object>();
                foreach (var o in e) r.Add(o);
                return r;
            }
            return new List<object>();
        }
    }

    /// Error ya traducido a un mensaje para el jugador.
    public class BeastException : Exception
    {
        public BeastException(string mensaje) : base(mensaje) { }
    }

    public static class Tareas
    {
        public const string SinConexion =
            "No se pudo conectar con el servidor. Comprueba tu conexión e inténtalo de nuevo.";

        /// Firestore no falla cuando no llega al servidor: se queda esperando.
        /// Con esto, a los [segundos] lanza un error en vez de colgar la pantalla.
        public static async Task<T> ConLimite<T>(Task<T> tarea, int segundos = 15)
        {
            if (await Task.WhenAny(tarea, Task.Delay(segundos * 1000)) != tarea)
                throw new BeastException(SinConexion);
            return await tarea;
        }

        public static async Task ConLimite(Task tarea, int segundos = 15)
        {
            if (await Task.WhenAny(tarea, Task.Delay(segundos * 1000)) != tarea)
                throw new BeastException(SinConexion);
            await tarea;
        }

        /// Mensaje para mostrar al jugador a partir de cualquier excepción.
        public static string Mensaje(Exception e)
        {
            while (e is AggregateException ag && ag.InnerExceptions.Count > 0) e = ag.InnerExceptions[0];
            if (e is BeastException || e is Auth.AuthException) return e.Message;
            var interna = e;
            while (interna != null)
            {
                if (interna is BeastException) return interna.Message;
                interna = interna.InnerException;
            }
            return string.IsNullOrEmpty(e?.Message) ? "Ha ocurrido un error." : e.Message;
        }
    }
}
