namespace Underveil.CoopBoard
{
    /// <summary>Un objeto que puede salir en un cofre.</summary>
    public class ChestItem
    {
        public readonly string id, name;
        public ChestItem(string id, string name) { this.id = id; this.name = name; }
    }

    /// <summary>Contenido de los cofres. Las 5 llaves salen siempre; el resto de cofres sortea un objeto de Items.</summary>
    public static class ChestLoot
    {
        public static readonly ChestItem Key = new ChestItem("llave", "una llave");

        /// <summary>
        /// Objetos que salen al azar en los cofres sin llave. Pendiente de definir la lista: mientras esté vacía,
        /// esos cofres están vacíos. Ejemplo: new ChestItem("pocion", "una poción de vida"),
        /// </summary>
        public static readonly ChestItem[] Items = { };
    }
}
