using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace Underveil.CharacterCreation
{
    /// <summary>
    /// Estado y lógica de la creación de personaje: familia, modelo, evolución, color y equipamiento.
    /// La UI solo llama a estos métodos y escucha <see cref="OnStateChanged"/>.
    /// </summary>
    public class CharacterCreationController : MonoBehaviour
    {
        [Serializable] public class JsonEvent : UnityEvent<string> { }

        public const string PlayerPrefsKey = "Underveil.CharacterAppearance";

        [Header("Referencias")]
        public CharacterDatabase database;
        public CharacterPreview preview;

        [Header("Opciones")]
        public BiologicalFamily startFamily = BiologicalFamily.Felidae;
        public bool loadSavedOnStart = true;
        public int maxNameLength = 16;
        [Tooltip("Escena a la que se pasa al confirmar (vacío = quedarse).")]
        public string gameplayScene = "Gameplay";
        [Tooltip("Escena del modo campaña (PlayModeChooser). Vacío = gameplayScene.")]
        public string campaignScene = "";
        [Tooltip("Escena del modo online (PlayModeChooser).")]
        public string onlineScene = "LobbyCoop";
        [Tooltip("Al confirmar, muestra la ventana CAMPAÑA / ONLINE en lugar de entrar directamente.")]
        public bool askPlayMode = true;

        /// <summary>Modo elegido en el último arranque: "campaign" u "online" (también en PlayerPrefs).</summary>
        public const string PlayModeKey = "Underveil.PlayMode";

        [Header("Modo equipamiento")]
        [Tooltip("Escena Equipamiento: sin nombre ni CONFIRMAR. Se equipa cada personaje de la colección " +
                 "del jugador; lo guarda el componente IEquipmentModeHandler del mismo GameObject.")]
        public bool equipmentMode;

        private IEquipmentModeHandler _equipmentHandler;
        public IEquipmentModeHandler EquipmentHandler =>
            _equipmentHandler ?? (_equipmentHandler = GetComponent<IEquipmentModeHandler>());

        [Header("Eventos")]
        [Tooltip("Se lanza al confirmar con el JSON del personaje. Conéctalo a tu servicio de Firebase.")]
        public JsonEvent onCharacterConfirmed = new JsonEvent();

        public event Action OnStateChanged;
        public event Action<CharacterAppearance> OnConfirmed;

        public FamilyDefinition CurrentFamily { get; private set; }
        public int ModelIndex { get; private set; }
        public int VariantIndex { get; private set; }
        public string CharacterName { get; private set; } = "";
        /// <summary>
        /// True si se está viendo la forma evolucionada. Es solo una vista previa: se evoluciona durante el combate, así que
        /// ni se guarda ni se puede cambiar su color o su equipo, y al volver a la forma base todo sigue como estaba.
        /// </summary>
        public bool Evolved { get; private set; }

        // -1 = sin objeto en ese hueco.
        private readonly Dictionary<EquipmentSlot, int> _equipIndex = new Dictionary<EquipmentSlot, int>();

        /// <summary>Modelo de la familia seleccionado (forma base, la que se guarda).</summary>
        public CharacterModelDefinition BaseModel =>
            CurrentFamily != null && CurrentFamily.HasModels
                ? CurrentFamily.models[Mathf.Clamp(ModelIndex, 0, CurrentFamily.models.Count - 1)]
                : null;

        /// <summary>Modelo que se ve: la evolución si está activada y existe.</summary>
        public CharacterModelDefinition CurrentModel =>
            BaseModel != null && Evolved && BaseModel.evolution != null ? BaseModel.evolution : BaseModel;

        public bool CanEvolve => BaseModel != null && BaseModel.evolution != null;

        public ColorVariant CurrentVariant => CurrentModel != null ? CurrentModel.GetVariant(VariantIndex) : null;

        public bool CanConfirm => CurrentModel != null && !Evolved && (equipmentMode || !string.IsNullOrWhiteSpace(CharacterName));

        private void Start()
        {
            if (database == null)
            {
                Debug.LogError("[CharacterCreation] Falta asignar el CharacterDatabase.");
                return;
            }

            ResetEquipment();
            if (equipmentMode) SelectFamily(startFamily);
            else if (loadSavedOnStart && TryLoad(out var saved)) Apply(saved);
            else SelectFamily(startFamily);
        }

        // ---------- Familia ----------
        public void SelectFamily(BiologicalFamily family)
        {
            var def = database.GetFamily(family);
            if (def == CurrentFamily && def != null) return;
            CurrentFamily = def;
            ModelIndex = 0;
            VariantIndex = 0;
            Evolved = false;
            ResetEquipment();
            if (equipmentMode) ApplySavedForCurrentModel();
            RefreshPreview(true);
        }

        // ---------- Modelo ----------
        public void NextModel() => ChangeModel(+1);
        public void PreviousModel() => ChangeModel(-1);

        private void ChangeModel(int dir)
        {
            if (CurrentFamily == null || !CurrentFamily.HasModels) return;
            LeaveEvolutionPreview();
            RememberEquipment();
            int count = CurrentFamily.models.Count;
            ModelIndex = (ModelIndex + dir + count) % count;
            VariantIndex = 0;
            DropUnavailableItems();
            if (equipmentMode) ApplySavedForCurrentModel();
            RefreshPreview(true);
        }

        // ---------- Evolución ----------
        private int _baseVariant;
        private Dictionary<EquipmentSlot, int> _baseEquip;

        /// <summary>Enseña la evolución del modelo, o vuelve a la forma base. No la elige.</summary>
        public void ToggleEvolution()
        {
            if (!CanEvolve) return;
            if (Evolved) LeaveEvolutionPreview();
            else
            {
                string color = CurrentVariant != null ? CurrentVariant.id : "";
                _baseVariant = VariantIndex;
                _baseEquip = new Dictionary<EquipmentSlot, int>(_equipIndex);
                RememberEquipment();
                Evolved = true;
                VariantIndex = Mathf.Max(0, CurrentModel.colorVariants.FindIndex(v => v.id == color));
                // Los trajes de cada forma son distintos: se quitan los que no existen en la nueva.
                DropUnavailableItems();
            }
            RefreshPreview(true);
        }

        /// <summary>Vuelve a la forma base con el color y el equipo que tenía.</summary>
        private void LeaveEvolutionPreview()
        {
            if (!Evolved) return;
            Evolved = false;
            VariantIndex = _baseVariant;
            foreach (var kv in _baseEquip) _equipIndex[kv.Key] = kv.Value;
        }

        // ---------- Color ----------
        public void SelectVariant(int index)
        {
            if (CurrentModel == null || Evolved) return;
            VariantIndex = Mathf.Clamp(index, 0, CurrentModel.colorVariants.Count - 1);
            if (preview != null) preview.ApplyVariant(VariantIndex);
            OnStateChanged?.Invoke();
        }

        // ---------- Equipamiento ----------
        /// <summary>Piezas del hueco disponibles para la forma actual (base o evolucionada).</summary>
        public List<EquipmentItem> GetItems(EquipmentSlot slot)
        {
            var result = new List<EquipmentItem>();
            if (CurrentFamily == null) return result;
            int stage = Evolved && CanEvolve ? 1 : 0;
            foreach (var item in CurrentFamily.GetItems(slot))
                if (item.stage < 0 || item.stage == stage) result.Add(item);
            return result;
        }

        public EquipmentItem GetEquipped(EquipmentSlot slot)
        {
            var items = GetItems(slot);
            int i = _equipIndex.TryGetValue(slot, out var v) ? v : -1;
            return i >= 0 && i < items.Count ? items[i] : null;
        }

        public void NextItem(EquipmentSlot slot) => CycleItem(slot, +1);
        public void PreviousItem(EquipmentSlot slot) => CycleItem(slot, -1);

        private void CycleItem(EquipmentSlot slot, int dir)
        {
            if (Evolved) return;   // vista previa
            var items = GetItems(slot);
            // Opciones: -1 (nada) + cada item.
            int total = items.Count + 1;
            int current = (_equipIndex.TryGetValue(slot, out var v) ? v : -1) + 1;
            int next = (current + dir + total) % total;
            _equipIndex[slot] = next - 1;
            if (preview != null) preview.Equip(slot, GetEquipped(slot));
            OnStateChanged?.Invoke();
        }

        private void ResetEquipment()
        {
            foreach (EquipmentSlot s in Enum.GetValues(typeof(EquipmentSlot))) _equipIndex[s] = -1;
        }

        /// <summary>Tras cambiar de forma, los índices se recolocan para mantener las piezas comunes.</summary>
        private Dictionary<EquipmentSlot, EquipmentItem> _beforeChange;
        private void DropUnavailableItems()
        {
            // Se llama después de cambiar Evolved/ModelIndex: buscamos cada pieza anterior en la lista nueva.
            if (_beforeChange == null) return;
            foreach (var kv in _beforeChange)
                _equipIndex[kv.Key] = kv.Value != null ? GetItems(kv.Key).IndexOf(kv.Value) : -1;
            _beforeChange = null;
        }

        private void RememberEquipment()
        {
            _beforeChange = new Dictionary<EquipmentSlot, EquipmentItem>();
            foreach (EquipmentSlot s in Enum.GetValues(typeof(EquipmentSlot))) _beforeChange[s] = GetEquipped(s);
        }

        // ---------- Nombre ----------
        public void SetName(string value)
        {
            value = value ?? "";
            if (value.Length > maxNameLength) value = value.Substring(0, maxNameLength);
            CharacterName = value;
            OnStateChanged?.Invoke();
        }

        // ---------- Aleatorio ----------
        public void Randomize()
        {
            var playable = new List<FamilyDefinition>();
            foreach (var f in database.families) if (f != null && f.HasModels) playable.Add(f);
            if (playable.Count == 0) return;

            CurrentFamily = playable[UnityEngine.Random.Range(0, playable.Count)];
            ModelIndex = UnityEngine.Random.Range(0, CurrentFamily.models.Count);
            Evolved = false;
            VariantIndex = UnityEngine.Random.Range(0, Mathf.Max(1, CurrentModel.colorVariants.Count));
            foreach (EquipmentSlot s in Enum.GetValues(typeof(EquipmentSlot)))
                _equipIndex[s] = UnityEngine.Random.Range(-1, GetItems(s).Count);
            RefreshPreview(true);
        }

        // ---------- Confirmar / guardar ----------
        /// <summary>El personaje elegido, siempre en su forma base (aunque se esté viendo la evolución).</summary>
        public CharacterAppearance BuildAppearance()
        {
            if (Evolved)
            {
                int variant = VariantIndex;
                var equip = new Dictionary<EquipmentSlot, int>(_equipIndex);
                LeaveEvolutionPreview();
                var chosen = BuildAppearance();
                Evolved = true;
                VariantIndex = variant;
                foreach (var kv in equip) _equipIndex[kv.Key] = kv.Value;
                return chosen;
            }
            var a = new CharacterAppearance
            {
                characterName = CharacterName.Trim(),
                family = CurrentFamily != null ? CurrentFamily.family.ToString() : "",
                modelId = BaseModel != null ? BaseModel.id : "",
                colorId = CurrentVariant != null ? CurrentVariant.id : "",
                createdAtUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };
            foreach (EquipmentSlot s in Enum.GetValues(typeof(EquipmentSlot)))
            {
                var item = GetEquipped(s);
                a.SetItemId(s, item != null ? item.id : "");
            }
            return a;
        }

        // ---------- Modo equipamiento ----------
        /// <summary>Vuelve a aplicar lo guardado para el personaje actual (p.ej. tras cargar de Firebase).</summary>
        public void ReloadSaved()
        {
            if (!equipmentMode) return;
            ApplySavedForCurrentModel();
            RefreshPreview(true);
        }

        /// <summary>Color y equipamiento guardados del modelo actual (o todo vacío).</summary>
        private void ApplySavedForCurrentModel()
        {
            _beforeChange = null;
            ResetEquipment();
            Evolved = false;
            VariantIndex = 0;
            var handler = EquipmentHandler;
            var model = BaseModel;
            if (handler == null || model == null) return;
            var a = handler.GetSaved(model.id);
            if (a == null) return;
            if (CurrentModel != null)
                VariantIndex = Mathf.Max(0, CurrentModel.colorVariants.FindIndex(v => v.id == a.colorId));
            foreach (EquipmentSlot s in Enum.GetValues(typeof(EquipmentSlot)))
            {
                string id = a.GetItemId(s);
                _equipIndex[s] = string.IsNullOrEmpty(id) ? -1 : GetItems(s).FindIndex(i => i.id == id);
            }
        }

        /// <summary>Guarda el personaje y pregunta cómo jugar (CAMPAÑA / ONLINE).</summary>
        public void Confirm()
        {
            if (!CanConfirm || equipmentMode) return;
            if (askPlayMode) { SaveAppearance(); PlayModeChooser.Show(this); }
            else ConfirmAndLoad(gameplayScene);
        }

        /// <summary>Guarda en PlayerPrefs y lanza los eventos (para Firebase) sin cambiar de escena.</summary>
        public CharacterAppearance SaveAppearance()
        {
            var appearance = BuildAppearance();
            string json = appearance.ToJson();
            PlayerPrefs.SetString(PlayerPrefsKey, json);
            PlayerPrefs.Save();
            Debug.Log("[CharacterCreation] Personaje confirmado: " + json);
            OnConfirmed?.Invoke(appearance);
            onCharacterConfirmed?.Invoke(json);
            return appearance;
        }

        /// <summary>Guarda el personaje y entra en el modo campaña.</summary>
        public void PlayCampaign()
        {
            PlayerPrefs.SetString(PlayModeKey, "campaign");
            ConfirmAndLoad(string.IsNullOrEmpty(campaignScene) ? gameplayScene : campaignScene);
        }

        /// <summary>Guarda el personaje y entra en el modo online.</summary>
        public void PlayOnline()
        {
            PlayerPrefs.SetString(PlayModeKey, "online");
            ConfirmAndLoad(string.IsNullOrEmpty(onlineScene) ? "LobbyCoop" : onlineScene);
        }

        private void ConfirmAndLoad(string sceneName)
        {
            if (!CanConfirm) return;
            SaveAppearance();
            if (!string.IsNullOrEmpty(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName))
                SceneManager.LoadScene(sceneName);
            else if (!string.IsNullOrEmpty(sceneName))
                Debug.LogWarning($"[CharacterCreation] La escena '{sceneName}' no está en Build Settings.");
        }

        public static bool TryLoad(out CharacterAppearance appearance)
        {
            appearance = CharacterAppearance.FromJson(PlayerPrefs.GetString(PlayerPrefsKey, ""));
            return appearance != null;
        }

        /// <summary>Aplica una apariencia guardada (p.ej. descargada de Firebase).</summary>
        public void Apply(CharacterAppearance a)
        {
            if (a == null) return;
            if (!Enum.TryParse(a.family, out BiologicalFamily fam)) fam = startFamily;
            CurrentFamily = database.GetFamily(fam);
            ModelIndex = 0;
            VariantIndex = 0;
            Evolved = false;
            ResetEquipment();

            if (CurrentFamily != null && CurrentFamily.HasModels)
            {
                int mi = CurrentFamily.models.FindIndex(m => m != null && m.id == a.modelId);
                ModelIndex = Mathf.Max(0, mi);
                int vi = CurrentModel.colorVariants.FindIndex(v => v.id == a.colorId);
                VariantIndex = Mathf.Max(0, vi);
                foreach (EquipmentSlot s in Enum.GetValues(typeof(EquipmentSlot)))
                {
                    string id = a.GetItemId(s);
                    _equipIndex[s] = GetItems(s).FindIndex(i => i.id == id);
                }
            }
            CharacterName = a.characterName ?? "";
            RefreshPreview(true);
        }

        private void RefreshPreview(bool rebuildModel)
        {
            if (preview != null)
            {
                if (CurrentModel == null) preview.Clear();
                else
                {
                    if (rebuildModel) preview.ShowModel(CurrentModel, VariantIndex);
                    foreach (EquipmentSlot s in Enum.GetValues(typeof(EquipmentSlot)))
                        preview.Equip(s, GetEquipped(s));
                }
            }
            OnStateChanged?.Invoke();
        }
    }
}
