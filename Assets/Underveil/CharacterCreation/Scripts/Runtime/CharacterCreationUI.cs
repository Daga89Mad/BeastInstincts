using System;
using System.Collections.Generic;
using BeastInstincts.Personajes;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underveil.CharacterCreation
{
    /// <summary>
    /// Interfaz de creación de personaje construida por código (uGUI, sin TMP).
    /// Adaptable: en horizontal el personaje queda a la izquierda y las opciones a la derecha;
    /// en vertical el personaje arriba y las opciones abajo. El panel de opciones tiene scroll,
    /// así nunca tapa al personaje. La cámara se encuadra sola en la zona libre.
    /// </summary>
    [RequireComponent(typeof(CharacterCreationController))]
    public class CharacterCreationUI : MonoBehaviour
    {
        [Header("Estilo")]
        public Color panelColor = new Color(0.06f, 0.06f, 0.09f, 0.94f);
        public Color sectionColor = new Color(1f, 1f, 1f, 0.04f);
        public Color buttonColor = new Color(0.17f, 0.17f, 0.23f, 1f);
        public Color accentColor = new Color(0.95f, 0.72f, 0.3f, 1f);
        public Color textColor = new Color(0.95f, 0.95f, 0.95f, 1f);
        public Color mutedText = new Color(1f, 1f, 1f, 0.55f);

        [Header("Distribución")]
        [Range(0.3f, 0.7f)] public float landscapePanelWidth = 0.42f;
        [Range(0.3f, 0.7f)] public float portraitPanelHeight = 0.52f;

        private CharacterCreationController _c;
        private Font _font;
        private CanvasScaler _scaler;
        private RectTransform _safe, _previewArea, _panel, _content;
        private GridLayoutGroup _familyGrid;
        private RectTransform _swatchRow;
        private Text _familyDesc, _modelLabel, _colorLabel, _comingSoon;
        private Button _confirmButton, _prevModel, _nextModel, _evolveButton;
        private Text _evolveLabel;
        private InputField _nameField;
        // Modo equipamiento
        private Button _activeButton;
        private Text _activeLabel, _activeCount, _statusText;
        private IEquipmentModeHandler _handler;
        private readonly Dictionary<BiologicalFamily, Button> _familyButtons = new Dictionary<BiologicalFamily, Button>();
        private readonly Dictionary<EquipmentSlot, Text> _slotLabels = new Dictionary<EquipmentSlot, Text>();
        private readonly List<Image> _swatchFrames = new List<Image>();
        private CharacterModelDefinition _swatchesBuiltFor;
        private bool _swatchesBuilt;
        private bool? _isLandscape;
        private float _lastPanelWidth = -1f;

        public RectTransform PreviewArea => _previewArea;

        private void Awake()
        {
            _c = GetComponent<CharacterCreationController>();
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem();
            Build();
            _c.OnStateChanged += Refresh;

            var cam = Camera.main;
            if (cam != null)
            {
                var framer = cam.GetComponent<PreviewCameraFramer>();
                if (framer == null) framer = cam.gameObject.AddComponent<PreviewCameraFramer>();
                framer.preview = _c.preview;
                framer.previewArea = _previewArea;
            }
        }

        private void Start()
        {
            if (!_c.equipmentMode) return;
            _handler = _c.EquipmentHandler;
            if (_handler != null) _handler.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_c != null) _c.OnStateChanged -= Refresh;
            if (_handler != null) _handler.Changed -= Refresh;
        }

        private void Update()
        {
            bool landscape = Screen.width >= Screen.height;
            if (_isLandscape != landscape) ApplyOrientation(landscape);

            float w = _panel.rect.width;
            if (Mathf.Abs(w - _lastPanelWidth) > 0.5f) { _lastPanelWidth = w; ResizeFamilyGrid(); }
        }

        // ================================================================== construcción
        private void Build()
        {
            var canvasGo = new GameObject("CharacterCreationCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            _scaler = canvasGo.GetComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.matchWidthOrHeight = 0.5f;

            _safe = NewRect("SafeArea", canvasGo.transform);
            Stretch(_safe);
            _safe.gameObject.AddComponent<SafeAreaFitter>();

            BuildPreviewArea();
            BuildPanel();
        }

        private void BuildPreviewArea()
        {
            _previewArea = NewRect("PreviewArea", _safe);

            // Zona de arrastre para girar al personaje.
            var drag = NewRect("DragArea", _previewArea);
            Stretch(drag);
            drag.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0);
            drag.gameObject.AddComponent<PreviewDragRotator>().preview = _c.preview;

            var hint = NewText("Hint", _previewArea, "Arrastra para girar", 24, FontStyle.Italic, TextAnchor.UpperCenter);
            hint.color = mutedText;
            Anchor(hint.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1));
            hint.rectTransform.sizeDelta = new Vector2(0, 40);
            hint.rectTransform.anchoredPosition = new Vector2(0, -16);

            _comingSoon = NewText("ComingSoon", _previewArea, "Próximamente", 52, FontStyle.Bold, TextAnchor.MiddleCenter);
            Stretch(_comingSoon.rectTransform);
            _comingSoon.color = mutedText;

            // Barra inferior: < Nombre del modelo >
            var bar = NewRect("ModelBar", _previewArea);
            Anchor(bar, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0));
            bar.anchoredPosition = new Vector2(0, 24);
            bar.sizeDelta = new Vector2(620, 90);
            var h = AddHorizontal(bar.gameObject, 12, TextAnchor.MiddleCenter);
            h.childForceExpandHeight = true;

            _prevModel = NewButton("PrevModel", bar, "<", 48, _c.PreviousModel);
            Layout(_prevModel.gameObject, 90, 90);

            var labelBg = NewRect("ModelLabel", bar);
            labelBg.gameObject.AddComponent<Image>().color = panelColor;
            Layout(labelBg.gameObject, -1, 90, flexibleWidth: 1);
            _modelLabel = NewText("Text", labelBg, "", 34, FontStyle.Bold, TextAnchor.MiddleCenter);
            Stretch(_modelLabel.rectTransform);

            _nextModel = NewButton("NextModel", bar, ">", 48, _c.NextModel);
            Layout(_nextModel.gameObject, 90, 90);

            // Botón de evolución, encima de la barra del modelo.
            _evolveButton = NewButton("Evolucion", _previewArea, "EVOLUCIÓN", 32, _c.ToggleEvolution);
            var er = (RectTransform)_evolveButton.transform;
            Anchor(er, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0));
            er.anchoredPosition = new Vector2(0, 130);
            er.sizeDelta = new Vector2(340, 72);
            _evolveLabel = _evolveButton.GetComponentInChildren<Text>();
        }

        private void BuildPanel()
        {
            _panel = NewRect("OptionsPanel", _safe);
            _panel.gameObject.AddComponent<Image>().color = panelColor;

            // ScrollRect vertical para que todo quepa en cualquier pantalla.
            var scroll = _panel.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            var viewport = NewRect("Viewport", _panel);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll.viewport = viewport;

            _content = NewRect("Content", viewport);
            _content.anchorMin = new Vector2(0, 1); _content.anchorMax = new Vector2(1, 1);
            _content.pivot = new Vector2(0.5f, 1);
            _content.offsetMin = _content.offsetMax = Vector2.zero;
            var v = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(36, 36, 30, 36);
            v.spacing = 18;
            v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            _content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = _content;

            // Título
            var title = NewText("Title", _content, _c.equipmentMode ? "EQUIPAMIENTO" : "CREA TU PERSONAJE", 46, FontStyle.Bold, TextAnchor.MiddleCenter);
            title.color = accentColor;
            Layout(title.gameObject, -1, 64);

            // --- Familia
            Header("FAMILIA");
            var gridGo = NewRect("FamilyGrid", _content);
            _familyGrid = gridGo.gameObject.AddComponent<GridLayoutGroup>();
            _familyGrid.spacing = new Vector2(12, 12);
            _familyGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _familyGrid.constraintCount = 3;
            _familyGrid.cellSize = new Vector2(200, 64);
            _familyGrid.childAlignment = TextAnchor.UpperCenter;
            Layout(gridGo.gameObject, -1, 64 * 2 + 12);
            foreach (BiologicalFamily fam in Enum.GetValues(typeof(BiologicalFamily)))
            {
                var f = fam;
                var def = _c.database != null ? _c.database.GetFamily(fam) : null;
                _familyButtons[fam] = NewButton("Family_" + fam, gridGo, def != null ? def.displayName : fam.ToString(), 28, () => _c.SelectFamily(f));
            }
            _familyDesc = NewText("FamilyDesc", _content, "", 26, FontStyle.Italic, TextAnchor.MiddleCenter);
            _familyDesc.color = mutedText;
            Layout(_familyDesc.gameObject, -1, 44);

            // --- Color
            _colorLabel = Header("COLOR");
            _swatchRow = NewRect("Swatches", _content);
            var sh = AddHorizontal(_swatchRow.gameObject, 16, TextAnchor.MiddleLeft);
            sh.childControlWidth = false; sh.childControlHeight = false;
            Layout(_swatchRow.gameObject, -1, 84);

            // --- Equipamiento
            Header("EQUIPAMIENTO");
            foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot)))
                BuildSlotRow(slot);

            if (_c.equipmentMode) { BuildEquipmentModeFooter(); return; }

            // --- Nombre
            Header("NOMBRE");
            _nameField = NewInputField("NameField", _content, "Escribe un nombre…");
            Layout(_nameField.gameObject, -1, 80);
            _nameField.characterLimit = _c.maxNameLength;
            _nameField.onValueChanged.AddListener(_c.SetName);

            // --- Botones finales
            var actions = NewRect("Actions", _content);
            var ah = AddHorizontal(actions.gameObject, 16, TextAnchor.MiddleCenter);
            ah.childForceExpandHeight = true;
            Layout(actions.gameObject, -1, 96);
            var random = NewButton("Random", actions, "Aleatorio", 32, _c.Randomize);
            Layout(random.gameObject, -1, 96, flexibleWidth: 1);
            _confirmButton = NewButton("Confirm", actions, "CONFIRMAR", 36, _c.Confirm);
            Layout(_confirmButton.gameObject, -1, 96, flexibleWidth: 2);
            _confirmButton.GetComponent<Image>().color = accentColor;
            _confirmButton.GetComponentInChildren<Text>().color = Color.black;
            var cb = _confirmButton.colors; cb.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.6f); _confirmButton.colors = cb;
        }

        /// <summary>Modo equipamiento: casilla de personaje activo, estado del guardado y VOLVER.</summary>
        private void BuildEquipmentModeFooter()
        {
            Header("PERSONAJE ACTIVO");
            var row = NewRect("Active", _content);
            var h = AddHorizontal(row.gameObject, 16, TextAnchor.MiddleLeft);
            h.childForceExpandHeight = true;
            Layout(row.gameObject, -1, 90);
            _activeButton = NewButton("ActiveToggle", row, "", 32, () =>
            {
                var m = _c.BaseModel;
                if (m != null) _c.EquipmentHandler?.ToggleActive(m.id);
            });
            Layout(_activeButton.gameObject, -1, 90, flexibleWidth: 2);
            _activeLabel = _activeButton.GetComponentInChildren<Text>();
            _activeCount = NewText("ActiveCount", row, "", 30, FontStyle.Bold, TextAnchor.MiddleCenter);
            Layout(_activeCount.gameObject, -1, 90, flexibleWidth: 1);

            _statusText = NewText("Status", _content, "", 26, FontStyle.Italic, TextAnchor.MiddleCenter);
            Layout(_statusText.gameObject, -1, 44);

            var back = NewButton("Back", _content, "VOLVER", 36, () => _c.EquipmentHandler?.Back());
            Layout(back.gameObject, -1, 96);
            back.GetComponent<Image>().color = accentColor;
            back.GetComponentInChildren<Text>().color = Color.black;
        }

        private void RefreshEquipmentMode()
        {
            var handler = _c.EquipmentHandler;
            var m = _c.BaseModel;
            bool active = handler != null && m != null && handler.IsActive(m.id);
            _activeButton.interactable = handler != null && m != null;
            _activeLabel.text = active ? "ACTIVO" : "NO ACTIVO";
            _activeButton.GetComponent<Image>().color = active ? accentColor : buttonColor;
            _activeLabel.color = active ? Color.black : textColor;
            _activeCount.text = handler != null ? $"Activos {handler.ActiveCount}/{handler.MaxActive}" : "";
            _statusText.text = handler != null ? handler.Status : "";
            _statusText.color = handler != null && handler.StatusIsError ? new Color(0.95f, 0.35f, 0.35f) : mutedText;
        }

        private void BuildSlotRow(EquipmentSlot slot)
        {
            var row = NewRect("Slot_" + slot, _content);
            row.gameObject.AddComponent<Image>().color = sectionColor;
            var h = AddHorizontal(row.gameObject, 10, TextAnchor.MiddleLeft);
            h.padding = new RectOffset(18, 8, 6, 6);
            h.childForceExpandHeight = true;
            Layout(row.gameObject, -1, 80);

            var name = NewText("Name", row, slot.ToString(), 28, FontStyle.Bold, TextAnchor.MiddleLeft);
            Layout(name.gameObject, 150, -1);

            var s = slot;
            var prev = NewButton("Prev", row, "<", 36, () => _c.PreviousItem(s));
            Layout(prev.gameObject, 76, -1);

            var label = NewText("Item", row, "-", 28, FontStyle.Normal, TextAnchor.MiddleCenter);
            Layout(label.gameObject, -1, -1, flexibleWidth: 1);
            _slotLabels[slot] = label;

            var next = NewButton("Next", row, ">", 36, () => _c.NextItem(s));
            Layout(next.gameObject, 76, -1);
        }

        private Text Header(string text)
        {
            var t = NewText("Header_" + text, _content, text, 26, FontStyle.Bold, TextAnchor.LowerLeft);
            t.color = accentColor;
            Layout(t.gameObject, -1, 40);
            return t;
        }

        // ================================================================== orientación
        private void ApplyOrientation(bool landscape)
        {
            _isLandscape = landscape;
            _scaler.referenceResolution = landscape ? new Vector2(1920, 1080) : new Vector2(1080, 1920);

            if (landscape)
            {
                SetAnchors(_previewArea, new Vector2(0, 0), new Vector2(1f - landscapePanelWidth, 1));
                SetAnchors(_panel, new Vector2(1f - landscapePanelWidth, 0), new Vector2(1, 1));
            }
            else
            {
                SetAnchors(_previewArea, new Vector2(0, portraitPanelHeight), new Vector2(1, 1));
                SetAnchors(_panel, new Vector2(0, 0), new Vector2(1, portraitPanelHeight));
            }
            _lastPanelWidth = -1f;
        }

        private void ResizeFamilyGrid()
        {
            if (_familyGrid == null) return;
            float available = _panel.rect.width - 72f; // padding del content
            float cell = Mathf.Max(120f, (available - _familyGrid.spacing.x * 2f) / 3f);
            _familyGrid.cellSize = new Vector2(cell, 64f);
        }

        // ================================================================== refresco
        private void Refresh()
        {
            var fam = _c.CurrentFamily;
            foreach (var kv in _familyButtons)
            {
                var def = _c.database.GetFamily(kv.Key);
                bool selected = fam != null && fam.family == kv.Key;
                bool playable = def != null && def.HasModels;
                var img = kv.Value.GetComponent<Image>();
                var baseCol = def != null ? def.themeColor : buttonColor;
                img.color = selected ? accentColor : (playable ? Color.Lerp(buttonColor, baseCol, 0.3f) : buttonColor * 0.75f);
                var t = kv.Value.GetComponentInChildren<Text>();
                t.color = selected ? Color.black : (playable ? textColor : mutedText);
            }
            _familyDesc.text = fam != null ? fam.description : "";

            var model = _c.CurrentModel;
            _comingSoon.gameObject.SetActive(model == null);
            bool multi = fam != null && fam.HasModels && fam.models.Count > 1;
            _prevModel.interactable = multi;
            _nextModel.interactable = multi;
            _modelLabel.text = model != null
                ? (multi ? $"{model.displayName}  {_c.ModelIndex + 1}/{fam.models.Count}" : model.displayName)
                : (fam != null ? fam.displayName : "");

            bool canEvolve = _c.CanEvolve;
            _evolveButton.gameObject.SetActive(canEvolve);
            if (canEvolve)
            {
                _evolveLabel.text = _c.Evolved ? "VOLVER A LA BASE" : "VER EVOLUCIÓN";
                _evolveButton.GetComponent<Image>().color = _c.Evolved ? buttonColor : accentColor;
                _evolveLabel.color = _c.Evolved ? textColor : Color.black;
            }

            if (!_swatchesBuilt || _swatchesBuiltFor != model) RebuildSwatches(model);
            for (int i = 0; i < _swatchFrames.Count; i++)
                _swatchFrames[i].color = i == _c.VariantIndex ? accentColor : new Color(1, 1, 1, 0.12f);
            var variant = _c.CurrentVariant;
            _colorLabel.text = _c.Evolved ? "VISTA PREVIA · SE EVOLUCIONA EN COMBATE" : variant != null ? "COLOR · " + variant.displayName.ToUpperInvariant() : "COLOR";

            foreach (var kv in _slotLabels)
            {
                var item = _c.GetEquipped(kv.Key);
                int count = _c.GetItems(kv.Key).Count;
                kv.Value.text = item != null ? NameAndBonus(item) : (count == 0 ? "—" : "Ninguno");
                kv.Value.color = item != null ? textColor : mutedText;
            }

            if (_c.equipmentMode) { RefreshEquipmentMode(); return; }
            if (_nameField.text != _c.CharacterName) _nameField.SetTextWithoutNotify(_c.CharacterName);
            _confirmButton.interactable = _c.CanConfirm;
        }

        private static string NameAndBonus(EquipmentItem item)
        {
            var bonus = BonusEquipo.De(item.id);
            return bonus == null ? item.displayName : $"{item.displayName}\n<size=20>{bonus}</size>";
        }

        private void RebuildSwatches(CharacterModelDefinition model)
        {
            _swatchesBuilt = true;
            _swatchesBuiltFor = model;
            _swatchFrames.Clear();
            for (int i = _swatchRow.childCount - 1; i >= 0; i--) Destroy(_swatchRow.GetChild(i).gameObject);
            if (model == null) return;

            for (int i = 0; i < model.colorVariants.Count; i++)
            {
                int index = i;
                var frame = NewRect("Swatch_" + i, _swatchRow);
                frame.sizeDelta = new Vector2(80, 80);
                var frameImg = frame.gameObject.AddComponent<Image>();
                var btn = frame.gameObject.AddComponent<Button>();
                btn.targetGraphic = frameImg;
                btn.onClick.AddListener(() => _c.SelectVariant(index));

                var inner = NewRect("Color", frame);
                Stretch(inner);
                inner.offsetMin = new Vector2(7, 7); inner.offsetMax = new Vector2(-7, -7);
                var innerImg = inner.gameObject.AddComponent<Image>();
                innerImg.color = model.colorVariants[i].swatchColor;
                innerImg.raycastTarget = false;
                _swatchFrames.Add(frameImg);
            }
        }

        // ================================================================== helpers
        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            AddInputModule(new GameObject("EventSystem", typeof(EventSystem)));
        }

        /// <summary>Añade el módulo de input correcto según el Input System activo.</summary>
        public static void AddInputModule(GameObject go)
        {
            var t = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (t != null) go.AddComponent(t);
            else go.AddComponent<StandaloneInputModule>();
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }

        private static void SetAnchors(RectTransform r, Vector2 min, Vector2 max)
        {
            r.anchorMin = min; r.anchorMax = max;
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }

        private static void Anchor(RectTransform r, Vector2 min, Vector2 max, Vector2 pivot)
        {
            r.anchorMin = min; r.anchorMax = max; r.pivot = pivot;
            r.anchoredPosition = Vector2.zero;
        }

        private static HorizontalLayoutGroup AddHorizontal(GameObject go, float spacing, TextAnchor align)
        {
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = align;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            return h;
        }

        private static void Layout(GameObject go, float width, float height, float flexibleWidth = -1)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            if (width >= 0) { le.minWidth = width; le.preferredWidth = width; }
            if (height >= 0) { le.minHeight = height; le.preferredHeight = height; }
            le.flexibleWidth = flexibleWidth;
        }

        private Text NewText(string name, Transform parent, string content, int size, FontStyle style, TextAnchor align)
        {
            var r = NewRect(name, parent);
            var t = r.gameObject.AddComponent<Text>();
            t.font = _font; t.text = content; t.fontSize = size; t.fontStyle = style;
            t.alignment = align; t.color = textColor; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Max(12, size / 2);
            t.resizeTextMaxSize = size;
            return t;
        }

        private Button NewButton(string name, Transform parent, string label, int size, UnityEngine.Events.UnityAction onClick)
        {
            var r = NewRect(name, parent);
            var img = r.gameObject.AddComponent<Image>();
            img.color = buttonColor;
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(onClick);
            var t = NewText("Label", r, label, size, FontStyle.Bold, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform);
            return b;
        }

        private InputField NewInputField(string name, Transform parent, string placeholder)
        {
            var r = NewRect(name, parent);
            var img = r.gameObject.AddComponent<Image>();
            img.color = new Color(1, 1, 1, 0.08f);
            var field = r.gameObject.AddComponent<InputField>();

            var ph = NewText("Placeholder", r, placeholder, 30, FontStyle.Italic, TextAnchor.MiddleLeft);
            Stretch(ph.rectTransform); ph.rectTransform.offsetMin = new Vector2(22, 0);
            ph.color = mutedText;
            ph.resizeTextForBestFit = false;

            var txt = NewText("Text", r, "", 30, FontStyle.Normal, TextAnchor.MiddleLeft);
            Stretch(txt.rectTransform); txt.rectTransform.offsetMin = new Vector2(22, 0);
            txt.supportRichText = false;
            txt.resizeTextForBestFit = false;

            field.textComponent = txt;
            field.placeholder = ph;
            field.targetGraphic = img;
            return field;
        }
    }
}
