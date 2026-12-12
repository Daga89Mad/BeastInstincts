using UnityEngine;

namespace Underveil.Combat
{
    /// <summary>
    /// Mueve el anclaje de armas del personaje (Anchor_Armas) a la mano derecha del esqueleto.
    /// La orientación se calcula respecto al PERSONAJE (no al hueso, cuyos ejes varían en cada rig):
    /// en la pose de reposo la hoja apunta hacia delante y un poco hacia arriba, y a partir de ahí
    /// sigue a la mano en todas las animaciones. Los valores se pueden ajustar en Play.
    /// </summary>
    public class WeaponHandAttacher : MonoBehaviour
    {
        public HumanBodyBones hand = HumanBodyBones.RightHand;
        [Tooltip("Referencia de \"delante/arriba\" del personaje. Vacío = el Turntable del modelo si existe, si no este objeto.")]
        public Transform characterRoot;

        [Header("Ajuste respecto al personaje (en la pose de reposo)")]
        [Tooltip("Inclinación de la hoja: 0 = horizontal hacia delante, 90 = vertical hacia arriba.")]
        [Range(-90f, 90f)] public float bladePitch = 35f;
        [Tooltip("Giro de la hoja hacia fuera (+) o hacia dentro (-).")]
        [Range(-90f, 90f)] public float bladeYaw = 10f;
        [Tooltip("Giro del filo sobre su propio eje.")]
        [Range(-180f, 180f)] public float bladeRoll = 0f;
        [Tooltip("Desplazamiento del puño respecto a la mano (x derecha, y arriba, z delante), en metros.")]
        public Vector3 gripOffset = new Vector3(0f, -0.02f, 0.03f);
        [Tooltip("Escala del arma (1 = la del anclaje original).")]
        [Range(0.2f, 2f)] public float weaponScale = 0.75f;

        private Transform _anchor, _hand;
        private Vector3 _worldScale = Vector3.one;
        private Quaternion _handRestToRoot;   // rotación de la mano relativa al personaje en reposo
        private float _nextCheck;

        private void LateUpdate()
        {
            if (Time.time >= _nextCheck || _anchor == null || _hand == null)
            {
                _nextCheck = Time.time + 0.2f;   // el modelo o el arma pueden cambiar
                Resolve();
            }
            if (_anchor == null || _hand == null) return;

            // Rotación deseada en reposo (espacio del personaje): eje +Y del arma = hoja.
            Quaternion bladeInRoot = Quaternion.Euler(0f, bladeYaw, 0f)
                                   * Quaternion.Euler(90f - bladePitch, 0f, 0f)
                                   * Quaternion.Euler(0f, bladeRoll, 0f);
            // Pasar a espacio de la mano usando la pose de reposo, y aplicar la mano actual.
            Quaternion gripLocal = Quaternion.Inverse(_handRestToRoot) * bladeInRoot;
            _anchor.rotation = _hand.rotation * gripLocal;

            Vector3 offsetLocal = Quaternion.Inverse(_handRestToRoot) * gripOffset;
            _anchor.position = _hand.position + _hand.rotation * offsetLocal;

            _anchor.localScale = Divide(_worldScale * weaponScale, _hand.lossyScale);
        }

        private void Resolve()
        {
            Transform anchor = null;
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "Anchor_Armas") { anchor = t; break; }
            if (anchor == null) { _anchor = null; return; }

            var anim = GetComponentInChildren<Animator>();
            Transform handBone = (anim != null && anim.avatar != null && anim.avatar.isHuman) ? anim.GetBoneTransform(hand) : null;
            if (handBone == null) handBone = FindByName(hand == HumanBodyBones.RightHand ? "RightHand" : "LeftHand");
            if (handBone == null) { _hand = null; return; }

            if (anchor != _anchor || handBone != _hand)
            {
                _worldScale = anchor.lossyScale;
                // Pose de reposo: rotación de la mano vista desde el personaje (o su plataforma giratoria).
                _handRestToRoot = Quaternion.Inverse(RootRotation()) * handBone.rotation;
                anchor.SetParent(handBone, true);
                _anchor = anchor;
                _hand = handBone;
            }
        }

        private Quaternion RootRotation()
        {
            if (characterRoot == null)
            {
                foreach (var t in GetComponentsInChildren<Transform>(true))
                    if (t.name == "Turntable") { characterRoot = t; break; }
                if (characterRoot == null) characterRoot = transform;
            }
            return characterRoot.rotation;
        }

        private Transform FindByName(string contains)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name.Replace(" ", "").IndexOf(contains, System.StringComparison.OrdinalIgnoreCase) >= 0) return t;
            return null;
        }

        private static Vector3 Divide(Vector3 a, Vector3 b) =>
            new Vector3(a.x / NonZero(b.x), a.y / NonZero(b.y), a.z / NonZero(b.z));

        private static float NonZero(float v) => Mathf.Abs(v) < 1e-6f ? 1e-6f : v;
    }
}
