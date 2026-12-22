using System.Linq;
using UnityEditor;

/// Makes sure a build starts with the menu and contains the restaurant. Scenes added by hand stay in the list.
static class SceneList
{
    static readonly string[] Needed = { "Assets/Scenes/MainMenu.unity", "Assets/Scenes/Restaurant.unity", "Assets/Scenes/BeachCafe.unity" };

    [InitializeOnLoadMethod]
    static void Check() => EditorApplication.delayCall += () =>
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var list = EditorBuildSettings.scenes.ToList();
        bool changed = false;
        for (int i = Needed.Length - 1; i >= 0; i--)
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(Needed[i]) || list.Any(s => s.path == Needed[i])) continue;
            list.Insert(0, new EditorBuildSettingsScene(Needed[i], true));
            changed = true;
        }
        if (changed) EditorBuildSettings.scenes = list.ToArray();
    };
}
