using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Materiales y medidas del tablero 3D. El constructor de escena genera uno con texturas
    /// procedurales (piedra mojada, ladrillo, agua verde, runas de neón). Puedes cambiar
    /// cualquier material por uno de la Asset Store y el tablero lo usará al reconstruirse.
    /// Si falta algún material se genera en memoria al arrancar.
    /// </summary>
    [CreateAssetMenu(menuName = "Underveil/Coop Board/Dungeon Theme", fileName = "DungeonTheme")]
    public class DungeonTheme : ScriptableObject
    {
        [Header("Medidas")]
        public float tileSize = 2f;
        public float wallHeight = 2.4f;
        public float floorThickness = 0.3f;
        public float waterDepth = 0.45f;

        [Header("Materiales")]
        public Material floor;
        public Material floorAlt;
        public Material wall;
        public Material wallTop;
        public Material water;
        public Material bridge;
        public Material wood;
        public Material metal;
        public Material runeCircle;
        public Material highlight;
        public Material banner;

        [Header("Neón")]
        public Color neonPurple = new Color(0.75f, 0.25f, 1f);
        public Color neonCyan = new Color(0.2f, 0.85f, 1f);
        public Color neonGreen = new Color(0.25f, 1f, 0.35f);
        public Color torchColor = new Color(1f, 0.62f, 0.25f);
        [Range(0, 12)] public float neonIntensity = 5f;

        [Header("Ambiente")]
        public Color ambient = new Color(0.12f, 0.1f, 0.2f);
        public Color fogColor = new Color(0.05f, 0.04f, 0.09f);
        public float fogDensity = 0.012f;

        /// <summary>Completa en memoria cualquier material que falte.</summary>
        public void EnsureRuntimeMaterials()
        {
            if (floor == null) floor = DungeonMaterials.Lit(DungeonTextures.Cobble(256, 1), 0.65f, new Color(0.62f, 0.6f, 0.66f));
            if (floorAlt == null) floorAlt = DungeonMaterials.Lit(DungeonTextures.Cobble(256, 2), 0.7f, new Color(0.55f, 0.53f, 0.6f));
            if (wall == null) wall = DungeonMaterials.Lit(DungeonTextures.Bricks(256, 3), 0.25f, new Color(0.5f, 0.5f, 0.55f));
            if (wallTop == null) wallTop = DungeonMaterials.Lit(DungeonTextures.Cobble(128, 4), 0.35f, new Color(0.42f, 0.42f, 0.48f));
            if (water == null) water = DungeonMaterials.Emissive(DungeonTextures.Water(256, 5), neonGreen * 0.7f, 0.95f, new Color(0.1f, 0.6f, 0.2f, 0.85f));
            if (bridge == null) bridge = DungeonMaterials.Lit(DungeonTextures.Planks(128, 6), 0.3f, new Color(0.55f, 0.5f, 0.5f));
            if (wood == null) wood = DungeonMaterials.Lit(DungeonTextures.Planks(128, 7), 0.2f, new Color(0.55f, 0.35f, 0.2f));
            if (metal == null) metal = DungeonMaterials.Lit(null, 0.8f, new Color(0.6f, 0.38f, 0.22f), 0.9f);
            if (runeCircle == null) runeCircle = DungeonMaterials.Decal(DungeonTextures.RuneCircle(512, 8), neonCyan * neonIntensity * 0.5f);
            if (highlight == null) highlight = DungeonMaterials.Decal(DungeonTextures.TileGlow(128), neonGreen * 2.5f);
            if (banner == null) banner = DungeonMaterials.Lit(null, 0.1f, new Color(0.35f, 0.1f, 0.4f));
        }
    }
}
