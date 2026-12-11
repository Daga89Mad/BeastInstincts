using System.Collections.Generic;
using UnityEngine;

namespace Underveil.CharacterCreation
{
    /// <summary>
    /// Instancia el modelo seleccionado sobre el pedestal, lo normaliza en altura,
    /// aplica la variante de color y coloca el equipamiento en sus anclajes.
    /// </summary>
    public class CharacterPreview : MonoBehaviour
    {
        [Header("Rotación")]
        public float idleSpinSpeed = 12f;
        public float dragSensitivity = 0.35f;
        public float spinResumeDelay = 2.5f;

        private Transform _turntable;
        private GameObject _modelInstance;
        private CharacterModelDefinition _model;
        private Bounds _localBounds;
        private readonly Dictionary<EquipmentSlot, Transform> _anchors = new Dictionary<EquipmentSlot, Transform>();
        private readonly Dictionary<EquipmentSlot, GameObject> _equipped = new Dictionary<EquipmentSlot, GameObject>();
        private readonly Dictionary<EquipmentSlot, GameObject> _toggled = new Dictionary<EquipmentSlot, GameObject>();
        private readonly Dictionary<string, EquipmentPiece> _pieces = new Dictionary<string, EquipmentPiece>();
        private readonly List<Renderer> _baseBody = new List<Renderer>();
        private float _lastDragTime = -100f;
        private Quaternion _baseRotation = Quaternion.identity;
        private Vector3 _baseScale = Vector3.one;

        public CharacterModelDefinition CurrentModel => _model;

        /// <summary>Instancia del modelo (con su esqueleto) que se está mostrando.</summary>
        public GameObject ModelInstance => _modelInstance;

        /// <summary>Altura visible del personaje (para encuadrar la cámara).</summary>
        public float CurrentHeight => _model != null ? _model.targetHeight : 1.6f;

        /// <summary>Radio horizontal aproximado del personaje.</summary>
        public float CurrentRadius => _model != null
            ? Mathf.Max(_localBounds.extents.x, _localBounds.extents.z, 0.3f)
            : 0.6f;

        private void Awake()
        {
            EnsureTurntable();
        }

        private void EnsureTurntable()
        {
            if (_turntable != null) return;
            var t = transform.Find("Turntable");
            if (t == null)
            {
                t = new GameObject("Turntable").transform;
                t.SetParent(transform, false);
            }
            _turntable = t;
        }

        private void Update()
        {
            if (_turntable == null) return;
            if (idleSpinSpeed != 0f && Time.time - _lastDragTime > spinResumeDelay)
                _turntable.Rotate(0f, idleSpinSpeed * Time.deltaTime, 0f, Space.Self);
        }

        /// <summary>Llamado por el arrastre en pantalla.</summary>
        public void RotateBy(float deltaPixels)
        {
            EnsureTurntable();
            _lastDragTime = Time.time;
            _turntable.Rotate(0f, -deltaPixels * dragSensitivity, 0f, Space.Self);
        }

        public void ResetRotation()
        {
            EnsureTurntable();
            _turntable.localRotation = Quaternion.identity;
        }

        public void Clear()
        {
            foreach (var kv in _equipped)
                if (kv.Value != null) Destroy(kv.Value);
            _equipped.Clear();
            foreach (var kv in _anchors)
                if (kv.Value != null) Destroy(kv.Value.gameObject);
            _anchors.Clear();
            _toggled.Clear();
            _pieces.Clear();
            _baseBody.Clear();
            if (_modelInstance != null) Destroy(_modelInstance);
            _modelInstance = null;
            _model = null;
        }

        public void ShowModel(CharacterModelDefinition model, int variantIndex)
        {
            EnsureTurntable();
            if (model == _model && _modelInstance != null)
            {
                ApplyVariant(variantIndex);
                return;
            }

            Clear();
            if (model == null || model.prefab == null) return;

            _model = model;
            _modelInstance = Instantiate(model.prefab, _turntable, false);
            _modelInstance.name = model.displayName;
            // IMPORTANTE: se conserva la rotación/escala propia del FBX (los de Meshy traen
            // -90º en X y escala 100 en el nodo raíz). Si se sobrescribe, el modelo sale tumbado.
            _baseRotation = model.prefab.transform.localRotation;
            _baseScale = model.prefab.transform.localScale;
            _modelInstance.transform.localPosition = Vector3.zero;
            _modelInstance.transform.localRotation = Quaternion.Euler(0f, model.yawOffset, 0f) * _baseRotation;
            _modelInstance.transform.localScale = _baseScale;

            // Evitamos que animators o colliders del FBX interfieran en el preview.
            foreach (var col in _modelInstance.GetComponentsInChildren<Collider>()) Destroy(col);

            // Prendas incorporadas: se registran y se ocultan antes de medir el cuerpo.
            foreach (var piece in _modelInstance.GetComponentsInChildren<EquipmentPiece>(true))
            {
                if (!string.IsNullOrEmpty(piece.pieceId)) _pieces[piece.pieceId] = piece;
                piece.gameObject.SetActive(false);
            }

            foreach (var r in _modelInstance.GetComponentsInChildren<Renderer>(true))
                if (r.GetComponentInParent<EquipmentPiece>(true) == null) _baseBody.Add(r);

            FitToHeight();
            ApplyVariant(variantIndex);
            BuildAnchors();
        }

        private void FitToHeight()
        {
            var b = ComputeLocalBounds();
            if (b.size.y <= 0.0001f) return;
            float scale = _model.targetHeight / b.size.y;
            _modelInstance.transform.localScale = _baseScale * scale;

            b = ComputeLocalBounds();
            // Apoya el modelo en el suelo y lo centra en X/Z.
            var offset = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            _modelInstance.transform.localPosition += offset;
            _localBounds = ComputeLocalBounds();
        }

        /// <summary>Caja envolvente de los renderers, en el espacio local del turntable.</summary>
        private Bounds ComputeLocalBounds() => ComputeLocalBounds(_modelInstance);

        private Bounds ComputeLocalBounds(GameObject target)
        {
            var renderers = target.GetComponentsInChildren<Renderer>();
            bool has = false;
            var result = new Bounds(Vector3.zero, Vector3.zero);
            var saved = _turntable.rotation;
            _turntable.rotation = Quaternion.identity;
            foreach (var r in renderers)
            {
                var wb = r.bounds;
                var c = _turntable.InverseTransformPoint(wb.center);
                var lb = new Bounds(c, wb.size);
                if (!has) { result = lb; has = true; }
                else result.Encapsulate(lb);
            }
            _turntable.rotation = saved;
            return result;
        }

        public void ApplyVariant(int variantIndex)
        {
            if (_modelInstance == null || _model == null) return;
            var variant = _model.GetVariant(variantIndex);
            if (variant == null || variant.material == null) return;

            foreach (var r in _modelInstance.GetComponentsInChildren<Renderer>(true))
                if (r.GetComponentInParent<EquipmentPiece>(true) == null) AssignMaterial(r, variant.material);
        }

        /// <summary>Oculta el cuerpo base si hay equipado un atuendo completo.</summary>
        private void RefreshBaseBodyVisibility()
        {
            bool hide = false;
            foreach (var kv in _toggled)
                if (kv.Value != null && kv.Value.TryGetComponent<EquipmentPiece>(out var p) && p.hideBaseBody) hide = true;
            foreach (var r in _baseBody) if (r != null) r.enabled = !hide;
        }

        /// <summary>
        /// Asigna el material a todos los submeshes. Cubre FBX exportados sin materiales,
        /// cuyo renderer puede venir con la lista de materiales vacía.
        /// </summary>
        private static void AssignMaterial(Renderer r, Material mat)
        {
            int count = 1;
            if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null) count = smr.sharedMesh.subMeshCount;
            else if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null) count = mf.sharedMesh.subMeshCount;
            count = Mathf.Max(1, Mathf.Max(count, r.sharedMaterials.Length));
            var mats = new Material[count];
            for (int i = 0; i < count; i++) mats[i] = mat;
            r.sharedMaterials = mats;
        }

        private void BuildAnchors()
        {
            foreach (EquipmentSlot slot in System.Enum.GetValues(typeof(EquipmentSlot)))
            {
                var def = _model.GetAnchor(slot);
                var go = new GameObject("Anchor_" + slot);
                go.transform.SetParent(_turntable, false);
                var n = def != null ? def.normalizedPosition : new Vector3(0.5f, 0.5f, 0.5f);
                go.transform.localPosition = _localBounds.min + Vector3.Scale(_localBounds.size, n);
                go.transform.localRotation = Quaternion.Euler(def != null ? def.localEuler : Vector3.zero);
                float s = (def != null ? def.scale : 1f) * _model.targetHeight;
                go.transform.localScale = Vector3.one * s;
                _anchors[slot] = go.transform;
            }
        }

        public void Equip(EquipmentSlot slot, EquipmentItem item)
        {
            if (_equipped.TryGetValue(slot, out var old) && old != null) Destroy(old);
            _equipped.Remove(slot);
            if (_toggled.TryGetValue(slot, out var shown) && shown != null) shown.SetActive(false);
            _toggled.Remove(slot);
            RefreshBaseBodyVisibility();

            if (item == null || _model == null) return;

            if (item.fitMode == EquipmentItem.FitMode.ToggleChild)
            {
                if (!_pieces.TryGetValue(item.childName ?? "", out var piece))
                {
                    Debug.LogWarning($"[CharacterCreation] {_model.displayName} no tiene la prenda '{item.childName}' en su prefab.");
                    return;
                }
                piece.gameObject.SetActive(true);
                if (item.materialOverride != null)
                    foreach (var r in piece.GetComponentsInChildren<Renderer>(true)) AssignMaterial(r, item.materialOverride);
                _toggled[slot] = piece.gameObject;
                RefreshBaseBodyVisibility();
                return;
            }

            if (item.prefab == null) return;

            GameObject root;
            switch (item.fitMode)
            {
                case EquipmentItem.FitMode.SkinnedToSkeleton: root = SpawnSkinned(item); break;
                case EquipmentItem.FitMode.FitToBodyRegion: root = SpawnFittedToBody(item); break;
                default: root = SpawnAtAnchor(slot, item); break;
            }
            if (root == null) return;

            if (item.fitMode != EquipmentItem.FitMode.SkinnedToSkeleton) ApplyFitOverride(root, item);
            foreach (var col in root.GetComponentsInChildren<Collider>()) Destroy(col);
            if (item.materialOverride != null)
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>())
                    AssignMaterial(r, item.materialOverride);
            }
            _equipped[slot] = root;
        }

        /// <summary>
        /// Instancia la prenda riggeada y enlaza sus huesos, por nombre, al esqueleto del personaje.
        /// Así la prenda sigue exactamente al cuerpo (y a futuras animaciones).
        /// </summary>
        private GameObject SpawnSkinned(EquipmentItem item)
        {
            var prefab = item.GetSkinnedPrefab(_model);
            if (prefab == null)
            {
                Debug.LogWarning($"[CharacterCreation] '{item.displayName}' no tiene versión riggeada para {_model.displayName}.");
                return null;
            }

            var inst = Instantiate(prefab, _modelInstance.transform.parent, false);
            inst.name = item.displayName;
            inst.transform.localPosition = _modelInstance.transform.localPosition;
            inst.transform.localRotation = _modelInstance.transform.localRotation;
            inst.transform.localScale = _modelInstance.transform.localScale;

            var bones = new Dictionary<string, Transform>();
            foreach (var t in _modelInstance.GetComponentsInChildren<Transform>(true))
                if (!bones.ContainsKey(t.name)) bones[t.name] = t;

            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var src = smr.bones;
                var dst = new Transform[src.Length];
                for (int i = 0; i < src.Length; i++)
                    dst[i] = src[i] != null && bones.TryGetValue(src[i].name, out var b) ? b : src[i];
                smr.bones = dst;
                if (smr.rootBone != null && bones.TryGetValue(smr.rootBone.name, out var rb)) smr.rootBone = rb;
                smr.updateWhenOffscreen = true;
            }
            return inst;
        }

        /// <summary>Aplica el ajuste fino guardado en el modelo para esta prenda.</summary>
        private void ApplyFitOverride(GameObject root, EquipmentItem item)
        {
            var fit = _model.GetFit(item);
            if (fit == null) return;
            var t = root.transform;
            // Escala y gira alrededor del centro visual de la prenda para que no "salte".
            var before = ComputeLocalBounds(root).center;
            t.localScale = Vector3.Scale(t.localScale, fit.scale);
            t.localRotation = Quaternion.Euler(fit.euler) * t.localRotation;
            var after = ComputeLocalBounds(root).center;
            Vector3 correction = before - after;
            if (t.parent == _turntable) t.localPosition += correction;
            else t.position += _turntable.TransformVector(correction);
            Vector3 off = fit.offset * _model.targetHeight;
            if (t.parent == _turntable) t.localPosition += off;
            else t.position += _turntable.TransformVector(off);
        }

        private GameObject SpawnAtAnchor(EquipmentSlot slot, EquipmentItem item)
        {
            if (!_anchors.TryGetValue(slot, out var anchor) || anchor == null) return null;
            var inst = Instantiate(item.prefab, anchor, false);
            inst.name = item.displayName;
            inst.transform.localPosition = item.positionOffset;
            inst.transform.localRotation = Quaternion.Euler(item.rotationOffset) * item.prefab.transform.localRotation;
            inst.transform.localScale = item.prefab.transform.localScale * item.scaleMultiplier;
            return inst;
        }

        /// <summary>
        /// Instancia la prenda dentro de un contenedor alineado con el personaje y lo escala
        /// (no uniforme) para que envuelva la zona del torso definida en el modelo.
        /// El contenedor es necesario porque los FBX de Meshy traen -90º en X en su raíz.
        /// </summary>
        private GameObject SpawnFittedToBody(EquipmentItem item)
        {
            var wrapper = new GameObject(item.displayName);
            wrapper.transform.SetParent(_turntable, false);

            var inst = Instantiate(item.prefab, wrapper.transform, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.Euler(item.rotationOffset) * item.prefab.transform.localRotation;
            inst.transform.localScale = item.prefab.transform.localScale;

            var itemBounds = ComputeLocalBounds(inst);
            if (itemBounds.size.x < 1e-4f || itemBounds.size.y < 1e-4f || itemBounds.size.z < 1e-4f) return wrapper;

            // Zona del cuerpo del personaje (franja de brazos, sin cola).
            Vector3 bMin = _localBounds.min + Vector3.Scale(_localBounds.size, _model.bodyRegionMin);
            Vector3 bMax = _localBounds.min + Vector3.Scale(_localBounds.size, _model.bodyRegionMax);
            // Zona de referencia de la prenda (franja de mangas).
            Vector3 rMin = itemBounds.min + Vector3.Scale(itemBounds.size, item.fitReferenceMin);
            Vector3 rMax = itemBounds.min + Vector3.Scale(itemBounds.size, item.fitReferenceMax);
            Vector3 bodySize = bMax - bMin, refSize = rMax - rMin;

            // Escala proporcional por envergadura; el fondo se ajusta aparte para no atravesar el torso.
            float s = bodySize.x * item.fitPadding.x / Mathf.Max(1e-4f, refSize.x) * item.scaleMultiplier;
            float sz = bodySize.z * item.fitPadding.z / Mathf.Max(1e-4f, refSize.z) * item.scaleMultiplier;
            sz = Mathf.Clamp(sz, s * 0.6f, s * 1.8f);
            wrapper.transform.localScale = new Vector3(s, s * item.fitPadding.y, sz);

            // Alinea el centro de la franja de mangas con el de la franja de brazos.
            itemBounds = ComputeLocalBounds(inst);
            rMin = itemBounds.min + Vector3.Scale(itemBounds.size, item.fitReferenceMin);
            rMax = itemBounds.min + Vector3.Scale(itemBounds.size, item.fitReferenceMax);
            Vector3 targetCenter = (bMin + bMax) * 0.5f + item.positionOffset * _model.targetHeight;
            wrapper.transform.localPosition += targetCenter - (rMin + rMax) * 0.5f;
            return wrapper;
        }

        /// <summary>Vuelve a colocar todo el equipo (útil tras tocar la zona del cuerpo en el inspector).</summary>
        [ContextMenu("Recolocar equipamiento")]
        public void RefitEquipment()
        {
            var ctrl = FindAnyObjectByType<CharacterCreationController>();
            if (ctrl == null) return;
            foreach (EquipmentSlot s in System.Enum.GetValues(typeof(EquipmentSlot)))
                Equip(s, ctrl.GetEquipped(s));
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            foreach (var kv in _anchors)
                if (kv.Value != null) Gizmos.DrawWireSphere(kv.Value.position, 0.05f);
        }
    }
}
