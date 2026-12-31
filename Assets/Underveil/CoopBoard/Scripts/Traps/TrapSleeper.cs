using System.Collections;
using TMPro;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// La criatura dormida de una sala trampa: tumbada en la casilla 'N', con la barra de ruido encima. Es el mismo modelo
    /// que pasea por la mazmorra (DungeonCatalog). Wake la pone en pie, ataca y se vuelve a tumbar.
    /// </summary>
    public class TrapSleeper : MonoBehaviour
    {
        private const float BarWidth = 1.9f, BarHeight = 0.2f;
        // Tumbada boca arriba: la cabeza queda hacia un lado, y el cuerpo, centrado en la casilla
        private static readonly Quaternion Lying = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(-90f, 0f, 0f);

        private RoomTrap _trap;
        private Transform _root, _body, _bar, _fill;
        private CreatureRig _rig;
        private TextMeshPro _label;
        private Material _back, _front;
        private Vector3 _lyingAt;
        private int _round = 1;
        private float _level;
        private bool _awake;

        public Vector3 Position => _root.position;

        public void Init(DungeonBoard3D board, RoomTrap trap)
        {
            _trap = trap;
            _root = new GameObject("TrapSleeper").transform;
            _root.SetParent(transform, false);
            _root.position = board.CellToWorld(board.layout.FindFirst('N', board.layout.FindFirst('J', Vector2Int.one)));

            _body = new GameObject("Body").transform;
            _body.SetParent(_root, false);
            var enemy = DungeonCatalog.Current.wanderer;
            float height = enemy != null ? enemy.height : 0f;
            _lyingAt = Lying * Vector3.down * (height * 0.5f) + Vector3.up * 0.28f;   // 0,28: medio grosor del cuerpo
            _body.localPosition = _lyingAt;
            _body.localRotation = Lying;
            if (enemy != null) _rig = CreatureRig.Create(_body, enemy.folder, enemy.animations, height);

            _bar = new GameObject("Noise").transform;
            _bar.SetParent(_root, false);
            _bar.localPosition = new Vector3(0f, 1.7f, 0f);
            _back = DungeonMaterials.Decal(null, new Color(0.12f, 0.13f, 0.16f));
            _front = DungeonMaterials.Decal(null, Color.green);
            Quad("Back", _back).localScale = new Vector3(BarWidth, BarHeight, 1f);
            _fill = Quad("Fill", _front);

            _label = new GameObject("Label").AddComponent<TextMeshPro>();
            _label.transform.SetParent(_bar, false);
            _label.transform.localPosition = new Vector3(0f, 0.38f, 0f);
            _label.rectTransform.sizeDelta = new Vector2(4f, 0.6f);
            _label.fontSize = 3.6f;
            _label.fontStyle = FontStyles.Bold;
            _label.alignment = TextAlignmentOptions.Center;
        }

        private Transform Quad(string name, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_bar, false);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        /// <summary>Ronda de la que se enseña la barra.</summary>
        public void Show(int round) => _round = round;

        private void LateUpdate()
        {
            if (_root == null) return;
            var cam = Camera.main;
            if (cam != null) _bar.rotation = cam.transform.rotation;
            float target = _awake ? 1f : _trap.NoiseLevel(_round);
            _level = Mathf.MoveTowards(_level, target, Time.deltaTime * 0.8f);
            var color = _level < 0.5f ? Color.Lerp(new Color(0.3f, 1f, 0.45f), new Color(1f, 0.8f, 0.2f), _level * 2f)
                                      : Color.Lerp(new Color(1f, 0.8f, 0.2f), new Color(1f, 0.2f, 0.2f), _level * 2f - 1f);
            _front.SetColor("_BaseColor", color);
            _fill.localScale = new Vector3(Mathf.Max(0.001f, BarWidth * _level), BarHeight * 0.8f, 1f);
            _fill.localPosition = new Vector3(-BarWidth * (1f - _level) * 0.5f, 0f, -0.01f);
            _label.color = color;
            _label.text = _awake ? "¡DESPIERTA!" : $"Zzz  Ruido {Mathf.RoundToInt(target * 100f)} %";
        }

        /// <summary>Se levanta, ataca y se vuelve a tumbar.</summary>
        public void Wake() { if (!_awake) StartCoroutine(WakeRoutine()); }

        private IEnumerator WakeRoutine()
        {
            _awake = true;
            var standing = Quaternion.Euler(0f, 180f, 0f);   // de cara a la cámara
            yield return Turn(_lyingAt, Lying, Vector3.zero, standing, 0.45f);
            if (_rig != null) _rig.Attack();
            yield return new WaitForSeconds(_rig != null ? Mathf.Min(_rig.AttackLength, 2f) : 1f);
            yield return Turn(Vector3.zero, standing, _lyingAt, Lying, 0.8f);
            _awake = false;
        }

        private IEnumerator Turn(Vector3 from, Quaternion fromTurn, Vector3 to, Quaternion toTurn, float seconds)
        {
            for (float t = 0f; t < 1f;)
            {
                t += Time.deltaTime / seconds;
                float k = Mathf.SmoothStep(0f, 1f, t);
                _body.localPosition = Vector3.Lerp(from, to, k);
                _body.localRotation = Quaternion.Slerp(fromTurn, toTurn, k);
                yield return null;
            }
        }

        private void OnDestroy()
        {
            if (_back != null) Destroy(_back);
            if (_front != null) Destroy(_front);
        }
    }
}
