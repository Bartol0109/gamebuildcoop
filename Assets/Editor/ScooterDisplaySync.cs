using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Places the Beach Market "Scooter Shop Display" as a real object in the open Restaurant scene
/// (once, then saves the scene) and rebuilds its non-saved edit-mode preview so the scooter, mat
/// and €1000 sign are always visible in Scene view. Play mode builds the real display itself.
[InitializeOnLoad]
public static class ScooterDisplaySync
{
    static ScooterDisplaySync()
    {
        EditorApplication.delayCall += Sync;
        EditorSceneManager.sceneOpened += (s, m) => EditorApplication.delayCall += Sync;
        EditorApplication.playModeStateChanged += st =>
        {
            if (st == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += Sync;
        };
    }

    static void Sync()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        var display = Object.FindAnyObjectByType<ScooterShopDisplay>(FindObjectsInactive.Include);
        if (!display)
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.name != "Restaurant") return;
            var market = GameObject.Find("Beach Market");
            if (!market) return;
            var inside = market.transform.Find("Inside") ?? market.transform;
            display = ScooterShopDisplay.CreateAt(inside);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("REPORT ScooterDisplaySync: placed Scooter Shop Display under Beach Market/Inside and saved Restaurant.unity.");
        }

        foreach (var d in Object.FindObjectsByType<ScooterShopDisplay>(FindObjectsInactive.Include))
            if (!d.transform.Find(ScooterShopDisplay.EditorPreviewName))
                d.BuildEditorPreview();
    }

    [MenuItem("Tools/Rebuild Scooter Display Preview")]
    static void Rebuild()
    {
        foreach (var d in Object.FindObjectsByType<ScooterShopDisplay>(FindObjectsInactive.Include))
            d.BuildEditorPreview();
    }
}
