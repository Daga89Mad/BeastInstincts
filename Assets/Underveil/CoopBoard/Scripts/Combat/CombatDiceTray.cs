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
    /// mostrando las caras indicadas; Dim() apaga dados (p. ej. espadas anuladas por escudos).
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
        private static readonly Dictionary<DieFace, Material> Mats = new Dictionary<DieFace, Material>();
        private static Material _bodyMat;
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
        }

        public void Hide() => gameObject.SetActive(false);

        /// <summary>Muestra los dados de una acción ya asentados (sin animación).</summary>
        public void Show(CombatAction action, int[] faces)
        {
            gameObject.SetActive(true);
            Ensure(action, faces.Length);
            for (int i = 0; i < _dice.Count; i++)
            {
                _dice[i].localRotation = RestRotation(faces[i]);
                _dice[i].localPosition = Slot(i);
                _dice[i].localScale = Vector3.one;
                Dim(i, false);
            }
        }

        /// <summary>Lanza los dados y los asienta en 'faces'. Llama a onDone al terminar.</summary>
        public void Roll(CombatAction action, int[] faces, Action onDone = null)
        {
            gameObject.SetActive(true);
            StopAllCoroutines();
            Ensure(action, faces.Length);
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

        private void Ensure(CombatAction action, int n)
        {
            var table = CombatDice.FacesFor(action);
            if (_builtTable == table && _dice.Count == n) return;
            StopAllCoroutines();
            foreach (var d in _dice) if (d != null) Destroy(d.gameObject);
            _dice.Clear(); _faces.Clear();
            _builtTable = table;

            for (int i = 0; i < n; i++)
            {
                var die = new GameObject("Die" + i).transform;
                die.SetParent(transform, false);
                die.localPosition = Slot(i);

                var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Strip(body);
                body.transform.SetParent(die, false);
                body.transform.localScale = Vector3.one * dieSize * 0.98f;
                body.GetComponent<Renderer>().sharedMaterial = BodyMat();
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
                    r.sharedMaterial = FaceMat(table[f]);
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    rends[f] = r;
                }
                _dice.Add(die);
                _faces.Add(rends);
            }
        }

        private static void Strip(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }

        private static Shader Unlit => Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");

        private static Material FaceMat(DieFace f)
        {
            if (Mats.TryGetValue(f, out var m) && m != null) return m;
            m = new Material(Unlit) { name = "M_DieFace_" + f };
            var tex = DiceFaceArt.Face(f);
            m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            m.SetColor("_BaseColor", Color.white);
            Mats[f] = m;
            return m;
        }

        private static Material BodyMat()
        {
            if (_bodyMat != null) return _bodyMat;
            _bodyMat = new Material(Unlit) { name = "M_DieBody" };
            _bodyMat.SetColor("_BaseColor", new Color(0.06f, 0.05f, 0.09f));
            return _bodyMat;
        }
    }
}
