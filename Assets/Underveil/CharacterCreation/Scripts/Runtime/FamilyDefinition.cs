using System.Collections.Generic;
using UnityEngine;

namespace Underveil.CharacterCreation
{
    /// <summary>Agrupa los modelos y el equipamiento compartido de una familia biológica.</summary>
    [CreateAssetMenu(menuName = "Underveil/Character Creation/Family Definition", fileName = "Family_")]
    public class FamilyDefinition : ScriptableObject
    {
        public BiologicalFamily family;
        public string displayName;
        [TextArea] public string description;
        public Color themeColor = Color.white;
        public List<CharacterModelDefinition> models = new List<CharacterModelDefinition>();
        public List<EquipmentItem> equipment = new List<EquipmentItem>();

        public bool HasModels => models != null && models.Count > 0;

        public List<EquipmentItem> GetItems(EquipmentSlot slot)
        {
            var result = new List<EquipmentItem>();
            if (equipment == null) return result;
            foreach (var item in equipment)
                if (item != null && item.slot == slot) result.Add(item);
            return result;
        }
    }
}
