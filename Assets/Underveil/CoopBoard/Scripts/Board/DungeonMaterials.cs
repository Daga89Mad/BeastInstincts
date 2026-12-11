using UnityEngine;
using UnityEngine.Rendering;

namespace Underveil.CoopBoard
{
    /// <summary>Crea materiales URP (Lit / Unlit) por código para el tablero.</summary>
    public static class DungeonMaterials
    {
        private static Shader LitShader => Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        private static Shader UnlitShader => Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent");

        public static Material Lit(Texture2D tex, float smoothness, Color tint, float metallic = 0f)
        {
            var m = new Material(LitShader);
            if (tex != null) { m.SetTexture("_BaseMap", tex); m.mainTexture = tex; }
            m.SetColor("_BaseColor", tint);
            m.color = tint;
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Glossiness", smoothness);
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        public static Material Emissive(Texture2D tex, Color emission, float smoothness, Color tint)
        {
            var m = Lit(tex, smoothness, tint);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            if (tex != null) m.SetTexture("_EmissionMap", tex);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return m;
        }

        public static Material Glow(Color hdr)
        {
            var m = Lit(null, 0.5f, Color.black);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", hdr);
            return m;
        }

        /// <summary>Unlit transparente aditivo (runas, resaltado de casillas). Admite color HDR para el bloom.</summary>
        public static Material Decal(Texture2D tex, Color hdr)
        {
            var m = new Material(UnlitShader);
            if (tex != null) { m.SetTexture("_BaseMap", tex); m.mainTexture = tex; }
            m.SetColor("_BaseColor", hdr);
            m.color = hdr;
            m.SetFloat("_Surface", 1f);   // Transparent
            m.SetFloat("_Blend", 2f);     // Additive
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent + 10;
            return m;
        }
    }
}
