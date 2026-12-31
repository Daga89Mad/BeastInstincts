using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Apoya los dos pies planos en el suelo mientras el personaje está en reposo. Los modelos no tienen hueso en la
    /// punta del pie y, al pasarles la animación Humanoid, el tobillo queda girado y a distinta altura en cada pierna.
    /// En la pose de partida del modelo las suelas sí están planas: se guarda cómo están ahí los tobillos y, después de
    /// cada fotograma de la animación, se dejan igual, doblando las rodillas lo que haga falta.
    /// </summary>
    public class FootPlanter
    {
        private class Leg
        {
            public Transform upper, lower, foot;
            public Vector3 soleUp;   // la normal de la suela, en los ejes del tobillo
            public float height;     // del suelo al tobillo
        }

        private readonly Transform _root, _hips;
        private readonly Leg[] _legs;

        private FootPlanter(Transform root, Transform hips, Leg[] legs) { _root = root; _hips = hips; _legs = legs; }

        /// <summary>
        /// Hay que llamarlo con el modelo aún en su pose de partida. 'root' tiene el suelo en y = 0. null si falta algún hueso.
        /// </summary>
        public static FootPlanter Create(Transform root, Animator anim)
        {
            if (anim.avatar == null || !anim.avatar.isHuman) return null;
            var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            var left = MakeLeg(root, anim, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            var right = MakeLeg(root, anim, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
            return hips == null || left == null || right == null ? null : new FootPlanter(root, hips, new[] { left, right });
        }

        private static Leg MakeLeg(Transform root, Animator anim, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones foot)
        {
            var leg = new Leg { upper = anim.GetBoneTransform(upper), lower = anim.GetBoneTransform(lower), foot = anim.GetBoneTransform(foot) };
            if (leg.upper == null || leg.lower == null || leg.foot == null) return null;
            leg.soleUp = Quaternion.Inverse(leg.foot.rotation) * root.up;
            leg.height = root.InverseTransformPoint(leg.foot.position).y;
            return leg;
        }

        /// <summary>Se llama en LateUpdate, con la animación ya aplicada. weight: 0 = como en la animación, 1 = pies planos.</summary>
        public void Apply(float weight)
        {
            if (weight <= 0f || _hips == null) return;
            Vector3 up = _root.up;

            // La cadera baja hasta que el pie más alto llega al suelo; el otro se acomoda doblando la rodilla
            float drop = Mathf.Max(Excess(_legs[0]), Excess(_legs[1]));
            _hips.position -= _root.TransformVector(Vector3.up * (drop * weight));

            foreach (var leg in _legs)
            {
                var flat = Quaternion.FromToRotation(leg.foot.rotation * leg.soleUp, up) * leg.foot.rotation;
                var rotation = Quaternion.Slerp(leg.foot.rotation, flat, weight);
                Reach(leg, leg.foot.position - _root.TransformVector(Vector3.up * (Excess(leg) * weight)));
                leg.foot.rotation = rotation;
            }
        }

        /// <summary>Lo que le sobra de altura al tobillo.</summary>
        private float Excess(Leg leg) => _root.InverseTransformPoint(leg.foot.position).y - leg.height;

        /// <summary>Lleva el tobillo a 'target' girando el muslo y la pantorrilla, con la rodilla hacia donde ya apuntaba.</summary>
        private void Reach(Leg leg, Vector3 target)
        {
            Vector3 hip = leg.upper.position, knee = leg.lower.position, ankle = leg.foot.position;
            float thigh = (knee - hip).magnitude, shin = (ankle - knee).magnitude;
            Vector3 dir = target - hip;
            float reach = Mathf.Clamp(dir.magnitude, Mathf.Abs(thigh - shin) + 0.001f, (thigh + shin) * 0.9999f);
            dir = dir.normalized;

            Vector3 old = (ankle - hip).normalized, bend = (knee - hip) - old * Vector3.Dot(knee - hip, old);
            if (bend.sqrMagnitude < 1e-6f * thigh * thigh) bend = _root.forward;   // pierna recta
            bend = (bend - dir * Vector3.Dot(bend, dir)).normalized;

            float along = (thigh * thigh + reach * reach - shin * shin) / (2f * reach);
            Vector3 newKnee = hip + dir * along + bend * Mathf.Sqrt(Mathf.Max(0f, thigh * thigh - along * along));
            leg.upper.rotation = Quaternion.FromToRotation(knee - hip, newKnee - hip) * leg.upper.rotation;
            leg.lower.rotation = Quaternion.FromToRotation(leg.foot.position - leg.lower.position, hip + dir * reach - leg.lower.position) * leg.lower.rotation;
        }
    }
}
