using System.Collections.Generic;
using UnityEngine;

namespace Underveil.CharacterCreation
{
    /// <summary>
    /// Define un modelo jugable (p.ej. Sir Fluffington) dentro de una familia biológica.
    /// Los anclajes de equipamiento se expresan en coordenadas normalizadas (0..1) sobre
    /// la caja envolvente del modelo ya escalado, así sirven para cualquier malla.
    /// </summary>
    [CreateAssetMenu(menuName = "Underveil/Character Creation/Model Definition", fileName = "Model_")]
    public class CharacterModelDefinition : ScriptableObject
    {
        [System.Serializable]
        public class SlotAnchor
        {
            public EquipmentSlot slot;
            [Tooltip("Posición normalizada dentro de la caja del modelo (0..1 en X,Y,Z).")]
            public Vector3 normalizedPosition = new Vector3(0.5f, 0.5f, 0.5f);
            public Vector3 localEuler = Vector3.zero;
            public float scale = 1f;
        }

        [Header("Identidad")]
        public string id;
        public string displayName;
        public BiologicalFamily family;

        [Header("Evolución")]
        [Tooltip("Forma evolucionada de este modelo (se activa con el botón EVOLUCIÓN). Vacío = no evoluciona.")]
        public CharacterModelDefinition evolution;
        [Tooltip("Marca este modelo como forma evolucionada (no aparece por sí solo en la lista de la familia).")]
        public bool isEvolution;

        [Header("Visual")]
        [Tooltip("FBX o prefab del modelo.")]
        public GameObject prefab;
        [Tooltip("Altura en metros a la que se normaliza el modelo en la escena.")]
        public float targetHeight = 1.6f;
        [Tooltip("Rotación extra en Y si el modelo no mira hacia +Z.")]
        public float yawOffset = 0f;
        public List<ColorVariant> colorVariants = new List<ColorVariant>();

        [Header("Zona del cuerpo (ropa ajustable)")]
        [Tooltip("Franja de brazos/hombros normalizada sobre la caja del modelo (X = envergadura, " +
                 "Y = alturas de los brazos, Z = fondo del torso sin cola). La ropa alinea su zona de referencia aquí.")]
        public Vector3 bodyRegionMin = new Vector3(0.02f, 0.35f, 0.45f);
        public Vector3 bodyRegionMax = new Vector3(0.98f, 0.55f, 0.95f);

        [System.Serializable]
        public class ItemFitOverride
        {
            public EquipmentItem item;
            [Tooltip("Desplazamiento en fracciones de la altura del personaje.")]
            public Vector3 offset = Vector3.zero;
            public Vector3 scale = Vector3.one;
            public Vector3 euler = Vector3.zero;
        }

        [Tooltip("Ajustes finos por prenda para este modelo. Se editan con Underveil ▸ Ajustar prendas.")]
        public List<ItemFitOverride> itemFits = new List<ItemFitOverride>();

        public ItemFitOverride GetFit(EquipmentItem item)
        {
            if (item == null || itemFits == null) return null;
            foreach (var f in itemFits)
                if (f != null && f.item == item) return f;
            return null;
        }

        public ItemFitOverride GetOrCreateFit(EquipmentItem item)
        {
            var f = GetFit(item);
            if (f == null) { f = new ItemFitOverride { item = item }; itemFits.Add(f); }
            return f;
        }

        [Header("Anclajes de equipamiento")]
        public List<SlotAnchor> anchors = new List<SlotAnchor>
        {
            new SlotAnchor { slot = EquipmentSlot.Cabeza, normalizedPosition = new Vector3(0.5f, 0.97f, 0.5f) },
            new SlotAnchor { slot = EquipmentSlot.Cuerpo, normalizedPosition = new Vector3(0.5f, 0.55f, 0.5f) },
            new SlotAnchor { slot = EquipmentSlot.Pies,   normalizedPosition = new Vector3(0.5f, 0.02f, 0.5f) },
            new SlotAnchor { slot = EquipmentSlot.Armas,  normalizedPosition = new Vector3(0.92f, 0.45f, 0.6f) },
        };

        public SlotAnchor GetAnchor(EquipmentSlot slot)
        {
            foreach (var a in anchors)
                if (a.slot == slot) return a;
            return null;
        }

        public ColorVariant GetVariant(int index)
        {
            if (colorVariants == null || colorVariants.Count == 0) return null;
            return colorVariants[Mathf.Clamp(index, 0, colorVariants.Count - 1)];
        }
    }
}
