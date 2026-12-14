// Assets/Scripts/Auth/SafeArea.cs

using UnityEngine;

namespace BeastInstincts.Auth
{
    /// Ajusta el RectTransform al área segura (notch, barra de gestos).
    [RequireComponent(typeof(RectTransform))]
    public class SafeArea : MonoBehaviour
    {
        Rect _ultima;

        void Update()
        {
            var zona = Screen.safeArea;
            if (zona == _ultima || Screen.width == 0 || Screen.height == 0) return;
            _ultima = zona;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(zona.xMin / Screen.width, zona.yMin / Screen.height);
            rt.anchorMax = new Vector2(zona.xMax / Screen.width, zona.yMax / Screen.height);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
