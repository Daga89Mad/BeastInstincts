using UnityEngine;

namespace Underveil.CharacterCreation
{
    /// <summary>
    /// Pieza de equipamiento (ropa o arma). Las familias la referencian en su lista de
    /// equipamiento; una misma pieza puede estar en varias familias (p.ej. las chaquetas).
    /// </summary>
    [CreateAssetMenu(menuName = "Underveil/Character Creation/Equipment Item", fileName = "Item_")]
    public class EquipmentItem : ScriptableObject
    {
        public enum FitMode
        {
            /// <summary>Se coloca en el anclaje del hueco, diseñado para un personaje de 1 m.</summary>
            Anchor,
            /// <summary>Se escala para envolver la zona del cuerpo del modelo (aproximado, malla rígida).</summary>
            FitToBodyRegion,
            /// <summary>Prenda riggeada al esqueleto común: sus huesos se enlazan a los del personaje.</summary>
            SkinnedToSkeleton,
            /// <summary>La prenda ya está dentro del prefab del personaje; solo se activa/desactiva.</summary>
            ToggleChild
        }

        [System.Serializable]
        public class SkinnedVariant
        {
            public CharacterModelDefinition model;
            [Tooltip("FBX de la prenda ya ajustada y pesada al esqueleto de ese modelo.")]
            public GameObject prefab;
        }

        public string id;
        public string displayName;
        [Tooltip("Familia de origen (informativo). Lo que manda es la lista de equipamiento de cada familia.")]
        public BiologicalFamily family;
        public EquipmentSlot slot;
        [Tooltip("-1 = cualquier forma, 0 = solo forma base, 1 = solo forma evolucionada.")]
        public int stage = -1;
        public GameObject prefab;
        [Tooltip("Si se asigna, sustituye a todos los materiales del prefab (acabados de color).")]
        public Material materialOverride;

        [Tooltip("Solo ToggleChild: nombre (pieceId) de la prenda incorporada en el prefab del personaje.")]
        public string childName;

        [Tooltip("Solo SkinnedToSkeleton: versión de la prenda para cada modelo.")]
        public System.Collections.Generic.List<SkinnedVariant> skinnedVariants = new System.Collections.Generic.List<SkinnedVariant>();

        public GameObject GetSkinnedPrefab(CharacterModelDefinition model)
        {
            foreach (var v in skinnedVariants)
                if (v != null && v.model == model) return v.prefab;
            return null;
        }

        [Header("Colocación")]
        public FitMode fitMode = FitMode.Anchor;
        [Tooltip("Solo FitToBodyRegion: zona de referencia de la prenda (normalizada sobre su caja) que debe " +
                 "coincidir con la zona del cuerpo del modelo. En chaquetas: la franja de las mangas.")]
        public Vector3 fitReferenceMin = Vector3.zero;
        public Vector3 fitReferenceMax = Vector3.one;
        [Tooltip("Solo FitToBodyRegion: holgura. X = ancho (y escala proporcional), Z = fondo.")]
        public Vector3 fitPadding = new Vector3(1.12f, 1.05f, 1.35f);

        [Header("Ajuste fino")]
        public Vector3 positionOffset = Vector3.zero;
        public Vector3 rotationOffset = Vector3.zero;
        public float scaleMultiplier = 1f;
    }
}
