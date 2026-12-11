#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underveil.Coop.EditorTools
{
    /// <summary>
    /// Menú: Underveil ▸ Coop ▸ Crear escena de mazmorra cooperativa
    /// Genera la escena completa: cámara, tablero sobre el arte, fichas, dado abajo a la derecha,
    /// botón «Cerrar turno», textos de estado y el CoopTurnManager cableado.
    /// </summary>
    public static class CoopDungeonSceneBuilder
    {
        private const string Root = "Assets/Underveil/Coop";
        private const string ArtPath = Root + "/Art/MazmorraCoop.png";
        private const string LayoutPath = Root + "/Data/DungeonLayout_Demo.asset";
        private const string ScenePath = Root + "/Scenes/CoopDungeon.unity";

        [MenuItem("Underveil/Coop/Crear escena de mazmorra cooperativa")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Root + "/Data");
            Directory.CreateDirectory(Root + "/Scenes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Cámara
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.03f, 0.07f);
            camGo.transform.position = new Vector3(0, 0, -10);

            // Layout
            var layout = AssetDatabase.LoadAssetAtPath<DungeonLayout>(LayoutPath);
            if (layout == null)
            {
                layout = ScriptableObject.CreateInstance<DungeonLayout>();
                AssetDatabase.CreateAsset(layout, LayoutPath);
            }

            // Tablero + fondo
            var boardGo = new GameObject("DungeonBoard");
            var board = boardGo.AddComponent<DungeonBoard>();
            board.layout = layout;
            var bgGo = new GameObject("Background");
            bgGo.transform.SetParent(boardGo.transform, false);
            var bg = bgGo.AddComponent<SpriteRenderer>();
            bg.sprite = LoadArt();
            board.background = bg;
            // Colocación del fondo también en editor (en runtime la recalcula el tablero)
            layout.Parse();
            if (bg.sprite != null)
            {
                var sz = bg.sprite.bounds.size;
                bgGo.transform.localPosition = new Vector3(layout.Width * 0.5f, layout.Height * 0.5f, 1);
                bgGo.transform.localScale = new Vector3(layout.Width / sz.x, layout.Height / sz.y, 1);
            }

            // Fichas
            var me = NewPawn("Pawn_Local", board, new Color(0.3f, 0.85f, 1f), new Vector2(-0.12f, 0.05f));
            var partner = NewPawn("Pawn_Partner", board, new Color(1f, 0.45f, 0.85f), new Vector2(0.12f, -0.05f));

            // UI
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif

            // Panel de estado (arriba)
            var top = Panel(canvasGo.transform, "TopBar", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -60), new Vector2(0, 120),
                            new Color(0, 0, 0, 0.55f));
            var round = Text(top, "RoundText", "Ronda 1", 44, TextAlignmentOptions.Left);
            Stretch(round.rectTransform, new Vector2(0, 0), new Vector2(0.25f, 1), new Vector2(40, 0), Vector2.zero);
            var status = Text(top, "StatusText", "Conectando…", 38, TextAlignmentOptions.Center);
            Stretch(status.rectTransform, new Vector2(0.2f, 0), new Vector2(0.8f, 1), Vector2.zero, Vector2.zero);

            // Dado (abajo a la derecha)
            var diceGo = new GameObject("Dice", typeof(RectTransform), typeof(Image), typeof(Button));
            var diceRt = (RectTransform)diceGo.transform;
            diceRt.SetParent(canvasGo.transform, false);
            diceRt.anchorMin = diceRt.anchorMax = diceRt.pivot = new Vector2(1, 0);
            diceRt.anchoredPosition = new Vector2(-50, 50);
            diceRt.sizeDelta = new Vector2(190, 190);
            var diceImg = diceGo.GetComponent<Image>();
            diceImg.color = new Color(0.97f, 0.95f, 0.9f);
            var colors = diceGo.GetComponent<Button>().colors;
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.8f);
            diceGo.GetComponent<Button>().colors = colors;
            diceGo.AddComponent<Outline>().effectColor = new Color(0.6f, 0.3f, 1f, 0.9f);
            var dice = diceGo.AddComponent<DiceView>();
            dice.body = diceRt;
            var diceLabel = Text(diceRt, "Label", "TIRAR", 30, TextAlignmentOptions.Center);
            Stretch(diceLabel.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, -50), new Vector2(0, -5));

            // Botón cerrar turno (a la izquierda del dado)
            var endGo = new GameObject("EndTurnButton", typeof(RectTransform), typeof(Image), typeof(Button));
            var endRt = (RectTransform)endGo.transform;
            endRt.SetParent(canvasGo.transform, false);
            endRt.anchorMin = endRt.anchorMax = endRt.pivot = new Vector2(1, 0);
            endRt.anchoredPosition = new Vector2(-280, 70);
            endRt.sizeDelta = new Vector2(320, 110);
            endGo.GetComponent<Image>().color = new Color(0.45f, 0.2f, 0.75f);
            var endTxt = Text(endRt, "Label", "Cerrar turno", 40, TextAlignmentOptions.Center);
            Stretch(endTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Manager
            var mgrGo = new GameObject("CoopTurnManager");
            var mgr = mgrGo.AddComponent<CoopTurnManager>();
            mgr.board = board;
            mgr.localPawn = me;
            mgr.partnerPawn = partner;
            mgr.cam = cam;
            mgr.dice = dice;
            mgr.endTurnButton = endGo.GetComponent<Button>();
            mgr.statusText = status;
            mgr.roundText = round;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            Debug.Log("[Coop] Escena creada en " + ScenePath + ". Dale a Play: sin Firebase juega contra un compañero simulado.");
        }

        private static Sprite LoadArt()
        {
            var imp = AssetImporter.GetAtPath(ArtPath) as TextureImporter;
            if (imp == null) { Debug.LogWarning("[Coop] No encuentro " + ArtPath + ". El tablero se verá sin fondo."); return null; }
            if (imp.textureType != TextureImporterType.Sprite || imp.maxTextureSize < 2048)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.maxTextureSize = 2048;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath);
        }

        private static PlayerPawn NewPawn(string name, DungeonBoard board, Color c, Vector2 offset)
        {
            var go = new GameObject(name);
            var p = go.AddComponent<PlayerPawn>();
            p.board = board;
            p.color = c;
            p.offset = offset;
            return p;
        }

        private static RectTransform Panel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return rt;
        }

        private static TextMeshProUGUI Text(Transform parent, string name, string text, float size, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            t.raycastTarget = false;
            return t;
        }

        private static void Stretch(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.offsetMin = offMin; rt.offsetMax = offMax;
        }

        private static void AddToBuildSettings(string path)
        {
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (list.Exists(s => s.path == path)) return;
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
#endif
