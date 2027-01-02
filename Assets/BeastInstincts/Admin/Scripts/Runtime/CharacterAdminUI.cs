using System;
using System.Collections.Generic;
using System.Linq;
using BeastInstincts.Personajes;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BeastInstincts.Admin
{
    /// <summary>
    /// Escena de administrador: lista, crea, edita, guarda y borra los atributos genéricos
    /// de los personajes (nombre, raza, evolución, fuerza, defensa, ataque, mágico, defensa mágica)
    /// y su ficha de combate (vida, daño por espada y dados de cada tipo).
    ///
    /// Toda la interfaz se construye por código al arrancar, así la escena solo necesita
    /// una cámara y un GameObject con este componente.
    ///
    /// Almacén: Firestore si el proyecto define BEAST_FIREBASE; si no, JSON local.
    /// </summary>
    public class CharacterAdminUI : MonoBehaviour
    {
        [Header("Datos")]
        [Tooltip("Si el almacén está vacío, guarda los siete personajes actuales como punto de partida.")]
        public bool seedIfEmpty = true;
        [Tooltip("Colección de Firestore (solo con BEAST_FIREBASE).")]
        public string firestoreCollection = "characters";

        [Header("Estilo")]
        public Color background = new Color(0.08f, 0.07f, 0.09f, 1f);
        public Color panel = new Color(0.15f, 0.13f, 0.16f, 1f);
        public Color field = new Color(0.22f, 0.2f, 0.24f, 1f);
        public Color accent = new Color(0.85f, 0.55f, 0.25f, 1f);
        public Color danger = new Color(0.75f, 0.25f, 0.22f, 1f);
        public Color textColor = new Color(0.95f, 0.93f, 0.9f, 1f);
        public Color mutedText = new Color(1f, 1f, 1f, 0.55f);

        private ICharacterRepository _repo;
        private readonly List<CharacterRecord> _items = new List<CharacterRecord>();
        private CharacterRecord _editing;
        private bool _isNew;
        private bool _busy;
        private float _deleteArmedUntil;

        private Font _font;
        private RectTransform _safeRoot;
        private Rect _lastSafeArea;
        private Text _status, _formTitle, _razaLabel, _deleteLabel;
        private RectTransform _listContent;
        private InputField _nombre;
        private Stepper _evolucion, _fuerza, _defensa, _ataque, _magico, _defensaMagica;
        private Stepper _vida, _danoEspada, _mutageno, _dadosAtaque, _dadosDefensa, _dadosMagia, _dadosHabilidad;
        private Button _saveButton, _deleteButton;

        // ------------------------------------------------------------------ ciclo de vida
        private void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#if BEAST_FIREBASE
            _repo = new FirestoreCharacterRepository(firestoreCollection);
#else
            _repo = new LocalJsonCharacterRepository();
#endif
            BuildUI();
            EnsureEventSystem();
        }

        private void Start()
        {
            NewCharacter();
            Reload();
        }

        private void Update()
        {
            if (Screen.safeArea != _lastSafeArea) ApplySafeArea();
            if (_deleteArmedUntil > 0f && Time.unscaledTime > _deleteArmedUntil) DisarmDelete();
        }

        // ------------------------------------------------------------------ acciones
        private async void Reload()
        {
            if (_busy) return;
            SetBusy(true, "Cargando desde " + _repo.Name + "…");
            try
            {
                var loaded = await _repo.LoadAllAsync();
                if (loaded.Count == 0 && seedIfEmpty)
                {
                    foreach (var seed in CharacterSeedData.Create())
                    {
                        seed.actualizado = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                        await _repo.SaveAsync(seed);
                    }
                    loaded = await _repo.LoadAllAsync();
                }
                // Registros de antes de que existieran los dados: se completan y se guardan
                foreach (var old in CharacterSeedData.Upgrade(loaded))
                {
                    old.actualizado = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    await _repo.SaveAsync(old);
                }
                _items.Clear();
                _items.AddRange(loaded);
                SortItems();
                RebuildList();

                if (!_isNew && _editing != null)
                {
                    var same = _items.FirstOrDefault(c => c.id == _editing.id);
                    if (same != null) Select(same); else NewCharacter();
                }
                SetBusy(false, _items.Count + " personajes · " + _repo.Name);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                SetBusy(false, "Error al cargar: " + e.Message, true);
            }
        }

        private async void Save()
        {
            if (_busy) return;
            var record = ReadForm();
            string error = record.Validate();
            if (error != null) { SetStatus(error, true); return; }

            record.actualizado = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            SetBusy(true, "Guardando " + record.nombre + "…");
            try
            {
                await _repo.SaveAsync(record);
                int index = _items.FindIndex(c => c.id == record.id);
                if (index >= 0) _items[index] = record; else _items.Add(record);
                SortItems();
                RebuildList();
                Select(record);
                SetBusy(false, "Guardado: " + Describe(record));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                SetBusy(false, "Error al guardar: " + e.Message, true);
            }
        }

        private async void Delete()
        {
            if (_busy || _isNew || _editing == null) return;
            if (_deleteArmedUntil <= 0f)
            {
                _deleteArmedUntil = Time.unscaledTime + 3f;
                _deleteLabel.text = "¿Seguro?";
                SetStatus("Pulsa otra vez para borrar " + _editing.nombre + ".");
                return;
            }
            DisarmDelete();

            var target = _editing;
            SetBusy(true, "Borrando " + target.nombre + "…");
            try
            {
                await _repo.DeleteAsync(target.id);
                _items.RemoveAll(c => c.id == target.id);
                RebuildList();
                NewCharacter();
                SetBusy(false, "Borrado: " + target.nombre);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                SetBusy(false, "Error al borrar: " + e.Message, true);
            }
        }

        private void NewCharacter()
        {
            _editing = CharacterRecord.CreateNew();
            _isNew = true;
            WriteForm(_editing);
            RefreshFormState();
        }

        private void Select(CharacterRecord record)
        {
            _editing = record.Clone();
            _isNew = false;
            WriteForm(_editing);
            RefreshFormState();
            HighlightSelection();
        }

        // ------------------------------------------------------------------ formulario
        private CharacterRecord ReadForm()
        {
            var r = _editing.Clone();
            r.nombre = _nombre.text;
            r.evolucion = _evolucion.Value;
            r.fuerza = _fuerza.Value;
            r.defensa = _defensa.Value;
            r.ataque = _ataque.Value;
            r.magico = _magico.Value;
            r.defensaMagica = _defensaMagica.Value;
            r.vida = _vida.Value;
            r.danoEspada = _danoEspada.Value;
            r.mutageno = _mutageno.Value;
            r.dadosAtaque = _dadosAtaque.Value;
            r.dadosDefensa = _dadosDefensa.Value;
            r.dadosMagia = _dadosMagia.Value;
            r.dadosHabilidad = _dadosHabilidad.Value;
            r.Clamp();
            return r;
        }

        private void WriteForm(CharacterRecord r)
        {
            _nombre.SetTextWithoutNotify(r.nombre ?? "");
            _razaLabel.text = RazaInfo.DisplayName(r.raza);
            _evolucion.Value = r.evolucion;
            _fuerza.Value = r.fuerza;
            _defensa.Value = r.defensa;
            _ataque.Value = r.ataque;
            _magico.Value = r.magico;
            _defensaMagica.Value = r.defensaMagica;
            _vida.Value = r.vida;
            _danoEspada.Value = r.danoEspada;
            _mutageno.Value = r.mutageno;
            _dadosAtaque.Value = r.dadosAtaque;
            _dadosDefensa.Value = r.dadosDefensa;
            _dadosMagia.Value = r.dadosMagia;
            _dadosHabilidad.Value = r.dadosHabilidad;
        }

        private void CycleRaza(int delta)
        {
            int count = RazaInfo.All.Length;
            int index = Array.IndexOf(RazaInfo.All, _editing.raza);
            _editing.raza = RazaInfo.All[((index + delta) % count + count) % count];
            _razaLabel.text = RazaInfo.DisplayName(_editing.raza);
        }

        private void RefreshFormState()
        {
            _formTitle.text = _isNew ? "Nuevo personaje" : "Editando: " + _editing.nombre;
            _deleteButton.interactable = !_isNew && !_busy;
            DisarmDelete();
            HighlightSelection();
        }

        private void DisarmDelete()
        {
            _deleteArmedUntil = 0f;
            if (_deleteLabel != null) _deleteLabel.text = "Eliminar";
        }

        private void SetBusy(bool busy, string message, bool isError = false)
        {
            _busy = busy;
            _saveButton.interactable = !busy;
            _deleteButton.interactable = !busy && !_isNew;
            SetStatus(message, isError);
        }

        private void SetStatus(string message, bool isError = false)
        {
            _status.text = message;
            _status.color = isError ? new Color(1f, 0.5f, 0.45f) : mutedText;
        }

        private void SortItems()
        {
            _items.Sort((a, b) =>
            {
                int c = a.raza.CompareTo(b.raza);
                if (c != 0) return c;
                c = string.Compare(a.nombre, b.nombre, StringComparison.CurrentCultureIgnoreCase);
                return c != 0 ? c : a.evolucion.CompareTo(b.evolucion);
            });
        }

        private static string Describe(CharacterRecord r)
        {
            return r.nombre + " · " + RazaInfo.DisplayName(r.raza) + " · Evo " + r.evolucion;
        }

        // ------------------------------------------------------------------ lista
        private readonly Dictionary<string, Image> _rowImages = new Dictionary<string, Image>();

        private void RebuildList()
        {
            for (int i = _listContent.childCount - 1; i >= 0; i--)
                Destroy(_listContent.GetChild(i).gameObject);
            _rowImages.Clear();

            foreach (var item in _items)
            {
                var record = item;
                var button = NewButton("Item_" + record.id, _listContent, "", 28, field, () => Select(record));
                Layout(button.gameObject, preferredHeight: 96);
                var label = button.GetComponentInChildren<Text>();
                label.alignment = TextAnchor.MiddleLeft;
                label.supportRichText = true;
                label.text = "<b>" + Escape(record.nombre) + "</b>  <size=22>" + RazaInfo.DisplayName(record.raza) +
                             " · Evo " + record.evolucion + "</size>\n<size=22>FUE " + record.fuerza + "   DEF " +
                             record.defensa + "   ATQ " + record.ataque + "   MAG " + record.magico + "   DMG " +
                             record.defensaMagica + "   ·   Vida " + record.vida + "   Mut " + record.mutageno + "   Dados " + record.dadosAtaque + "/" +
                             record.dadosDefensa + "/" + record.dadosMagia + "/" + record.dadosHabilidad + "</size>";
                var lr = (RectTransform)label.transform;
                lr.offsetMin = new Vector2(24, 4);
                lr.offsetMax = new Vector2(-24, -4);
                _rowImages[record.id] = button.GetComponent<Image>();
            }
            HighlightSelection();
        }

        private void HighlightSelection()
        {
            foreach (var pair in _rowImages)
            {
                bool selected = !_isNew && _editing != null && pair.Key == _editing.id;
                pair.Value.color = selected ? Color.Lerp(field, accent, 0.45f) : field;
            }
        }

        private static string Escape(string s) => (s ?? "").Replace("<", "(").Replace(">", ")");

        // ------------------------------------------------------------------ construcción de la UI
        private void BuildUI()
        {
            var canvasGo = new GameObject("AdminCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var bg = NewRect("Background", canvasGo.transform);
            Stretch(bg);
            bg.gameObject.AddComponent<Image>().color = background;

            _safeRoot = NewRect("SafeArea", canvasGo.transform);
            Stretch(_safeRoot);
            ApplySafeArea();

            var root = NewRect("Root", _safeRoot);
            Stretch(root);
            var v = root.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(32, 32, 32, 32);
            v.spacing = 18;
            v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;

            var title = NewText("Title", root, "Administrador de personajes", 54, FontStyle.Bold, TextAnchor.MiddleLeft);
            Layout(title.gameObject, preferredHeight: 80);
            _status = NewText("Status", root, "", 26, FontStyle.Italic, TextAnchor.MiddleLeft);
            Layout(_status.gameObject, preferredHeight: 44);

            BuildList(root);
            BuildForm(root);
            BuildActions(root);
        }

        private void BuildList(RectTransform parent)
        {
            var scrollRt = NewRect("CharacterList", parent);
            Layout(scrollRt.gameObject, minHeight: 300, flexibleHeight: 1);
            scrollRt.gameObject.AddComponent<Image>().color = panel;
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30;

            var viewport = NewRect("Viewport", scrollRt);
            Stretch(viewport);
            viewport.offsetMin = new Vector2(12, 12);
            viewport.offsetMax = new Vector2(-12, -12);
            viewport.gameObject.AddComponent<RectMask2D>();

            _listContent = NewRect("Content", viewport);
            _listContent.anchorMin = new Vector2(0, 1);
            _listContent.anchorMax = new Vector2(1, 1);
            _listContent.pivot = new Vector2(0.5f, 1);
            _listContent.offsetMin = Vector2.zero;
            _listContent.offsetMax = Vector2.zero;
            var lv = _listContent.gameObject.AddComponent<VerticalLayoutGroup>();
            lv.spacing = 10;
            lv.childControlWidth = true; lv.childControlHeight = true;
            lv.childForceExpandWidth = true; lv.childForceExpandHeight = false;
            var fitter = _listContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = _listContent;
        }

        private void BuildForm(RectTransform parent)
        {
            var form = NewRect("Form", parent);
            form.gameObject.AddComponent<Image>().color = panel;
            var v = form.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(24, 24, 20, 24);
            v.spacing = 12;
            v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;

            _formTitle = NewText("FormTitle", form, "", 36, FontStyle.Bold, TextAnchor.MiddleLeft);
            _formTitle.color = accent;
            Layout(_formTitle.gameObject, preferredHeight: 56);

            // Nombre
            var row = NewRow(form, "Nombre");
            _nombre = NewInputField("Nombre", row, "Nombre del personaje", InputField.ContentType.Standard);
            _nombre.characterLimit = 40;
            Layout(_nombre.gameObject, flexibleWidth: 1);

            // Raza
            row = NewRow(form, "Raza");
            var prev = NewButton("RazaPrev", row, "<", 36, field, () => CycleRaza(-1));
            Layout(prev.gameObject, preferredWidth: 96);
            _razaLabel = NewText("Raza", row, "", 32, FontStyle.Bold, TextAnchor.MiddleCenter);
            Layout(_razaLabel.gameObject, flexibleWidth: 1);
            var next = NewButton("RazaNext", row, ">", 36, field, () => CycleRaza(1));
            Layout(next.gameObject, preferredWidth: 96);

            NewStepperPair(form, "Evolución", 0, CharacterRecord.MaxEvolucion, out _evolucion, FichaCombate.NombreMutageno, 1, CharacterRecord.MaxStat, out _mutageno);
            _fuerza = NewStepper(form, "Fuerza", CharacterRecord.MinStat, CharacterRecord.MaxStat);
            _defensa = NewStepper(form, "Defensa", CharacterRecord.MinStat, CharacterRecord.MaxStat);
            _ataque = NewStepper(form, "Ataque", CharacterRecord.MinStat, CharacterRecord.MaxStat);
            _magico = NewStepper(form, "Mágico", CharacterRecord.MinStat, CharacterRecord.MaxStat);
            _defensaMagica = NewStepper(form, "Defensa mágica", CharacterRecord.MinStat, CharacterRecord.MaxStat);

            // Combate: dos por fila para que quepa todo en vertical
            NewStepperPair(form, "Vida", 1, CharacterRecord.MaxStat, out _vida, "Daño espada", 1, CharacterRecord.MaxStat, out _danoEspada);
            NewStepperPair(form, "Dados ataque", 1, FichaCombate.MaxDados, out _dadosAtaque, "Dados defensa", 1, FichaCombate.MaxDados, out _dadosDefensa);
            NewStepperPair(form, "Dados magia", 1, FichaCombate.MaxDados, out _dadosMagia, "Dados habilidad", 1, FichaCombate.MaxDados, out _dadosHabilidad);
        }

        private void BuildActions(RectTransform parent)
        {
            var bar = NewRect("Actions", parent);
            Layout(bar.gameObject, preferredHeight: 110);
            var h = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 16;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = true; h.childForceExpandHeight = true;

            NewButton("New", bar, "Nuevo", 34, field, NewCharacter);
            NewButton("Reload", bar, "Recargar", 34, field, Reload);
            _deleteButton = NewButton("Delete", bar, "Eliminar", 34, danger, Delete);
            _deleteLabel = _deleteButton.GetComponentInChildren<Text>();
            _saveButton = NewButton("Save", bar, "Guardar", 34, accent, Save);
            _saveButton.GetComponentInChildren<Text>().fontStyle = FontStyle.Bold;
        }

        private RectTransform NewRow(RectTransform parent, string label)
        {
            var row = NewRect("Row_" + label, parent);
            Layout(row.gameObject, preferredHeight: 84);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 12;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = true;

            var t = NewText("Label", row, label, 30, FontStyle.Normal, TextAnchor.MiddleLeft);
            Layout(t.gameObject, preferredWidth: 300);
            return row;
        }

        private Stepper NewStepper(RectTransform parent, string label, int min, int max)
        {
            return FillStepper(NewRow(parent, label), label, min, max, 96);
        }

        private void NewStepperPair(RectTransform parent, string labelA, int minA, int maxA, out Stepper a,
                                    string labelB, int minB, int maxB, out Stepper b)
        {
            var row = NewRect("Row_" + labelA, parent);
            Layout(row.gameObject, preferredHeight: 84);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = true;
            Stepper Half(string label, int min, int max)
            {
                var t = NewText("Label", row, label, 25, FontStyle.Normal, TextAnchor.MiddleLeft);
                Layout(t.gameObject, preferredWidth: 180);
                return FillStepper(row, label, min, max, 64);
            }
            a = Half(labelA, minA, maxA);
            b = Half(labelB, minB, maxB);
        }

        private Stepper FillStepper(RectTransform row, string label, int min, int max, float buttonWidth)
        {
            var stepper = new Stepper { Min = min, Max = max };

            var minus = NewButton("Minus", row, "-", 40, field, () => stepper.Value -= 1);
            Layout(minus.gameObject, preferredWidth: buttonWidth);
            stepper.Input = NewInputField(label, row, "0", InputField.ContentType.IntegerNumber);
            stepper.Input.characterLimit = 3;
            stepper.Input.textComponent.alignment = TextAnchor.MiddleCenter;
            stepper.Input.onEndEdit.AddListener(_ => stepper.Value = stepper.Value);
            Layout(stepper.Input.gameObject, flexibleWidth: 1);
            var plus = NewButton("Plus", row, "+", 40, field, () => stepper.Value += 1);
            Layout(plus.gameObject, preferredWidth: buttonWidth);
            return stepper;
        }

        /// <summary>Campo numérico con botones − / + y límites.</summary>
        private class Stepper
        {
            public int Min, Max;
            public InputField Input;

            public int Value
            {
                get
                {
                    int.TryParse(Input.text, out int v);
                    return Mathf.Clamp(v, Min, Max);
                }
                set => Input.SetTextWithoutNotify(Mathf.Clamp(value, Min, Max).ToString());
            }
        }

        // ------------------------------------------------------------------ utilidades de UI
        private void ApplySafeArea()
        {
            _lastSafeArea = Screen.safeArea;
            if (_safeRoot == null || Screen.width <= 0 || Screen.height <= 0) return;
            var min = _lastSafeArea.position;
            var max = _lastSafeArea.position + _lastSafeArea.size;
            _safeRoot.anchorMin = new Vector2(min.x / Screen.width, min.y / Screen.height);
            _safeRoot.anchorMax = new Vector2(max.x / Screen.width, max.y / Screen.height);
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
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
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }

        private static void Layout(GameObject go, float preferredWidth = -1, float preferredHeight = -1,
            float flexibleWidth = -1, float flexibleHeight = -1, float minHeight = -1)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            if (preferredWidth >= 0) { le.preferredWidth = preferredWidth; le.minWidth = preferredWidth; }
            if (preferredHeight >= 0) { le.preferredHeight = preferredHeight; le.minHeight = preferredHeight; }
            if (flexibleWidth >= 0) le.flexibleWidth = flexibleWidth;
            if (flexibleHeight >= 0) le.flexibleHeight = flexibleHeight;
            if (minHeight >= 0) le.minHeight = minHeight;
        }

        private Text NewText(string name, Transform parent, string content, int size, FontStyle style, TextAnchor align)
        {
            var r = NewRect(name, parent);
            var t = r.gameObject.AddComponent<Text>();
            t.font = _font; t.text = content; t.fontSize = size; t.fontStyle = style;
            t.alignment = align; t.color = textColor; t.raycastTarget = false;
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Max(12, size / 2);
            t.resizeTextMaxSize = size;
            return t;
        }

        private Button NewButton(string name, Transform parent, string label, int size, Color color,
            UnityEngine.Events.UnityAction onClick)
        {
            var r = NewRect(name, parent);
            var img = r.gameObject.AddComponent<Image>();
            img.color = color;
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(onClick);
            var t = NewText("Text", r, label, size, FontStyle.Normal, TextAnchor.MiddleCenter);
            Stretch((RectTransform)t.transform);
            return b;
        }

        private InputField NewInputField(string name, Transform parent, string placeholder, InputField.ContentType type)
        {
            var r = NewRect("Input_" + name, parent);
            var img = r.gameObject.AddComponent<Image>();
            img.color = field;

            var text = NewText("Text", r, "", 32, FontStyle.Normal, TextAnchor.MiddleLeft);
            text.resizeTextForBestFit = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var tr = (RectTransform)text.transform;
            Stretch(tr);
            tr.offsetMin = new Vector2(20, 6);
            tr.offsetMax = new Vector2(-20, -6);

            var ph = NewText("Placeholder", r, placeholder, 32, FontStyle.Italic, TextAnchor.MiddleLeft);
            ph.color = mutedText;
            ph.resizeTextForBestFit = false;
            var pr = (RectTransform)ph.transform;
            Stretch(pr);
            pr.offsetMin = new Vector2(20, 6);
            pr.offsetMax = new Vector2(-20, -6);

            var input = r.gameObject.AddComponent<InputField>();
            input.targetGraphic = img;
            input.textComponent = text;
            input.placeholder = ph;
            input.contentType = type;
            input.lineType = InputField.LineType.SingleLine;
            return input;
        }
    }
}
