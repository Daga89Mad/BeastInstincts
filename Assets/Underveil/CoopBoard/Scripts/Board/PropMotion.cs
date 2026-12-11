using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>Giro y flotación suave para cristales, runas y símbolos.</summary>
    public class PropMotion : MonoBehaviour
    {
        public float spinSpeed;
        public Vector3 axis = Vector3.up;
        public float bobAmplitude;
        public float bobSpeed = 1.5f;
        private Vector3 _start; private float _seed;
        private void Awake() { _start = transform.localPosition; _seed = Random.value * 10f; }
        private void Update()
        {
            if (spinSpeed != 0) transform.Rotate(axis, spinSpeed * Time.deltaTime, Space.Self);
            if (bobAmplitude != 0) transform.localPosition = _start + Vector3.up * Mathf.Sin((Time.time + _seed) * bobSpeed) * bobAmplitude;
        }
    }
}
