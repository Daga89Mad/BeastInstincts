using System.Collections.Generic;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Articulaciones medidas sobre la malla de cada modelo sin esqueleto (metros; pies en y = 0, x = derecha de la
    /// criatura, z = delante). CreatureRig le pone los huesos con ellas. Para otro modelo se añade aquí su carpeta.
    /// </summary>
    public class CreatureBody
    {
        public class Joint
        {
            public string name, parent;
            /// <summary>Articulación y final del hueso.</summary>
            public Vector3 pos, end;
            /// <summary>Hasta dónde manda este hueso, más o menos el grosor del cuerpo ahí.</summary>
            public float radius;
        }

        /// <summary>Altura de la malla con la que se midieron las articulaciones.</summary>
        public float height;
        /// <summary>Centro del cuerpo en la malla, si no está en el origen.</summary>
        public Vector3 center;
        /// <summary>Los padres van siempre antes que los hijos.</summary>
        public readonly List<Joint> joints = new List<Joint>();
        /// <summary>Partes que no se doblan (un arma): lo que hay dentro sigue solo a un hueso.</summary>
        public readonly List<(string bone, Vector3 a, Vector3 b, float radius)> rigid = new List<(string bone, Vector3 a, Vector3 b, float radius)>();

        public int Index(string name) => joints.FindIndex(j => j.name == name);

        private void Add(string name, string parent, float x, float y, float z, float ex, float ey, float ez, float radius) =>
            joints.Add(new Joint { name = name, parent = parent, pos = new Vector3(x, y, z), end = new Vector3(ex, ey, ez), radius = radius });

        /// <summary>Hueso de cada lado, dado en el derecho.</summary>
        private void Pair(string name, string parent, float x, float y, float z, float ex, float ey, float ez, float radius)
        {
            foreach (var side in new[] { "Left", "Right" })
            {
                float s = side == "Left" ? -1f : 1f;
                Add(side + name, parent == "Hips" || parent == "Spine2" ? parent : side + parent, s * x, y, z, s * ex, ey, ez, radius);
            }
        }

        private static readonly Dictionary<string, CreatureBody> Bodies = new Dictionary<string, CreatureBody>
        {
            ["Criaturas/EspectroOseo"] = BonewroughtWraith(),
            ["Criaturas/TitanQuebrantahuesos"] = BonebreakerTitan(),
        };

        public static CreatureBody For(string folder) => folder != null && Bodies.TryGetValue(folder, out var b) ? b : null;

        private static CreatureBody BonewroughtWraith()
        {
            var b = new CreatureBody { height = 1.911f };
            b.Add("Hips", null, 0, 1.10f, -0.01f, 0, 1.20f, -0.02f, 0.15f);
            b.Add("Spine", "Hips", 0, 1.20f, -0.02f, 0, 1.31f, -0.02f, 0.13f);
            b.Add("Spine1", "Spine", 0, 1.31f, -0.02f, 0, 1.42f, -0.03f, 0.14f);
            b.Add("Spine2", "Spine1", 0, 1.42f, -0.03f, 0, 1.58f, -0.06f, 0.16f);
            b.Add("Neck", "Spine2", 0, 1.60f, -0.05f, 0, 1.69f, -0.01f, 0.065f);
            b.Add("Head", "Neck", 0, 1.70f, 0, 0, 1.86f, 0.02f, 0.09f);
            b.Pair("Shoulder", "Spine2", 0.05f, 1.55f, -0.06f, 0.19f, 1.53f, -0.06f, 0.09f);
            b.Pair("Arm", "Shoulder", 0.21f, 1.50f, -0.06f, 0.36f, 1.275f, -0.06f, 0.075f);
            b.Pair("ForeArm", "Arm", 0.365f, 1.27f, -0.06f, 0.475f, 1.08f, -0.01f, 0.07f);
            b.Pair("Hand", "ForeArm", 0.485f, 1.06f, 0, 0.54f, 0.82f, 0.06f, 0.07f);
            b.Pair("UpLeg", "Hips", 0.115f, 1.03f, -0.01f, 0.145f, 0.68f, 0, 0.095f);
            b.Pair("Leg", "UpLeg", 0.15f, 0.66f, 0, 0.195f, 0.13f, -0.05f, 0.075f);
            b.Pair("Foot", "Leg", 0.20f, 0.10f, -0.055f, 0.22f, 0.035f, 0.07f, 0.05f);
            b.Pair("ToeBase", "Foot", 0.22f, 0.03f, 0.08f, 0.235f, 0.02f, 0.17f, 0.05f);
            return b;
        }

        /// <summary>Titán muy ancho, con un mazo en la mano derecha (por él, la malla no está centrada en el cuerpo).</summary>
        private static CreatureBody BonebreakerTitan()
        {
            var b = new CreatureBody { height = 1.90f, center = new Vector3(-0.10f, 0, -0.11f) };
            b.Add("Hips", null, 0, 1.00f, 0, 0, 1.11f, 0, 0.21f);
            b.Add("Spine", "Hips", 0, 1.12f, 0, 0, 1.24f, 0, 0.19f);
            b.Add("Spine1", "Spine", 0, 1.25f, 0, 0, 1.37f, 0, 0.20f);
            b.Add("Spine2", "Spine1", 0, 1.38f, 0, 0, 1.58f, -0.01f, 0.23f);
            b.Add("Neck", "Spine2", 0, 1.60f, 0, 0, 1.69f, 0.05f, 0.08f);
            b.Add("Head", "Neck", 0, 1.71f, 0.07f, 0, 1.86f, 0.09f, 0.09f);
            b.Pair("Shoulder", "Spine2", 0.08f, 1.55f, -0.05f, 0.31f, 1.56f, -0.07f, 0.13f);
            b.Pair("Arm", "Shoulder", 0.33f, 1.49f, -0.06f, 0.44f, 1.22f, -0.08f, 0.11f);
            b.Pair("ForeArm", "Arm", 0.45f, 1.20f, -0.08f, 0.505f, 0.91f, -0.01f, 0.10f);
            b.Pair("Hand", "ForeArm", 0.51f, 0.88f, 0, 0.53f, 0.66f, 0.08f, 0.09f);
            b.Pair("UpLeg", "Hips", 0.15f, 0.94f, 0, 0.25f, 0.57f, 0.01f, 0.14f);
            b.Pair("Leg", "UpLeg", 0.255f, 0.55f, 0.01f, 0.30f, 0.15f, -0.09f, 0.11f);
            b.Pair("Foot", "Leg", 0.30f, 0.12f, -0.10f, 0.33f, 0.04f, 0.10f, 0.07f);
            b.Pair("ToeBase", "Foot", 0.335f, 0.035f, 0.12f, 0.36f, 0.03f, 0.22f, 0.07f);
            b.rigid.Add(("RightHand", new Vector3(0.34f, 1.07f, -0.21f), new Vector3(0.46f, 0.80f, 0.05f), 0.065f));   // mango
            b.rigid.Add(("RightHand", new Vector3(0.46f, 0.80f, 0.05f), new Vector3(0.56f, 0.66f, 0.19f), 0.08f));
            b.rigid.Add(("RightHand", new Vector3(0.62f, 0.50f, 0.27f), new Vector3(0.63f, 0.49f, 0.27f), 0.28f));     // cabeza
            return b;
        }
    }

    /// <summary>
    /// Esqueleto de Mixamo en reposo (brazos en cruz): giro inverso de cada hueso y hacia dónde apunta. No se lee del
    /// FBX porque Unity lo importa en la postura del primer fotograma de la animación.
    /// </summary>
    internal static class MixamoRest
    {
        public static readonly Vector3 Hips = new Vector3(0, 1.042749f, 0);
        public const float LegLength = 0.8879f;   // de la cadera al tobillo

        private static readonly Dictionary<string, (Quaternion inverse, Vector3 dir)> Bones = new Dictionary<string, (Quaternion inverse, Vector3 dir)>
        {
            ["Hips"] = (new Quaternion(-0.00646f, 0, 0, 0.99998f), new Vector3(0, 0, 0)),
            ["Spine"] = (new Quaternion(0.07372f, 0, 0, 0.99728f), new Vector3(0, 0, 0)),
            ["Spine1"] = (new Quaternion(0.07372f, 0, 0, 0.99728f), new Vector3(0, 0, 0)),
            ["Spine2"] = (new Quaternion(0.06086f, 0, 0, 0.99815f), new Vector3(0, 0, 0)),
            ["Neck"] = (new Quaternion(0.06086f, 0, 0, 0.99815f), new Vector3(0, 0, 0)),
            ["Head"] = (new Quaternion(0.06086f, 0, 0, 0.99815f), new Vector3(0, 0, 0)),
            ["LeftShoulder"] = (new Quaternion(-0.45899f, 0.53789f, -0.55994f, 0.43182f), new Vector3(-0.9774f, -0.0484f, -0.2060f)),
            ["LeftArm"] = (new Quaternion(-0.50000f, 0.50000f, -0.50000f, 0.50000f), new Vector3(-1.0000f, 0, 0)),
            ["LeftForeArm"] = (new Quaternion(-0.50000f, 0.50000f, -0.50000f, 0.50000f), new Vector3(-1.0000f, 0, 0)),
            ["LeftHand"] = (new Quaternion(-0.50000f, 0.50000f, -0.50000f, 0.50000f), new Vector3(-1.0000f, 0, 0)),
            ["LeftUpLeg"] = (new Quaternion(0, 0.00391f, 0.99999f, 0), new Vector3(0, -1.0000f, 0.0078f)),
            ["LeftLeg"] = (new Quaternion(0, -0.03421f, 0.99941f, 0), new Vector3(0, -0.9977f, -0.0684f)),
            ["LeftFoot"] = (new Quaternion(0, 0.42910f, 0.90326f, 0), new Vector3(0, 0, 0)),
            ["LeftToeBase"] = (new Quaternion(0, 0.70708f, 0.70713f, 0), new Vector3(0, 0, 0)),
            ["RightShoulder"] = (new Quaternion(-0.45900f, -0.53788f, 0.55994f, 0.43182f), new Vector3(0.9774f, -0.0484f, -0.2059f)),
            ["RightArm"] = (new Quaternion(-0.50000f, -0.50000f, 0.50000f, 0.50000f), new Vector3(1.0000f, 0, 0)),
            ["RightForeArm"] = (new Quaternion(-0.50000f, -0.50000f, 0.50000f, 0.50000f), new Vector3(1.0000f, 0, 0)),
            ["RightHand"] = (new Quaternion(-0.50000f, -0.50000f, 0.50000f, 0.50000f), new Vector3(1.0000f, 0, 0)),
            ["RightUpLeg"] = (new Quaternion(0, 0.00390f, 0.99999f, 0), new Vector3(0, -1.0000f, 0.0078f)),
            ["RightLeg"] = (new Quaternion(0, -0.03420f, 0.99942f, 0), new Vector3(0, -0.9977f, -0.0684f)),
            ["RightFoot"] = (new Quaternion(0, 0.42910f, 0.90326f, 0), new Vector3(0, 0, 0)),
            ["RightToeBase"] = (new Quaternion(0, 0.70708f, 0.70713f, 0), new Vector3(0, 0, 0)),
        };

        /// <summary>Deshace el reposo de un hueso y lo lleva a la postura de la malla (brazos caídos).</summary>
        public static Quaternion ToBind(CreatureBody.Joint joint)
        {
            var (inverse, dir) = Bones[joint.name];
            if (dir == Vector3.zero) return inverse;   // tronco, cabeza y pies: igual en las dos posturas
            return inverse * Quaternion.Inverse(Quaternion.FromToRotation(dir, joint.end - joint.pos));
        }
    }
}
