#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underveil.CoopBoard.EditorTools
{
    /// <summary>
    /// El tablero se genera al darle a Play, así que las escenas no lo guardan. Para verlo también en el editor, aquí se
    /// genera una vista previa al abrir una sala y al salir de Play. No se guarda y no marca la escena como modificada.
    /// </summary>
    [InitializeOnLoad]
    public static class DungeonBoardPreview
    {
        static DungeonBoardPreview()
        {
            EditorSceneManager.sceneOpened += (scene, mode) => EditorApplication.delayCall += Refresh;
            EditorApplication.playModeStateChanged += state => { if (state == PlayModeStateChange.EnteredEditMode) Refresh(); };
            EditorApplication.delayCall += Refresh;   // al arrancar Unity y tras compilar
        }

        private static void Refresh()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var board in root.GetComponentsInChildren<DungeonBoard3D>())
                        if (board.transform.Find("_Built") == null) board.Rebuild();
            }
        }
    }
}
#endif
