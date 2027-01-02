using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Underveil.CharacterCreation;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Ficha del tablero con el personaje de Underveil (gato, shiba, oso, mono…).
    /// Reutiliza CharacterPreview para instanciar modelo + variante de color + equipo
    /// exactamente igual que en la creación de personaje, y lo anima al caminar.
    /// </summary>
    public class BoardCharacter : MonoBehaviour
    {
        [Header("Referencias")]
        public DungeonBoard3D board;
        public CharacterDatabase database;
        [Tooltip("Controller con parámetro float 'Speed' (Idle ↔ Walk). Lo crea el constructor de escena.")]
        public RuntimeAnimatorController controller;
        [Tooltip("Avatars Humanoid de los modelos (para que funcionen las animaciones Mixamo).")]
        public Avatar[] avatars;

        [Header("Aspecto en el tablero")]
        [Tooltip("Escala del personaje sobre el tablero (1 = altura definida en el modelo).")]
        public float scale = 0.95f;
        public Color ringColor = new Color(0.2f, 0.85f, 1f);
        public Vector3 cellOffset;   // separa dos fichas en la misma casilla

        [Header("Movimiento")]
        public float secondsPerStep = 0.34f;
        public float turnSpeed = 720f;

        public Vector2Int Cell { get; private set; }
        public bool IsMoving { get; private set; }
        public string DisplayName { get; private set; }

        private CharacterPreview _preview;
        private Animator _anim;
        private CharacterBars _bars;
        private CharacterAppearance _look;
        private string _fallbackName;
        private float _height = 1.6f;   // del modelo que se ve, en metros
        private Transform _visual;
        private TextMeshPro _label;
        private Coroutine _move;
        private int _toGround;        // fotogramas que faltan por medir
        private const int GroundFrames = 20;
        private FootPlanter _feet;
        private GameObject _feetModel;   // el modelo al que pertenece _feet
        private float _feetWeight = 1f;
        private static readonly int SpeedHash = Animator.StringToHash("Speed");

        private void Awake()
        {
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);
            _visual.localScale = Vector3.one * scale;

            _preview = _visual.gameObject.AddComponent<CharacterPreview>();
            _preview.idleSpinSpeed = 0f;   // en el tablero no gira solo

            BuildRing();
            BuildLabel();
        }

        // ─────────────────────────── Apariencia ───────────────────────────

        public void SetAppearance(CharacterAppearance a, string fallbackName = "Jugador")
        {
            var model = ResolveModel(a);
            if (model == null) { Debug.LogWarning("[CoopBoard] No hay modelos en la CharacterDatabase."); return; }

            _look = a;
            _fallbackName = fallbackName;
            bool evolvedForm = model.isEvolution;
            int variant = 0;
            if (a != null && model.colorVariants != null)
                variant = Mathf.Max(0, model.colorVariants.FindIndex(v => v != null && v.id == a.colorId));

            _preview.ShowModel(model, variant);
            if (a != null && database != null)
                foreach (EquipmentSlot s in Enum.GetValues(typeof(EquipmentSlot)))
                {
                    // La ropa de una forma no sirve para la otra
                    var item = database.FindItem(a.GetItemId(s));
                    _preview.Equip(s, item != null && (item.stage < 0 || item.stage == (evolvedForm ? 1 : 0)) ? item : null);
                }

            DisplayName = a != null && !string.IsNullOrWhiteSpace(a.characterName) ? a.characterName : fallbackName;
            if (_label) _label.text = DisplayName;
            _height = model.targetHeight;
            PlaceLabel();

            SetupAnimator();
        }

        // ─────────────────────────── Combate ───────────────────────────

        /// <summary>Caído en el suelo, sin poder participar hasta que lo rescaten.</summary>
        public bool Fallen { get; private set; }
        public bool Evolved { get; private set; }

        /// <summary>Barra de vida sobre la cabeza. 'energy' y 'mutagen' de 0 a 1 en combate; negativo = sin esa barra.</summary>
        public void SetBars(int hp, int maxHp, float energy = -1f, float mutagen = -1f)
        {
            if (_bars == null)
            {
                _bars = new GameObject("Bars").AddComponent<CharacterBars>();
                _bars.transform.SetParent(transform, false);
                PlaceLabel();
            }
            _bars.SetHp(maxHp > 0 ? (float)hp / maxHp : 0f);
            _bars.SetEnergy(energy);
            _bars.SetMutagen(mutagen);
        }

        /// <summary>Pasa a la forma evolucionada o vuelve a la base. Quien no tiene modelo de evolución crece.</summary>
        public void SetEvolved(bool evolved)
        {
            if (Evolved == evolved) return;
            Evolved = evolved;
            var look = _look != null ? CharacterAppearance.FromJson(_look.ToJson()) : new CharacterAppearance();
            look.evolved = evolved;
            var model = ResolveModel(look);
            if (model != null && model != _preview.CurrentModel) SetAppearance(look, _fallbackName);
            else
            {
                _visual.localScale = Vector3.one * scale * (evolved ? 1.25f : 1f);
                PlaceLabel();
            }
        }

        /// <summary>Tumba al personaje boca arriba o lo pone de pie.</summary>
        public void SetFallen(bool fallen, bool animate = false)
        {
            if (Fallen == fallen) return;
            Fallen = fallen;
            if (_fall != null) StopCoroutine(_fall);
            _fall = null;
            if (_anim != null) _anim.speed = fallen ? 0f : 1f;
            PlaceLabel();
            if (animate && isActiveAndEnabled) _fall = StartCoroutine(FallRoutine());
            else SetLying(fallen ? 1f : 0f);
        }

        private Coroutine _fall;

        private void OnDisable()
        {
            if (_fall == null) return;
            _fall = null;   // Unity para la corrutina: se deja ya en su postura final
            SetLying(Fallen ? 1f : 0f);
        }

        private IEnumerator FallRoutine()
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
            {
                SetLying(Fallen ? t * t : 1f - t);
                yield return null;
            }
            SetLying(Fallen ? 1f : 0f);
            _fall = null;
        }

        private void SetLying(float k)
        {
            _visual.localRotation = Quaternion.Euler(-88f * k, 0f, 0f);
            // Tumbado gira sobre los pies: se adelanta media altura para no salirse de la casilla y se sube el grosor del cuerpo
            _visual.localPosition = new Vector3(0f, 0.22f, _height * scale * 0.5f) * k;
        }

        private void PlaceLabel()
        {
            float top = Fallen ? 0.55f : _height * scale * (_visual.localScale.x / Mathf.Max(0.01f, scale));
            _label.transform.localPosition = Vector3.up * (top + (_bars != null ? 0.55f : 0.35f));
            if (_bars != null) _bars.transform.localPosition = Vector3.up * (top + 0.25f);
        }

        private CharacterModelDefinition ResolveModel(CharacterAppearance a)
        {
            if (database == null) return null;
            CharacterModelDefinition m = a != null ? database.FindModel(a.modelId) : null;
            if (m == null)
                foreach (var f in database.families)
                    if (f != null && f.HasModels) { m = f.models[0]; break; }
            if (m != null && a != null && a.evolved && m.evolution != null) m = m.evolution;
            return m;
        }

        private void SetupAnimator()
        {
            if (_preview.ModelInstance == null) return;
            _anim = Underveil.Coop.HumanoidAvatarUtil.Ensure(_preview.ModelInstance.transform, avatars);
            if (_anim == null) _anim = _preview.ModelInstance.GetComponentInChildren<Animator>();
            if (_anim == null) return;
            _anim.applyRootMotion = false;
            if (_feetModel != _preview.ModelInstance)   // recién creado: aún está en su pose de partida
            {
                _feetModel = _preview.ModelInstance;
                _feet = FootPlanter.Create(_visual, _anim);
            }
            if (controller != null) _anim.runtimeAnimatorController = controller;
            _anim.Rebind();
            _anim.speed = Fallen ? 0f : 1f;
            _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // si no, hasta que se ve por primera vez no mueve los huesos
            _toGround = GroundFrames;
        }

        /// <summary>
        /// CharacterPreview apoya el modelo con su pose de partida, pero la animación Humanoid vuelve a colocar la cadera
        /// y lo deja flotando o hundido. Se mide la malla ya animada y se baja (o sube) hasta el suelo.
        /// </summary>
        private void PutOnGround()
        {
            var model = _preview.ModelInstance;
            if (model == null) return;
            if (_toGround == GroundFrames) _anim.Update(0f);
            float min = float.MaxValue;
            var mesh = new Mesh();
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.enabled || r.sharedMesh == null) continue;
                r.BakeMesh(mesh, true);
                var toWorld = r.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices) min = Mathf.Min(min, toWorld.MultiplyPoint3x4(v).y);
            }
            Destroy(mesh);
            if (min == float.MaxValue) Debug.LogWarning($"[CoopBoard] No se ha podido medir {model.name} para apoyarlo en el suelo.");
            else model.transform.position += Vector3.up * (_visual.position.y - min);
        }

        /// <summary>Pies planos solo en reposo: al andar o en cualquier otra animación los mueve la animación.</summary>
        private void PlantFeet()
        {
            if (_feet == null || _anim == null) return;
            bool idle = !IsMoving && _anim.GetCurrentAnimatorStateInfo(0).IsName("Idle") && !_anim.IsInTransition(0);
            _feetWeight = Mathf.MoveTowards(_feetWeight, idle ? 1f : 0f, Time.deltaTime * 8f);
            _feet.Apply(_feetWeight);
        }

        /// <summary>Apariencia aleatoria (para el compañero simulado de la demo).</summary>
        public static CharacterAppearance RandomAppearance(CharacterDatabase db, string name)
        {
            var all = new List<CharacterModelDefinition>();
            if (db != null)
                foreach (var f in db.families)
                    if (f != null) foreach (var m in f.models) if (m != null && !m.isEvolution && m.prefab != null) all.Add(m);
            if (all.Count == 0) return null;
            var pick = all[UnityEngine.Random.Range(0, all.Count)];
            return new CharacterAppearance { characterName = name, family = pick.family.ToString(), modelId = pick.id };
        }

        // ─────────────────────────── Movimiento ───────────────────────────

        public void Place(Vector2Int cell, Vector2Int? lookAt = null)
        {
            if (_move != null) StopCoroutine(_move);
            IsMoving = false;
            Cell = cell;
            transform.position = Pos(cell);
            if (lookAt.HasValue) Face(Pos(lookAt.Value) - transform.position, true);
            SetSpeed(0);
        }

        public void MoveAlong(List<Vector2Int> path, Action onDone)
        {
            if (_move != null) StopCoroutine(_move);
            _move = StartCoroutine(MoveRoutine(path, onDone));
        }

        /// <summary>Camino más corto hasta la casilla (para reproducir el movimiento del compañero).</summary>
        public void MoveTo(Vector2Int target, Action onDone = null)
        {
            if (target == Cell) { onDone?.Invoke(); return; }
            var prev = board.layout.Reachable(Cell, 999, false);
            var path = DungeonLayout.BuildPath(prev, Cell, target);
            if (path.Count == 0 || path[path.Count - 1] != target) { Place(target); onDone?.Invoke(); return; }
            MoveAlong(path, onDone);
        }

        private IEnumerator MoveRoutine(List<Vector2Int> path, Action onDone)
        {
            IsMoving = true;
            SetSpeed(1f);
            foreach (var step in path)
            {
                Vector3 a = transform.position, b = Pos(step);
                float t = 0;
                while (t < 1f)
                {
                    t += Time.deltaTime / secondsPerStep;
                    transform.position = Vector3.Lerp(a, b, t);
                    Face(b - a, false);
                    if (_anim == null) // sin animación: pequeño salto de ficha
                        _visual.localPosition = Vector3.up * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * 0.25f;
                    yield return null;
                }
                transform.position = b;
                Cell = step;
            }
            _visual.localPosition = Vector3.zero;
            SetSpeed(0);
            IsMoving = false;
            _move = null;
            onDone?.Invoke();
        }

        private void Face(Vector3 dir, bool instant)
        {
            dir.y = 0;
            if (dir.sqrMagnitude < 0.0001f) return;
            var target = Quaternion.LookRotation(dir);
            transform.rotation = instant ? target : Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
        }

        private void SetSpeed(float s)
        {
            if (_anim != null && _anim.runtimeAnimatorController != null) _anim.SetFloat(SpeedHash, s);
        }

        private Vector3 Pos(Vector2Int c) => board.CellToWorld(c) + cellOffset;

        // ─────────────────────────── Extras visuales ───────────────────────────

        private void BuildRing()
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Ring";
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(transform, false);
            q.transform.localPosition = Vector3.up * 0.04f;
            q.transform.localRotation = Quaternion.Euler(90, 0, 0);
            q.transform.localScale = Vector3.one * 1.3f;
            q.GetComponent<Renderer>().sharedMaterial = DungeonMaterials.Decal(RingTexture(), ringColor * 2.5f);
            q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void BuildLabel()
        {
            var go = new GameObject("Name");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * 1.6f;
            _label = go.AddComponent<TextMeshPro>();
            _label.fontSize = 3.2f;
            _label.alignment = TextAlignmentOptions.Center;
            _label.color = ringColor;
            _label.outlineWidth = 0.2f;
            _label.outlineColor = new Color32(0, 0, 0, 200);
            _label.rectTransform.sizeDelta = new Vector2(6, 1);
        }

        private void LateUpdate()
        {
            // Aquí la animación ya ha movido los huesos. Se mide al aparecer y otra vez poco después, ya en reposo.
            if (_toGround > 0 && !IsMoving && !Fallen)
            {
                if (_toGround == GroundFrames || _toGround == 1) PutOnGround();
                _toGround--;
            }
            PlantFeet();
            var cam = Camera.main;
            if (_label != null && cam != null) _label.transform.rotation = cam.transform.rotation;   // siempre mirando a cámara
        }

        private static Texture2D _ringTex;
        private static Texture2D RingTexture()
        {
            if (_ringTex != null) return _ringTex;
            const int s = 128;
            _ringTex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float r = Vector2.Distance(new Vector2(x, y), new Vector2(s / 2f, s / 2f)) / (s / 2f);
                    float v = Mathf.Clamp01(1f - Mathf.Abs(r - 0.8f) * 9f) + Mathf.Clamp01(0.8f - r) * 0.25f;
                    _ringTex.SetPixel(x, y, new Color(v, v, v, v));
                }
            _ringTex.Apply(true);
            return _ringTex;
        }
    }
}
