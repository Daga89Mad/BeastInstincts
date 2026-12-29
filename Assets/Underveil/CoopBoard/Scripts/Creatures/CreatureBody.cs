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
            /// <summary>Hueso que no existe en Mixamo: sigue a su padre y ondea estos grados (0 = hueso normal).</summary>
            public float sway;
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
                Add(side + name, Index(parent) >= 0 ? parent : side + parent, s * x, y, z, s * ex, ey, ez, radius);
            }
        }

        /// <summary>Tentáculo de tres tramos a cada lado de la espalda.</summary>
        private void Tentacle(string name, Vector3 a, Vector3 b, Vector3 c, Vector3 tip)
        {
            Pair(name + "1", "Spine2", a.x, a.y, a.z, b.x, b.y, b.z, 0.07f);
            Pair(name + "2", name + "1", b.x, b.y, b.z, c.x, c.y, c.z, 0.07f);
            Pair(name + "3", name + "2", c.x, c.y, c.z, tip.x, tip.y, tip.z, 0.07f);
            foreach (var j in joints) if (j.name.Contains(name)) j.sway = 9f;
        }

        private static readonly Dictionary<string, CreatureBody> Bodies = new Dictionary<string, CreatureBody>
        {
            ["Criaturas/EspectroOseo"] = BonewroughtWraith(),
            ["Criaturas/ColosoDosCaras"] = TwinboneColossus(),
            ["Criaturas/ArchidemonioEspinal"] = DreadspineArchfiend(),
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

        /// <summary>Gigante de dos caras con un mazo en la mano derecha (por él, la malla no está centrada en el cuerpo).</summary>
        private static CreatureBody TwinboneColossus()
        {
            var b = new CreatureBody { height = 1.907f, center = new Vector3(-0.06f, 0, -0.05f) };
            b.Add("Hips", null, 0, 1.00f, 0, 0, 1.11f, 0, 0.21f);
            b.Add("Spine", "Hips", 0, 1.12f, 0, 0, 1.24f, 0, 0.19f);
            b.Add("Spine1", "Spine", 0, 1.25f, 0, 0, 1.37f, -0.02f, 0.20f);
            b.Add("Spine2", "Spine1", 0, 1.38f, -0.03f, 0, 1.57f, -0.04f, 0.23f);
            b.Add("Neck", "Spine2", 0, 1.59f, -0.03f, 0, 1.66f, 0.02f, 0.10f);
            b.Add("Head", "Neck", 0, 1.68f, 0.03f, 0, 1.84f, 0.05f, 0.14f);
            b.Pair("Shoulder", "Spine2", 0.08f, 1.54f, -0.07f, 0.30f, 1.55f, -0.08f, 0.13f);
            b.Pair("Arm", "Shoulder", 0.33f, 1.48f, -0.075f, 0.46f, 1.20f, -0.06f, 0.11f);
            b.Add("LeftForeArm", "LeftArm", -0.48f, 1.18f, -0.06f, -0.545f, 0.91f, 0.02f, 0.10f);
            b.Add("LeftHand", "LeftForeArm", -0.55f, 0.88f, 0.02f, -0.55f, 0.67f, 0.08f, 0.09f);
            b.Add("RightForeArm", "RightArm", 0.44f, 1.16f, -0.05f, 0.48f, 1.03f, 0.17f, 0.09f);
            b.Add("RightHand", "RightForeArm", 0.49f, 1.01f, 0.19f, 0.54f, 0.96f, 0.28f, 0.09f);
            b.Pair("UpLeg", "Hips", 0.15f, 0.94f, 0, 0.27f, 0.58f, 0.04f, 0.14f);
            b.Pair("Leg", "UpLeg", 0.28f, 0.56f, 0.04f, 0.33f, 0.16f, -0.02f, 0.11f);
            b.Pair("Foot", "Leg", 0.33f, 0.13f, -0.02f, 0.37f, 0.04f, 0.20f, 0.07f);
            b.Pair("ToeBase", "Foot", 0.37f, 0.035f, 0.22f, 0.39f, 0.03f, 0.31f, 0.07f);
            b.rigid.Add(("RightHand", new Vector3(0.456f, 0.37f, 0.22f), new Vector3(0.575f, 1.31f, 0.27f), 0.07f));   // mango
            b.rigid.Add(("RightHand", new Vector3(0.48f, 1.31f, 0.28f), new Vector3(0.70f, 1.31f, 0.28f), 0.17f));     // cabeza
            return b;
        }

        /// <summary>Demonio con dos guadañas en lugar de manos y cuatro tentáculos en la espalda, que ondean solos.</summary>
        private static CreatureBody DreadspineArchfiend()
        {
            var b = new CreatureBody { height = 1.904f, center = new Vector3(0, 0, 0.16f) };
            b.Add("Hips", null, 0, 1.02f, 0, 0, 1.10f, 0, 0.17f);
            b.Add("Spine", "Hips", 0, 1.12f, 0, 0, 1.21f, 0, 0.15f);
            b.Add("Spine1", "Spine", 0, 1.22f, 0, 0, 1.32f, 0, 0.16f);
            b.Add("Spine2", "Spine1", 0, 1.33f, 0, 0, 1.49f, 0, 0.18f);
            b.Add("Neck", "Spine2", 0, 1.51f, 0, 0, 1.59f, 0.02f, 0.09f);
            b.Add("Head", "Neck", 0, 1.61f, 0.03f, 0, 1.78f, 0.03f, 0.14f);
            b.Pair("Shoulder", "Spine2", 0.06f, 1.46f, -0.01f, 0.24f, 1.45f, -0.01f, 0.10f);
            b.Pair("Arm", "Shoulder", 0.27f, 1.41f, -0.01f, 0.42f, 1.16f, 0.02f, 0.09f);
            b.Pair("ForeArm", "Arm", 0.43f, 1.14f, 0.03f, 0.61f, 0.96f, 0.13f, 0.09f);
            b.Pair("Hand", "ForeArm", 0.625f, 0.94f, 0.14f, 0.72f, 0.70f, 0.28f, 0.08f);
            b.Pair("UpLeg", "Hips", 0.15f, 0.97f, 0, 0.235f, 0.63f, -0.05f, 0.12f);
            b.Pair("Leg", "UpLeg", 0.24f, 0.61f, -0.06f, 0.31f, 0.18f, -0.06f, 0.09f);
            b.Pair("Foot", "Leg", 0.31f, 0.13f, -0.06f, 0.35f, 0.04f, 0.10f, 0.06f);
            b.Pair("ToeBase", "Foot", 0.35f, 0.035f, 0.12f, 0.37f, 0.03f, 0.21f, 0.06f);
            b.Tentacle("TopTentacle", new Vector3(0.19f, 1.56f, -0.14f), new Vector3(0.34f, 1.74f, -0.21f), new Vector3(0.50f, 1.87f, -0.30f), new Vector3(0.72f, 1.65f, -0.57f));
            b.Tentacle("LowTentacle", new Vector3(0.12f, 1.28f, -0.14f), new Vector3(0.34f, 1.38f, -0.28f), new Vector3(0.50f, 1.46f, -0.38f), new Vector3(0.73f, 1.10f, -0.62f));
            foreach (float s in new[] { -1f, 1f })
            {
                string hand = s < 0f ? "LeftHand" : "RightHand";   // las guadañas no se doblan
                b.rigid.Add((hand, new Vector3(s * 0.66f, 0.85f, 0.19f), new Vector3(s * 0.75f, 0.62f, 0.30f), 0.12f));
                b.rigid.Add((hand, new Vector3(s * 0.75f, 0.62f, 0.30f), new Vector3(s * 0.62f, 0.13f, 0.17f), 0.12f));
            }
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
