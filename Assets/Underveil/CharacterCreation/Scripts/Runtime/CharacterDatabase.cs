using System.Collections.Generic;
using UnityEngine;

namespace Underveil.CharacterCreation
{
    /// <summary>Base de datos raíz con todas las familias biológicas.</summary>
    [CreateAssetMenu(menuName = "Underveil/Character Creation/Character Database", fileName = "CharacterDatabase")]
    public class CharacterDatabase : ScriptableObject
    {
        public List<FamilyDefinition> families = new List<FamilyDefinition>();

        public FamilyDefinition GetFamily(BiologicalFamily family)
        {
            foreach (var f in families)
                if (f != null && f.family == family) return f;
            return null;
        }

        public CharacterModelDefinition FindModel(string modelId)
        {
            foreach (var f in families)
            {
                if (f == null) continue;
                foreach (var m in f.models)
                    if (m != null && m.id == modelId) return m;
            }
            return null;
        }

        public EquipmentItem FindItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            foreach (var f in families)
            {
                if (f == null) continue;
                foreach (var i in f.equipment)
                    if (i != null && i.id == itemId) return i;
            }
            return null;
        }
    }
}
