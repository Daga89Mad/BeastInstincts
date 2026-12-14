using UnityEngine;

namespace Underveil.CharacterCreation
{
    /// <summary>
    /// Encuadra la cámara para que el personaje quede centrado y a tamaño completo dentro
    /// de la zona libre de la UI (<see cref="previewArea"/>), en vertical u horizontal.
    /// Usa lens shift de cámara física, así el fondo sigue ocupando toda la pantalla.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class PreviewCameraFramer : MonoBehaviour
    {
        public CharacterPreview preview;
        [Tooltip("Rect de la UI donde debe verse el personaje. Lo asigna CharacterCreationUI.")]
        public RectTransform previewArea;

        [Range(10f, 60f)] public float verticalFov = 28f;
        [Tooltip("Inclinación de la cámara mirando hacia abajo, en grados.")]
        public float pitch = 8f;
        [Tooltip("Margen alrededor del personaje (1 = justo).")]
        public float padding = 1.3f;
        public float smooth = 8f;

        private Camera _cam;
        private readonly Vector3[] _corners = new Vector3[4];

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _cam.usePhysicalProperties = true;
            _cam.gateFit = Camera.GateFitMode.Vertical;
        }

        private void LateUpdate()
        {
            if (_cam == null || preview == null) return;

            Rect area = GetNormalizedArea();
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);

            // Sensor con el mismo aspecto que la pantalla: el lens shift queda en unidades de pantalla.
            _cam.sensorSize = new Vector2(24f * aspect, 24f);
            _cam.fieldOfView = verticalFov;

            float h = preview.CurrentHeight * padding;
            float w = preview.CurrentRadius * 2f * padding;
            float tan = Mathf.Tan(verticalFov * 0.5f * Mathf.Deg2Rad);

            // Distancia necesaria para que quepa en alto y en ancho dentro del área.
            float dH = h / (2f * tan * Mathf.Max(0.05f, area.height));
            float dW = w / (2f * tan * aspect * Mathf.Max(0.05f, area.width));
            float dist = Mathf.Max(dH, dW) + preview.CurrentRadius;

            Vector3 target = preview.transform.position + Vector3.up * preview.CurrentHeight * 0.5f;
            Quaternion rot = Quaternion.Euler(pitch, 180f, 0f); // mira hacia -Z: el modelo mira a +Z
            Vector3 pos = target - rot * Vector3.forward * dist;

            float t = Application.isPlaying ? 1f - Mathf.Exp(-smooth * Time.unscaledDeltaTime) : 1f;
            transform.position = Vector3.Lerp(transform.position, pos, t);
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, t);

            // Desplaza la imagen para que el centro del personaje caiga en el centro del área.
            Vector2 shift = new Vector2(0.5f - area.center.x, 0.5f - area.center.y);
            _cam.lensShift = Vector2.Lerp(_cam.lensShift, shift, t);
        }

        private Rect GetNormalizedArea()
        {
            if (previewArea == null) return new Rect(0, 0, 1, 1);
            previewArea.GetWorldCorners(_corners);
            var canvas = previewArea.GetComponentInParent<Canvas>();
            Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 min = RectTransformUtility.WorldToScreenPoint(uiCam, _corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(uiCam, _corners[2]);
            float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
            return Rect.MinMaxRect(min.x / sw, min.y / sh, max.x / sw, max.y / sh);
        }
    }
}
