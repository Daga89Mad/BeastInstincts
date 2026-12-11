using System;
using UnityEngine;

namespace Underveil.CharacterCreation
{
    /// <summary>Una variante de color de un modelo. Cada variante es un material completo.</summary>
    [Serializable]
    public class ColorVariant
    {
        public string id = "original";
        public string displayName = "Original";
        [Tooltip("Color que se muestra en el selector de la UI.")]
        public Color swatchColor = Color.white;
        [Tooltip("Material aplicado a todos los renderers del modelo.")]
        public Material material;
    }
}
