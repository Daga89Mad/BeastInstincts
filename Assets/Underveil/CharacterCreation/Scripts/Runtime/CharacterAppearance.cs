using System;
using BeastInstincts.Personajes;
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

        /// <summary>Nivel del personaje: cada nivel por encima del 1 suma un dado de cada tipo.</summary>
        public int level = 1;
        /// <summary>Fichas de combate de la forma base y de la evolución (las pone FichasPersonajes al entrar en la sala).</summary>
        public FichaCombate stats, evolvedStats;

        /// <summary>Ficha con la que se lucha, ya con los dados de su nivel y los bonus del equipamiento que lleva.</summary>
        public FichaCombate CombatStats(bool evolvedForm)
        {
            var f = evolvedForm ? evolvedStats : stats;
            f = (f != null && f.Valida ? f : FichasPersonajes.De(modelId, evolvedForm)).ConNivel(level);
            return BonusEquipo.Sumar(f, bodyItemId, headItemId, feetItemId, weaponItemId);
        }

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
