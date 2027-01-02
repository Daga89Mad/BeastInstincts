// Assets/Scripts/Personajes/BonusEquipo.cs
//
// Lo que cada pieza de equipamiento suma a la ficha de combate de quien la lleva.
// El mismo traje tiene un id por raza y por forma, pero un solo bonus para todos.
//
// Para dar stats a otra pieza (por ejemplo, un arma) basta con añadir una línea
// a Tabla con sus ids (EquipmentItem.id). Una pieza que no está aquí no suma nada.
//
// Se suma al leer la ficha (CharacterAppearance.CombatStats), nunca se guarda: los
// dos jugadores lo calculan igual a partir del equipamiento de cada personaje. Es
// un valor fijo, el mismo en la forma base y en la evolución.

using System.Collections.Generic;

namespace BeastInstincts.Personajes
{
    public class BonusEquipo
    {
        public int vida, danoEspada, mutageno, dadosAtaque, dadosDefensa, dadosMagia, dadosHabilidad;

        static readonly Dictionary<string, BonusEquipo> Tabla = new Dictionary<string, BonusEquipo>();

        static BonusEquipo()
        {
            // Trajes: ids de la forma base (perro, gato, mono) y de la evolucionada

            // Conejo Mecha
            Poner(new BonusEquipo { vida = 20 },
                "outfit.mechabunnyshiba", "outfit.cyberbunnycat", "outfit.cyberbunnychimp",
                "outfit.cyberbunnyshibawarrior", "outfit.mechawhiskerronin", "outfit.mechabunnychimp");
            // Túnica Rúnica
            Poner(new BonusEquipo { dadosMagia = 1 },
                "outfit.hoodedshibamystic", "outfit.runeclawmysticfeline", "outfit.runicchimpsage",
                "outfit.runicshibasentinel", "outfit.runehoodape");
            // Centinela
            Poner(new BonusEquipo { danoEspada = 4 },
                "outfit.hoodedshibasentinel", "outfit.felineshadowscout", "outfit.shadowchimpsentinel",
                "outfit.runemarkedcatguardian");
            // Steampunk
            Poner(new BonusEquipo { dadosHabilidad = 1 },
                "outfit.steampunkshibacaptain", "outfit.gearwhiskerclockworkcat", "outfit.professorgearwhisker");
            // Nómada (gato y mono)
            Poner(new BonusEquipo { vida = 10, danoEspada = 1 },
                "outfit.mysticwhiskersage", "outfit.hoodedmonkeynomad");
            // Ninja (perro)
            Poner(new BonusEquipo { danoEspada = 1, dadosHabilidad = 1 },
                "outfit.ninjashiba");
        }

        static void Poner(BonusEquipo bonus, params string[] ids)
        {
            foreach (var id in ids) Tabla.Add(id, bonus);
        }

        /// Bonus de una pieza. Null si no da ninguno.
        public static BonusEquipo De(string itemId) =>
            !string.IsNullOrEmpty(itemId) && Tabla.TryGetValue(itemId, out var b) ? b : null;

        /// Copia de la ficha con el bonus de cada pieza sumado.
        public static FichaCombate Sumar(FichaCombate ficha, params string[] itemIds)
        {
            var f = ficha.Copia();
            foreach (var id in itemIds)
            {
                var b = De(id);
                if (b == null) continue;
                f.vida += b.vida;
                f.danoEspada += b.danoEspada;
                f.mutageno += b.mutageno;
                f.dadosAtaque = FichaCombate.Dados(f.dadosAtaque + b.dadosAtaque);
                f.dadosDefensa = FichaCombate.Dados(f.dadosDefensa + b.dadosDefensa);
                f.dadosMagia = FichaCombate.Dados(f.dadosMagia + b.dadosMagia);
                f.dadosHabilidad = FichaCombate.Dados(f.dadosHabilidad + b.dadosHabilidad);
            }
            return f;
        }

        /// Texto para la interfaz: "+10 vida, +1 daño".
        public override string ToString()
        {
            var t = new List<string>();
            if (vida != 0) t.Add($"+{vida} vida");
            if (danoEspada != 0) t.Add($"+{danoEspada} daño");
            if (mutageno != 0) t.Add($"+{mutageno} {FichaCombate.NombreMutageno.ToLower()}");
            Dado(t, dadosAtaque, "ataque");
            Dado(t, dadosDefensa, "defensa");
            Dado(t, dadosMagia, "magia");
            Dado(t, dadosHabilidad, "habilidad");
            return string.Join(", ", t);
        }

        static void Dado(List<string> t, int n, string tipo)
        {
            if (n != 0) t.Add($"+{n} {(n == 1 ? "dado" : "dados")} de {tipo}");
        }
    }
}
