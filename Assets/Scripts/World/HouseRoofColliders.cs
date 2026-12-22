using UnityEngine;
using UnityEngine.SceneManagement;

/// Ensures every HouseA-HouseG solid mesh uses its up-to-date FBX mesh (walls + sloped hip roof + chimney)
/// as a static non-convex MeshCollider, even if the scene still holds older cached wall-only collider assets.
public static class HouseRoofColliders
{
    public static bool IsHouseSolidMesh(MeshFilter mf)
    {
        if (!mf || !mf.sharedMesh) return false;
        string name = mf.sharedMesh.name;
        if (name.Length != 6 || !name.StartsWith("House")) return false;
        char c = name[5];
        return c >= 'A' && c <= 'G';
    }

    public static bool SyncOn(MeshFilter mf, bool immediate)
    {
        if (!IsHouseSolidMesh(mf)) return false;

        var go = mf.gameObject;
        var mesh = mf.sharedMesh;
        var existing = go.GetComponents<MeshCollider>();

        bool hasCurrent = false;
        bool hasStale = false;
        PhysicsMaterial material = null;

        for (int i = 0; i < existing.Length; i++)
        {
            var c = existing[i];
            if (!material && c.sharedMaterial) material = c.sharedMaterial;
            if (!hasCurrent && c.sharedMesh == mesh && !c.convex && c.enabled)
                hasCurrent = true;
            else
                hasStale = true;
        }

        if (hasCurrent && !hasStale) return false;

        bool keptOne = false;
        for (int i = 0; i < existing.Length; i++)
        {
            var c = existing[i];
            if (!keptOne && c.sharedMesh == mesh && !c.convex && c.enabled)
            {
                keptOne = true;
                continue;
            }
            if (immediate) Object.DestroyImmediate(c);
            else Object.Destroy(c);
        }

        if (!keptOne)
        {
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = false;
            if (material) mc.sharedMaterial = material;
        }

        return true;
    }

    public static int ApplyAll()
    {
        int updated = 0;
        var filters = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include);
        for (int i = 0; i < filters.Length; i++)
            if (SyncOn(filters[i], false))
                updated++;
        return updated;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Install();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Install();

    static void Install()
    {
        int updated = ApplyAll();
        if (updated > 0)
            Debug.Log($"REPORT HouseRoofColliders: updated {updated} house roof collider(s) at runtime.");

        // FishIsland spawns in AfterSceneLoad as well; run one deferred pass next frame so HouseF is always covered.
        if (!FishIsland.Instance && GameObject.Find("Beach Market"))
        {
            var runner = new GameObject("HouseRoofCollidersRunner") { hideFlags = HideFlags.HideAndDontSave };
            runner.AddComponent<DeferredSync>();
        }
    }

    sealed class DeferredSync : MonoBehaviour
    {
        void Start()
        {
            int updated = ApplyAll();
            if (updated > 0)
                Debug.Log($"REPORT HouseRoofColliders: updated {updated} late-spawned house roof collider(s).");
            Destroy(gameObject);
        }
    }
}
