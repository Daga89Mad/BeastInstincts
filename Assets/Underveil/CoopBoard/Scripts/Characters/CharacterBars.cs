using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Barras sobre la cabeza de un personaje: la vida y, en combate, el mutágeno y la energía para evolucionar.
    /// Las crea BoardCharacter la primera vez que se le da la vida. Siempre miran a la cámara.
    /// </summary>
    public class CharacterBars : MonoBehaviour
    {
        private const float Width = 1.15f, HpHeight = 0.14f, EnergyHeight = 0.07f, MutagenHeight = 0.07f;
        private static readonly Color Full = new Color(0.3f, 0.95f, 0.45f), Low = new Color(1f, 0.2f, 0.3f), Energy = new Color(1f, 0.8f, 0.25f), Mutagen = new Color(0.7f, 0.45f, 1f);

        private Transform _hp, _energy, _mutagen;
        private GameObject _energyRow, _mutagenRow;
        private Material _hpMat;

        private void Awake()
        {
            Quad("HpBack", Width + 0.05f, HpHeight + 0.05f, 0f, 0.03f, new Color(0.03f, 0.02f, 0.05f));
            _hp = Quad("Hp", Width, HpHeight, 0f, 0f, Full);
            _hpMat = _hp.GetComponent<Renderer>().sharedMaterial;
            float y = -(HpHeight + MutagenHeight) * 0.5f - 0.04f;
            _mutagenRow = Quad("MutagenBack", Width + 0.05f, MutagenHeight + 0.04f, y, 0.03f, new Color(0.03f, 0.02f, 0.05f)).gameObject;
            _mutagen = Quad("Mutagen", Width, MutagenHeight, y, 0f, Mutagen);
            y -= (MutagenHeight + EnergyHeight) * 0.5f + 0.03f;
            var back = Quad("EnergyBack", Width + 0.05f, EnergyHeight + 0.04f, y, 0.03f, new Color(0.03f, 0.02f, 0.05f));
            _energyRow = back.gameObject;
            _energy = Quad("Energy", Width, EnergyHeight, y, 0f, Energy);
            SetEnergy(-1f);
            SetMutagen(-1f);
        }

        public void SetHp(float k)
        {
            Fill(_hp, k, HpHeight);
            _hpMat.SetColor("_BaseColor", Color.Lerp(Low, Full, k));
        }

        /// <summary>De 0 a 1. Negativo: sin barra de energía (fuera del combate).</summary>
        public void SetEnergy(float k)
        {
            _energyRow.SetActive(k >= 0f);
            Fill(_energy, k, EnergyHeight);
        }

        /// <summary>De 0 a 1. Negativo: sin barra (fuera del combate, donde siempre está lleno).</summary>
        public void SetMutagen(float k)
        {
            _mutagenRow.SetActive(k >= 0f);
            Fill(_mutagen, k, MutagenHeight);
        }

        private static void Fill(Transform t, float k, float height)
        {
            k = Mathf.Clamp01(k);
            t.gameObject.SetActive(k > 0f);
            t.localScale = new Vector3(Width * k, height, 1f);
            var p = t.localPosition;
            t.localPosition = new Vector3(-Width * (1f - k) * 0.5f, p.y, p.z);   // se vacía hacia la izquierda
        }

        private Transform Quad(string name, float w, float h, float y, float z, Color c)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(transform, false);
            q.transform.localPosition = new Vector3(0f, y, z);
            q.transform.localScale = new Vector3(w, h, 1f);
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
            m.SetColor("_BaseColor", c);
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return q.transform;
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
        }

        private void OnDestroy()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true)) Destroy(r.sharedMaterial);
        }
    }
}
