using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BeastInstincts.Admin.EditorTools
{
    /// <summary>
    /// Menú: BeastInstincts ▸ Administrador ▸ Generar escena.
    /// Crea (o regenera) la escena CharacterAdmin con una cámara y el componente
    /// CharacterAdminUI, y la añade a Build Settings.
    /// </summary>
    public static class CharacterAdminSceneBuilder
    {
        private const string ScenePath = "Assets/BeastInstincts/Admin/Scenes/CharacterAdmin.unity";

        [MenuItem("BeastInstincts/Administrador/Generar escena")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.07f, 0.09f, 1f);
            camGo.AddComponent<AudioListener>();

            var admin = new GameObject("CharacterAdmin");
            admin.AddComponent<CharacterAdminUI>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild(ScenePath);
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("BeastInstincts", "Escena creada en " + ScenePath, "OK");
        }

        [MenuItem("BeastInstincts/Administrador/Abrir carpeta de datos locales")]
        public static void OpenLocalData()
        {
            EditorUtility.RevealInFinder(Path.Combine(Application.persistentDataPath, "characters.json"));
        }

        private static void AddSceneToBuild(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == path)) return;
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
