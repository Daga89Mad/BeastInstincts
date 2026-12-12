using UnityEngine;

namespace Underveil.Coop
{
    /// <summary>
    /// En escenas sin combate (lobby): asegura que el modelo del jugador tiene Animator con
    /// su Avatar Humanoid, que necesitan WeaponHandAttacher y GroundAligner para encontrar
    /// la mano y los pies. Reintenta porque el modelo puede crearse unos frames después.
    /// </summary>
    public class LocalAvatarFixer : MonoBehaviour
    {
        public Avatar[] avatars;
        private float _next;
        private bool _done;

        private void Update()
        {
            if (_done || Time.time < _next) return;
            _next = Time.time + 0.5f;
            var anim = HumanoidAvatarUtil.Ensure(transform, avatars);
            _done = anim != null && anim.avatar != null && anim.avatar.isHuman;
            if (_done) Debug.Log($"[Lobby] Avatar del jugador: {anim.avatar.name}");
        }

        /// <summary>Si cambia el modelo (otro personaje), vuelve a comprobar.</summary>
        private void OnTransformChildrenChanged() => _done = false;
    }
}
