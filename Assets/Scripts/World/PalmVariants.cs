using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Gives every object named "Palm" one of the v2 low-poly variants in Resources/Palms, mixed so neighbours differ.
/// Preserves the game's Restaurant/Sway wind shader on all palm materials.
/// Only the visual mesh and materials change: name, transform and trunk colliders stay untouched.
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class PalmVariants
{
    struct Variant { public Mesh mesh; public Material[] materials; }

    static List<Variant> cache;
    static bool cacheHasSway;

    static Material[] BuildMaterials(Material[] source, Shader swayShader, Material swayTemplate)
    {
        if (source == null || source.Length == 0) return source;
        if (!swayShader) return source;

        float from = swayTemplate && swayTemplate.HasProperty("_From") ? swayTemplate.GetFloat("_From") : 0.6f;
        float to = swayTemplate && swayTemplate.HasProperty("_To") ? swayTemplate.GetFloat("_To") : 5.0f;
        float strength = swayTemplate && swayTemplate.HasProperty("_Strength") ? swayTemplate.GetFloat("_Strength") : 0.2f;
        float speed = swayTemplate && swayTemplate.HasProperty("_Speed") ? swayTemplate.GetFloat("_Speed") : 0.8f;
        float up = swayTemplate && swayTemplate.HasProperty("_Up") ? swayTemplate.GetFloat("_Up") : 0f;
        float cull = swayTemplate && swayTemplate.HasProperty("_Cull") ? swayTemplate.GetFloat("_Cull") : 2f;

        var result = new Material[source.Length];
        for (int i = 0; i < source.Length; i++)
        {
            var src = source[i];
            if (!src) { result[i] = null; continue; }
            var mat = new Material(swayShader)
            {
                name = $"Wind Palm {src.name}",
                enableInstancing = true,
                hideFlags = HideFlags.HideAndDontSave,
            };
            Color c = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor")
                    : src.HasProperty("_Color") ? src.GetColor("_Color")
                    : Color.white;
            mat.SetColor("_BaseColor", c);
            mat.SetFloat("_From", from);
            mat.SetFloat("_To", to);
            mat.SetFloat("_Strength", strength);
            mat.SetFloat("_Speed", speed);
            mat.SetFloat("_Up", up);
            mat.SetFloat("_Cull", cull);
            result[i] = mat;
        }
        return result;
    }

    static List<Variant> Variants(Material swayTemplate)
    {
        Shader swayShader = swayTemplate && swayTemplate.shader && swayTemplate.shader.name == "Restaurant/Sway"
            ? swayTemplate.shader
            : Shader.Find("Restaurant/Sway");

        if (cache != null && cache.Count > 0 && cache.All(v => v.mesh) && (cacheHasSway || !swayShader))
            return cache;

        cache = new List<Variant>();
        cacheHasSway = swayShader != null;
        foreach (var go in Resources.LoadAll<GameObject>("Palms").OrderBy(g => g.name))
        {
            var mf = go.GetComponentInChildren<MeshFilter>(true);
            var mr = go.GetComponentInChildren<MeshRenderer>(true);
            if (mf && mr && mf.sharedMesh)
            {
                cache.Add(new Variant
                {
                    mesh = mf.sharedMesh,
                    materials = BuildMaterials(mr.sharedMaterials, swayShader, swayTemplate),
                });
            }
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

    /// Returns how many palms were updated.
    public static int Apply(int seed, bool onlyUnpainted = false)
    {
        var palms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)
            .Where(t => t.name == "Palm" && t.gameObject.scene.IsValid())
            .Where(t => !onlyUnpainted || !painted.Contains(t))
            .OrderBy(t => Mathf.Round(t.position.x * 2f)).ThenBy(t => t.position.z).ToList();

        Material swayTemplate = null;
        foreach (var t in palms)
        {
            var mr = t.GetComponent<MeshRenderer>() ?? t.GetComponentInChildren<MeshRenderer>(true);
            if (!mr || mr.sharedMaterials == null) continue;
            swayTemplate = mr.sharedMaterials.FirstOrDefault(m => m && m.shader && m.shader.name == "Restaurant/Sway");
            if (swayTemplate) break;
        }

        var variants = Variants(swayTemplate);
        if (variants.Count == 0) return 0;

        var rng = new System.Random(seed);
        var bag = new List<int>();
        int last = -1, done = 0;
        foreach (var t in palms)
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
            painted.Add(t);
            last = pick;
            done++;
        }
        return done;
    }
}
