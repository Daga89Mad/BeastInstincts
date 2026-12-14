using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>Parpadeo de llamas (luz y/o escala).</summary>
    public class FlameFlicker : MonoBehaviour
    {
        public bool scaleOnly;
        private Light _l; private float _base; private Vector3 _scale; private float _seed;
        private void Awake()
        {
            _l = GetComponent<Light>(); if (_l != null) _base = _l.intensity;
            _scale = transform.localScale; _seed = Random.value * 100f;
        }
        private void Update()
        {
            float n = Mathf.PerlinNoise(_seed, Time.time * 6f);
            if (_l != null && !scaleOnly) _l.intensity = _base * (0.75f + n * 0.5f);
            if (scaleOnly) transform.localScale = _scale * (0.85f + n * 0.3f);
        }
    }
}
