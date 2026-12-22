using UnityEngine;
using UnityEngine.SceneManagement;

/// Changes scenes. In the editor this works even before the scenes are listed in the build settings.
public static class SceneLoader
{
    public const string Restaurant = "Restaurant", MainMenu = "MainMenu", BeachCafe = "BeachCafe";

    public static void Load(string scene)
    {
        SaveGame.Now();
        if (Coop.Active && scene != Restaurant) Coop.Leave(null);
        Time.timeScale = 1;
        AudioListener.pause = false;
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode($"Assets/Scenes/{scene}.unity", new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(scene);
#endif
    }

    public static void Quit()
    {
        SaveGame.Now();
        Coop.Leave(null);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
