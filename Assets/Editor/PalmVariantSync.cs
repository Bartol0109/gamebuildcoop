using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Shows the mixed palm variants in the Scene view too (not saved into the scene) and lets you reshuffle them.
[InitializeOnLoad]
public static class PalmVariantSync
{
    static PalmVariantSync()
    {
        EditorSceneManager.sceneOpened += (s, m) => Paint(54321);
        EditorApplication.delayCall += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode) Paint(54321); };
    }

    static void Paint(int seed)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        PalmVariants.Apply(seed);
    }

    [MenuItem("Tools/Randomize Beach Palms")]
    static void Randomize()
    {
        int n = PalmVariants.Apply(System.Environment.TickCount);
        Debug.Log($"Randomized {n} beach palms.");
        SceneView.RepaintAll();
    }
}
