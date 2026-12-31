#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using Underveil.CharacterCreation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Underveil.CoopBoard.EditorTools
{
    /// <summary>
    /// Menú: Underveil ▸ Coop Board ▸ Crear escena de mazmorra 3D  /  Crear sala del jefe
    /// Genera materiales, animador, tablero 3D, personajes, luces + bloom, UI y gestor de turnos.
    /// La mazmorra tiene puertas futuristas ('D' lleva a la sala del jefe, 'P' sellada).
    /// Se puede relanzar: reutiliza los assets ya generados (tus cambios en el tema y el mapa se conservan).
    /// </summary>
    public static class CoopBoardSceneBuilder
    {
        private const string Root = "Assets/Underveil/CoopBoard";
        private const string Gen = Root + "/Generated";
        private const string ScenePath = Root + "/Scenes/" + DungeonWorld.Main + ".unity";
        private static string PathOf(string scene) => Root + "/Scenes/" + scene + ".unity";

        /// <summary>Una sala (escena) del mundo: su mapa, su partida y su aspecto.</summary>
        private class Room
        {
            public string scene, layoutAsset, map, matchId, variant;
            public bool boss;
            public char mustHave;   // carácter que tiene que tener su mapa (si no, se sustituye)
        }

        private static readonly Room[] Rooms =
        {
            new Room { scene = DungeonWorld.Main, layoutAsset = "DungeonLayout.asset", map = DungeonLayout.MainMap, matchId = "demo-coop", mustHave = 'D' },
            new Room { scene = DungeonWorld.Boss, layoutAsset = "BossRoomLayout.asset", map = DungeonLayout.BossRoomMap, matchId = "demo-coop-boss", boss = true, mustHave = 'K' },
            new Room { scene = DungeonWorld.Rect, layoutAsset = "RectRoomLayout.asset", map = DungeonLayout.RectRoomMap, matchId = "demo-coop-rect", mustHave = 'D' },
            new Room { scene = DungeonWorld.Stairs, layoutAsset = "StairsRoomLayout.asset", map = DungeonLayout.StairsRoomMap, matchId = "demo-coop-lift0", mustHave = 'E' },
            new Room { scene = DungeonWorld.Lower, layoutAsset = "LowerRoomLayout.asset", map = DungeonLayout.LowerRoomMap, matchId = "demo-coop-lift-1", mustHave = 'E', variant = "Abyss" },
            new Room { scene = DungeonWorld.Floor1, layoutAsset = "Floor1RoomLayout.asset", map = DungeonLayout.Floor1RoomMap, matchId = "demo-coop-lift1", mustHave = 'E', variant = "Frost" },
            new Room { scene = DungeonWorld.UpperRect, layoutAsset = "UpperRectRoomLayout.asset", map = DungeonLayout.UpperRectRoomMap, matchId = "demo-coop-lift2", mustHave = 'E', variant = "Ember" },
            new Room { scene = DungeonWorld.BossBlue, layoutAsset = "BossRoomLayout.asset", map = DungeonLayout.BossRoomMap, matchId = "demo-coop-boss-blue", boss = true, mustHave = 'K', variant = "Frost" },
            new Room { scene = DungeonWorld.BossGreen, layoutAsset = "BossRoomLayout.asset", map = DungeonLayout.BossRoomMap, matchId = "demo-coop-boss-green", boss = true, mustHave = 'K', variant = "Toxic" },
            // Planta 4: copias de otras salas y el jefe final
            new Room { scene = DungeonWorld.Floor4, layoutAsset = "LowerRoomLayout.asset", map = DungeonLayout.LowerRoomMap, matchId = "demo-coop-f4-lift", mustHave = 'E', variant = "Abyss" },
            new Room { scene = DungeonWorld.Floor4Hall, layoutAsset = "RectRoomLayout.asset", map = DungeonLayout.RectRoomMap, matchId = "demo-coop-f4-hall", mustHave = 'D' },
            new Room { scene = DungeonWorld.Floor4Vault, layoutAsset = "Floor1RoomLayout.asset", map = DungeonLayout.Floor1RoomMap, matchId = "demo-coop-f4-vault", mustHave = 'E', variant = "Frost" },
            new Room { scene = DungeonWorld.FinalBoss, layoutAsset = "BossRoomLayout.asset", map = DungeonLayout.BossRoomMap, matchId = "demo-coop-boss-final", boss = true, mustHave = 'K' },
            // Salas trampa: dos por planta, con los colores de las brasas y del residuo
            Trap(1, 0), Trap(1, 1), Trap(2, 0), Trap(2, 1), Trap(3, 0), Trap(3, 1), Trap(4, 0), Trap(4, 1),
            // Combate contra los enemigos de los cofres
            new Room { scene = DungeonWorld.Ambush, layoutAsset = "BossRoomLayout.asset", map = DungeonLayout.BossRoomMap, matchId = "demo-coop-ambush", boss = true, mustHave = 'K' },
        };

        private static Room Trap(int floor, int index) => new Room
        {
            scene = DungeonWorld.TrapScene(floor, index), layoutAsset = "TrapRoomLayout.asset", map = DungeonLayout.TrapRoomMap,
            matchId = $"demo-coop-trap{floor}{index}", mustHave = 'A', variant = index == 0 ? "Ember" : "Toxic",
        };

        private static Room RoomOf(string scene) => System.Array.Find(Rooms, r => r.scene == scene);

        private static void BuildRoom(string scene)
        {
            var r = RoomOf(scene);
            var layout = LoadOrCreateLayout(Root + "/" + r.layoutAsset, r.map, r.mustHave);
            BuildBoardScene(r, layout);
        }

        // Animaciones Mixamo del proyecto (se buscan por nombre)
        private static readonly string[] IdleNames = { "Great Sword Idle", "Idle" };
        private static readonly string[] WalkNames = { "Walking", "Walk" };

        [MenuItem("Underveil/Coop Board/Crear escena de mazmorra 3D", priority = 0)]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildRoom(DungeonWorld.Main);
            // Las salas a las que llevan puertas y ascensor tienen que existir para poder usarlas
            bool built = false;
            foreach (var r in Rooms)
                if (r.scene != DungeonWorld.Main && !File.Exists(PathOf(r.scene))) { BuildRoom(r.scene); built = true; }
            if (built) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Underveil/Coop Board/Regenerar todas las salas", priority = 20)]
        public static void BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var r in Rooms) if (r.scene != DungeonWorld.Main) BuildRoom(r.scene);
            BuildRoom(DungeonWorld.Main);   // la última: queda abierta
        }

        /// <summary>
        /// Genera todas las salas sin diálogos (para compilar en CI: GitHub Actions / GameCI).
        /// Las escenas generadas se añaden a Build Settings.
        /// </summary>
        public static void BuildAllForCI()
        {
            foreach (var r in Rooms) if (r.scene != DungeonWorld.Main) BuildRoom(r.scene);
            BuildRoom(DungeonWorld.Main);
            AssetDatabase.SaveAssets();
            Debug.Log("[CoopBoard] Salas generadas para la build: " + string.Join(", ", System.Array.ConvertAll(Rooms, r => r.scene)));
        }

        [MenuItem("Underveil/Coop Board/Crear sala del jefe", priority = 1)]
        public static void BuildBossRoom() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildRoom(DungeonWorld.Boss); }

        [MenuItem("Underveil/Coop Board/Crear sala alargada", priority = 2)]
        public static void BuildRectRoom() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildRoom(DungeonWorld.Rect); }

        [MenuItem("Underveil/Coop Board/Crear sala del ascensor", priority = 3)]
        public static void BuildStairsRoom() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildRoom(DungeonWorld.Stairs); }

        [MenuItem("Underveil/Coop Board/Crear plantas del ascensor y jefes extra", priority = 4)]
        public static void BuildElevatorFloors()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildRoom(DungeonWorld.Lower);
            BuildRoom(DungeonWorld.Floor1);
            BuildRoom(DungeonWorld.UpperRect);
            BuildRoom(DungeonWorld.BossBlue);
            BuildRoom(DungeonWorld.BossGreen);
        }

        private static void BuildBoardScene(Room room, DungeonLayout layout)
        {
            string scenePath = PathOf(room.scene), matchId = room.matchId;
            bool bossRoom = room.boss;
            // Crear tema/materiales reimporta assets y puede invalidar la referencia al mapa:
            // guardamos su ruta y lo recargamos justo antes de montar el tablero.
            string layoutPath = AssetDatabase.GetAssetPath(layout);
            string layoutMap = layout.map;
            Directory.CreateDirectory(Gen);
            Directory.CreateDirectory(Root + "/Scenes");
            var theme = BuildTheme();
            if (!string.IsNullOrEmpty(room.variant)) theme = ThemeVariant(theme, room.variant);
            var controller = BuildAnimator();
            var avatars = FindAvatars();
            var db = FindAsset<CharacterDatabase>();
            if (db == null) Debug.LogWarning("[CoopBoard] No encuentro ninguna CharacterDatabase: los personajes no tendrán modelo.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupLighting(theme);

            // Tablero
            var boardGo = new GameObject("DungeonBoard3D");
            var board = boardGo.AddComponent<DungeonBoard3D>();
            if (!string.IsNullOrEmpty(layoutPath)) layout = AssetDatabase.LoadAssetAtPath<DungeonLayout>(layoutPath);
            if (layout == null)
            {
                Debug.LogError($"[CoopBoard] No se pudo recargar el mapa {layoutPath}; uso una copia en memoria.");
                layout = ScriptableObject.CreateInstance<DungeonLayout>();
                layout.map = layoutMap;
            }
            Debug.Log($"[CoopBoard] Tablero de {Path.GetFileNameWithoutExtension(scenePath)} con {AssetDatabase.GetAssetPath(layout)} ({DungeonLayoutSize(layout)})");
            board.layout = layout;
            board.theme = theme;
            if (DungeonWorld.TryBoss(room.scene, out var bossInfo)) board.bossColor = bossInfo.color;
            board.Rebuild();

            // Cámara
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.fieldOfView = 38f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.012f, 0.016f, 0.02f);
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            var rig = camGo.AddComponent<BoardCameraRig>();
            rig.board = board;
            // colocación inicial para verla en el editor
            camGo.transform.rotation = Quaternion.Euler(rig.pitch, 0, 0);
            camGo.transform.position = board.Center - camGo.transform.forward * 34f;

            SetupPostProcessing();

            // Personajes
            var me = NewCharacter("Player_Local", board, db, controller, avatars, theme.neonCyan, new Vector3(-0.25f, 0, 0.1f));
            var mate = NewCharacter("Player_Partner", board, db, controller, avatars, new Color(1f, 0.4f, 0.85f), new Vector3(0.25f, 0, -0.1f));

            if (bossRoom) BuildBossBattle(board, rig, cam, me, mate, db, theme, matchId, room.scene);
            else
            {
                // Dado 3D (se coloca solo en la esquina inferior derecha de la cámara)
                var diceGo = new GameObject("Dice3D");
                var dice = diceGo.AddComponent<Dice3D>();
                dice.cam = cam;
                dice.glowColor = theme.neonPurple;

                var ui = BuildUI(theme);

                var mgr = new GameObject("CoopBoardTurnManager").AddComponent<CoopBoardTurnManager>();
                mgr.board = board;
                mgr.cameraRig = rig;
                mgr.localCharacter = me;
                mgr.partnerCharacter = mate;
                mgr.database = db;
                mgr.dice = dice;
                mgr.endTurnButton = ui.endTurn;
                mgr.statusText = ui.status;
                mgr.roundText = ui.round;
                mgr.matchId = matchId;
                // Las puertas se resuelven con DungeonWorld; bossScene es el respaldo solo en la sala inicial
                mgr.bossScene = room.scene == DungeonWorld.Main ? DungeonWorld.Boss : "";
            }

            EditorSceneManager.SaveScene(scene, scenePath);
            AddToBuildSettings(scenePath);
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
            Debug.Log($"[CoopBoard] Escena creada: {scenePath}. Animador: {(controller != null ? "OK" : "sin clips")}, avatars: {avatars.Length}.");
        }

        /// <summary>
        /// Sala del jefe: sin dado de tablero ni casillas. Dado numérico del jefe, bandejas de dados de combate
        /// (jugador abajo, jefe arriba), interfaz de combate (se crea al arrancar) y BossBattleManager.
        /// </summary>
        private static void BuildBossBattle(DungeonBoard3D board, BoardCameraRig rig, Camera cam, BoardCharacter me, BoardCharacter mate,
                                            CharacterDatabase db, DungeonTheme theme, string matchId, string sceneName)
        {
            rig.minZoom = 0.8f;   // sala pequeña: casi sin zoom

            var bossDie = new GameObject("BossMoveDie").AddComponent<Dice3D>();
            bossDie.cam = cam;
            bossDie.viewport = new Vector2(0.45f, 0.7f);
            bossDie.size = 0.6f;
            bossDie.bodyColor = new Color(0.25f, 0.04f, 0.06f);
            bossDie.pipColor = new Color(1f, 0.3f, 0.35f);
            bossDie.glowColor = new Color(1f, 0.15f, 0.2f);

            var playerTray = new GameObject("PlayerDiceTray").AddComponent<Underveil.CoopBoard.Combat.CombatDiceTray>();
            playerTray.cam = cam;
            playerTray.viewport = new Vector2(0.45f, 0.2f);

            var bossTray = new GameObject("BossDiceTray").AddComponent<Underveil.CoopBoard.Combat.CombatDiceTray>();
            bossTray.cam = cam;
            bossTray.viewport = new Vector2(0.45f, 0.7f);

            var go = new GameObject("BossBattle");
            var ui = go.AddComponent<Underveil.CoopBoard.Combat.BossBattleUI>();
            ui.neonA = theme.neonPurple;
            ui.neonB = theme.neonCyan;
            var mgr = go.AddComponent<Underveil.CoopBoard.Combat.BossBattleManager>();
            mgr.board = board;
            mgr.cameraRig = rig;
            mgr.localCharacter = me;
            mgr.partnerCharacter = mate;
            mgr.database = db;
            mgr.bossMoveDie = bossDie;
            mgr.playerTray = playerTray;
            mgr.bossTray = bossTray;
            mgr.ui = ui;
            mgr.matchId = matchId;
            mgr.returnScene = DungeonWorld.Main;
            if (DungeonWorld.TryBoss(sceneName, out var info))
            {
                mgr.bossName = info.name;
                mgr.returnScene = info.returnScene;
                bossDie.bodyColor = new Color(info.color.r * 0.25f, info.color.g * 0.25f, info.color.b * 0.25f, 1f);
                bossDie.pipColor = Color.Lerp(info.color, Color.white, 0.3f);
                bossDie.glowColor = info.color;
            }
        }

        // ─────────────────────────── Variantes de tema ───────────────────────────

        /// <summary>
        /// Copia del tema con otros colores de neón, antorchas, ambiente y suelo/muro teñidos,
        /// para que una sala tenga "algo distinto" sin cambiar sus piezas.
        /// </summary>
        private static DungeonTheme ThemeVariant(DungeonTheme baseTheme, string key)
        {
            string path = $"{Gen}/DungeonTheme_{key}.asset";
            var v = AssetDatabase.LoadAssetAtPath<DungeonTheme>(path);
            if (v == null) { v = ScriptableObject.CreateInstance<DungeonTheme>(); AssetDatabase.CreateAsset(v, path); }
            EditorUtility.CopySerialized(baseTheme, v);

            Color floorTint, wallTint;
            switch (key)
            {
                case "Frost":   // hielo: cian/azul, luz fría
                    v.neonCyan = new Color(0.3f, 0.9f, 1f); v.neonPurple = new Color(0.35f, 0.45f, 1f);
                    v.torchColor = new Color(0.55f, 0.8f, 1f); v.ambient = new Color(0.08f, 0.12f, 0.22f); v.fogColor = new Color(0.03f, 0.05f, 0.1f);
                    floorTint = new Color(0.78f, 0.88f, 1f); wallTint = new Color(0.7f, 0.8f, 0.95f);
                    break;
                case "Ember":   // brasas: naranja/rojo
                    v.neonCyan = new Color(1f, 0.6f, 0.2f); v.neonPurple = new Color(1f, 0.25f, 0.35f);
                    v.torchColor = new Color(1f, 0.45f, 0.15f); v.ambient = new Color(0.2f, 0.09f, 0.08f); v.fogColor = new Color(0.09f, 0.04f, 0.03f);
                    floorTint = new Color(1f, 0.85f, 0.78f); wallTint = new Color(0.95f, 0.78f, 0.72f);
                    break;
                case "Toxic":   // tóxico: verde ácido
                    v.neonCyan = new Color(0.4f, 1f, 0.45f); v.neonPurple = new Color(0.75f, 1f, 0.2f);
                    v.torchColor = new Color(0.7f, 1f, 0.4f); v.ambient = new Color(0.07f, 0.16f, 0.08f); v.fogColor = new Color(0.03f, 0.08f, 0.04f);
                    floorTint = new Color(0.82f, 0.95f, 0.82f); wallTint = new Color(0.75f, 0.9f, 0.75f);
                    break;
                default:        // "Abyss": morado oscuro
                    v.neonCyan = new Color(0.65f, 0.4f, 1f); v.neonPurple = new Color(1f, 0.3f, 0.8f);
                    v.torchColor = new Color(0.85f, 0.5f, 1f); v.ambient = new Color(0.12f, 0.07f, 0.2f); v.fogColor = new Color(0.05f, 0.02f, 0.08f);
                    floorTint = new Color(0.82f, 0.75f, 0.95f); wallTint = new Color(0.72f, 0.66f, 0.85f);
                    break;
            }
            v.floor = TintedCopy(baseTheme.floor, $"M_Floor_{key}", floorTint);
            v.floorAlt = TintedCopy(baseTheme.floorAlt, $"M_FloorAlt_{key}", floorTint * 0.9f);
            v.wall = TintedCopy(baseTheme.wall, $"M_Wall_{key}", wallTint);
            v.wallTop = TintedCopy(baseTheme.wallTop, $"M_WallTop_{key}", wallTint * 0.95f);
            v.runeCircle = TintedCopy(baseTheme.runeCircle, $"M_RuneCircle_{key}", Color.white, "_EmissionColor", v.neonCyan * v.neonIntensity * 0.5f);
            EditorUtility.SetDirty(v);
            AssetDatabase.SaveAssets();
            return v;
        }

        private static Material TintedCopy(Material src, string name, Color baseColor, string extraProp = null, Color extraColor = default)
        {
            if (src == null) return null;
            string path = $"{Gen}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
            else m.CopyPropertiesFromMaterial(src);
            var c = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white;
            m.SetColor("_BaseColor", new Color(c.r * baseColor.r, c.g * baseColor.g, c.b * baseColor.b, c.a));
            if (extraProp != null && m.HasProperty(extraProp)) m.SetColor(extraProp, extraColor);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ─────────────────────────── Tema (texturas + materiales) ───────────────────────────

        private static DungeonTheme BuildTheme()
        {
            var theme = LoadOrCreate<DungeonTheme>(Root + "/DungeonTheme.asset");
            theme.floor = theme.floor ?? MatAsset("M_Floor", DungeonMaterials.Lit(TexAsset("T_Cobble1", DungeonTextures.Cobble(512, 1)), 0.65f, new Color(0.62f, 0.6f, 0.66f)));
            theme.floorAlt = theme.floorAlt ?? MatAsset("M_FloorAlt", DungeonMaterials.Lit(TexAsset("T_Cobble2", DungeonTextures.Cobble(512, 2)), 0.72f, new Color(0.55f, 0.53f, 0.6f)));
            theme.wall = theme.wall ?? MatAsset("M_Wall", DungeonMaterials.Lit(TexAsset("T_Bricks", DungeonTextures.Bricks(512, 3)), 0.25f, new Color(0.5f, 0.5f, 0.56f)));
            theme.wallTop = theme.wallTop ?? MatAsset("M_WallTop", DungeonMaterials.Lit(TexAsset("T_Cobble3", DungeonTextures.Cobble(256, 4)), 0.35f, new Color(0.42f, 0.42f, 0.48f)));
            var waterTex = TexAsset("T_Water", DungeonTextures.Water(256, 5));
            theme.water = theme.water ?? MatAsset("M_Water", DungeonMaterials.Emissive(waterTex, theme.neonGreen * 1.6f, 0.95f, new Color(0.1f, 0.6f, 0.2f)));
            theme.bridge = theme.bridge ?? MatAsset("M_Bridge", DungeonMaterials.Lit(TexAsset("T_Planks", DungeonTextures.Planks(256, 6)), 0.3f, new Color(0.55f, 0.5f, 0.5f)));
            theme.wood = theme.wood ?? MatAsset("M_Wood", DungeonMaterials.Lit(TexAsset("T_Wood", DungeonTextures.Planks(256, 7)), 0.2f, new Color(0.55f, 0.35f, 0.2f)));
            theme.metal = theme.metal ?? MatAsset("M_Copper", DungeonMaterials.Lit(null, 0.75f, new Color(0.62f, 0.38f, 0.22f), 0.9f));
            theme.runeCircle = theme.runeCircle ?? MatAsset("M_RuneCircle", DungeonMaterials.Decal(TexAsset("T_RuneCircle", DungeonTextures.RuneCircle(1024, 8), true), theme.neonCyan * theme.neonIntensity * 0.5f));
            theme.highlight = theme.highlight ?? MatAsset("M_Highlight", DungeonMaterials.Decal(TexAsset("T_TileGlow", DungeonTextures.TileGlow(128), true), theme.neonGreen * 2.5f));
            theme.banner = theme.banner ?? MatAsset("M_Banner", DungeonMaterials.Lit(null, 0.1f, new Color(0.35f, 0.1f, 0.4f)));
            // Tonos claros para que la piedra se lea bien (se reajustan aunque ya existieran)
            Tint(theme.floor, new Color(1f, 0.98f, 1.02f), 0.6f);
            Tint(theme.floorAlt, new Color(0.9f, 0.88f, 0.95f), 0.68f);
            Tint(theme.wall, new Color(0.85f, 0.85f, 0.92f), 0.2f);
            Tint(theme.wallTop, new Color(0.8f, 0.8f, 0.88f), 0.3f);
            Tint(theme.bridge, new Color(0.9f, 0.85f, 0.85f), 0.3f);
            Tint(theme.wood, new Color(0.85f, 0.6f, 0.4f), 0.2f);
            if (theme.water != null)
            {
                theme.water.SetColor("_BaseColor", new Color(0.15f, 0.55f, 0.22f));
                theme.water.SetColor("_EmissionColor", theme.neonGreen * 0.7f);
                EditorUtility.SetDirty(theme.water);
            }
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            return theme;
        }

        private static void Tint(Material m, Color c, float smooth)
        {
            if (m == null) return;
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
        }

        private static Texture2D TexAsset(string name, Texture2D tex, bool alpha = false)
        {
            string path = $"{Gen}/{name}.png";
            if (!File.Exists(path))
            {
                File.WriteAllBytes(path, tex.EncodeToPNG());
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.wrapMode = alpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                imp.alphaIsTransparency = alpha;
                imp.anisoLevel = 4;
                imp.SaveAndReimport();
            }
            Object.DestroyImmediate(tex);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material MatAsset(string name, Material m)
        {
            string path = $"{Gen}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) { Object.DestroyImmediate(m); return existing; }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ─────────────────────────── Animación ───────────────────────────

        private static AnimatorController BuildAnimator()
        {
            string path = Gen + "/AC_BoardCharacter.controller";
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (existing != null) return existing;

            var idle = FindClip(IdleNames);
            var walk = FindClip(WalkNames);
            if (idle == null && walk == null) { Debug.LogWarning("[CoopBoard] No encuentro clips de Idle/Walking."); return null; }

            var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var sm = ac.layers[0].stateMachine;
            var sIdle = sm.AddState("Idle"); sIdle.motion = idle ?? walk;
            var sWalk = sm.AddState("Walk"); sWalk.motion = walk ?? idle;
            sm.defaultState = sIdle;

            var toWalk = sIdle.AddTransition(sWalk);
            toWalk.hasExitTime = false; toWalk.duration = 0.12f;
            toWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            var toIdle = sWalk.AddTransition(sIdle);
            toIdle.hasExitTime = false; toIdle.duration = 0.18f;
            toIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            AssetDatabase.SaveAssets();
            return ac;
        }

        private static AnimationClip FindClip(string[] names)
        {
            foreach (var n in names)
                foreach (var guid in AssetDatabase.FindAssets(n + " t:Model"))
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid);
                    if (!Path.GetFileNameWithoutExtension(p).StartsWith(n)) continue;
                    MakeLooping(p);
                    var clip = AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                    if (clip != null) return clip;
                }
            return null;
        }

        private static void MakeLooping(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) return;
            var clips = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
            bool changed = false;
            foreach (var c in clips)
                if (!c.loopTime) { c.loopTime = true; c.lockRootPositionXZ = true; c.keepOriginalPositionY = true; changed = true; }
            if (!changed) return;
            mi.clipAnimations = clips;
            mi.SaveAndReimport();
        }

        private static Avatar[] FindAvatars() =>
            AssetDatabase.FindAssets("t:Avatar")
                .Select(g => AssetDatabase.GUIDToAssetPath(g))
                .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<Avatar>())
                .Where(a => a != null && a.isHuman)
                .Distinct().ToArray();

        // ─────────────────────────── Luz y post ───────────────────────────

        private static void SetupLighting(DungeonTheme theme)
        {
            RenderSettings.skybox = null;
            var rigGo = new GameObject("Lighting");
            var main = new GameObject("MainLight").AddComponent<Light>();
            main.transform.SetParent(rigGo.transform, false);
            var fill = new GameObject("FillLight").AddComponent<Light>();
            fill.transform.SetParent(rigGo.transform, false);
            var rig = rigGo.AddComponent<SceneLightingRig>();
            rig.mainLight = main;
            rig.fillLight = fill;
            rig.Apply();
        }

        private static void SetupPostProcessing()
        {
            string path = Gen + "/VP_Dungeon.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            var bloom = Get<Bloom>(profile);
            bloom.intensity.Override(0.9f);
            bloom.threshold.Override(1.1f);
            bloom.scatter.Override(0.65f);
            Get<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
            var color = Get<ColorAdjustments>(profile);
            color.postExposure.Override(0.9f);
            color.contrast.Override(8f);
            color.saturation.Override(10f);
            var vig = Get<Vignette>(profile);
            vig.intensity.Override(0.22f);
            vig.color.Override(new Color(0.08f, 0f, 0.15f));
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var vol = new GameObject("PostProcess").AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        private static T Get<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var c)) return c;
            c = profile.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        // ─────────────────────────── Personajes ───────────────────────────

        private static BoardCharacter NewCharacter(string name, DungeonBoard3D board, CharacterDatabase db,
                                                   RuntimeAnimatorController ac, Avatar[] avatars, Color ring, Vector3 offset)
        {
            var go = new GameObject(name);
            var c = go.AddComponent<BoardCharacter>();
            c.board = board;
            c.database = db;
            c.controller = ac;
            c.avatars = avatars;
            c.ringColor = ring;
            c.cellOffset = offset;
            c.scale = 0.95f;
            return c;
        }

        // ─────────────────────────── UI ───────────────────────────

        private struct UIRefs { public Button endTurn; public TMP_Text status, round; public Transform canvas; }

        private static UIRefs BuildUI(DungeonTheme theme)
        {
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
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
            var purple = new Color(0.16f, 0.07f, 0.26f, 0.88f);

            // Barra superior
            var top = Rect(canvasGo.transform, "TopBar", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -130), Vector2.zero);
            var topImg = top.gameObject.AddComponent<Image>();
            topImg.color = new Color(0.03f, 0.02f, 0.06f, 0.75f);
            topImg.raycastTarget = false;
            var round = Text(top, "RoundText", "Ronda 1", 46, TextAlignmentOptions.Left, theme.neonCyan);
            Stretch(round.rectTransform, Vector2.zero, new Vector2(0.25f, 1), new Vector2(40, 0), Vector2.zero);
            var status = Text(top, "StatusText", "Conectando…", 38, TextAlignmentOptions.Center, Color.white);
            Stretch(status.rectTransform, new Vector2(0.2f, 0), new Vector2(0.8f, 1), Vector2.zero, Vector2.zero);

            // Etiqueta bajo el dado 3D
            var lblRt = Rect(canvasGo.transform, "DiceLabel", new Vector2(1, 0), new Vector2(1, 0), Vector2.zero, Vector2.zero);
            lblRt.pivot = new Vector2(1, 0);
            lblRt.sizeDelta = new Vector2(260, 50);
            lblRt.anchoredPosition = new Vector2(-55, 25);
            var lbl = Text(lblRt, "Label", "TIRAR DADO", 30, TextAlignmentOptions.Center, theme.neonCyan);
            Stretch(lbl.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Cerrar turno
            var endRt = Rect(canvasGo.transform, "EndTurnButton", new Vector2(1, 0), new Vector2(1, 0), Vector2.zero, Vector2.zero);
            endRt.pivot = new Vector2(1, 0);
            endRt.sizeDelta = new Vector2(330, 110);
            endRt.anchoredPosition = new Vector2(-330, 60);
            endRt.gameObject.AddComponent<Image>().color = purple;
            var endBtn = endRt.gameObject.AddComponent<Button>();
            endRt.gameObject.AddComponent<Outline>().effectColor = theme.neonPurple;
            var endTxt = Text(endRt, "Label", "Cerrar turno", 40, TextAlignmentOptions.Center, Color.white);
            Stretch(endTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            return new UIRefs { endTurn = endBtn, status = status, round = round, canvas = canvasGo.transform };
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = offMin; rt.offsetMax = offMax;
            return rt;
        }

        private static TextMeshProUGUI Text(Transform parent, string name, string text, float size, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.text = text; t.fontSize = size; t.alignment = align; t.color = color; t.raycastTarget = false;
            return t;
        }

        private static void Stretch(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = offMin; rt.offsetMax = offMax;
        }

        // ─────────────────────────── Utilidades ───────────────────────────

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        private static string DungeonLayoutSize(DungeonLayout l) { l.Parse(); return $"{l.Width}x{l.Height}"; }

        private static DungeonLayout LoadOrCreateLayout(string path, string defaultMap, char mustHave = '\0')
        {
            var a = AssetDatabase.LoadAssetAtPath<DungeonLayout>(path);
            if (a == null)
            {
                a = ScriptableObject.CreateInstance<DungeonLayout>();
                a.map = defaultMap;
                AssetDatabase.CreateAsset(a, path);
            }
            // Si el asset tiene un mapa de otro tamaño (p. ej. el de la sala inicial), se corrige
            if (!DungeonLayout.SameSize(a.map, defaultMap) || (mustHave != '\0' && !a.map.Contains(mustHave.ToString())))
            {
                Debug.LogWarning($"[CoopBoard] {path} tenía un mapa de otro tamaño: se sustituye por el de su sala.");
                a.map = defaultMap;
            }
            a.Parse();
            EditorUtility.SetDirty(a);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CoopBoard] Mapa {path} ({a.Width}x{a.Height}):\n{a.map}");
            return a;
        }

        private static T FindAsset<T>() where T : Object
        {
            var g = AssetDatabase.FindAssets("t:" + typeof(T).Name).FirstOrDefault();
            return g == null ? null : AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g));
        }

        private static void AddToBuildSettings(string path)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (list.Exists(s => s.path == path)) return;
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
#endif
