using UnityEditor;
using UnityEditor.SceneManagement;

namespace ProjectTest.Menu.Editor
{
    public static class MainMenuSetup
    {
        [MenuItem("Tools/Project Test/Open Main Menu")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        }

        [MenuItem("Tools/Project Test/Open Main Menu", true)]
        private static bool CanOpen() => !EditorApplication.isPlayingOrWillChangePlaymode;
    }
}
