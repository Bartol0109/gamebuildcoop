using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Gives every object named "Lounger" one of the colour variants in Resources/Loungers, mixed so neighbours differ.
/// Only the mesh and materials change: name, transform and collider stay as they are.
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class LoungerVariants
{
    struct Variant { public Mesh mesh; public Material[] materials; }

    static List<Variant> cache;

    static List<Variant> Variants()
    {
        if (cache != null && cache.All(v => v.mesh)) return cache;
        cache = new List<Variant>();
        foreach (var go in Resources.LoadAll<GameObject>("Loungers").OrderBy(g => g.name))
        {
            var mf = go.GetComponentInChildren<MeshFilter>(true);
            var mr = go.GetComponentInChildren<MeshRenderer>(true);
            if (mf && mr && mf.sharedMesh) cache.Add(new Variant { mesh = mf.sharedMesh, materials = mr.sharedMaterials });
        }
        return cache;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        Apply(Random.Range(int.MinValue, int.MaxValue));
        Deferred();
    }

    static void OnLoaded(Scene s, LoadSceneMode m) { Apply(Random.Range(int.MinValue, int.MaxValue)); Deferred(); }

    static async void Deferred()
    {
        await Awaitable.NextFrameAsync();
        if (Application.isPlaying) Apply(Random.Range(int.MinValue, int.MaxValue), onlyUnpainted: true);
    }

    static readonly HashSet<Transform> painted = new HashSet<Transform>();

    /// Returns how many loungers were painted.
    public static int Apply(int seed, bool onlyUnpainted = false)
    {
        var variants = Variants();
        if (variants.Count == 0) return 0;
        var loungers = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)
            .Where(t => t.name == "Lounger" && t.gameObject.scene.IsValid())
            .Where(t => !onlyUnpainted || !painted.Contains(t))
            .OrderBy(t => Mathf.Round(t.position.x * 2f)).ThenBy(t => t.position.z).ToList();
        var rng = new System.Random(seed);
        var bag = new List<int>();
        int last = -1, done = 0;
        foreach (var t in loungers)
        {
            var mf = t.GetComponent<MeshFilter>() ?? t.GetComponentInChildren<MeshFilter>(true);
            var mr = mf ? mf.GetComponent<MeshRenderer>() : null;
            if (!mf || !mr) continue;
            if (bag.Count == 0) bag = Enumerable.Range(0, variants.Count).OrderBy(_ => rng.Next()).ToList();
            int k = bag.FindIndex(i => i != last);
            if (k < 0) k = 0;
            int pick = bag[k];
            bag.RemoveAt(k);
            mf.sharedMesh = variants[pick].mesh;
            mr.sharedMaterials = variants[pick].materials;
            foreach (var mc in t.GetComponentsInChildren<MeshCollider>(true)) mc.sharedMesh = variants[pick].mesh;
            painted.Add(t);
            last = pick;
            done++;
        }
        return done;
    }
}
