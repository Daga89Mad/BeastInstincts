using System;
using System.Collections;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Dado 3D fijo en la esquina inferior derecha de la pantalla (va colgado de la cámara).
    /// Al tocarlo da vueltas, rebota, frena y se queda mostrando el resultado hacia la cámara.
    /// Caras: +Y=1, +Z=2, +X=3, -X=4, -Z=5, -Y=6 (las opuestas suman 7, como un dado real).
    /// </summary>
    public class Dice3D : MonoBehaviour
    {
        [Header("Colocación en pantalla")]
        public Camera cam;
        [Tooltip("Posición en la pantalla (0..1). (0.9, 0.16) = abajo a la derecha.")]
        public Vector2 viewport = new Vector2(0.9f, 0.17f);
        public float distance = 4f;
        public float size = 0.55f;

        [Header("Aspecto")]
        public Color bodyColor = new Color(0.95f, 0.93f, 1f);
        public Color pipColor = new Color(0.45f, 0.12f, 0.85f);
        public Color glowColor = new Color(0.75f, 0.3f, 1f);

        [Header("Tirada")]
        public float rollDuration = 1.1f;
        [Tooltip("Inclinación final para que se vean tres caras.")]
        public Vector3 restTilt = new Vector3(-22f, 28f, 0f);

        public event Action<int> OnRolled;
        public bool IsRolling { get; private set; }
        public bool Interactable
        {
            get => _interactable;
            set { _interactable = value; if (_glow) _glow.enabled = value; }
        }

        private bool _interactable;
        private Transform _pivot, _body;
        private Light _glow;
        private Collider _col;
        private Quaternion _rest;

        private static readonly Vector3[] FaceNormal =
        { Vector3.up, Vector3.forward, Vector3.right, Vector3.left, Vector3.back, Vector3.down };

        private void Awake()
        {
            if (cam == null) cam = Camera.main;
            Build();
            ShowValue(1, true);
            Interactable = false;
        }

        private void LateUpdate()
        {
            // Se recoloca siempre en la esquina (por si cambia la resolución / orientación)
            var p = cam.ViewportToWorldPoint(new Vector3(viewport.x, viewport.y, BoardCameraRig.HudDistance(cam, distance)));
            transform.SetPositionAndRotation(p, cam.transform.rotation);

            if (_interactable && !IsRolling)
            {
                // "respira" para invitar a pulsarlo
                float k = 1f + Mathf.Sin(Time.time * 4f) * 0.05f;
                _pivot.localScale = Vector3.one * k;
                _glow.intensity = 2.5f + Mathf.Sin(Time.time * 4f) * 1f;
            }
            else _pivot.localScale = Vector3.one;
        }

        /// <summary>Devuelve true si el toque ha caído sobre el dado (y lo lanza si se puede).</summary>
        public bool HandleTap(Vector2 screen)
        {
            if (!HitTest(screen)) return false;
            Roll();
            return true;
        }

        /// <summary>
        /// ¿Cae este punto de pantalla sobre el dado? Se mide en la propia pantalla (círculo alrededor
        /// del centro proyectado), así no depende de la física, de las capas ni de cuándo se sincronizan
        /// los colliders con el Transform. El raycast al collider queda solo como respaldo.
        /// </summary>
        public bool HitTest(Vector2 screen)
        {
            if (cam == null || !isActiveAndEnabled) return false;
            var center = cam.WorldToScreenPoint(transform.position);
            if (center.z <= 0f) return false;
            var edge = cam.WorldToScreenPoint(transform.position + cam.transform.right * size * 0.8f);
            float radius = Mathf.Max(Vector2.Distance(center, edge), 24f);
            if (Vector2.Distance(screen, center) <= radius) return true;
            return _col != null && _col.Raycast(cam.ScreenPointToRay(screen), out _, distance * 3f);
        }

        public void Roll()
        {
            if (IsRolling || !_interactable) return;
            StartCoroutine(RollRoutine(UnityEngine.Random.Range(1, 7), null));
        }

        /// <summary>Tirada con resultado fijado (p. ej. el dado del jefe, calculado igual en todos los clientes).
        /// No depende de Interactable ni lanza OnRolled: avisa por onDone.</summary>
        public void RollTo(int value, Action onDone = null)
        {
            gameObject.SetActive(true);
            StopAllCoroutines();
            IsRolling = false;
            StartCoroutine(RollRoutine(Mathf.Clamp(value, 1, 6), onDone));
        }

        private IEnumerator RollRoutine(int result, Action onDone)
        {
            IsRolling = true;
            Interactable = false;

            Vector3 axis = UnityEngine.Random.onUnitSphere;
            float spin = UnityEngine.Random.Range(900f, 1300f);
            float t = 0;
            while (t < rollDuration)
            {
                t += Time.deltaTime;
                float k = t / rollDuration;
                // gira cada vez más despacio
                _body.Rotate(axis, spin * (1f - k) * (1f - k) * Time.deltaTime, Space.World);
                // 3 botes que se van apagando
                float bounce = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 3f)) * (1f - k) * size * 0.9f;
                _body.localPosition = Vector3.up * bounce;
                yield return null;
            }

            // Se asienta mostrando el resultado hacia la cámara
            Quaternion from = _body.localRotation, to = RestRotation(result);
            for (float s = 0; s < 1f; s += Time.deltaTime / 0.25f)
            {
                _body.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, s));
                _body.localPosition = Vector3.Lerp(_body.localPosition, Vector3.zero, s);
                yield return null;
            }
            _body.localRotation = to;
            _body.localPosition = Vector3.zero;

            // golpe final
            for (float s = 0; s < 1f; s += Time.deltaTime / 0.2f)
            {
                _pivot.localScale = Vector3.one * (1f + Mathf.Sin(s * Mathf.PI) * 0.18f);
                yield return null;
            }
            _pivot.localScale = Vector3.one;

            IsRolling = false;
            if (onDone != null) onDone();
            else OnRolled?.Invoke(result);
        }

        /// <summary>Rotación (local a la cámara) que deja la cara 'value' mirando al jugador.</summary>
        private Quaternion RestRotation(int value)
        {
            var n = FaceNormal[Mathf.Clamp(value, 1, 6) - 1];
            return Quaternion.Euler(restTilt) * Quaternion.FromToRotation(n, Vector3.back);
        }

        public void ShowValue(int value, bool instant)
        {
            _body.localRotation = RestRotation(value);
        }

        // ─────────────────────────── Malla ───────────────────────────

        private void Build()
        {
            _pivot = new GameObject("Pivot").transform;
            _pivot.SetParent(transform, false);
            _body = new GameObject("Body").transform;
            _body.SetParent(_pivot, false);

            var bodyMat = DungeonMaterials.Lit(null, 0.75f, bodyColor);
            bodyMat.EnableKeyword("_EMISSION");
            bodyMat.SetColor("_EmissionColor", bodyColor * 0.25f);   // se ve aunque la esquina esté oscura
            var edgeMat = DungeonMaterials.Glow(glowColor * 1.5f);
            var pipMat = DungeonMaterials.Glow(pipColor * 2.2f);

            // Cuerpo con aristas redondeadas aparentes: cubo + 3 cubos un poco más finos y largos
            float s = size, r = s * 0.12f;
            Cube("Core", _body, Vector3.zero, new Vector3(s, s - r, s - r), bodyMat);
            Cube("CoreY", _body, Vector3.zero, new Vector3(s - r, s, s - r), bodyMat);
            Cube("CoreZ", _body, Vector3.zero, new Vector3(s - r, s - r, s), bodyMat);
            // filo de neón en las aristas
            for (int a = 0; a < 3; a++)
                for (int i = -1; i <= 1; i += 2)
                    for (int j = -1; j <= 1; j += 2)
                    {
                        Vector3 pos, scale;
                        float e = s * 0.5f - r * 0.5f, th = r * 0.55f;
                        if (a == 0) { pos = new Vector3(0, i * e, j * e); scale = new Vector3(s - r, th, th); }
                        else if (a == 1) { pos = new Vector3(i * e, 0, j * e); scale = new Vector3(th, s - r, th); }
                        else { pos = new Vector3(i * e, j * e, 0); scale = new Vector3(th, th, s - r); }
                        Cube("Edge", _body, pos, scale, edgeMat);
                    }

            // Puntos de cada cara
            for (int v = 1; v <= 6; v++) Pips(v, pipMat, s);

            var box = gameObject.AddComponent<BoxCollider>();
            box.size = Vector3.one * s * 1.4f;   // área de toque generosa
            box.isTrigger = true;
            _col = box;

            _glow = new GameObject("Glow").AddComponent<Light>();
            _glow.transform.SetParent(transform, false);
            _glow.transform.localPosition = new Vector3(0, 0, -s * 1.5f);
            _glow.type = LightType.Point;
            _glow.color = glowColor;
            _glow.range = s * 5f;
            _glow.intensity = 2.5f;

            var key = new GameObject("KeyLight").AddComponent<Light>();
            key.transform.SetParent(transform, false);
            key.transform.localPosition = new Vector3(-s, s * 1.5f, -s * 2f);
            key.type = LightType.Point;
            key.color = Color.white;
            key.range = s * 6f;
            key.intensity = 3f;
        }

        // Disposición clásica 3x3
        private static readonly int[][] Layout =
        {
            new[] { 4 }, new[] { 0, 8 }, new[] { 0, 4, 8 }, new[] { 0, 2, 6, 8 },
            new[] { 0, 2, 4, 6, 8 }, new[] { 0, 2, 3, 5, 6, 8 },
        };

        private void Pips(int value, Material mat, float s)
        {
            Vector3 n = FaceNormal[value - 1];
            Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.Cross(Vector3.up, n).normalized;
            Vector3 v = Vector3.Cross(n, u).normalized;
            float step = s * 0.26f, pip = s * 0.17f;
            foreach (int idx in Layout[value - 1])
            {
                int cx = idx % 3 - 1, cy = 1 - idx / 3;
                var pos = n * (s * 0.5f + 0.002f) + u * cx * step + v * cy * step;
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = $"Pip{value}";
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(_body, false);
                go.transform.localPosition = pos;
                go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, n);
                go.transform.localScale = new Vector3(pip, 0.006f, pip);
                go.GetComponent<Renderer>().sharedMaterial = mat;
            }
        }

        private static void Cube(string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
