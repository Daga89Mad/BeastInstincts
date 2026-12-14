using System;
using UnityEngine;

namespace Underveil.CharacterCreation
{
    /// <summary>
    /// Datos serializables del personaje creado. Pensado para guardarse tal cual en
    /// Firebase (Realtime Database / Firestore) como JSON.
    /// </summary>
    [Serializable]
    public class CharacterAppearance
    {
        public string characterName;
        public string family;
        public string modelId;
        public bool evolved;
        public string colorId;
        public string bodyItemId;
        public string headItemId;
        public string feetItemId;
        public string weaponItemId;
        public long createdAtUnix;

        public string GetItemId(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Cuerpo: return bodyItemId;
                case EquipmentSlot.Cabeza: return headItemId;
                case EquipmentSlot.Pies: return feetItemId;
                default: return weaponItemId;
            }
        }

        public void SetItemId(EquipmentSlot slot, string id)
        {
            switch (slot)
            {
                case EquipmentSlot.Cuerpo: bodyItemId = id; break;
                case EquipmentSlot.Cabeza: headItemId = id; break;
                case EquipmentSlot.Pies: feetItemId = id; break;
                default: weaponItemId = id; break;
            }
        }

        public string ToJson(bool pretty = false) => JsonUtility.ToJson(this, pretty);

        public static CharacterAppearance FromJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<CharacterAppearance>(json); }
            catch { return null; }
        }
    }
}
