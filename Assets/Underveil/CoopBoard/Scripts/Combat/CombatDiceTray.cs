using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Underveil.CoopBoard.Combat
{
    /// <summary>
    /// Fila de dados 3D de combate/huida colgada de la cámara (en una posición fija de la pantalla).
    /// Cada dado tiene 6 caras con iconos (DiceFaceArt). Roll() los hace girar y botar y los asienta
    /// mostrando las caras indicadas. Los de magia y habilidad tienen su propio aspecto (DiceStyleArt), con un halo y
    /// chispas alrededor. Dim() apaga dados (p. ej. espadas anuladas por escudos).
    /// </summary>
    public class CombatDiceTray : MonoBehaviour
    {
        public Camera cam;
        [Tooltip("Centro de la fila en la pantalla (0..1).")]
        public Vector2 viewport = new Vector2(0.4f, 0.2f);
        public float distance = 6f;
        public float dieSize = 0.42f;
        public float spacing = 0.58f;
        public float rollDuration = 1.0f;
        public Vector3 restTilt = new Vector3(-18f, 0f, 0f);

        public bool IsRolling { get; private set; }

        private static readonly Vector3[] FaceNormal =
        { Vector3.up, Vector3.forward, Vector3.right, Vector3.left, Vector3.back, Vector3.down };

        private readonly List<Transform> _dice = new List<Transform>();
        private readonly List<Renderer[]> _faces = new List<Renderer[]>();
        private DieFace[] _builtTable;
        private DieStyle _style;
        private static readonly Dictionary<(DieFace, DieStyle), Material> Mats = new Dictionary<(DieFace, DieStyle), Material>();
        private static readonly Dictionary<DieStyle, Material> BodyMats = new Dictionary<DieStyle, Material>();

        /// <summary>Halo y chispas de un dado de magia o habilidad. Cuelgan de la bandeja para no girar con él.</summary>
        private class Aura
        {
            public Transform root;
            public SpriteRenderer halo;
            public SpriteRenderer[] sparks;
            public bool dim;
        }
        private const int SparksPerDie = 4;
        private readonly List<Aura> _auras = new List<Aura>();
        private static Sprite _haloSprite, _sparkSprite;
        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            if (cam == null) cam = Camera.main;
            _mpb = new MaterialPropertyBlock();
            Hide();
        }

        private void LateUpdate()
        {
            var p = cam.ViewportToWorldPoint(new Vector3(viewport.x, viewport.y, BoardCameraRig.HudDistance(cam, distance)));
            transform.SetPositionAndRotation(p, cam.transform.rotation);
            for (int i = 0; i < _auras.Count; i++) AnimateAura(i);
        }

        /// <summary>El halo late; las chispas de la magia giran alrededor del dado y las de la habilidad suben como brasas.</summary>
        private void AnimateAura(int i)
        {
            var a = _auras[i];
            var color = DiceStyleArt.Glow(_style);
            float time = Time.time + i * 1.7f, power = a.dim ? 0.15f : 1f;
            a.root.localPosition = _dice[i].localPosition;
            color.a = (0.5f + Mathf.Sin(time * 3f) * 0.12f) * power;
            a.halo.color = color;
            a.halo.transform.localScale = Vector3.one * dieSize * (2.3f + Mathf.Sin(time * 3f) * 0.12f);

            for (int s = 0; s < a.sparks.Length; s++)
            {
                float phase = (float)s / a.sparks.Length, k;
                Vector3 pos;
                if (_style == DieStyle.Magic)
                {
                    float ang = (time * 0.22f + phase) * Mathf.PI * 2f;
                    pos = new Vector3(Mathf.Cos(ang) * 0.95f, Mathf.Sin(ang) * 0.8f, -0.75f);
                    k = 0.6f + Mathf.Sin(time * 5f + s * 2f) * 0.4f;
                }
                else
                {
                    float up = Mathf.Repeat(time * 0.55f + phase, 1f);
                    pos = new Vector3(Mathf.Sin(s * 2.4f + i) * 0.75f + Mathf.Sin(time * 2f + s) * 0.06f, up * 1.7f - 0.75f, -0.75f);
                    k = Mathf.Sin(up * Mathf.PI);
                }
                var t = a.sparks[s].transform;
                t.localPosition = pos * dieSize;
                t.localScale = Vector3.one * dieSize * 0.2f * k;
                var c = Color.Lerp(DiceStyleArt.Glow(_style), Color.white, 0.45f);
                c.a = k * power;
                a.sparks[s].color = c;
            }
        }

        public void Hide() => gameObject.SetActive(false);

        /// <summary>Muestra los dados de una acción ya asentados (sin animación).</summary>
        public void Show(CombatAction action, int[] faces, RaceSkill skill = null)
        {
            gameObject.SetActive(true);
            Ensure(action, faces.Length, skill);
            for (int i = 0; i < _dice.Count; i++)
            {
                _dice[i].localRotation = RestRotation(faces[i]);
                _dice[i].localPosition = Slot(i);
                _dice[i].localScale = Vector3.one;
                Dim(i, false);
            }
        }

        /// <summary>Lanza los dados y los asienta en 'faces'. Llama a onDone al terminar.</summary>
        public void Roll(CombatAction action, int[] faces, Action onDone = null, RaceSkill skill = null)
        {
            gameObject.SetActive(true);
            StopAllCoroutines();
            Ensure(action, faces.Length, skill);
            for (int i = 0; i < _dice.Count; i++) Dim(i, false);
            StartCoroutine(RollRoutine(faces, onDone));
        }

        /// <summary>Apaga (gris) o enciende un dado.</summary>
        public void Dim(int index, bool dim)
        {
            if (index < 0 || index >= _faces.Count) return;
            foreach (var r in _faces[index])
            {
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor("_BaseColor", dim ? new Color(0.25f, 0.25f, 0.3f) : Color.white);
                r.SetPropertyBlock(_mpb);
            }
            _dice[index].localScale = Vector3.one * (dim ? 0.85f : 1f);
            if (index < _auras.Count) _auras[index].dim = dim;
        }

        /// <summary>Pequeño salto de un dado para señalarlo.</summary>
        public void Pop(int index)
        {
            if (index >= 0 && index < _dice.Count && gameObject.activeInHierarchy) StartCoroutine(PopRoutine(_dice[index]));
        }

        private IEnumerator PopRoutine(Transform d)
        {
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.25f)
            {
                d.localScale = Vector3.one * (1f + Mathf.Sin(t * Mathf.PI) * 0.3f);
                yield return null;
            }
            d.localScale = Vector3.one;
        }

        private IEnumerator RollRoutine(int[] faces, Action onDone)
        {
            IsRolling = true;
            var axes = new Vector3[_dice.Count];
            var spins = new float[_dice.Count];
            for (int i = 0; i < _dice.Count; i++)
            {
                axes[i] = UnityEngine.Random.onUnitSphere;
                spins[i] = UnityEngine.Random.Range(900f, 1400f);
            }

            float t = 0;
            while (t < rollDuration)
            {
                t += Time.deltaTime;
                float k = t / rollDuration;
                for (int i = 0; i < _dice.Count; i++)
                {
                    _dice[i].Rotate(axes[i], spins[i] * (1f - k) * (1f - k) * Time.deltaTime, Space.Self);
                    float bounce = Mathf.Abs(Mathf.Sin((k + i * 0.13f) * Mathf.PI * 3f)) * (1f - k) * dieSize * 1.2f;
                    _dice[i].localPosition = Slot(i) + Vector3.up * bounce;
                }
                yield return null;
            }

            var from = new Quaternion[_dice.Count];
            for (int i = 0; i < _dice.Count; i++) from[i] = _dice[i].localRotation;
            for (float s = 0; s < 1f; s += Time.deltaTime / 0.25f)
            {
                for (int i = 0; i < _dice.Count; i++)
                {
                    _dice[i].localRotation = Quaternion.Slerp(from[i], RestRotation(faces[i]), Mathf.SmoothStep(0, 1, s));
                    _dice[i].localPosition = Vector3.Lerp(_dice[i].localPosition, Slot(i), s);
                }
                yield return null;
            }
            for (int i = 0; i < _dice.Count; i++)
            {
                _dice[i].localRotation = RestRotation(faces[i]);
                _dice[i].localPosition = Slot(i);
            }
            IsRolling = false;
            onDone?.Invoke();
        }

        private Quaternion RestRotation(int face) =>
            Quaternion.Euler(restTilt) * Quaternion.FromToRotation(FaceNormal[Mathf.Clamp(face, 0, 5)], Vector3.back);

        private Vector3 Slot(int i) => new Vector3((i - (_dice.Count - 1) * 0.5f) * spacing, 0, 0);

        // ───────────── Construcción ─────────────

        private void Ensure(CombatAction action, int n, RaceSkill skill)
        {
            var table = skill != null ? CombatDice.FacesFor(skill) : CombatDice.FacesFor(action);
            var style = DiceStyleArt.StyleOf(action);
            if (_builtTable == table && _style == style && _dice.Count == n) return;
            StopAllCoroutines();
            foreach (var d in _dice) if (d != null) Destroy(d.gameObject);
            foreach (var a in _auras) if (a.root != null) Destroy(a.root.gameObject);
            _dice.Clear(); _faces.Clear(); _auras.Clear();
            _builtTable = table;
            _style = style;

            for (int i = 0; i < n; i++)
            {
                var die = new GameObject("Die" + i).transform;
                die.SetParent(transform, false);
                die.localPosition = Slot(i);

                var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Strip(body);
                body.transform.SetParent(die, false);
                body.transform.localScale = Vector3.one * dieSize * 0.98f;
                body.GetComponent<Renderer>().sharedMaterial = BodyMat(style);
                body.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

                var rends = new Renderer[6];
                for (int f = 0; f < 6; f++)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Strip(q);
                    q.name = "Face" + f;
                    q.transform.SetParent(die, false);
                    q.transform.localPosition = FaceNormal[f] * (dieSize * 0.5f + 0.002f);
                    q.transform.localRotation = Quaternion.LookRotation(-FaceNormal[f], Mathf.Abs(FaceNormal[f].y) > 0.5f ? Vector3.forward : Vector3.up);
                    q.transform.localScale = Vector3.one * dieSize;
                    var r = q.GetComponent<Renderer>();
                    r.sharedMaterial = FaceMat(table[f], style);
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    rends[f] = r;
                }
                _dice.Add(die);
                _faces.Add(rends);
                if (style != DieStyle.Normal) _auras.Add(BuildAura(i));
            }
        }

        private Aura BuildAura(int i)
        {
            if (_haloSprite == null) _haloSprite = DiceFaceArt.HaloSprite();
            if (_sparkSprite == null) _sparkSprite = DiceFaceArt.SparkSprite(Color.white);
            var a = new Aura { root = new GameObject("Aura" + i).transform, sparks = new SpriteRenderer[SparksPerDie] };
            a.root.SetParent(transform, false);
            SpriteRenderer Light(string name, Sprite sprite, float z)
            {
                var r = new GameObject(name).AddComponent<SpriteRenderer>();
                r.transform.SetParent(a.root, false);
                r.transform.localPosition = Vector3.forward * z;
                r.sprite = sprite;
                return r;
            }
            a.halo = Light("Halo", _haloSprite, dieSize);   // detrás del dado
            for (int s = 0; s < SparksPerDie; s++) a.sparks[s] = Light("Spark" + s, _sparkSprite, 0f);
            return a;
        }

        private static void Strip(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }

        private static Shader Unlit => Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");

        private static Material FaceMat(DieFace f, DieStyle style)
        {
            if (Mats.TryGetValue((f, style), out var m) && m != null) return m;
            m = new Material(Unlit) { name = $"M_DieFace_{f}_{style}" };
            var tex = DiceFaceArt.Face(f, style);
            m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            m.SetColor("_BaseColor", Color.white);
            Mats[(f, style)] = m;
            return m;
        }

        private static Material BodyMat(DieStyle style)
        {
            if (BodyMats.TryGetValue(style, out var m) && m != null) return m;
            m = new Material(Unlit) { name = "M_DieBody_" + style };
            m.SetColor("_BaseColor", style == DieStyle.Normal ? new Color(0.06f, 0.05f, 0.09f) : DiceStyleArt.Body(style));
            BodyMats[style] = m;
            return m;
        }
    }
}
