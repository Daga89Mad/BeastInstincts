using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
#endif

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Cámara del tablero en vista isométrica inclinada (como un diorama).
    /// Arrastrar = desplazar, pellizco / rueda = zoom. Distingue "toque" de "arrastre"
    /// para que el CoopTurnManager sepa cuándo se ha pulsado una casilla.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class BoardCameraRig : MonoBehaviour
    {
        public DungeonBoard3D board;
        [Range(30, 80)] public float pitch = 55f;
        public float yaw = 0f;
        [Tooltip("Margen extra al encuadrar el tablero completo.")]
        public float fitPadding = 1.08f;
        public float minZoom = 0.35f, maxZoom = 1.15f;
        public float tapMaxPixels = 18f;
        public float smooth = 10f;

        public Camera Cam { get; private set; }

        // Salas de jefe: vista baja y en diagonal, con los combatientes a la izquierda del menú de acciones
        private const float BossPitch = 26f, BossYaw = 12f, BossDistance = 11.2f, BossFov = 50f, BossMaxFov = 70f;
        private const float BossHalfWidth = 0.98f;   // tangente de medio ángulo horizontal que tiene que caber siempre
        private static readonly Vector3 BossFocus = new Vector3(1.7f, 0, 0.9f);   // desde el centro del tablero
        private bool _bossView;

        private Vector3 Home => _bossView ? board.transform.TransformPoint(board.transform.InverseTransformPoint(board.Center) + BossFocus) : board.Center;

        /// <summary>
        /// Distancia a la que colgar de la cámara algo (los dados) colocado para la vista normal, de 38 grados, para que
        /// se vea del mismo tamaño con otro ángulo de visión y no se hunda en el suelo.
        /// </summary>
        public static float HudDistance(Camera cam, float distance) =>
            distance * Mathf.Tan(19f * Mathf.Deg2Rad) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);

        private Vector3 _focus, _focusTarget;
        private float _zoom = 1f, _zoomTarget = 1f;
        private float _fitDistance = 20f;

        private Vector2 _pressPos, _lastPos;
        private bool _pressing, _dragging, _overUI;
        private float _lastPinch;
        private bool _tapThisFrame;
        private Vector2 _tapPos;

        private void Awake() => Cam = GetComponent<Camera>();

        private void OnEnable()
        {
#if ENABLE_INPUT_SYSTEM
            EnhancedTouchSupport.Enable();
#endif
        }

        private bool _init;

        private void Start() => EnsureInit();

        private void EnsureInit()
        {
            if (_init) return;
            _init = true;
            if (Cam == null) Cam = GetComponent<Camera>();
            string scene = gameObject.scene.name;
            _bossView = DungeonWorld.IsBoss(scene) && scene != DungeonWorld.Ambush;
            if (_bossView) { pitch = BossPitch; yaw = BossYaw; }
            _focus = _focusTarget = Home;
            _fitDistance = FitDistance();
            _lastAspect = Cam.aspect;
            Apply(true);
        }

        /// <summary>Distancia para que todo el tablero quepa en pantalla.</summary>
        private float FitDistance()
        {
            if (_bossView)
            {
                float half = Mathf.Max(Mathf.Tan(BossFov * 0.5f * Mathf.Deg2Rad), BossHalfWidth / Cam.aspect);
                Cam.fieldOfView = Mathf.Min(2f * Mathf.Atan(half) * Mathf.Rad2Deg, BossMaxFov);
                return BossDistance;
            }
            var size = board.SizeWorld;
            float vFov = Cam.fieldOfView * Mathf.Deg2Rad;
            float hFov = 2f * Mathf.Atan(Mathf.Tan(vFov / 2f) * Cam.aspect);
            float depthProj = size.y * Mathf.Sin(pitch * Mathf.Deg2Rad) + board.theme.wallHeight;
            float dV = depthProj * 0.5f / Mathf.Tan(vFov / 2f);
            float dH = size.x * 0.5f / Mathf.Tan(hFov / 2f);
            return Mathf.Max(dV, dH) * fitPadding;
        }

        public void FocusOn(Vector3 world, float zoom = -1f)
        {
            EnsureInit();
            _focusTarget = ClampFocus(world);
            if (zoom > 0) _zoomTarget = Mathf.Clamp(zoom, minZoom, maxZoom);
        }

        public void ShowWholeBoard() { EnsureInit(); _focusTarget = Home; _zoomTarget = 1f; }

        /// <summary>True durante un frame cuando el jugador toca (sin arrastrar) fuera de la UI.</summary>
        public bool TryGetTap(out Vector2 screen) { screen = _tapPos; return _tapThisFrame; }

        /// <summary>
        /// Se consulta al empezar cada pulsación. Si devuelve true, la pulsación es para otra cosa
        /// (p. ej. el dado) y la cámara no la usa: ni arrastre ni toque. No mira si hay UI encima.
        /// </summary>
        public System.Func<Vector2, bool> pressInterceptor;

        /// <summary>Píxeles que puede moverse el dedo y que siga contando como toque (crece con la resolución).</summary>
        private float TapSlop => Mathf.Max(tapMaxPixels, Mathf.Min(Screen.width, Screen.height) * 0.025f);

        private void Update()
        {
            _tapThisFrame = false;
            if (Mathf.Abs(_lastAspect - Cam.aspect) > 0.001f) { _fitDistance = FitDistance(); _lastAspect = Cam.aspect; }
            HandleInput();
            Apply(false);
        }
        private float _lastAspect;

        private void HandleInput()
        {
            int touches = 0; Vector2 p0 = default, p1 = default; bool down = false, up = false, held = false;
            float wheel = 0;
#if ENABLE_INPUT_SYSTEM
            touches = Touch.activeTouches.Count;
            if (touches > 0)
            {
                var t = Touch.activeTouches[0];
                p0 = t.screenPosition;
                down = t.phase == UnityEngine.InputSystem.TouchPhase.Began;
                up = t.phase == UnityEngine.InputSystem.TouchPhase.Ended || t.phase == UnityEngine.InputSystem.TouchPhase.Canceled;
                held = !up;
                if (touches > 1) p1 = Touch.activeTouches[1].screenPosition;
            }
            else if (Mouse.current != null)
            {
                p0 = Mouse.current.position.ReadValue();
                down = Mouse.current.leftButton.wasPressedThisFrame;
                up = Mouse.current.leftButton.wasReleasedThisFrame;
                held = Mouse.current.leftButton.isPressed;
                wheel = Mouse.current.scroll.ReadValue().y / 120f;
            }
#else
            touches = Input.touchCount;
            if (touches > 0)
            {
                var t = Input.GetTouch(0);
                p0 = t.position;
                down = t.phase == TouchPhase.Began;
                up = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                held = !up;
                if (touches > 1) p1 = Input.GetTouch(1).position;
            }
            else
            {
                p0 = Input.mousePosition;
                down = Input.GetMouseButtonDown(0); up = Input.GetMouseButtonUp(0); held = Input.GetMouseButton(0);
                wheel = Input.mouseScrollDelta.y;
            }
#endif
            if (wheel != 0) _zoomTarget = Mathf.Clamp(_zoomTarget - wheel * 0.08f, minZoom, maxZoom);

            // Pellizco
            if (touches >= 2)
            {
                float d = Vector2.Distance(p0, p1);
                if (_lastPinch > 0) _zoomTarget = Mathf.Clamp(_zoomTarget * (_lastPinch / Mathf.Max(1f, d)), minZoom, maxZoom);
                _lastPinch = d;
                _dragging = true;   // un pellizco nunca cuenta como toque
                return;
            }
            _lastPinch = 0;

            if (down && pressInterceptor != null && pressInterceptor(p0))
            {
                _pressing = false; _dragging = false;
                return;
            }

            if (down)
            {
                _pressing = true; _dragging = false;
                _pressPos = _lastPos = p0;
                _overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touches > 0 ? 0 : -1);
#if ENABLE_INPUT_SYSTEM
                if (touches > 0 && EventSystem.current != null)
                    _overUI = EventSystem.current.IsPointerOverGameObject(Touch.activeTouches[0].touchId);
#endif
            }

            if (_pressing && held && !_overUI)
            {
                if (!_dragging && Vector2.Distance(p0, _pressPos) > TapSlop) _dragging = true;
                if (_dragging)
                {
                    Vector3 a = GroundPoint(_lastPos), b = GroundPoint(p0);
                    _focusTarget = ClampFocus(_focusTarget + (a - b));
                    _focus = _focusTarget;   // arrastre directo, sin retardo
                }
                _lastPos = p0;
            }

            if (_pressing && up)
            {
                if (!_dragging && !_overUI) { _tapThisFrame = true; _tapPos = p0; }
                _pressing = false;
            }
        }

        private Vector3 GroundPoint(Vector2 screen)
        {
            var ray = Cam.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, board.transform.position);
            return plane.Raycast(ray, out float d) ? ray.GetPoint(Mathf.Min(d, _fitDistance * 2f)) : _focus;   // con tope: cerca del horizonte se iría lejísimos
        }

        private Vector3 ClampFocus(Vector3 f)
        {
            var c = board.Center; var s = board.SizeWorld * 0.5f;
            f.x = Mathf.Clamp(f.x, c.x - s.x, c.x + s.x);
            f.z = Mathf.Clamp(f.z, c.z - s.y, c.z + s.y);
            f.y = c.y;
            return f;
        }

        private void Apply(bool instant)
        {
            float k = instant ? 1f : 1f - Mathf.Exp(-smooth * Time.deltaTime);
            _focus = Vector3.Lerp(_focus, _focusTarget, k);
            _zoom = Mathf.Lerp(_zoom, _zoomTarget, k);
            var rot = Quaternion.Euler(pitch, yaw, 0);
            transform.rotation = rot;
            transform.position = _focus - rot * Vector3.forward * (_fitDistance * _zoom);
        }
    }
}
