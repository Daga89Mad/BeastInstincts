using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Modelo animado de una criatura, a partir de los archivos de Resources/{carpeta}:
    ///   Modelo.fbx   malla sin esqueleto (Meshy), de pie y con los brazos caídos
    ///   Reposo.fbx   animación de Mixamo (solo esqueleto)
    ///   Ataque.fbx   animación de Mixamo (solo esqueleto)
    ///   {último nombre de la carpeta}.mat
    ///
    /// Como la malla no trae huesos, se le pone aquí un esqueleto con las articulaciones de 'Joints' y se reparte
    /// cada vértice entre los huesos más cercanos. Un esqueleto de Mixamo invisible reproduce la animación y sus
    /// giros se pasan al de la malla en LateUpdate. Al andar, las piernas se mueven por código (no hay animación de andar).
    /// </summary>
    public class CreatureRig : MonoBehaviour
    {
        private const float ModelHeight = 1.911f;   // altura de la malla con la que se midieron las articulaciones

        private class Joint
        {
            public string name, parent;
            public Vector3 pos, end;
            public float radius;
            public Quaternion toBind;
        }

        private static readonly List<Joint> Joints = BuildJoints();
        private static readonly Dictionary<string, (Mesh mesh, Material mat)> Shared = new Dictionary<string, (Mesh mesh, Material mat)>();

        private Transform[] _bones, _source;
        private Quaternion[] _delta;
        private Transform _sourceRoot;
        private int[] _parent;

        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private AnimationClipPlayable _idle, _attack;
        private float _idleLength, _attackLength;
        private double _idleTime;
        private float _attackTime = -1f, _attackWeight, _walk, _phase;

        /// <summary>true mientras camina de una casilla a otra.</summary>
        public bool Walking { get; set; }

        /// <summary>Lo que dura la animación de ataque.</summary>
        public float AttackLength => _attackLength;

        /// <summary>Reproduce una vez el ataque y vuelve al reposo.</summary>
        public void Attack() { if (_attackLength > 0f) _attackTime = 0f; }

        // ───────────── Creación ─────────────

        /// <summary>Crea la criatura como hija de 'parent', con los pies en su origen y mirando a +Z. null si faltan los archivos.</summary>
        public static CreatureRig Create(Transform parent, string folder, float height)
        {
            var model = Resources.Load<GameObject>(folder + "/Modelo");
            var idle = Resources.Load<GameObject>(folder + "/Reposo");
            var idleClip = Clip(folder + "/Reposo");
            var attackClip = Clip(folder + "/Ataque");
            if (model == null || idle == null || idleClip == null || attackClip == null)
            {
                Debug.LogError($"[Criaturas] Faltan archivos en Resources/{folder}.");
                return null;
            }

            var go = new GameObject("Creature");
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * (height / ModelHeight);
            var rig = go.AddComponent<CreatureRig>();
            if (!rig.Build(folder, model, idle, idleClip, attackClip)) { Destroy(go); return null; }
            return rig;
        }

        private static AnimationClip Clip(string path)
        {
            var clips = Resources.LoadAll<AnimationClip>(path);
            return clips.Length > 0 ? clips[0] : null;
        }

        private bool Build(string folder, GameObject model, GameObject skeleton, AnimationClip idleClip, AnimationClip attackClip)
        {
            _sourceRoot = new GameObject("Animation").transform;
            _sourceRoot.SetParent(transform, false);
            var skel = Instantiate(skeleton, _sourceRoot);
            var byName = new Dictionary<string, Transform>();
            foreach (var t in skel.GetComponentsInChildren<Transform>())
                byName[t.name.Substring(t.name.LastIndexOf(':') + 1)] = t;

            int n = Joints.Count;
            _source = new Transform[n];
            _bones = new Transform[n];
            _delta = new Quaternion[n];
            _parent = new int[n];
            for (int i = 0; i < n; i++)
            {
                if (!byName.TryGetValue(Joints[i].name, out _source[i]))
                {
                    Debug.LogError($"[Criaturas] La animación de {folder} no tiene el hueso {Joints[i].name}.");
                    return false;
                }
                _parent[i] = Index(Joints[i].parent);
            }

            for (int i = 0; i < n; i++)
            {
                _bones[i] = new GameObject(Joints[i].name).transform;
                _bones[i].SetParent(transform, false);
                _bones[i].localPosition = Joints[i].pos;
            }

            if (!Shared.TryGetValue(folder, out var look) || look.mesh == null)
            {
                look = (Skin(model), Resources.Load<Material>(folder + "/" + folder.Substring(folder.LastIndexOf('/') + 1)));
                if (look.mesh == null) return false;
                Shared[folder] = look;
            }
            var smr = gameObject.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = look.mesh;
            smr.sharedMaterial = look.mat;
            smr.bones = _bones;
            smr.rootBone = transform;
            smr.quality = SkinQuality.Bone4;   // en móvil la calidad general usa 2 huesos por vértice
            smr.localBounds = new Bounds(new Vector3(0, 1f, 0), Vector3.one * 3f);

            var anim = skel.GetComponent<Animator>();
            if (anim == null) anim = skel.AddComponent<Animator>();
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // el esqueleto no tiene nada que se vea
            _graph = PlayableGraph.Create("Criatura");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _mixer = AnimationMixerPlayable.Create(_graph, 2);
            _idle = AnimationClipPlayable.Create(_graph, idleClip);
            _attack = AnimationClipPlayable.Create(_graph, attackClip);
            _graph.Connect(_idle, 0, _mixer, 0);
            _graph.Connect(_attack, 0, _mixer, 1);
            _idle.SetSpeed(0);      // el tiempo se pone a mano
            _attack.SetSpeed(0);
            AnimationPlayableOutput.Create(_graph, "Animación", anim).SetSourcePlayable(_mixer);
            _idleLength = idleClip.length;
            _attackLength = attackClip.length;
            _idleTime = Random.value * _idleLength;   // que no vayan todas a la vez
            SetPlayables();
            _graph.Play();
            return true;
        }

        private Vector3 SourcePos(Transform t) => _sourceRoot.InverseTransformPoint(t.position);
        private Quaternion SourceRot(Transform t) => Quaternion.Inverse(_sourceRoot.rotation) * t.rotation;

        // ───────────── Animación ─────────────

        private void Update()
        {
            if (!_graph.IsValid()) return;
            float dt = Time.deltaTime;
            _walk = Mathf.MoveTowards(_walk, Walking ? 1f : 0f, dt * 6f);
            if (Walking) _phase += dt * 7.5f;
            else _idleTime = (_idleTime + dt) % _idleLength;
            if (_attackTime >= 0f)
            {
                _attackTime += dt;
                if (_attackTime >= _attackLength) _attackTime = -1f;
            }
            bool attacking = _attackTime >= 0f && _attackTime < _attackLength - 0.25f;
            _attackWeight = Mathf.MoveTowards(_attackWeight, attacking ? 1f : 0f, dt * 5f);
            SetPlayables();
        }

        private void SetPlayables()
        {
            _idle.SetTime(_idleTime);
            if (_attackTime >= 0f) _attack.SetTime(_attackTime);
            _mixer.SetInputWeight(0, 1f - _attackWeight);
            _mixer.SetInputWeight(1, _attackWeight);
        }

        private void LateUpdate()
        {
            if (_bones == null) return;
            int n = _bones.Length;
            for (int i = 0; i < n; i++)
            {
                _delta[i] = SourceRot(_source[i]) * Joints[i].toBind;
                if (_walk > 0f) _delta[i] = Quaternion.Slerp(_delta[i], WalkPose(Joints[i].name), _walk);
                _bones[i].localRotation = _delta[i];
            }
            var hips = Joints[0].pos + (SourcePos(_source[0]) - HipsRest) * HipsScale;
            _bones[0].localPosition = Vector3.Lerp(hips, Joints[0].pos, _walk);
            for (int i = 1; i < n; i++)
            {
                int p = _parent[i];
                _bones[i].localPosition = _bones[p].localPosition + _delta[p] * (Joints[i].pos - Joints[p].pos);
            }

            // Al andar, el pie más bajo siempre toca el suelo
            if (_walk <= 0f) return;
            int l = Index("LeftFoot"), r = Index("RightFoot");
            float gap = Mathf.Min(_bones[l].localPosition.y, _bones[r].localPosition.y) - Joints[l].pos.y;
            for (int i = 0; i < n; i++) _bones[i].localPosition += Vector3.down * (gap * _walk);
        }

        /// <summary>Paso encorvado: giro de cada hueso respecto a la postura de la malla.</summary>
        private Quaternion WalkPose(string bone)
        {
            float side = bone.StartsWith("Left") ? 0f : Mathf.PI;
            float s = Mathf.Sin(_phase + side), c = Mathf.Cos(_phase + side);
            float thigh = -14f + 26f * s;                       // positivo = pierna atrás
            float knee = thigh + 20f + 32f * Mathf.Max(0f, -c); // se dobla al adelantar la pierna
            if (bone.EndsWith("UpLeg")) return Quaternion.Euler(thigh, 0, 0);
            if (bone.EndsWith("Leg")) return Quaternion.Euler(knee, 0, 0);
            if (bone.EndsWith("Foot") || bone.EndsWith("ToeBase")) return Quaternion.Euler(Mathf.Max(0f, s) * 18f, 0, 0);
            if (bone.EndsWith("Shoulder")) return Quaternion.Euler(18f, 0, 0);
            if (bone.EndsWith("ForeArm") || bone.EndsWith("Hand")) return Quaternion.Euler(-32f - 16f * s, 0, 0);
            if (bone.EndsWith("Arm")) return Quaternion.Euler(-4f - 20f * s, 0, 0);
            switch (bone)
            {
                case "Hips": return Quaternion.Euler(6f, 0, 0);
                case "Spine": return Quaternion.Euler(12f, 0, 0);
                case "Neck": return Quaternion.Euler(14f, 0, 0);
                case "Head": return Quaternion.Euler(2f, 0, 0);
                default: return Quaternion.Euler(18f, 0, 0);    // Spine1, Spine2
            }
        }

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }

        // ───────────── Malla con huesos ─────────────

        /// <summary>Copia de la malla con sus vértices repartidos entre los huesos.</summary>
        private static Mesh Skin(GameObject model)
        {
            var filter = model.GetComponentInChildren<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable)
            {
                Debug.LogError($"[Criaturas] {model.name} no tiene malla o no se puede leer (activa Read/Write en su importación).");
                return null;
            }
            var mesh = Instantiate(filter.sharedMesh);
            mesh.name = model.name + " con huesos";

            // Malla → espacio de las articulaciones: metros, pies en y = 0
            var toRoot = filter.transform.localToWorldMatrix;   // el prefab está en el origen: incluye su giro y su escala
            var vertices = mesh.vertices;
            float min = float.MaxValue, max = float.MinValue;
            foreach (var v in vertices)
            {
                float y = toRoot.MultiplyPoint3x4(v).y;
                min = Mathf.Min(min, y);
                max = Mathf.Max(max, y);
            }
            float k = ModelHeight / (max - min);
            toRoot = Matrix4x4.TRS(Vector3.down * (min * k), Quaternion.identity, Vector3.one * k) * toRoot;

            var weights = new BoneWeight[vertices.Length];
            for (int i = 0; i < vertices.Length; i++) weights[i] = WeightsAt(toRoot.MultiplyPoint3x4(vertices[i]));
            mesh.boneWeights = weights;

            var bind = new Matrix4x4[Joints.Count];
            for (int i = 0; i < bind.Length; i++) bind[i] = Matrix4x4.Translate(-Joints[i].pos) * toRoot;
            mesh.bindposes = bind;
            return mesh;
        }

        private static BoneWeight WeightsAt(Vector3 v)
        {
            var idx = new int[4];
            var w = new float[4];
            for (int i = 0; i < Joints.Count; i++)
            {
                var j = Joints[i];
                var axis = j.end - j.pos;
                float t = Mathf.Clamp01(Vector3.Dot(v - j.pos, axis) / axis.sqrMagnitude);
                float d = (v - (j.pos + axis * t)).magnitude / j.radius;
                float value = 1f / Mathf.Pow(Mathf.Max(d, 0.05f), 5f);
                // Cada pierna y cada brazo, solo con su lado
                if (j.pos.x != 0f) value *= Mathf.Clamp01((v.x * Mathf.Sign(j.pos.x) + 0.03f) / 0.06f);
                for (int s = 0; s < 4; s++)
                {
                    if (value <= w[s]) continue;
                    for (int m = 3; m > s; m--) { w[m] = w[m - 1]; idx[m] = idx[m - 1]; }
                    w[s] = value;
                    idx[s] = i;
                    break;
                }
            }
            float sum = w[0] + w[1] + w[2] + w[3];
            return new BoneWeight
            {
                boneIndex0 = idx[0], boneIndex1 = idx[1], boneIndex2 = idx[2], boneIndex3 = idx[3],
                weight0 = w[0] / sum, weight1 = w[1] / sum, weight2 = w[2] / sum, weight3 = w[3] / sum,
            };
        }

        // ───────────── Articulaciones ─────────────

        private static int Index(string name) => Joints.FindIndex(j => j.name == name);

        // Esqueleto de Mixamo en su postura de reposo (brazos en cruz). No se lee del FBX porque Unity lo importa en la
        // postura del primer fotograma de la animación.
        private static readonly Vector3 HipsRest = new Vector3(0, 1.042749f, 0);
        private const float HipsScale = 1.0474f;   // piernas de la malla / piernas de Mixamo

        /// <summary>Deshace el reposo de cada hueso de Mixamo y lo lleva a la postura de la malla (brazos caídos).</summary>
        private static Dictionary<string, Quaternion> ToBind => new Dictionary<string, Quaternion>
        {
            ["Hips"] = new Quaternion(-0.00646f, 0f, 0f, 0.99998f),
            ["Spine"] = new Quaternion(0.07372f, 0f, 0f, 0.99728f),
            ["Spine1"] = new Quaternion(0.07372f, 0f, 0f, 0.99728f),
            ["Spine2"] = new Quaternion(0.06086f, 0f, 0f, 0.99815f),
            ["Neck"] = new Quaternion(0.06086f, 0f, 0f, 0.99815f),
            ["Head"] = new Quaternion(0.06086f, 0f, 0f, 0.99815f),
            ["LeftShoulder"] = new Quaternion(-0.56211f, 0.41326f, -0.57721f, 0.42436f),
            ["LeftArm"] = new Quaternion(-0.67625f, 0.20660f, -0.67625f, 0.20660f),
            ["LeftForeArm"] = new Quaternion(-0.74505f, 0.11563f, -0.60518f, 0.25550f),
            ["LeftHand"] = new Quaternion(-0.76942f, 0.01066f, -0.61766f, 0.16241f),
            ["LeftUpLeg"] = new Quaternion(0.00018f, -0.01347f, -0.99880f, 0.04712f),
            ["LeftLeg"] = new Quaternion(-0.00152f, 0.04885f, -0.99782f, 0.04428f),
            ["LeftFoot"] = new Quaternion(0f, 0.42910f, 0.90326f, 0f),
            ["LeftToeBase"] = new Quaternion(0f, 0.70708f, 0.70713f, 0f),
            ["RightShoulder"] = new Quaternion(-0.56211f, -0.41326f, 0.57721f, 0.42436f),
            ["RightArm"] = new Quaternion(-0.67625f, -0.20660f, 0.67625f, 0.20660f),
            ["RightForeArm"] = new Quaternion(-0.74505f, -0.11563f, 0.60518f, 0.25550f),
            ["RightHand"] = new Quaternion(-0.76941f, -0.01066f, 0.61767f, 0.16241f),
            ["RightUpLeg"] = new Quaternion(0.00018f, 0.01347f, 0.99880f, 0.04712f),
            ["RightLeg"] = new Quaternion(-0.00151f, -0.04885f, 0.99782f, 0.04428f),
            ["RightFoot"] = new Quaternion(0f, 0.42910f, 0.90326f, 0f),
            ["RightToeBase"] = new Quaternion(0f, 0.70708f, 0.70713f, 0f),
        };

        /// <summary>
        /// Articulaciones medidas sobre la malla del Espectro Óseo (metros; x = derecha de la criatura, z = delante).
        /// Los padres van siempre antes que los hijos. Otra criatura con otra silueta necesitaría las suyas.
        /// </summary>
        private static List<Joint> BuildJoints()
        {
            var list = new List<Joint>();
            var toBind = ToBind;
            void Add(string name, string parent, float x, float y, float z, float ex, float ey, float ez, float radius) =>
                list.Add(new Joint { name = name, parent = parent, pos = new Vector3(x, y, z), end = new Vector3(ex, ey, ez), radius = radius, toBind = toBind[name] });

            Add("Hips", null, 0, 1.10f, -0.01f, 0, 1.20f, -0.02f, 0.15f);
            Add("Spine", "Hips", 0, 1.20f, -0.02f, 0, 1.31f, -0.02f, 0.13f);
            Add("Spine1", "Spine", 0, 1.31f, -0.02f, 0, 1.42f, -0.03f, 0.14f);
            Add("Spine2", "Spine1", 0, 1.42f, -0.03f, 0, 1.58f, -0.06f, 0.16f);
            Add("Neck", "Spine2", 0, 1.60f, -0.05f, 0, 1.69f, -0.01f, 0.065f);
            Add("Head", "Neck", 0, 1.70f, 0, 0, 1.86f, 0.02f, 0.09f);
            foreach (var side in new[] { "Left", "Right" })
            {
                float s = side == "Left" ? -1f : 1f;   // al importar, Unity invierte la X: la izquierda queda en -X
                Add(side + "Shoulder", "Spine2", s * 0.05f, 1.55f, -0.06f, s * 0.19f, 1.53f, -0.06f, 0.09f);
                Add(side + "Arm", side + "Shoulder", s * 0.21f, 1.50f, -0.06f, s * 0.36f, 1.275f, -0.06f, 0.075f);
                Add(side + "ForeArm", side + "Arm", s * 0.365f, 1.27f, -0.06f, s * 0.475f, 1.08f, -0.01f, 0.07f);
                Add(side + "Hand", side + "ForeArm", s * 0.485f, 1.06f, 0, s * 0.54f, 0.82f, 0.06f, 0.07f);
                Add(side + "UpLeg", "Hips", s * 0.115f, 1.03f, -0.01f, s * 0.145f, 0.68f, 0, 0.095f);
                Add(side + "Leg", side + "UpLeg", s * 0.15f, 0.66f, 0, s * 0.195f, 0.13f, -0.05f, 0.075f);
                Add(side + "Foot", side + "Leg", s * 0.20f, 0.10f, -0.055f, s * 0.22f, 0.035f, 0.07f, 0.05f);
                Add(side + "ToeBase", side + "Foot", s * 0.22f, 0.03f, 0.08f, s * 0.235f, 0.02f, 0.17f, 0.05f);
            }
            return list;
        }
    }
}
