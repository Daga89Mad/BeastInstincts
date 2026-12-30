using System.Collections.Generic;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Materiales del laboratorio abandonado. Los de base (PBR: color, relieve, metal y suavidad) están en
    /// Resources/Laboratorio y se pueden retocar en el inspector; aquí solo se tiñen con los colores del tema.
    /// Si falta alguno se usa el del tema de siempre, así que el tablero se ve igualmente.
    /// </summary>
    public class LabMaterials
    {
        private const string Folder = "Laboratorio/";

        public readonly Material floor, wall, cap, metal, dark, steel, white, orange, red, hazard, cable, residue, glass, platform;
        /// <summary>Colores de los tubos de luz, de las señales de emergencia y del residuo.</summary>
        public readonly Color main, accent, toxic;

        /// <summary>Metros que ocupa cada repetición de la textura (ancho, alto).</summary>
        private static readonly Dictionary<Material, Vector2> Sizes = new Dictionary<Material, Vector2>();
        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        public LabMaterials(DungeonTheme t, Color main, Color accent, Color toxic)
        {
            this.main = main; this.accent = accent; this.toxic = toxic;
            var tint = Color.Lerp(Color.white, main, 0.10f);
            floor = Get("M_LabSuelo", t.floor, tint, new Vector2(8, 8));
            wall = Get("M_LabPared", t.wall, new Color(tint.r * 0.72f, tint.g * 0.72f, tint.b * 0.72f), new Vector2(8, 2.4f));
            cap = Get("M_LabTecho", t.wallTop, new Color(tint.r * 0.34f, tint.g * 0.37f, tint.b * 0.42f), new Vector2(4, 4));
            var two = new Vector2(2, 2);
            metal = Get("M_LabMetal", t.metal, new Color(0.38f, 0.40f, 0.43f), two);
            dark = Get("M_LabMetal", t.metal, new Color(0.16f, 0.17f, 0.19f), two);
            steel = Get("M_LabMetal", t.metal, Color.white, two);
            white = Get("M_LabPintura", t.wallTop, new Color(0.62f, 0.65f, 0.65f), two);
            orange = Get("M_LabPintura", t.wood, new Color(0.88f, 0.42f, 0.10f), two);
            red = Get("M_LabPintura", t.wood, new Color(0.70f, 0.10f, 0.07f), two);
            hazard = Get("M_LabPeligro", t.wood, Color.white, new Vector2(1, 1));
            cable = Get("M_LabGoma", t.metal, new Color(0.10f, 0.10f, 0.11f), two);
            glass = Get("M_LabCristal", null, new Color(0.75f, 0.92f, 0.95f, 0.13f), two);
            residue = Get("M_LabResiduo", t.water, toxic * 0.10f + new Color(0, 0, 0, 1), two, toxic * 0.7f);
            platform = Get("M_LabPlataforma", t.runeCircle, main * 1.7f, two);
        }

        public static Vector2 SizeOf(Material m) => m != null && Sizes.TryGetValue(m, out var s) ? s : Vector2.one;

        /// <summary>Superficie que brilla sola (tubos, pilotos, líquidos). Color HDR: por encima de 1 deja resplandor.</summary>
        public static Material Glow(Color hdr) => Get("M_LabLuz", null, Color.black, Vector2.one, hdr);

        /// <summary>Pantalla encendida. Las cuatro imágenes van en la misma textura (LabMesh.Screen elige cuál).</summary>
        public static Material Screen(Color hdr) => Get("M_LabPantalla", null, new Color(0.02f, 0.02f, 0.02f), Vector2.one, hdr);

        /// <summary>Líquido de los tanques: deja ver lo que hay dentro.</summary>
        public static Material Liquid(Color c) => Get("M_LabCristal", null, new Color(c.r * 0.35f, c.g * 0.35f, c.b * 0.35f, 0.34f), Vector2.one, c * 0.22f);

        private static Material Get(string name, Material fallback, Color tint, Vector2 size, Color? emission = null)
        {
            string key = $"{name}|{tint}|{emission}|{(fallback != null ? fallback.GetHashCode() : 0)}";
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            var source = Resources.Load<Material>(Folder + name);
            if (source == null)
            {
                Debug.LogWarning($"[Laboratorio] Falta el material Resources/{Folder}{name}: uso uno provisional.");
                m = fallback != null ? new Material(fallback) : DungeonMaterials.Glow(emission ?? tint);
            }
            else
            {
                m = new Material(source);
                m.SetColor("_BaseColor", tint);
                m.color = tint;
                if (emission.HasValue)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", emission.Value);
                }
            }
            m.name = name;
            m.hideFlags = HideFlags.DontSave;
            Cache[key] = m;
            Sizes[m] = size;
            return m;
        }
    }
}
