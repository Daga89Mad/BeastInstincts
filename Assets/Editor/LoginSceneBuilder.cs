// Assets/Editor/LoginSceneBuilder.cs
//
// Menú Tools > Beast Instincts > Crear escena de Login
// Crea Assets/Scenes/Login.unity con la pantalla de login y la pone la
// primera en Build Settings, por delante de CharacterCreation y del resto.

using System.Linq;
using BeastInstincts.Auth;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BeastInstincts.EditorTools
{
    public static class LoginSceneBuilder
    {
        const string RutaEscena = "Assets/Scenes/Login.unity";

        [MenuItem("Tools/Beast Instincts/Crear escena de Login")]
        public static void Crear()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (System.IO.File.Exists(RutaEscena) &&
                !EditorUtility.DisplayDialog("Escena de Login",
                    "Ya existe Assets/Scenes/Login.unity. ¿Quieres sobrescribirla?", "Sobrescribir", "Cancelar"))
                return;

            System.IO.Directory.CreateDirectory("Assets/Scenes");
            var escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camara = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camara.tag = "MainCamera";
            var cam = camara.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.07f, 0.10f);
            cam.orthographic = true;

            var login = new GameObject("Login", typeof(LoginScreen));
            login.GetComponent<LoginScreen>().escenaSiguiente = "CharacterCreation";

            EditorSceneManager.SaveScene(escena, RutaEscena);
            PonerPrimeraEnBuild();
            Debug.Log("[Login] Escena creada en " + RutaEscena + " y puesta la primera en Build Settings.");
        }

        [MenuItem("Tools/Beast Instincts/Poner Login como escena inicial")]
        public static void PonerPrimeraEnBuild()
        {
            var resto = EditorBuildSettings.scenes.Where(s => s.path != RutaEscena).ToList();
            resto.Insert(0, new EditorBuildSettingsScene(RutaEscena, true));
            EditorBuildSettings.scenes = resto.ToArray();
        }
    }
}
