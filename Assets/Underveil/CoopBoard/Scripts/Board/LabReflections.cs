using UnityEngine;
using UnityEngine.Rendering;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Entorno que se refleja en el metal y en los charcos: una nave oscura con filas de tubos de luz.
    /// Se dibuja una vez por color y sustituye a una sonda de reflexión, que habría que hornear en cada sala.
    /// </summary>
    public static class LabReflections
    {
        private const int Size = 64;
        private static Cubemap _cube;
        private static Color _main, _accent;

        public static void Apply(Color main, Color accent)
        {
            if (_cube == null || _main != main || _accent != accent)
            {
                if (_cube != null) Object.Destroy(_cube);
                _main = main; _accent = accent;
                _cube = new Cubemap(Size, TextureFormat.RGBAHalf, true) { name = "ReflejoLaboratorio", hideFlags = HideFlags.DontSave };
                for (int f = 0; f < 6; f++)
                {
                    var px = new Color[Size * Size];
                    for (int y = 0; y < Size; y++)
                        for (int x = 0; x < Size; x++)
                            px[y * Size + x] = Sky(Direction((CubemapFace)f, (x + 0.5f) / Size * 2f - 1f, (y + 0.5f) / Size * 2f - 1f), main, accent);
                    _cube.SetPixels(px, (CubemapFace)f);
                }
                _cube.Apply(true);
            }
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = _cube;
            RenderSettings.reflectionIntensity = 1f;
        }

        private static Vector3 Direction(CubemapFace face, float u, float v)
        {
            switch (face)
            {
                case CubemapFace.PositiveX: return new Vector3(1, -v, -u).normalized;
                case CubemapFace.NegativeX: return new Vector3(-1, -v, u).normalized;
                case CubemapFace.PositiveY: return new Vector3(u, 1, v).normalized;
                case CubemapFace.NegativeY: return new Vector3(u, -1, -v).normalized;
                case CubemapFace.PositiveZ: return new Vector3(u, -v, 1).normalized;
                default: return new Vector3(-u, -v, -1).normalized;
            }
        }

        /// <summary>Lo que se ve en una dirección: techo con luminarias, paredes con tubos y suelo oscuro.</summary>
        public static Color Sky(Vector3 d, Color main, Color accent)
        {
            var c = Color.Lerp(new Color(0.03f, 0.035f, 0.04f), new Color(0.12f, 0.14f, 0.16f), Mathf.Clamp01(d.y * 0.5f + 0.5f));
            if (d.y > 0.25f)   // luminarias del techo, en filas
            {
                float x = d.x / d.y, z = d.z / d.y;
                if (Mathf.Abs(Mathf.Repeat(x, 1.6f) - 0.8f) < 0.13f && Mathf.Repeat(z, 1.3f) < 0.95f) c += Color.Lerp(main, Color.white, 0.6f) * 1.6f;
            }
            else if (d.y > -0.1f)   // tubos verticales en las paredes
            {
                float a = Mathf.Repeat(Mathf.Atan2(d.x, d.z) / (Mathf.PI * 2f) * 10f, 1f);
                int i = Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(d.x, d.z) / (Mathf.PI * 2f), 1f) * 10f);
                if (Mathf.Abs(a - 0.5f) < 0.05f) c += (i % 4 == 0 ? accent : main) * 2.2f;
            }
            c.a = 1f;
            return c;
        }
    }
}
