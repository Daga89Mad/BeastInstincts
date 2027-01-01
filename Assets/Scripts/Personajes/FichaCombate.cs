// Assets/Scripts/Personajes/FichaCombate.cs
//
// Lo que un personaje lleva al combate: vida, daño por espada y cuántos dados
// lanza de cada tipo. Cada personaje tiene dos fichas, la de su forma base y la
// de su evolución, con los valores ya escritos (la evolución no se calcula al
// jugar). Se ajustan en la escena de administrador (colección characters).
//
// Los dados de la ficha son los del nivel 1; cada nivel del personaje suma uno.

using System;
using System.Collections.Generic;

namespace BeastInstincts.Personajes
{
    [Serializable]
    public class FichaCombate
    {
        /// Tope de dados por tirada (lo que cabe en la bandeja y en la codificación de CombatDice).
        public const int MaxDados = 8;

        public int vida;
        /// Vida que quita cada espada que no para un escudo.
        public int danoEspada;
        public int dadosAtaque, dadosDefensa, dadosMagia, dadosHabilidad;

        /// False en datos guardados antes de que existiera la ficha.
        public bool Valida => vida > 0 && danoEspada > 0 && dadosAtaque > 0 && dadosDefensa > 0;

        /// Ficha de un personaje sin datos propios, en su nivel más bajo.
        public static FichaCombate Base() => new FichaCombate
        { vida = 300, danoEspada = 20, dadosAtaque = 2, dadosDefensa = 2, dadosMagia = 2, dadosHabilidad = 2 };

        /// Lo mismo, evolucionado: el doble de vida y daño, y un dado más de cada tipo.
        public static FichaCombate Evolucion() => new FichaCombate
        { vida = 600, danoEspada = 40, dadosAtaque = 3, dadosDefensa = 3, dadosMagia = 3, dadosHabilidad = 3 };

        public FichaCombate Copia() => (FichaCombate)MemberwiseClone();

        /// Ficha a un nivel: un dado más de cada tipo por cada nivel por encima del 1.
        public FichaCombate ConNivel(int nivel)
        {
            var f = Copia();
            int mas = Math.Max(1, nivel) - 1;
            f.dadosAtaque = Dados(dadosAtaque + mas);
            f.dadosDefensa = Dados(dadosDefensa + mas);
            f.dadosMagia = Dados(dadosMagia + mas);
            f.dadosHabilidad = Dados(dadosHabilidad + mas);
            return f;
        }

        public static int Dados(int n) => Math.Max(1, Math.Min(MaxDados, n));

        public Dictionary<string, object> ADiccionario() => new Dictionary<string, object>
        {
            { "vida", vida },
            { "danoEspada", danoEspada },
            { "dadosAtaque", dadosAtaque },
            { "dadosDefensa", dadosDefensa },
            { "dadosMagia", dadosMagia },
            { "dadosHabilidad", dadosHabilidad },
        };

        /// Null si no hay ficha guardada.
        public static FichaCombate DesdeDiccionario(IDictionary<string, object> d)
        {
            if (d == null) return null;
            var f = new FichaCombate
            {
                vida = (int)Datos.Entero(d, "vida"),
                danoEspada = (int)Datos.Entero(d, "danoEspada"),
                dadosAtaque = (int)Datos.Entero(d, "dadosAtaque"),
                dadosDefensa = (int)Datos.Entero(d, "dadosDefensa"),
                dadosMagia = (int)Datos.Entero(d, "dadosMagia"),
                dadosHabilidad = (int)Datos.Entero(d, "dadosHabilidad"),
            };
            return f.Valida ? f : null;
        }
    }
}
