using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Shows the coloured lounger variants in the Scene view too (not saved into the scene) and lets you reshuffle them.
[InitializeOnLoad]
public static class LoungerVariantSync
{
    static LoungerVariantSync()
    {
        EditorSceneManager.sceneOpened += (s, m) => Paint(12345);
        EditorApplication.delayCall += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode) Paint(12345); };
    }

    static void Paint(int seed)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        LoungerVariants.Apply(seed);
    }

    [MenuItem("Tools/Randomize Beach Loungers")]
    static void Randomize()
    {
        int n = LoungerVariants.Apply(System.Environment.TickCount);
        Debug.Log($"Randomized {n} beach loungers.");
        SceneView.RepaintAll();
    }
}
