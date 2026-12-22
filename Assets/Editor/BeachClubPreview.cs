using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Shows the Beach Club in the Scene view of Restaurant.unity, where it only comes into being when the game starts.
/// Nothing of it is saved.
[InitializeOnLoad]
public static class BeachClubPreview
{
    const string Name = "Beach Club (preview)";

    static BeachClubPreview()
    {
        if (Application.isBatchMode) return;
        EditorApplication.delayCall += Show;
        EditorSceneManager.sceneOpened += (s, m) => EditorApplication.delayCall += Show;
        EditorSceneManager.sceneClosing += (s, removing) => Remove();
        AssemblyReloadEvents.beforeAssemblyReload += Remove;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode) Remove();
            if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += Show;
        };
    }

    static void Remove()
    {
        foreach (var t in Resources.FindObjectsOfTypeAll<BeachClub>())
            if (t && t.name == Name && !EditorUtility.IsPersistent(t)) Object.DestroyImmediate(t.gameObject);
    }

    public static void Show()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || SceneManager.GetActiveScene().name != "Restaurant") return;
        Remove();
        var prefab = Resources.Load<BeachClub>("Beach Club");
        if (!prefab) return;
        var shown = Object.Instantiate(prefab);
        shown.name = Name;
        foreach (var t in shown.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
    }
}
