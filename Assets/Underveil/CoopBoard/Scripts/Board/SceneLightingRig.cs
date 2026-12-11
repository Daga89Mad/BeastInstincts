using UnityEngine;
using UnityEngine.Rendering;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Iluminación general de la mazmorra. Ajustable desde el inspector y en tiempo real
    /// (en Play puedes mover los valores y ver el resultado al momento).
    /// </summary>
    [ExecuteAlways]
    public class SceneLightingRig : MonoBehaviour
    {
        [Header("Luz ambiente (cielo / horizonte / suelo)")]
        public Color skyColor = new Color(0.62f, 0.58f, 0.85f);
        public Color equatorColor = new Color(0.5f, 0.44f, 0.6f);
        public Color groundColor = new Color(0.28f, 0.24f, 0.32f);
        [Range(0, 3)] public float ambientIntensity = 1.25f;

        [Header("Luz principal")]
        public Light mainLight;
        public Color mainColor = new Color(0.92f, 0.88f, 1f);
        [Range(0, 4)] public float mainIntensity = 1.35f;
        public Vector3 mainRotation = new Vector3(55f, -30f, 0f);

        [Header("Luz de relleno (sin sombras)")]
        public Light fillLight;
        public Color fillColor = new Color(0.55f, 0.6f, 1f);
        [Range(0, 3)] public float fillIntensity = 0.55f;

        [Header("Niebla")]
        public bool fog = true;
        public Color fogColor = new Color(0.07f, 0.05f, 0.12f);
        [Range(0, 0.05f)] public float fogDensity = 0.004f;

        private void OnEnable() => Apply();
        private void OnValidate() => Apply();

        public void Apply()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = skyColor * ambientIntensity;
            RenderSettings.ambientEquatorColor = equatorColor * ambientIntensity;
            RenderSettings.ambientGroundColor = groundColor * ambientIntensity;
            RenderSettings.fog = fog;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;

            if (mainLight != null)
            {
                mainLight.type = LightType.Directional;
                mainLight.color = mainColor;
                mainLight.intensity = mainIntensity;
                mainLight.shadows = LightShadows.Soft;
                mainLight.shadowStrength = 0.75f;
                mainLight.transform.rotation = Quaternion.Euler(mainRotation);
            }
            if (fillLight != null)
            {
                fillLight.type = LightType.Directional;
                fillLight.color = fillColor;
                fillLight.intensity = fillIntensity;
                fillLight.shadows = LightShadows.None;
                fillLight.transform.rotation = Quaternion.Euler(35f, mainRotation.y + 160f, 0f);
            }
        }
    }
}
