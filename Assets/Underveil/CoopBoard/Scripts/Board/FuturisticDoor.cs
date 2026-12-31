using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Puerta futurista de dos hojas deslizantes. Se abre sola cuando un personaje del tablero
    /// está cerca (salvo que esté bloqueada) y la luz late con más fuerza mientras está abierta.
    /// La genera DungeonProps.Door a partir de las casillas 'D' (abierta) y 'P' (sellada).
    /// </summary>
    public class FuturisticDoor : MonoBehaviour
    {
        public Transform leftLeaf;
        public Transform rightLeaf;
        public float slideDistance = 0.6f;
        [Tooltip("Distancia (m) a la que un personaje abre la puerta.")]
        public float openDistance = 3.2f;
        public float speed = 4f;
        public bool locked;
        [Tooltip("Se ve solo mientras está bloqueada / solo al desbloquearla.")]
        public GameObject lockedVisual, unlockedVisual;
        [Tooltip("Color de la luz al desbloquearla.")]
        public Color unlockedColor;
        public Light doorLight;
        public Vector2Int cell;

        private Vector3 _leftClosed, _rightClosed;
        private float _open, _baseIntensity;
        private bool _forcedOpen;
        private BoardCharacter[] _chars = new BoardCharacter[0];
        private float _nextScan;

        public bool IsOpen => _open > 0.95f;

        // En Start y no en Awake: DungeonProps rellena los campos después de AddComponent
        private void Start()
        {
            if (leftLeaf) _leftClosed = leftLeaf.localPosition;
            if (rightLeaf) _rightClosed = rightLeaf.localPosition;
            if (doorLight) _baseIntensity = doorLight.intensity;
        }

        /// <summary>Desbloquea (y opcionalmente abre ya) la puerta, p. ej. al derrotar al jefe.</summary>
        public void Unlock(bool openNow = true)
        {
            locked = false;
            _forcedOpen = openNow;
            if (lockedVisual) lockedVisual.SetActive(false);
            if (unlockedVisual) unlockedVisual.SetActive(true);
            if (doorLight && unlockedColor != default) doorLight.color = unlockedColor;
        }

        private void Update()
        {
            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + 0.5f;
                _chars = FindObjectsByType<BoardCharacter>(FindObjectsSortMode.None);
            }

            bool want = _forcedOpen;
            if (!locked && !want)
                foreach (var c in _chars)
                    if (c != null && c.isActiveAndEnabled &&
                        Vector3.Distance(c.transform.position, transform.position) < openDistance) { want = true; break; }

            _open = Mathf.MoveTowards(_open, want ? 1f : 0f, Time.deltaTime * speed);
            float e = _open * _open * (3f - 2f * _open);   // smoothstep
            if (leftLeaf) leftLeaf.localPosition = _leftClosed + Vector3.left * slideDistance * e;
            if (rightLeaf) rightLeaf.localPosition = _rightClosed + Vector3.right * slideDistance * e;

            if (doorLight)
            {
                float pulse = locked ? 0.85f + Mathf.Sin(Time.time * 2f) * 0.15f
                                     : 1f + e * (0.8f + Mathf.Sin(Time.time * 6f) * 0.3f);
                doorLight.intensity = _baseIntensity * pulse;
            }
        }
    }
}
