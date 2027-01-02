using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underveil.CoopBoard.Combat
{
    /// <summary>
    /// Interfaz del combate contra el jefe (se crea por código al arrancar):
    ///  · Menú moderno a la derecha: Evolucionar (con la energía llena), Atacar, Defender, Magia y
    ///    Habilidad (si queda mutágeno), Objeto, Rescatar (si hay algún caído) y Huir.
    ///  · Barra de vida del jefe arriba, banner central de acciones y tarjetas de vida, mutágeno y energía de los jugadores.
    ///  · Números de daño flotantes sobre los personajes y el jefe.
    /// </summary>
    public class BossBattleUI : MonoBehaviour
    {
        public Color neonA = new Color(0.75f, 0.25f, 1f);
        public Color neonB = new Color(0.2f, 0.85f, 1f);
        public Color danger = new Color(1f, 0.2f, 0.3f);

        public event Action<CombatAction> OnActionChosen;
        /// <summary>Se ha elegido un objeto de la lista (índice en ChestLoot.Items).</summary>
        public event Action<int> OnItemChosen;

        /// <summary>Se ha elegido una habilidad de la lista (índice en RaceSkills.All).</summary>
        public event Action<int> OnSkillChosen;

        private Canvas _canvas;
        private RectTransform _root, _menu, _cards;
        private CanvasGroup _menuGroup;
        private RectTransform _bossFill;
        private TMP_Text _bossLabel, _banner, _status, _round, _playerTrayLabel, _bossTrayLabel;
        private readonly Dictionary<string, (RectTransform fill, RectTransform mutagen, RectTransform energy, TMP_Text label, Image frame)> _cardsById =
            new Dictionary<string, (RectTransform, RectTransform, RectTransform, TMP_Text, Image)>();
        private Camera _cam;
        private Coroutine _bannerCo;

        private static readonly Color Glass = new Color(0.05f, 0.03f, 0.1f, 0.86f);

        public void Build(Camera cam)
        {
            _cam = cam;
            var go = new GameObject("BossBattleCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            var sc = go.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 0.5f;
            _root = (RectTransform)go.transform;

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }

            // Ronda + estado (arriba a la izquierda)
            _round = Label(_root, "Round", "RONDA 1", 40, TextAlignmentOptions.TopLeft, neonB, FontStyles.Bold);
            Place(_round.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -30), new Vector2(400, 60));
            _status = Label(_root, "Status", "", 30, TextAlignmentOptions.TopLeft, new Color(1, 1, 1, 0.85f));
            _status.textWrappingMode = TextWrappingModes.Normal;
            Place(_status.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -85), new Vector2(760, 90));

            // Vida del jefe (arriba en el centro)
            var bar = Panel(_root, "BossBar", Glass);
            Place(bar, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-420, -30), new Vector2(840, 64));
            bar.gameObject.AddComponent<Outline>().effectColor = danger;
            _bossFill = Panel(bar, "Fill", danger);
            Stretch(_bossFill, new Vector2(6, 6), new Vector2(-6, -6));
            _bossLabel = Label(bar, "Label", "JEFE", 30, TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
            Stretch(_bossLabel.rectTransform, Vector2.zero, Vector2.zero);

            // Banner central
            _banner = Label(_root, "Banner", "", 64, TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
            Place(_banner.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-700, 120), new Vector2(1400, 110));
            _banner.textWrappingMode = TextWrappingModes.Normal;
            _banner.enableAutoSizing = true; _banner.fontSizeMin = 36; _banner.fontSizeMax = 64;
            _banner.outlineWidth = 0.2f;
            _banner.outlineColor = new Color(0, 0, 0, 0.9f);
            _banner.alpha = 0;

            // Etiquetas de las bandejas de dados
            _playerTrayLabel = Label(_root, "PlayerDiceLabel", "", 30, TextAlignmentOptions.Center, neonB, FontStyles.Bold);
            Place(_playerTrayLabel.rectTransform, new Vector2(0.45f, 0), new Vector2(0.45f, 0), new Vector2(-400, 290), new Vector2(800, 50));
            _bossTrayLabel = Label(_root, "BossDiceLabel", "", 30, TextAlignmentOptions.Center, danger, FontStyles.Bold);
            Place(_bossTrayLabel.rectTransform, new Vector2(0.45f, 1), new Vector2(0.45f, 1), new Vector2(-400, -150), new Vector2(800, 50));

            // Tarjetas de jugadores (abajo a la izquierda)
            _cards = new GameObject("Cards", typeof(RectTransform)).GetComponent<RectTransform>();
            _cards.SetParent(_root, false);
            // Hasta 6 tarjetas: 2 jugadores × 3 personajes
            Place(_cards, new Vector2(0, 0), new Vector2(0, 0), new Vector2(30, 290), new Vector2(420, 420));
            var vl = _cards.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 4; vl.childControlHeight = false; vl.childForceExpandHeight = false; vl.childAlignment = TextAnchor.LowerLeft;

            BuildMenu();
            BuildContinue();
        }

        // ───────────── Menú ─────────────

        private const float MenuW = 440f, MenuHead = 142f, ButtonH = 92f, ButtonGap = 12f;
        private float _menuH = 760f;   // depende de los botones que se vean
        private readonly List<(CombatAction action, RectTransform rt, TMP_Text sub)> _menuButtons = new List<(CombatAction, RectTransform, TMP_Text)>();
        private static Sprite RoundSp => UiKit.Round;
        private static Sprite PillSp => UiKit.Pill;
        private static Image RoundImg(RectTransform rt, Sprite sp, float ppuMul = 1f) => UiKit.RoundImg(rt, sp, ppuMul);

        private void BuildMenu()
        {

            _menu = new GameObject("ActionMenu", typeof(RectTransform)).GetComponent<RectTransform>();
            _menu.SetParent(_root, false);
            _menu.anchorMin = _menu.anchorMax = new Vector2(1, 0.5f);
            _menu.pivot = Vector2.zero;
            _menuGroup = _menu.gameObject.AddComponent<CanvasGroup>();

            // Halo exterior + cristal
            var glow = Panel(_menu, "Glow", new Color(neonA.r, neonA.g, neonA.b, 0.18f));
            Stretch(glow, new Vector2(-10, -10), new Vector2(10, 10));
            RoundImg(glow, RoundSp, 0.8f).raycastTarget = false;
            var glass = Panel(_menu, "Glass", new Color(0.04f, 0.03f, 0.09f, 0.9f));
            Stretch(glass, Vector2.zero, Vector2.zero);
            RoundImg(glass, RoundSp);
            var edge = glass.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(neonA.r, neonA.g, neonA.b, 0.55f);
            edge.effectDistance = new Vector2(1.5f, -1.5f);

            // Cabecera
            var kicker = Label(_menu, "Kicker", "TU TURNO", 22, TextAlignmentOptions.Left, neonB, FontStyles.Bold);
            kicker.characterSpacing = 18;
            Place(kicker.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(34, -58), new Vector2(-30, -26), true);
            var title = Label(_menu, "Title", "Elige tu acción", 40, TextAlignmentOptions.Left, Color.white, FontStyles.Bold);
            Place(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(34, -108), new Vector2(-30, -58), true);
            var line = Panel(_menu, "Line", neonA);
            Place(line, new Vector2(0, 1), new Vector2(0, 1), new Vector2(34, -122), new Vector2(110, -118), true);
            RoundImg(line, PillSp, 4f);

            MenuButton("Evolucionar", "No gasta la acción", DiceFaceArt.BoltSprite(Color.white), new Color(1f, 0.8f, 0.25f), CombatAction.Evolve, true);
            MenuButton("Atacar", "", DiceFaceArt.IconSprite(DieFace.Sword, Color.white), new Color(1f, 0.32f, 0.35f), CombatAction.Attack, true);
            MenuButton("Defender", "", DiceFaceArt.IconSprite(DieFace.Shield, Color.white), neonB, CombatAction.Defend, true);
            MenuButton("Magia", "", DiceFaceArt.SparkSprite(Color.white), MutagenColor, CombatAction.Magic, true);
            MenuButton("Habilidad", "", DiceFaceArt.BoltSprite(Color.white), new Color(0.6f, 1f, 0.2f), CombatAction.Skill, true);
            MenuButton("Objeto", "Usar algo de la bolsa", DiceFaceArt.BoltSprite(Color.white), new Color(0.75f, 0.5f, 1f), CombatAction.Item, true);
            MenuButton("Rescatar", $"Levanta a un caído ({CombatRules.RescuePercent} % PV)", DiceFaceArt.IconSprite(DieFace.Shield, Color.white), new Color(0.4f, 1f, 0.75f), CombatAction.Rescue, true);
            MenuButton("Huir", "3 dados de huida", DiceFaceArt.IconSprite(DieFace.Run, Color.white), new Color(0.35f, 1f, 0.55f), CombatAction.Flee, true);
            SetMenuOptions(BeastInstincts.Personajes.FichaCombate.Base(), false, false, 0, 0);
            ShowMenu(false, true);
        }

        private static readonly Color MutagenColor = new Color(0.7f, 0.45f, 1f);

        /// <summary>
        /// Ajusta el menú al personaje que elige: cuántos dados lanza, si puede evolucionar o rescatar, y si le llega el
        /// mutágeno para la magia y para su habilidad más barata.
        /// </summary>
        public void SetMenuOptions(BeastInstincts.Personajes.FichaCombate stats, bool canEvolve, bool canRescue, int mutagen, int cheapestSkill)
        {
            bool Shows(CombatAction a) => (a != CombatAction.Evolve || canEvolve) && (a != CombatAction.Rescue || canRescue);
            int shown = 0;
            foreach (var b in _menuButtons) if (Shows(b.action)) shown++;
            float gap = shown > 7 ? 4f : ButtonGap;   // con los ocho, más juntos para que quepan
            float y = -MenuHead;
            foreach (var b in _menuButtons)
            {
                bool show = Shows(b.action);
                b.rt.gameObject.SetActive(show);
                if (!show) continue;
                if (b.action == CombatAction.Attack) b.sub.text = Dice(stats.dadosAtaque, "ataque");
                else if (b.action == CombatAction.Defend) b.sub.text = Dice(stats.dadosDefensa, "defensa");
                else if (b.action == CombatAction.Magic || b.action == CombatAction.Skill)
                {
                    bool magic = b.action == CombatAction.Magic;
                    int cost = magic ? CombatRules.MagicCost : cheapestSkill;
                    bool enough = mutagen >= cost;
                    string dados = stats.dadosMagia == 1 ? "1 dado" : $"{stats.dadosMagia} dados";
                    b.sub.text = enough && !magic ? "Elige una · los escudos no la paran"
                               : enough ? $"{dados} · daño ×{CombatRules.DamagePercent(b.action) / 100f:0.#} · gasta {cost}"
                                        : $"{BeastInstincts.Personajes.FichaCombate.NombreMutageno}: {mutagen} de {cost}";
                    b.rt.GetComponent<Button>().interactable = enough;   // MenuButtonFx lo apaga
                }
                Place(b.rt, new Vector2(0, 1), new Vector2(1, 1), new Vector2(22, y - ButtonH), new Vector2(-22, y), true);
                y -= ButtonH + gap;
            }
            _menuH = -y + 10f;
            SetMenuRect(1f - _menuGroup.alpha);
        }

        private static string Dice(int n, string kind) => n == 1 ? $"1 dado de {kind}" : $"{n} dados de {kind}";

        // ───────────── Lista de objetos ─────────────

        /// <summary>Un consumible que se puede elegir en combate.</summary>
        public struct ItemEntry
        {
            public int index;          // en ChestLoot.Items o RaceSkills.All
            public string name, description;
            public int count;
            public bool usable;        // p. ej. Revive sin nadie K.O.
        }

        private RectTransform _items;

        /// <summary>Sustituye el menú por la lista de objetos. "Volver" regresa al menú.</summary>
        public void ShowItems(IList<ItemEntry> entries) =>
            ShowList("Objetos", "No llevas objetos que se puedan usar en combate.", entries, 66f, i => OnItemChosen?.Invoke(i));

        /// <summary>Sustituye el menú por las habilidades del personaje.</summary>
        public void ShowSkills(IList<ItemEntry> entries) => ShowList("Habilidades", "", entries, 92f, i => OnSkillChosen?.Invoke(i));

        private void ShowList(string heading, string emptyText, IList<ItemEntry> entries, float rowH, Action<int> onChosen)
        {
            ShowMenu(false, true);
            if (_items) Destroy(_items.gameObject);
            const float gap = 8f, head = 104f;
            int rows = Mathf.Max(1, entries.Count);
            float h = head + rows * (rowH + gap) + rowH + 30f;

            _items = Panel(_root, "ItemList", new Color(0.04f, 0.03f, 0.09f, 0.94f));
            _items.anchorMin = _items.anchorMax = new Vector2(1, 0.5f);
            _items.pivot = Vector2.zero;
            _items.anchoredPosition = new Vector2(-MenuW - 28f, -h * 0.5f);
            _items.sizeDelta = new Vector2(MenuW, h);
            RoundImg(_items, RoundSp);
            _items.gameObject.AddComponent<Outline>().effectColor = new Color(neonA.r, neonA.g, neonA.b, 0.55f);

            var title = Label(_items, "Title", heading, 40, TextAlignmentOptions.Left, Color.white, FontStyles.Bold);
            Place(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(34, -84), new Vector2(-30, -30), true);

            float y = -head;
            if (entries.Count == 0)
            {
                var none = Label(_items, "Empty", emptyText, 24, TextAlignmentOptions.TopLeft, new Color(1, 1, 1, 0.6f));
                none.textWrappingMode = TextWrappingModes.Normal;
                Place(none.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(34, y - rowH), new Vector2(-30, y), true);
                y -= rowH + gap;
            }
            foreach (var e in entries)
            {
                var entry = e;
                ItemRow(entry.name + (entry.count > 1 ? $"  ×{entry.count}" : ""), entry.description, entry.usable,
                        () => { HideItems(); onChosen(entry.index); }, ref y, rowH, gap);
            }
            ItemRow("‹  Volver", "Elegir otra acción", true, () => { HideItems(); ShowMenu(true); }, ref y, rowH, gap);
        }

        public void HideItems()
        {
            if (_items) Destroy(_items.gameObject);
            _items = null;
        }

        // ───────────── Quién entra ─────────────

        /// <summary>Un personaje propio que puede entrar en la sala del jefe.</summary>
        public struct EntryOption
        {
            public int index;   // en el equipo
            public string name;
            public int hp, maxHp;
        }

        /// <summary>Personajes elegidos para entrar (índices en el equipo), o null si prefiere volver.</summary>
        public event Action<List<int>> OnEntryChosen;

        private RectTransform _entry;

        /// <summary>
        /// Ventana para elegir hasta 'max' personajes antes de entrar. Los caídos no se pueden elegir. Con 'preselect'
        /// salen ya marcados los primeros que caben.
        /// </summary>
        public void ShowEntry(string title, string info, IList<EntryOption> options, int max, bool preselect)
        {
            if (_entry) Destroy(_entry.gameObject);
            const float w = 760f, rowH = 92f, gap = 12f, head = 230f, foot = 128f;
            float h = head + options.Count * (rowH + gap) + foot;
            _entry = Panel(_root, "BossEntry", new Color(0.04f, 0.03f, 0.09f, 0.95f));
            _entry.anchorMin = _entry.anchorMax = _entry.pivot = new Vector2(0.5f, 0.5f);
            _entry.anchoredPosition = Vector2.zero;
            _entry.sizeDelta = new Vector2(w, h);
            RoundImg(_entry, RoundSp);
            _entry.gameObject.AddComponent<Outline>().effectColor = new Color(neonA.r, neonA.g, neonA.b, 0.55f);

            var t = Label(_entry, "Title", title, 44, TextAlignmentOptions.Left, Color.white, FontStyles.Bold);
            Place(t.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -90), new Vector2(-40, -28), true);
            var d = Label(_entry, "Info", info, 24, TextAlignmentOptions.TopLeft, new Color(1, 1, 1, 0.75f));
            d.textWrappingMode = TextWrappingModes.Normal;
            Place(d.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -head + 14), new Vector2(-40, -96), true);

            var picked = new List<int>();
            if (preselect)
                foreach (var o in options)
                    if (o.hp > 0 && picked.Count < max) picked.Add(o.index);

            var rows = new List<(int index, Image frame, TMP_Text mark)>();
            Button enter = null;
            TMP_Text enterText = null;
            void Refresh()
            {
                foreach (var r in rows)
                {
                    bool on = picked.Contains(r.index);
                    r.frame.color = on ? neonB : new Color(1, 1, 1, 0.12f);
                    r.mark.text = on ? "ENTRA" : "";
                }
                enter.interactable = picked.Count > 0;
                enterText.text = $"ENTRAR ({picked.Count}/{max})";
                enterText.alpha = picked.Count > 0 ? 1f : 0.35f;
            }

            float y = -head;
            foreach (var o in options)
            {
                var opt = o;
                bool usable = opt.hp > 0;
                var rt = Panel(_entry, "Character" + opt.index, Color.white);
                Place(rt, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, y - rowH), new Vector2(-36, y), true);
                y -= rowH + gap;
                var frame = RoundImg(rt, RoundSp, 1.3f);
                var fill = Panel(rt, "Fill", usable ? new Color(0.1f, 0.08f, 0.2f, 1f) : new Color(0.1f, 0.1f, 0.13f, 1f));
                Stretch(fill, new Vector2(3, 3), new Vector2(-3, -3));
                RoundImg(fill, RoundSp, 1.3f).raycastTarget = false;
                var name = Label(rt, "Name", opt.name, 30, TextAlignmentOptions.BottomLeft, usable ? Color.white : new Color(1, 1, 1, 0.35f), FontStyles.Bold);
                Place(name.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(28, -4), new Vector2(-180, -8), true);
                var sub = Label(rt, "Hp", usable ? $"{opt.hp} / {opt.maxHp} PV" : "Caído: hay que rescatarlo antes", 21, TextAlignmentOptions.TopLeft, new Color(1, 1, 1, usable ? 0.65f : 0.35f));
                Place(sub.rectTransform, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(28, 8), new Vector2(-180, -4), true);
                var mark = Label(rt, "Mark", "", 26, TextAlignmentOptions.Right, neonB, FontStyles.Bold);
                Place(mark.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-180, 0), new Vector2(-28, 0), true);
                rows.Add((opt.index, frame, mark));

                var b = rt.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.interactable = usable;
                b.onClick.AddListener(() =>
                {
                    if (!picked.Remove(opt.index))
                    {
                        if (max == 1) picked.Clear();   // con un solo sitio, tocar otro lo cambia
                        if (picked.Count < max) picked.Add(opt.index);
                    }
                    Refresh();
                });
            }

            EntryButton("Back", "‹  VOLVER", new Color(0.16f, 0.1f, 0.26f, 1f), 0f, 0.38f, () => CloseEntry(null), out _);
            enter = EntryButton("Enter", "", new Color(neonA.r * 0.8f, neonA.g * 0.8f, neonA.b * 0.8f, 1f), 0.38f, 1f,
                                () => { picked.Sort(); CloseEntry(picked); }, out enterText);
            Refresh();
        }

        private Button EntryButton(string name, string text, Color color, float from, float to, Action onClick, out TMP_Text label)
        {
            var rt = Panel(_entry, name, color);
            Place(rt, new Vector2(from, 0), new Vector2(to, 0), new Vector2(from > 0 ? 8 : 36, 30), new Vector2(to < 1 ? -8 : -36, 112), true);
            RoundImg(rt, RoundSp, 1.3f);
            var b = rt.gameObject.AddComponent<Button>();
            b.onClick.AddListener(() => onClick());
            label = Label(rt, "Text", text, 30, TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
            Stretch(label.rectTransform, Vector2.zero, Vector2.zero);
            return b;
        }

        private void CloseEntry(List<int> picked)
        {
            if (_entry) Destroy(_entry.gameObject);
            _entry = null;
            OnEntryChosen?.Invoke(picked);
        }

        private void ItemRow(string text, string sub, bool enabled, Action onClick, ref float y, float h, float gap)
        {
            var rt = Panel(_items, "Item", enabled ? new Color(0.16f, 0.1f, 0.26f, 1f) : new Color(0.1f, 0.1f, 0.13f, 0.9f));
            Place(rt, new Vector2(0, 1), new Vector2(1, 1), new Vector2(22, y - h), new Vector2(-22, y), true);
            y -= h + gap;
            RoundImg(rt, RoundSp, 1.3f);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.interactable = enabled;
            if (enabled) btn.onClick.AddListener(() => onClick());
            var t = Label(rt, "Text", text, 25, TextAlignmentOptions.BottomLeft, enabled ? Color.white : new Color(1, 1, 1, 0.35f), FontStyles.Bold);
            Place(t.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(20, -2), new Vector2(-16, -8), true);
            var d = Label(rt, "Sub", sub, 17, TextAlignmentOptions.TopLeft, new Color(1, 1, 1, enabled ? 0.6f : 0.25f));
            d.textWrappingMode = TextWrappingModes.Normal;
            Place(d.rectTransform, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(20, 4), new Vector2(-16, 0), true);
        }

        private void MenuButton(string text, string sub, Sprite icon, Color accent, CombatAction action, bool enabled)
        {
            var rt = Panel(_menu, "Btn_" + text, Color.white);
            var frame = RoundImg(rt, RoundSp, 1.3f);   // el propio botón hace de borde
            frame.color = new Color(accent.r, accent.g, accent.b, enabled ? 0.35f : 0.1f);
            var fill = Panel(rt, "Fill", enabled ? new Color(accent.r * 0.16f + 0.06f, accent.g * 0.16f + 0.05f, accent.b * 0.16f + 0.1f, 1f)
                                                  : new Color(0.1f, 0.1f, 0.13f, 0.9f));
            Stretch(fill, new Vector2(2, 2), new Vector2(-2, -2));
            var img = RoundImg(fill, RoundSp, 1.3f);
            img.raycastTarget = false;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;   // la animación la hace MenuButtonFx
            btn.interactable = enabled;
            if (enabled) btn.onClick.AddListener(() => OnActionChosen?.Invoke(action));
            var fx = rt.gameObject.AddComponent<MenuButtonFx>();
            fx.button = btn;
            fx.background = img;
            fx.accent = accent;
            fx.border = frame;
            btn.targetGraphic = frame;

            // Insignia con el icono
            var badge = Panel(rt, "Badge", enabled ? accent : new Color(0.35f, 0.35f, 0.4f));
            Place(badge, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, -36), new Vector2(88, 36), true);
            RoundImg(badge, RoundSp, 1.6f).raycastTarget = false;
            var ic = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            ic.SetParent(badge, false);
            Stretch(ic, new Vector2(12, 12), new Vector2(-12, -12));
            var ii = ic.GetComponent<Image>();
            ii.sprite = icon; ii.raycastTarget = false; ii.preserveAspect = true;
            ii.color = enabled ? new Color(0.05f, 0.03f, 0.08f) : new Color(0.15f, 0.15f, 0.18f);

            var t = Label(rt, "Text", text.ToUpper(), 34, TextAlignmentOptions.BottomLeft, enabled ? Color.white : new Color(1, 1, 1, 0.35f), FontStyles.Bold);
            t.characterSpacing = 4;
            Place(t.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(108, -2), new Vector2(-56, -14), true);
            var s = Label(rt, "Sub", sub, 22, TextAlignmentOptions.TopLeft, new Color(1, 1, 1, enabled ? 0.55f : 0.25f));
            Place(s.rectTransform, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(108, 14), new Vector2(-56, -2), true);

            _menuButtons.Add((action, rt, s));

            if (enabled)
            {
                var chev = Label(rt, "Chevron", "›", 54, TextAlignmentOptions.Center, accent, FontStyles.Bold);
                Place(chev.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-56, 0), new Vector2(-14, 0), true);
                fx.chevron = chev.rectTransform;
            }
            else
            {
                var pill = Panel(rt, "Soon", new Color(1f, 0.8f, 0.3f, 0.18f));
                Place(pill, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-104, -16), new Vector2(-18, 16), true);
                RoundImg(pill, PillSp, 1f).raycastTarget = false;
                var pt = Label(pill, "Text", "PRONTO", 18, TextAlignmentOptions.Center, new Color(1f, 0.8f, 0.3f), FontStyles.Bold);
                Stretch(pt.rectTransform, Vector2.zero, Vector2.zero);
            }
        }

        public void ShowMenu(bool show, bool instant = false)
        {
            StartCoroutine(FadeMenu(show, instant));
        }

        private IEnumerator FadeMenu(bool show, bool instant)
        {
            _menuGroup.interactable = show;
            _menuGroup.blocksRaycasts = show;
            float from = _menuGroup.alpha, to = show ? 1f : 0f;
            if (!instant)
                for (float t = 0; t < 1f; t += Time.deltaTime / 0.25f)
                {
                    float k = Mathf.SmoothStep(0, 1, t);
                    _menuGroup.alpha = Mathf.Lerp(from, to, k);
                    SetMenuRect(1f - _menuGroup.alpha);
                    yield return null;
                }
            _menuGroup.alpha = to;
            SetMenuRect(show ? 0f : 1f);
        }

        private void SetMenuRect(float hidden)
        {
            _menu.anchoredPosition = new Vector2(-MenuW - 28f + hidden * 80f, -_menuH * 0.5f);
            _menu.sizeDelta = new Vector2(MenuW, _menuH);
        }

        // ───────────── Botón Continuar ─────────────

        private RectTransform _continue;
        private bool _continuePressed;

        private void BuildContinue()
        {
            _continue = Panel(_root, "ContinueButton", new Color(neonA.r, neonA.g, neonA.b, 0.95f));
            _continue.anchorMin = _continue.anchorMax = new Vector2(0.45f, 0);
            _continue.pivot = new Vector2(0.5f, 0);
            _continue.anchoredPosition = new Vector2(0, 40);
            _continue.sizeDelta = new Vector2(340, 84);
            var img = RoundImg(_continue, RoundSp, 1.4f);
            var b = _continue.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => _continuePressed = true);
            var fx = _continue.gameObject.AddComponent<MenuButtonFx>();
            fx.button = b; fx.background = img; fx.accent = Color.white; fx.pulse = true;
            var t = Label(_continue, "Text", "CONTINUAR  ›", 34, TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
            t.characterSpacing = 6;
            Stretch(t.rectTransform, Vector2.zero, Vector2.zero);
            _continue.gameObject.SetActive(false);
        }

        /// <summary>Muestra "Continuar" y espera a que el jugador lo pulse.</summary>
        public IEnumerator WaitForContinue()
        {
            _continuePressed = false;
            _continue.gameObject.SetActive(true);
            _continue.SetAsLastSibling();
            while (!_continuePressed) yield return null;
            _continue.gameObject.SetActive(false);
        }

        // ───────────── Datos ─────────────

        public void SetRound(int r) => _round.text = $"RONDA {r}";
        public void SetStatus(string s) => _status.text = s;
        public void SetPlayerTrayLabel(string s) => _playerTrayLabel.text = s;
        public void SetBossTrayLabel(string s) => _bossTrayLabel.text = s;

        public void SetBoss(string name, int hp, int max)
        {
            _bossFill.anchorMax = new Vector2(max > 0 ? Mathf.Clamp01((float)hp / max) : 0f, 1f);
            _bossLabel.text = $"{name.ToUpper()}   {hp} / {max}";
        }

        public void SetFighter(string id, string name, int hp, int max, bool local, bool fled, float energy, bool evolved, int mutagen, int maxMutagen)
        {
            if (!_cardsById.TryGetValue(id, out var card))
            {
                var rt = Panel(_cards, "Card_" + id, Glass);
                rt.sizeDelta = new Vector2(420, 76);
                var frame = rt.GetComponent<Image>();
                rt.gameObject.AddComponent<Outline>().effectColor = local ? neonB : neonA;
                var bg = Panel(rt, "Bg", new Color(0.2f, 0.05f, 0.08f, 1f));
                Place(bg, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 27), new Vector2(-14, 42), true);
                var fill = Panel(bg, "Fill", new Color(0.3f, 0.95f, 0.45f));
                Stretch(fill, Vector2.zero, Vector2.zero);
                var label = Label(rt, "Name", name, 22, TextAlignmentOptions.TopLeft, Color.white, FontStyles.Bold);
                Place(label.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -34), new Vector2(-10, -5), true);
                var mutagenBg = Panel(rt, "MutagenBg", new Color(0.1f, 0.06f, 0.18f, 1f));
                Place(mutagenBg, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 16), new Vector2(-14, 24), true);
                var mutagenFill = Panel(mutagenBg, "Fill", MutagenColor);
                Stretch(mutagenFill, Vector2.zero, Vector2.zero);
                var energyBg = Panel(rt, "EnergyBg", new Color(0.16f, 0.12f, 0.04f, 1f));
                Place(energyBg, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 6), new Vector2(-14, 13), true);
                var energyFill = Panel(energyBg, "Fill", new Color(1f, 0.8f, 0.25f));
                Stretch(energyFill, Vector2.zero, Vector2.zero);
                card = (fill, mutagenFill, energyFill, label, frame);
                _cardsById[id] = card;
            }
            float k = max > 0 ? Mathf.Clamp01((float)hp / max) : 0;
            card.fill.anchorMax = new Vector2(k, 1);
            card.fill.GetComponent<Image>().color = Color.Lerp(danger, new Color(0.3f, 0.95f, 0.45f), k);
            card.mutagen.anchorMax = new Vector2(maxMutagen > 0 ? Mathf.Clamp01((float)mutagen / maxMutagen) : 0f, 1);
            card.energy.anchorMax = new Vector2(Mathf.Clamp01(energy), 1);
            string state = fled ? "  · HUYÓ" : hp <= 0 ? "  · CAÍDO" : evolved ? "  · EVOLUCIÓN" : energy >= 1f ? "  · ¡ENERGÍA!" : "";
            card.label.text = $"{name}{(local && name != "Tú" ? " (tú)" : "")}   {hp}/{max}  <color=#B98CFF>{mutagen}/{maxMutagen}</color>{state}";
            card.frame.color = hp <= 0 || fled ? new Color(0.05f, 0.03f, 0.08f, 0.5f) : Glass;
        }

        public void HighlightFighter(string id)
        {
            foreach (var kv in _cardsById)
                kv.Value.frame.transform.localScale = kv.Key == id ? Vector3.one * 1.06f : Vector3.one;
        }

        // ───────────── Banner y textos flotantes ─────────────

        public void Banner(string text, Color color, float seconds = 1.4f)
        {
            if (_bannerCo != null) StopCoroutine(_bannerCo);
            _bannerCo = StartCoroutine(BannerRoutine(text, color, seconds));
        }

        private IEnumerator BannerRoutine(string text, Color color, float seconds)
        {
            _banner.text = text;
            _banner.color = color;
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.15f)
            {
                _banner.alpha = t;
                _banner.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.3f, 1f, t);
                yield return null;
            }
            _banner.alpha = 1; _banner.rectTransform.localScale = Vector3.one;
            yield return new WaitForSeconds(seconds);
            for (float t = 1; t > 0f; t -= Time.deltaTime / 0.25f) { _banner.alpha = t; yield return null; }
            _banner.alpha = 0;
        }

        /// <summary>Número flotante sobre un punto del mundo (daño, "¡BLOQUEADO!", etc.).</summary>
        public void Float(Vector3 world, string text, Color color, float size = 56)
        {
            var t = Label(_root, "Float", text, size, TextAlignmentOptions.Center, color, FontStyles.Bold);
            t.outlineWidth = 0.25f; t.outlineColor = Color.black;
            t.rectTransform.sizeDelta = new Vector2(500, 90);
            StartCoroutine(FloatRoutine(t, world));
        }

        private IEnumerator FloatRoutine(TMP_Text t, Vector3 world)
        {
            float life = 1.4f;
            for (float a = 0; a < life; a += Time.deltaTime)
            {
                var sp = _cam.WorldToScreenPoint(world + Vector3.up * a * 0.8f);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, sp, null, out var lp);
                t.rectTransform.anchoredPosition = lp;
                t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                t.alpha = a < life - 0.4f ? 1f : (life - a) / 0.4f;
                t.rectTransform.localScale = Vector3.one * (a < 0.12f ? Mathf.Lerp(1.6f, 1f, a / 0.12f) : 1f);
                yield return null;
            }
            Destroy(t.gameObject);
        }

        // ───────────── Utilidades ─────────────

        private static RectTransform Panel(Transform parent, string name, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = c;
            return (RectTransform)go.transform;
        }

        private static TextMeshProUGUI Label(Transform parent, string name, string text, float size, TextAlignmentOptions align, Color c, FontStyles style = FontStyles.Normal)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.text = text; t.fontSize = size; t.alignment = align; t.color = c; t.fontStyle = style;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        /// <summary>Coloca un rect con anclas; si 'offsets' es true, pos/size son offsetMin/offsetMax.</summary>
        private static void Place(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, bool offsets = false)
        {
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            if (offsets) { rt.offsetMin = pos; rt.offsetMax = size; return; }
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void Stretch(RectTransform rt, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = offMin; rt.offsetMax = offMax;
        }
    }
}
