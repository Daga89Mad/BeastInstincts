using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>Desplaza la textura del agua para que parezca que corre.</summary>
    public class WaterScroll : MonoBehaviour
    {
        public Vector2 speed = new Vector2(0.03f, 0.05f);
        private Renderer _r; private MaterialPropertyBlock _mpb;
        private void Awake() { _r = GetComponent<Renderer>(); _mpb = new MaterialPropertyBlock(); }
        private void Update()
        {
            var o = speed * Time.time;
            _mpb.SetVector("_BaseMap_ST", new Vector4(1, 1, o.x, o.y));
            _r.SetPropertyBlock(_mpb);
        }
    }
}
