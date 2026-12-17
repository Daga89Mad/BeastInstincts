// Assets/Editor/MenuSceneBuilder.cs
//
// Menú Tools > Beast Instincts > Crear escenas de menú y salas
// Crea (o vuelve a crear) estas escenas en Assets/Scenes:
//   · MenuPrincipal.unity   → MenuPrincipalScreen
//   · Equipamiento.unity    → copia de CharacterCreation en modo equipamiento
//                              (+ EquipamientoPersonajes, que guarda en Firestore)
//   · SeleccionEquipo.unity → SeleccionEquipoScreen (3 personajes + sala)
// Cambia la escena de Login para que vaya a MenuPrincipal y ordena Build
// Settings: Login, MenuPrincipal, Equipamiento, SeleccionEquipo y el resto.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using BeastInstincts.Auth;
using BeastInstincts.Personajes;
using BeastInstincts.Salas;
using BeastInstincts.UI;
using Underveil.CharacterCreation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BeastInstincts.EditorTools
{
    public static class MenuSceneBuilder
    {
        const string Carpeta = "Assets/Scenes";
        const string RutaLogin = Carpeta + "/Login.unity";
        const string RutaMenu = Carpeta + "/MenuPrincipal.unity";
        const string RutaEquipamiento = Carpeta + "/Equipamiento.unity";
        const string RutaSeleccion = Carpeta + "/SeleccionEquipo.unity";
        const string RutaCreacion = "Assets/Underveil/CharacterCreation/Scenes/CharacterCreation.unity";
        const string RutaBaseDatos = "Assets/Underveil/CharacterCreation/Data/CharacterDatabase.asset";

        static readonly Color ColorFondo = new Color(0.08f, 0.07f, 0.10f);

        [MenuItem("Tools/Beast Instincts/Crear escenas de menú y salas")]
        public static void Crear()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var existentes = new[] { RutaMenu, RutaEquipamiento, RutaSeleccion }.Where(File.Exists).ToList();
            if (existentes.Count > 0 && !EditorUtility.DisplayDialog("Escenas de menú",
                    "Ya existen:\n" + string.Join("\n", existentes) + "\n\n¿Quieres sobrescribirlas?", "Sobrescribir", "Cancelar"))
                return;

            Directory.CreateDirectory(Carpeta);
            var baseDatos = AssetDatabase.LoadAssetAtPath<CharacterDatabase>(RutaBaseDatos);
            if (baseDatos == null)
                Debug.LogWarning("[Menú] No se encontró " + RutaBaseDatos + ". Asigna la base de datos a mano en SeleccionEquipo.");

            CrearMenu();
            CrearSeleccion(baseDatos);
            if (!CrearEquipamiento()) return;
            ApuntarLoginAlMenu();
            OrdenarBuildSettings();

            EditorSceneManager.OpenScene(RutaMenu);
            Debug.Log("[Menú] Escenas MenuPrincipal, Equipamiento y SeleccionEquipo creadas y añadidas a Build Settings.");
        }

        static void CrearMenu()
        {
            var escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camara(ortografica: true);
            new GameObject("MenuPrincipal", typeof(MenuPrincipalScreen));
            EditorSceneManager.SaveScene(escena, RutaMenu);
        }

        static void CrearSeleccion(CharacterDatabase baseDatos)
        {
            var escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camara(ortografica: false);

            var luz = new GameObject("Directional Light", typeof(Light));
            var l = luz.GetComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.2f;
            l.shadows = LightShadows.Soft;
            // Desde delante y arriba (la cámara está en +Z mirando a -Z).
            luz.transform.rotation = Quaternion.Euler(35f, 200f, 0f);

            var go = new GameObject("SeleccionEquipo", typeof(SeleccionEquipoScreen));
            go.GetComponent<SeleccionEquipoScreen>().database = baseDatos;
            EditorSceneManager.SaveScene(escena, RutaSeleccion);
        }

        static bool CrearEquipamiento()
        {
            if (!File.Exists(RutaCreacion))
            {
                Debug.LogError("[Menú] No existe " + RutaCreacion + ": no se puede crear la escena Equipamiento.");
                return false;
            }
            if (File.Exists(RutaEquipamiento)) AssetDatabase.DeleteAsset(RutaEquipamiento);
            if (!AssetDatabase.CopyAsset(RutaCreacion, RutaEquipamiento))
            {
                Debug.LogError("[Menú] No se pudo copiar CharacterCreation a " + RutaEquipamiento);
                return false;
            }

            var escena = EditorSceneManager.OpenScene(RutaEquipamiento, OpenSceneMode.Single);
            var controlador = Object.FindFirstObjectByType<CharacterCreationController>();
            if (controlador == null)
            {
                Debug.LogError("[Menú] La escena CharacterCreation no tiene CharacterCreationController.");
                return false;
            }
            controlador.equipmentMode = true;
            controlador.askPlayMode = false;
            controlador.loadSavedOnStart = false;
            if (controlador.GetComponent<EquipamientoPersonajes>() == null)
                controlador.gameObject.AddComponent<EquipamientoPersonajes>();
            EditorUtility.SetDirty(controlador);
            EditorSceneManager.MarkSceneDirty(escena);
            EditorSceneManager.SaveScene(escena);
            return true;
        }

        static void ApuntarLoginAlMenu()
        {
            if (!File.Exists(RutaLogin))
            {
                Debug.LogWarning("[Menú] No existe " + RutaLogin + ". Créala con Tools > Beast Instincts > Crear escena de Login.");
                return;
            }
            var escena = EditorSceneManager.OpenScene(RutaLogin, OpenSceneMode.Single);
            var login = Object.FindFirstObjectByType<LoginScreen>();
            if (login != null && login.escenaSiguiente != "MenuPrincipal")
            {
                login.escenaSiguiente = "MenuPrincipal";
                EditorUtility.SetDirty(login);
                EditorSceneManager.MarkSceneDirty(escena);
                EditorSceneManager.SaveScene(escena);
            }
        }

        static void OrdenarBuildSettings()
        {
            var primeras = new List<string> { RutaLogin, RutaMenu, RutaEquipamiento, RutaSeleccion }.Where(File.Exists).ToList();
            var lista = primeras.Select(p => new EditorBuildSettingsScene(p, true)).ToList();
            lista.AddRange(EditorBuildSettings.scenes.Where(s => !primeras.Contains(s.path)));
            EditorBuildSettings.scenes = lista.ToArray();
        }

        static void Camara(bool ortografica)
        {
            var go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            go.tag = "MainCamera";
            var cam = go.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ColorFondo;
            cam.orthographic = ortografica;
            if (!ortografica)
            {
                cam.fieldOfView = 30f;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 100f;
                go.transform.SetPositionAndRotation(new Vector3(0f, 0.9f, 8f), Quaternion.Euler(0f, 180f, 0f));
            }
        }
    }
}
