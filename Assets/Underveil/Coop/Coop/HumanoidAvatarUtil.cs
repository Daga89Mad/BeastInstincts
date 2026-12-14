using System.Collections.Generic;
using UnityEngine;

namespace Underveil.Coop
{
    /// <summary>Busca o crea el Animator de un modelo y le pone su Avatar Humanoid por nombre.</summary>
    public static class HumanoidAvatarUtil
    {
        public static Animator Ensure(Transform searchRoot, Avatar[] avatars)
        {
            Transform root = null;
            foreach (var t in searchRoot.GetComponentsInChildren<Transform>(true))
                if (t.name == "Armature" && t.parent != null) { root = t.parent; break; }

            var anim = root != null ? root.GetComponent<Animator>() : searchRoot.GetComponentInChildren<Animator>();
            if (root == null) return anim;

            if (anim == null)
            {
                anim = root.gameObject.AddComponent<Animator>();
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            if ((anim.avatar == null || !anim.avatar.isHuman) && avatars != null)
            {
                var av = Find(root, avatars);
                if (av != null) { anim.avatar = av; anim.Rebind(); }
                else Debug.LogWarning($"[Coop] Sin Avatar Humanoid para '{root.name}'.");
            }
            return anim;
        }

        private static Avatar Find(Transform root, Avatar[] avatars)
        {
            var names = new List<string> { Norm(root.name) };
            foreach (Transform c in root) names.Add(Norm(c.name));
            foreach (var av in avatars)
            {
                if (av == null || !av.isHuman) continue;
                string a = Norm(av.name).Replace("avatar", "");
                foreach (var n in names) if (n.Length > 0 && a == n) return av;
            }
            foreach (var av in avatars)
            {
                if (av == null || !av.isHuman) continue;
                string a = Norm(av.name).Replace("avatar", "");
                foreach (var n in names) if (n.Length > 3 && a.Length > 3 && (a.Contains(n) || n.Contains(a))) return av;
            }
            return null;
        }

        private static string Norm(string s) =>
            (s ?? "").Replace(" ", "").Replace("_", "").Replace("(Clone)", "").ToLowerInvariant();
    }
}
