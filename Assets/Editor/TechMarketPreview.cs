using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Shows the Tech Market in the Scene view of Restaurant.unity, where it only comes into being when the game starts.
/// Nothing of it is saved, and the pink house is only hidden from view.
[InitializeOnLoad]
public static class TechMarketPreview
{
    const string Name = "Tech Market (preview)";

    static TechMarketPreview()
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
        foreach (var t in Resources.FindObjectsOfTypeAll<TechMarket>())
            if (t && t.name == Name && !EditorUtility.IsPersistent(t)) Object.DestroyImmediate(t.gameObject);
    }

    public static void Show()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || SceneManager.GetActiveScene().name != "Restaurant") return;
        Remove();
        var prefab = Resources.Load<TechMarket>("Tech Market");
        var house = TechMarket.OldHouse();
        if (!prefab || !house) return;
        var shown = Object.Instantiate(prefab, house.position, house.rotation);
        shown.name = Name;
        if (shown.scooter) shown.scooter.BuildEditorPreview();
        foreach (var t in shown.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
        SceneVisibilityManager.instance.Hide(house.gameObject, true);
        foreach (var d in Object.FindObjectsByType<ScooterShopDisplay>(FindObjectsInactive.Include))
            if (d != shown.scooter) SceneVisibilityManager.instance.Hide(d.gameObject, true);
    }
}
