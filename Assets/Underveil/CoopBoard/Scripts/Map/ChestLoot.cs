using System;

namespace Underveil.CoopBoard
{
    public enum LootKind
    {
        Key,
        /// <summary>Se gasta durante la partida.</summary>
        Consumable,
        /// <summary>Ropa o arma: se queda en el inventario del jugador al salir de la partida.</summary>
        Gear,
        /// <summary>Tesoro para vender: también se queda en el inventario.</summary>
        Relic,
    }

    /// <summary>Qué hace un consumible. 'amount' de ChestItem es la cantidad.</summary>
    public enum LootEffect
    {
        None,
        Heal,         // cura 'amount' PV (0 = todos)
        Attack,       // +amount espadas en cada ataque, hasta el final del combate
        Defense,      // +amount escudos en cada defensa, hasta el final del combate
        Power,        // +amount de daño por espada, hasta el final del combate
        Magic,        // 'amount' de daño directo: los escudos no lo paran
        Stun,         // el jefe no actúa esta ronda
        Escape,       // la huida sale bien
        Revive,       // levanta a un compañero K.O. con 'amount' % de sus PV
        RevealFloor,  // descubre en el mapa las salas de la planta actual (se usa en el tablero)
    }

    /// <summary>Un objeto que puede salir en un cofre.</summary>
    public class ChestItem
    {
        public string id, name, description;
        public LootKind kind;
        /// <summary>Probabilidad relativa. La lista suma 100, así que equivale a un porcentaje.</summary>
        public int weight;
        public LootEffect effect;
        public int amount;
        /// <summary>Solo Gear: "cuerpo", "cabeza", "pies" o "armas" (los huecos de Equipamiento).</summary>
        public string slot;
        /// <summary>Solo Relic: dinero que vale al venderla.</summary>
        public int value;

        /// <summary>¿Se conserva al salir de la partida?</summary>
        public bool Exported => kind == LootKind.Gear || kind == LootKind.Relic;
    }

    /// <summary>
    /// Contenido de los cofres. Las 5 llaves salen siempre; cada uno de los demás cofres sortea un objeto de Items
    /// según su peso. Para cambiar nombres, efectos o probabilidades basta con tocar esta lista (no cambies los id
    /// de los objetos que ya tengan los jugadores: con ellos se guardan en Firestore).
    /// </summary>
    public static class ChestLoot
    {
        public static readonly ChestItem Key = new ChestItem
        { id = "llave", name = "Llave del Abismo", kind = LootKind.Key, description = "Hacen falta 5 para subir a la planta del jefe final." };

        public static readonly ChestItem[] Items =
        {
            // Consumibles
            Use("savia_roja",      "Savia Roja",                14, LootEffect.Heal, 100,       "Cura 100 PV."),
            Use("savia_alfa",      "Savia Alfa",                 4, LootEffect.Heal, 0,         "Cura todos los PV."),
            Use("colmillo_plasma", "Colmillo de Plasma",         9, LootEffect.Attack, 1,       "Ataque: 1 espada más en cada ataque durante el combate."),
            Use("caparazon_nano",  "Caparazón de Nanofibra",     9, LootEffect.Defense, 1,      "Defensa: 1 escudo más en cada defensa durante el combate."),
            Use("suero_feral",     "Suero Feral",                7, LootEffect.Power, 10,       "Poder: cada espada hace 10 más de daño durante el combate."),
            Use("nucleo_arcano",   "Núcleo Arcano",              7, LootEffect.Magic, 80,       "Mágico: 80 de daño directo que los escudos no paran."),
            Use("granada_pem",     "Granada PEM",                4, LootEffect.Stun, 1,         "El jefe no actúa esa ronda."),
            Use("baliza_humo",     "Baliza de Humo",             5, LootEffect.Escape, 1,       "La huida sale bien seguro."),
            Use("desfibrilador",   "Desfibrilador de Chatarra",  3, LootEffect.Revive, 50,      "Levanta a un compañero K.O. con la mitad de sus PV."),
            Use("radar_ecos",      "Radar de Ecos",              4, LootEffect.RevealFloor, 1,  "Descubre en el mapa todas las salas de la planta."),
            // Ropa y armas
            Gear("chaqueta_saqueador", "Chaqueta de Saqueador",      4, "cuerpo", "Cuero remendado con placas de dron."),
            Gear("mascara_filtro",     "Máscara de la Zona Gris",    3, "cabeza", "Filtra el aire de las ruinas."),
            Gear("botas_gravitatorias", "Botas Gravitatorias",       3, "pies",   "Aún les queda carga de antes del desastre."),
            Gear("garras_hidraulicas", "Garras Hidráulicas",         3, "armas",  "Piezas de taller convertidas en zarpas."),
            Gear("katana_neon",        "Katana de Neón Roto",        2, "armas",  "El filo parpadea, pero corta."),
            Gear("casco_titan",        "Casco del Último Titán",     1, "cabeza", "De un guardián de los túneles."),
            Gear("exotraje_colmena",   "Exotraje Colmena",           1, "cuerpo", "Mil celdas de blindaje inteligente."),
            Gear("baston_satelite",    "Bastón del Satélite Caído",  1, "armas",  "Todavía recibe señal de la órbita."),
            // Reliquias para vender
            Relic("bateria_grafeno", "Batería de Grafeno",           8, 50,   "Alimenta un barrio entero durante un día."),
            Relic("consola_retro",   "Consola Retro Intacta",        5, 120,  "Nadie recuerda las reglas del juego."),
            Relic("chip_vieja_red",  "Chip de la Vieja Red",         2, 250,  "Guarda recuerdos de los humanos."),
            Relic("corona_humana",   "Corona del Último Humano",     1, 1000, "Los coleccionistas matarían por ella."),
        };

        public static ChestItem Find(string id) => id == Key.id ? Key : Array.Find(Items, i => i.id == id);

        public static int TotalWeight
        {
            get
            {
                int total = 0;
                foreach (var i in Items) total += i.weight;
                return total;
            }
        }

        /// <summary>Objeto que corresponde a una tirada de 0 a TotalWeight - 1.</summary>
        public static ChestItem Pick(int roll)
        {
            foreach (var i in Items)
            {
                if (roll < i.weight) return i;
                roll -= i.weight;
            }
            return null;
        }

        private static ChestItem Use(string id, string name, int weight, LootEffect effect, int amount, string description) =>
            new ChestItem { id = id, name = name, weight = weight, kind = LootKind.Consumable, effect = effect, amount = amount, description = description };

        private static ChestItem Gear(string id, string name, int weight, string slot, string description) =>
            new ChestItem { id = id, name = name, weight = weight, kind = LootKind.Gear, slot = slot, description = description };

        private static ChestItem Relic(string id, string name, int weight, int value, string description) =>
            new ChestItem { id = id, name = name, weight = weight, kind = LootKind.Relic, value = value, description = description };
    }
}
