using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Keeps HouseA-HouseG roof colliders synced in the open scene and Resources/Fish Island.prefab
/// without rebuilding the whole scene or losing manual scene edits.
[InitializeOnLoad]
public static class HouseRoofColliderSync
{
    const string IsletPrefab = "Assets/Resources/Fish Island.prefab";

    static HouseRoofColliderSync()
    {
        EditorApplication.delayCall += Sync;
        EditorSceneManager.sceneOpened += (_, _) => EditorApplication.delayCall += Sync;
        EditorApplication.playModeStateChanged += st =>
        {
            if (st == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += Sync;
        };
    }

    [MenuItem("Tools/Sync House Roof Colliders")]
    static void SyncMenu() => Sync();

    static void Sync()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        int sceneUpdated = SyncOpenScene();
        int prefabUpdated = SyncIsletPrefab();

        if (sceneUpdated > 0 || prefabUpdated > 0)
            Debug.Log($"REPORT HouseRoofColliderSync: updated {sceneUpdated} house(s) in open scene and {prefabUpdated} in {IsletPrefab}.");
    }

    static int SyncOpenScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return 0;

        int updated = 0;
        var filters = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include);
        for (int i = 0; i < filters.Length; i++)
            if (HouseRoofColliders.SyncOn(filters[i], true))
                updated++;

        if (updated > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        return updated;
    }

    static int SyncIsletPrefab()
    {
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(IsletPrefab)) return 0;

        var root = PrefabUtility.LoadPrefabContents(IsletPrefab);
        if (!root) return 0;

        int updated = 0;
        try
        {
            var filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
                if (HouseRoofColliders.SyncOn(filters[i], true))
                    updated++;

            if (updated > 0)
                PrefabUtility.SaveAsPrefabAsset(root, IsletPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return updated;
    }
}
