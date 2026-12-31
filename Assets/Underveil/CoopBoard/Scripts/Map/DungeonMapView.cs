using System.Collections.Generic;
using BeastInstincts.Auth;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Botón «MAPA» (arriba a la derecha) y ventana con todas las plantas. Lo crea DungeonMap en cada sala.
    /// Se dibujan las salas descubiertas por cualquiera de los dos jugadores; las que están detrás de una
    /// puerta que nadie ha cruzado salen como «?», y el resto no aparece.
    /// </summary>
    public class DungeonMapView : MonoBehaviour
    {
        private const float PitchX = 176f, PitchY = 138f, BoxW = 156f, BoxH = 116f;
        private const float CellW = 830f, CellH = 340f, HeaderW = 170f;

        private static readonly Color Glass = new Color(0.04f, 0.03f, 0.09f, 0.97f);
        private static readonly Color Cyan = new Color(0.2f, 0.85f, 1f);
        private static readonly Color Purple = new Color(0.75f, 0.25f, 1f);
        private static readonly Color Trap = new Color(1f, 0.45f, 0.15f);
        private static readonly Color Pink = new Color(1f, 0.4f, 0.85f);
        private static readonly Color Dim = new Color(1f, 1f, 1f, 0.55f);

        private static readonly Dictionary<string, string> RoomNames = new Dictionary<string, string>
        {
            [DungeonWorld.Main] = "Sala inicial",
            [DungeonWorld.Rect] = "Sala alargada",
            [DungeonWorld.UpperRect] = "Sala de las brasas",
            [DungeonWorld.Lower] = "Ascensor",
            [DungeonWorld.Stairs] = "Ascensor",
            [DungeonWorld.Floor1] = "Ascensor",
            [DungeonWorld.Floor4] = "Ascensor",
            [DungeonWorld.Floor4Hall] = "Antesala",
            [DungeonWorld.Floor4Vault] = "Cámara helada",
        };

        private string _here;
        private GameObject _window;
        private readonly RectTransform[] _columns = new RectTransform[DungeonPlanner.Floors];
        private TMP_Text _count, _keys;
        private BoardCameraRig _rig;

        private void Awake()
        {
            _here = DungeonMap.RoomOf(gameObject.scene.name);
            _rig = FindAnyObjectByType<BoardCameraRig>();
            Build();
            DungeonMap.OnChanged += Refresh;
        }

        private void OnDestroy() => DungeonMap.OnChanged -= Refresh;

        // ───────────── Construcción ─────────────

        private void Build()
        {
            var canvas = NewCanvas(transform, "MapCanvas", out var safe);
            var open = UiKit.CardButton(safe, "MapButton", "Mapa", "Llaves", Cyan, Open, out _, out _keys);
            UiKit.Offsets((RectTransform)open.transform, Vector2.one, Vector2.one, new Vector2(-270, -118), new Vector2(-24, -16));

            // Ventana: fondo oscuro a pantalla completa (tapa los toques) y panel
            var dim = UiKit.Panel(canvas, "MapWindow", new Color(0, 0, 0, 0.75f));
            UiKit.Offsets(dim, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _window = dim.gameObject;

            var panel = UiKit.Panel(dim, "Panel", Glass);
            var mid = new Vector2(0.5f, 0.5f);
            UiKit.Offsets(panel, mid, mid, new Vector2(-870, -440), new Vector2(870, 440));
            UiKit.RoundImg(panel, UiKit.Round);

            var title = UiKit.Label(panel, "Title", "MAPA DE LA MAZMORRA", 44, TextAlignmentOptions.Left, Color.white, FontStyles.Bold);
            UiKit.Offsets(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(44, -104), new Vector2(900, -28));
            _count = UiKit.Label(panel, "Count", "", 28, TextAlignmentOptions.Right, Dim);
            UiKit.Offsets(_count.rectTransform, Vector2.one, Vector2.one, new Vector2(-800, -104), new Vector2(-310, -28));
            var close = UiKit.CardButton(panel, "Close", "Cerrar", null, Purple, Close, out _, out _);
            UiKit.Offsets((RectTransform)close.transform, Vector2.one, Vector2.one, new Vector2(-280, -108), new Vector2(-28, -24));

            for (int i = 0; i < _columns.Length; i++)
            {
                // Rejilla de 2 columnas: plantas 1 y 2 arriba, 3 y 4 abajo
                float x = i % 2 == 0 ? -840 : 10, y = i / 2 == 0 ? -20 : -372;
                var col = UiKit.Panel(panel, "Floor" + (i + 1), new Color(1, 1, 1, 0.04f));
                UiKit.Offsets(col, mid, mid, new Vector2(x, y), new Vector2(x + CellW, y + CellH));
                UiKit.RoundImg(col, UiKit.Round);
                _columns[i] = col;
            }

            var help = UiKit.Label(panel, "Help", "Las salas se descubren cuando tú o tu compañero cruzáis su puerta. Buscad las llaves en los cofres para subir a la planta " + DungeonPlanner.FinalFloor + ".", 24, TextAlignmentOptions.Center, Dim);
            UiKit.Offsets(help.rectTransform, Vector2.zero, new Vector2(1, 0), new Vector2(40, 14), new Vector2(-40, 62));

            _window.SetActive(false);
            Refresh();
        }

        /// <summary>Lienzo a pantalla completa por encima del tablero y del combate. 'safe' es su zona sin notch.</summary>
        internal static Transform NewCanvas(Transform parent, string name, out RectTransform safe)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            safe = Node(go.transform, "Safe");
            UiKit.Offsets(safe, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            safe.gameObject.AddComponent<SafeArea>();
            return go.transform;
        }

        private static RectTransform Node(Transform parent, string name)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }

        private void Open()
        {
            _window.SetActive(true);
            transform.Find("MapCanvas").GetComponent<Canvas>().sortingOrder = 60;   // sobre el botón de la bolsa
            // El dado no mira si hay interfaz encima: sin la cámara no se puede lanzar a través del mapa
            if (_rig != null) _rig.enabled = false;
            Refresh();
        }

        private void Close()
        {
            _window.SetActive(false);
            transform.Find("MapCanvas").GetComponent<Canvas>().sortingOrder = 50;
            if (_rig != null) _rig.enabled = true;
        }

        // ───────────── Dibujo ─────────────

        private void Refresh()
        {
            if (_window == null) return;
            string keys = $"Llaves {DungeonMap.Keys} de {DungeonMap.KeysNeeded}";
            _keys.text = keys;
            if (!_window.activeSelf) return;
            var plan = DungeonMap.Plan;
            _count.text = $"{keys}   ·   Salas {DungeonMap.Discovered.Count} de {plan.rooms.Count}";

            for (int i = 0; i < _columns.Length; i++)
            {
                var col = _columns[i];
                for (int k = col.childCount - 1; k >= 0; k--) Destroy(col.GetChild(k).gameObject);
                DrawFloor(plan, i + 1, col);
            }
        }

        private void DrawFloor(DungeonPlan plan, int floor, RectTransform col)
        {
            var header = UiKit.Label(col, "Header", "PLANTA " + floor, 32, TextAlignmentOptions.Center, Cyan, FontStyles.Bold);
            UiKit.Offsets(header.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -64), new Vector2(HeaderW, -12));

            // Salas visibles: las descubiertas y, como «?», las que hay detrás de sus puertas
            var visible = plan.rooms.FindAll(r => r.floor == floor && IsVisible(plan, r));
            if (visible.Count == 0)
            {
                var none = UiKit.Label(col, "Unknown", "Sin explorar", 30, TextAlignmentOptions.Center, Dim);
                UiKit.Offsets(none.rectTransform, Vector2.zero, Vector2.one, new Vector2(HeaderW, 0), Vector2.zero);
                return;
            }

            // Se centra lo que se ve: así la posición no da pistas de lo que falta
            Vector2 min = visible[0].pos, max = visible[0].pos;
            foreach (var r in visible) { min = Vector2.Min(min, r.pos); max = Vector2.Max(max, r.pos); }
            var center = (min + max) * 0.5f;
            Vector2 At(PlacedRoom r) => Vector2.Scale(r.pos - center, new Vector2(PitchX, PitchY));

            // El dibujo se encoge si la planta no cabe en su hueco
            var content = Node(col, "Rooms");
            Box(content, new Vector2(HeaderW * 0.5f, 0), Vector2.zero);
            var size = Vector2.Scale(max - min, new Vector2(PitchX, PitchY)) + new Vector2(BoxW, BoxH);
            content.localScale = Vector3.one * Mathf.Min(1f, (CellW - HeaderW - 30f) / size.x, (CellH - 24f) / size.y);

            // Pasillos primero, para que queden detrás de las salas
            foreach (var r in visible)
            {
                if (!DungeonMap.IsDiscovered(r.scene)) continue;
                foreach (var target in r.links.Values)
                {
                    var other = plan.Find(target);
                    if (DungeonMap.IsDiscovered(target) && string.CompareOrdinal(r.scene, target) > 0) continue;   // ya dibujado
                    Vector2 a = At(r), b = At(other);
                    bool horizontal = Mathf.Abs(a.x - b.x) > Mathf.Abs(a.y - b.y);
                    var bar = UiKit.Panel(content, "Corridor", new Color(Purple.r, Purple.g, Purple.b, 0.8f));
                    Box(bar, (a + b) * 0.5f, horizontal ? new Vector2(PitchX, 22) : new Vector2(22, PitchY));
                }
            }
            foreach (var r in visible) DrawRoom(r, content, At(r));
        }

        private static bool IsVisible(DungeonPlan plan, PlacedRoom room)
        {
            if (DungeonMap.IsDiscovered(room.scene)) return true;
            foreach (var neighbour in room.links.Values)
                if (DungeonMap.IsDiscovered(neighbour)) return true;
            return false;
        }

        private void DrawRoom(PlacedRoom room, RectTransform col, Vector2 at)
        {
            bool known = DungeonMap.IsDiscovered(room.scene);
            bool here = room.scene == _here, partner = room.scene == DungeonMap.PartnerRoom;
            Color accent = Purple;
            string text = "?";
            if (known)
            {
                if (DungeonWorld.TryBoss(room.scene, out var boss)) { accent = boss.color; text = boss.name; }
                else
                {
                    if (room.central) accent = Cyan;
                    var chests = DungeonMap.Plan.chests.FindAll(c => c.scene == room.scene);
                    int open = chests.FindAll(c => DungeonMap.IsChestOpen(c.id)).Count;
                    string title = room.trap != TrapKind.None ? RoomTrap.NameOf(room.trap) : RoomNames[room.scene];
                    if (room.trap != TrapKind.None) accent = Trap;
                    text = $"{title}\n<size=75%>Cofres {open} de {chests.Count}</size>";
                }
            }

            var frame = UiKit.Panel(col, room.scene, known ? accent : new Color(1, 1, 1, 0.25f));
            Box(frame, at, new Vector2(BoxW, BoxH));
            UiKit.RoundImg(frame, UiKit.Pill);
            var fill = UiKit.Panel(frame, "Fill", known ? new Color(accent.r * 0.25f + 0.04f, accent.g * 0.25f + 0.03f, accent.b * 0.25f + 0.06f, 1f)
                                                        : new Color(0.08f, 0.07f, 0.12f, 1f));
            float border = here ? 6f : 3f;
            UiKit.Offsets(fill, Vector2.zero, Vector2.one, new Vector2(border, border), new Vector2(-border, -border));
            UiKit.RoundImg(fill, UiKit.Pill);

            bool tags = known && (here || partner);
            var name = UiKit.Label(frame, "Name", text, known ? 24 : 48, TextAlignmentOptions.Center, known ? Color.white : Dim, FontStyles.Bold);
            name.textWrappingMode = TextWrappingModes.Normal;
            name.enableAutoSizing = known; name.fontSizeMin = 13; name.fontSizeMax = 24;
            UiKit.Offsets(name.rectTransform, Vector2.zero, Vector2.one, new Vector2(8, tags ? 34 : 6), new Vector2(-8, -6));
            if (!tags) return;

            if (here) Tag(frame, "TÚ", Cyan, partner ? 0f : 0.15f, partner ? 0.36f : 0.85f);
            if (partner) Tag(frame, "COMPAÑERO", Pink, here ? 0.38f : 0.05f, here ? 1f : 0.95f);
        }

        private static void Tag(RectTransform frame, string text, Color color, float from, float to)
        {
            var tag = UiKit.Panel(frame, "Tag", color);
            UiKit.Offsets(tag, new Vector2(from, 0), new Vector2(to, 0), new Vector2(8, 8), new Vector2(-8, 36));
            UiKit.RoundImg(tag, UiKit.Pill, 2f);
            var label = UiKit.Label(tag, "Text", text, 17, TextAlignmentOptions.Center, new Color(0.05f, 0.03f, 0.1f), FontStyles.Bold);
            label.enableAutoSizing = true; label.fontSizeMin = 11; label.fontSizeMax = 17;
            UiKit.Offsets(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(4, 0), new Vector2(-4, 0));
        }

        private static void Box(RectTransform rt, Vector2 center, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = center;
        }
    }
}
