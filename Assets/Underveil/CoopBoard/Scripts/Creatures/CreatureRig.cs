using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Modelo animado de una criatura o de un jefe, a partir de los archivos de Resources/{carpeta}:
    ///   Modelo.fbx   malla sin esqueleto (Meshy), de pie y con los brazos caídos
    ///   {último nombre de la carpeta}.mat
    /// y de los de la carpeta de animaciones, que pueden compartir varios modelos:
    ///   Reposo.fbx   animación de Mixamo (solo esqueleto)
    ///   Ataque.fbx   animación de Mixamo (solo esqueleto)
    ///
    /// Como la malla no trae huesos, se le pone aquí un esqueleto con las articulaciones de CreatureBody y se reparte
    /// cada vértice entre los huesos más cercanos. Un esqueleto de Mixamo invisible reproduce la animación y sus
    /// giros se pasan al de la malla en LateUpdate. Al andar, las piernas se mueven por código (no hay animación de andar).
    /// </summary>
    public class CreatureRig : MonoBehaviour
    {
        private static readonly Dictionary<string, (Mesh mesh, Material mat)> Shared = new Dictionary<string, (Mesh mesh, Material mat)>();

        private CreatureBody _body;
        private Transform[] _bones, _source;
        private Quaternion[] _delta, _toBind;   // _toBind: del reposo de Mixamo a la postura de la malla
        private Transform _sourceRoot;
        private int[] _parent;
        private float _hipsScale;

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

        /// <summary>Tiñe el modelo sin tocar su material.</summary>
        public void Tint(Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            GetComponent<SkinnedMeshRenderer>().SetPropertyBlock(block);
        }

        // ───────────── Creación ─────────────

        /// <summary>Crea la criatura como hija de 'parent', con los pies en su origen y mirando a +Z. null si faltan los archivos.</summary>
        public static CreatureRig Create(Transform parent, string folder, string animations, float height)
        {
            var body = CreatureBody.For(folder);
            var model = Resources.Load<GameObject>(folder + "/Modelo");
            var idle = Resources.Load<GameObject>(animations + "/Reposo");
            var idleClip = Clip(animations + "/Reposo");
            var attackClip = Clip(animations + "/Ataque");
            var missing = new List<string>();
            if (body == null) missing.Add($"las articulaciones de '{folder}' en CreatureBody");
            if (model == null) missing.Add($"el modelo Resources/{folder}/Modelo");
            if (idle == null) missing.Add($"el esqueleto de Resources/{animations}/Reposo");
            if (idleClip == null) missing.Add($"la animación de Resources/{animations}/Reposo");
            if (attackClip == null) missing.Add($"la animación de Resources/{animations}/Ataque");
            if (missing.Count > 0)
            {
                Debug.LogError("[Criaturas] No se ha podido cargar " + string.Join(", ", missing) + ".");
                return null;
            }

            var go = new GameObject("Creature");
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * (height / body.height);
            var rig = go.AddComponent<CreatureRig>();
            rig._body = body;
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

            var joints = _body.joints;
            int n = joints.Count;
            _source = new Transform[n];
            _bones = new Transform[n];
            _delta = new Quaternion[n];
            _toBind = new Quaternion[n];
            _parent = new int[n];
            for (int i = 0; i < n; i++)
            {
                _parent[i] = _body.Index(joints[i].parent);
                if (joints[i].sway > 0f) continue;   // no está en la animación
                if (!byName.TryGetValue(joints[i].name, out _source[i]))
                {
                    Debug.LogError($"[Criaturas] La animación de {folder} no tiene el hueso {joints[i].name}.");
                    return false;
                }
                _toBind[i] = MixamoRest.ToBind(joints[i]);
            }

            for (int i = 0; i < n; i++)
            {
                _bones[i] = new GameObject(joints[i].name).transform;
                _bones[i].SetParent(transform, false);
                _bones[i].localPosition = joints[i].pos;
            }

            _hipsScale = (joints[_body.Index("LeftUpLeg")].pos.y - joints[_body.Index("LeftFoot")].pos.y) / MixamoRest.LegLength;

            if (!Shared.TryGetValue(folder, out var look) || look.mesh == null)
            {
                look = (Skin(model, _body), Resources.Load<Material>(folder + "/" + folder.Substring(folder.LastIndexOf('/') + 1)));
                if (look.mesh == null) return false;
                Shared[folder] = look;
            }
            var smr = gameObject.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = look.mesh;
            smr.sharedMaterial = look.mat;
            smr.bones = _bones;
            smr.rootBone = transform;
            smr.quality = SkinQuality.Bone4;   // en móvil la calidad general usa 2 huesos por vértice
            smr.localBounds = new Bounds(new Vector3(0, 1f, 0), Vector3.one * 5f);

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
            var joints = _body.joints;
            int n = _bones.Length;
            for (int i = 0; i < n; i++)
            {
                if (joints[i].sway > 0f) _delta[i] = _delta[_parent[i]] * Sway(joints[i].sway, i);
                else _delta[i] = SourceRot(_source[i]) * _toBind[i];
                if (_walk > 0f && joints[i].sway == 0f) _delta[i] = Quaternion.Slerp(_delta[i], WalkPose(joints[i].name), _walk);
                _bones[i].localRotation = _delta[i];
            }
            var hips = joints[0].pos + (SourcePos(_source[0]) - MixamoRest.Hips) * _hipsScale;
            _bones[0].localPosition = Vector3.Lerp(hips, joints[0].pos, _walk);
            for (int i = 1; i < n; i++)
            {
                int p = _parent[i];
                _bones[i].localPosition = _bones[p].localPosition + _delta[p] * (joints[i].pos - joints[p].pos);
            }

            // Al andar, el pie más bajo siempre toca el suelo
            if (_walk <= 0f) return;
            int l = _body.Index("LeftFoot"), r = _body.Index("RightFoot");
            float gap = Mathf.Min(_bones[l].localPosition.y, _bones[r].localPosition.y) - joints[l].pos.y;
            for (int i = 0; i < n; i++) _bones[i].localPosition += Vector3.down * (gap * _walk);
        }

        /// <summary>Ondeo de un tentáculo. Cada tramo va con otro ritmo, y al atacar se agitan más.</summary>
        private Quaternion Sway(float degrees, int bone)
        {
            float t = Time.time * 1.6f + bone * 1.3f;
            degrees *= 1f + _attackWeight;
            return Quaternion.Euler(Mathf.Sin(t) * degrees, Mathf.Sin(t * 0.7f + 1f) * degrees, Mathf.Cos(t * 0.9f) * degrees);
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
        private static Mesh Skin(GameObject model, CreatureBody body)
        {
            var filter = model.GetComponentInChildren<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable)
            {
                Debug.LogError($"[Criaturas] {model.name} no tiene malla o no se puede leer (activa Read/Write en su importación).");
                return null;
            }
            var mesh = Instantiate(filter.sharedMesh);
            mesh.name = model.name + " con huesos";

            // Malla → espacio de las articulaciones: metros, pies en y = 0 y cuerpo centrado en x = 0, z = 0
            var toRoot = filter.transform.localToWorldMatrix;   // el prefab está en el origen: incluye su giro y su escala
            var vertices = mesh.vertices;
            float min = float.MaxValue, max = float.MinValue;
            foreach (var v in vertices)
            {
                float y = toRoot.MultiplyPoint3x4(v).y;
                min = Mathf.Min(min, y);
                max = Mathf.Max(max, y);
            }
            float k = body.height / (max - min);
            toRoot = Matrix4x4.TRS(Vector3.down * (min * k) - body.center, Quaternion.identity, Vector3.one * k) * toRoot;

            var weights = new BoneWeight[vertices.Length];
            for (int i = 0; i < vertices.Length; i++) weights[i] = WeightsAt(body, toRoot.MultiplyPoint3x4(vertices[i]));
            mesh.boneWeights = weights;

            var bind = new Matrix4x4[body.joints.Count];
            for (int i = 0; i < bind.Length; i++) bind[i] = Matrix4x4.Translate(-body.joints[i].pos) * toRoot;
            mesh.bindposes = bind;
            return mesh;
        }

        private static BoneWeight WeightsAt(CreatureBody body, Vector3 v)
        {
            foreach (var part in body.rigid)
                if (Distance(v, part.a, part.b) <= part.radius)
                    return new BoneWeight { boneIndex0 = body.Index(part.bone), weight0 = 1f };

            var idx = new int[4];
            var w = new float[4];
            for (int i = 0; i < body.joints.Count; i++)
            {
                var j = body.joints[i];
                float d = Distance(v, j.pos, j.end) / j.radius;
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

        /// <summary>Distancia de un punto a un segmento.</summary>
        private static float Distance(Vector3 v, Vector3 a, Vector3 b)
        {
            var axis = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(v - a, axis) / axis.sqrMagnitude);
            return (v - (a + axis * t)).magnitude;
        }
    }
}
