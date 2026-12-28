using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Botón «BOLSA» (debajo del botón del mapa) y ventana con lo que lleva este jugador. Solo sale en el tablero:
    /// en las salas de jefe los objetos se usan desde el menú de combate.
    /// </summary>
    public class LootBagView : MonoBehaviour
    {
        private const float CardW = 840f, CardH = 96f;

        private static readonly Color Gold = new Color(1f, 0.75f, 0.3f);
        private static readonly Color Green = new Color(0.35f, 1f, 0.55f);
        private static readonly Color Purple = new Color(0.75f, 0.25f, 1f);
        private static readonly Color Cyan = new Color(0.2f, 0.85f, 1f);
        private static readonly Color Dim = new Color(1f, 1f, 1f, 0.6f);

        private GameObject _window;
        private RectTransform _panel, _list;
        private TMP_Text _count, _message;
        private BoardCameraRig _rig;

        private void Awake()
        {
            _rig = FindAnyObjectByType<BoardCameraRig>();
            Build();
            LootBag.OnChanged += Refresh;
        }

        private void OnDestroy() => LootBag.OnChanged -= Refresh;

        private void Build()
        {
            var canvas = DungeonMapView.NewCanvas(transform, "BagCanvas", out var safe);
            var open = UiKit.CardButton(safe, "BagButton", "Bolsa", "Vacía", Gold, Open, out _, out _count);
            UiKit.Offsets((RectTransform)open.transform, Vector2.one, Vector2.one, new Vector2(-270, -230), new Vector2(-24, -128));

            var dim = UiKit.Panel(canvas, "BagWindow", new Color(0, 0, 0, 0.75f));
            UiKit.Offsets(dim, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _window = dim.gameObject;
            var mid = new Vector2(0.5f, 0.5f);
            _panel = UiKit.Panel(dim, "Panel", new Color(0.04f, 0.03f, 0.09f, 0.97f));
            UiKit.Offsets(_panel, mid, mid, new Vector2(-870, -440), new Vector2(870, 440));
            UiKit.RoundImg(_panel, UiKit.Round);

            var title = UiKit.Label(_panel, "Title", "TU BOLSA", 44, TextAlignmentOptions.Left, Color.white, FontStyles.Bold);
            UiKit.Offsets(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(44, -104), new Vector2(420, -28));
            _message = UiKit.Label(_panel, "Message", "", 26, TextAlignmentOptions.Right, Gold);
            UiKit.Offsets(_message.rectTransform, Vector2.one, Vector2.one, new Vector2(-1300, -104), new Vector2(-310, -28));
            var close = UiKit.CardButton(_panel, "Close", "Cerrar", null, Purple, Close, out _, out _);
            UiKit.Offsets((RectTransform)close.transform, Vector2.one, Vector2.one, new Vector2(-280, -108), new Vector2(-28, -24));

            _window.SetActive(false);
            Refresh();
        }

        private void Open()
        {
            _window.SetActive(true);
            transform.Find("BagCanvas").GetComponent<Canvas>().sortingOrder = 60;   // sobre el botón del mapa
            _message.text = "";
            if (_rig != null) _rig.enabled = false;   // igual que el mapa: que no se lance el dado a través
            Refresh();
        }

        private void Close()
        {
            _window.SetActive(false);
            transform.Find("BagCanvas").GetComponent<Canvas>().sortingOrder = 50;
            if (_rig != null) _rig.enabled = true;
        }

        private void Refresh()
        {
            int total = LootBag.Items.Values.Sum();
            _count.text = total == 0 ? "Vacía" : total == 1 ? "1 objeto" : $"{total} objetos";
            if (!_window.activeSelf) return;

            if (_list != null) Destroy(_list.gameObject);
            _list = new GameObject("List", typeof(RectTransform)).GetComponent<RectTransform>();
            _list.SetParent(_panel, false);
            UiKit.Offsets(_list, Vector2.zero, Vector2.one, new Vector2(20, 20), new Vector2(-20, -126));

            if (total == 0)
            {
                var none = UiKit.Label(_list, "Empty", "Todavía no llevas nada. Busca cofres por la mazmorra.", 30, TextAlignmentOptions.Center, Dim);
                UiKit.Offsets(none.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                return;
            }

            // Como mucho hay 13 cofres sin llave en una partida: caben en dos columnas de 7
            int i = 0;
            foreach (var item in ChestLoot.Items)
            {
                int n = LootBag.Count(item.id);
                if (n > 0) Card(item, n, i++);
            }
        }

        private void Card(ChestItem item, int count, int index)
        {
            var color = item.kind == LootKind.Consumable ? Green : item.kind == LootKind.Gear ? Cyan : Gold;
            var card = UiKit.Panel(_list, item.id, new Color(color.r * 0.16f + 0.05f, color.g * 0.16f + 0.04f, color.b * 0.16f + 0.08f, 1f));
            float x = index % 2 * (CardW + 20), y = -(index / 2) * (CardH + 8);
            var top = new Vector2(0, 1);
            UiKit.Offsets(card, top, top, new Vector2(x, y - CardH), new Vector2(x + CardW, y));
            UiKit.RoundImg(card, UiKit.Pill);

            bool usable = item.effect == LootEffect.RevealFloor;
            float right = usable ? -200 : -20;
            var name = UiKit.Label(card, "Name", $"{item.name}{(count > 1 ? $"  x{count}" : "")}", 28, TextAlignmentOptions.Left, color, FontStyles.Bold);
            UiKit.Offsets(name.rectTransform, new Vector2(0, 0.5f), Vector2.one, new Vector2(24, 0), new Vector2(right, -6));
            string note = item.kind == LootKind.Gear ? "Se guarda en tu inventario. "
                        : item.kind == LootKind.Relic ? $"Vale {item.value}. Se guarda en tu inventario. " : "";
            var desc = UiKit.Label(card, "Description", note + item.description, 21, TextAlignmentOptions.Left, Dim);
            desc.enableAutoSizing = true; desc.fontSizeMin = 14; desc.fontSizeMax = 21;
            UiKit.Offsets(desc.rectTransform, Vector2.zero, new Vector2(1, 0.5f), new Vector2(24, 8), new Vector2(right, 0));

            if (!usable) return;
            var use = UiKit.CardButton(card, "Use", "Usar", null, Green, () => UseRadar(item), out _, out _);
            UiKit.Offsets((RectTransform)use.transform, new Vector2(1, 0), Vector2.one, new Vector2(-190, 10), new Vector2(-10, -10));
        }

        private void UseRadar(ChestItem item)
        {
            var room = DungeonMap.Plan.Find(gameObject.scene.name);
            if (room == null) return;
            if (DungeonMap.IsFloorDiscovered(room.floor)) { _message.text = "Ya conocéis todas las salas de esta planta."; return; }
            if (!LootBag.Use(item.id)) return;
            DungeonMap.RevealFloor(room.floor);
            _message.text = $"El radar descubre las salas de la planta {room.floor}.";
        }
    }
}
