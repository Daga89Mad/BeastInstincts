using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>Desplaza la textura del líquido para que parezca que corre.</summary>
    public class WaterScroll : MonoBehaviour
    {
        public Vector2 speed = new Vector2(0.03f, 0.05f);
        [Tooltip("Repeticiones de la textura en la casilla y desplazamiento inicial (para que siga de una casilla a otra).")]
        public Vector2 tile = Vector2.one, offset;
        private Renderer _r; private MaterialPropertyBlock _mpb;
        private void Awake() { _r = GetComponent<Renderer>(); _mpb = new MaterialPropertyBlock(); }
        private void Update()
        {
            var o = offset + speed * Time.time;
            _mpb.SetVector("_BaseMap_ST", new Vector4(tile.x, tile.y, o.x, o.y));
            _r.SetPropertyBlock(_mpb);
        }
    }
}
