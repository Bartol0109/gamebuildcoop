using UnityEngine;
using UnityEngine.SceneManagement;

/// The third island, out to sea from the rental beach: a little wooden bar with a covered terrace and a few houses behind it.
/// One prefab (Resources/Cafe Island, made by Editor/CafeIslandBuilder) that comes into the restaurant scene by itself, like the fish island.
/// Who works in the bar and how it is bought is in CoveBar, who lives here in CoveLife.
[DefaultExecutionOrder(-19)]
public class CafeIsland : MonoBehaviour
{
    const string Prefab = "Cafe Island";
    /// How far from the nearest beach the boat may go now that there is a third island to drive to.
    const float FarOut = 100;

    public static CafeIsland Instance { get; private set; }

    public Jetty jetty;
    public Transform coffeePlace;
    public Transform[] fridgePlaces;
    [Tooltip("Where people can walk, and who may live here.")]
    public UnityEngine.AI.NavMeshData floor;
    public GameObject[] residents = new GameObject[0];

    UnityEngine.AI.NavMeshDataInstance ground;
    void OnEnable() { if (floor) ground = UnityEngine.AI.NavMesh.AddNavMeshData(floor); }
    void OnDisable() => ground.Remove();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
        Install();
    }

    static void Loaded(Scene scene, LoadSceneMode mode) => Install();

    static void Install()
    {
        if (FindAnyObjectByType<CafeIsland>() || !GameObject.Find("Beach Market")) return;
        var prefab = Resources.Load<CafeIsland>(Prefab);
        if (prefab) Instantiate(prefab).name = Prefab;
    }

    void Awake()
    {
        Instance = this;
        BuildEdge();
        if (!GetComponent<CoveLife>()) gameObject.AddComponent<CoveLife>();
    }

    void Start()
    {
        var fish = FishIsland.Instance;
        if (!fish) return;
        fish.cove = jetty;
        if (fish.boat) fish.boat.farthest = Mathf.Max(fish.boat.farthest, FarOut);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    /// Ankle deep is as far as a waiter goes, here as well; the jetty is the way out.
    void BuildEdge()
    {
        var root = new GameObject("Cove edge").transform;
        root.SetParent(transform, false);
        var shore = SeaSurface.CoveShore;
        int n = shore.Count / 5;
        var deep = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 p = shore[i * 5], along = (shore[(i * 5 + 1) % shore.Count] - shore[(i * 5 + shore.Count - 1) % shore.Count]).normalized, outward = new Vector2(along.y, -along.x);
            if (Vector2.Dot(outward, p - SeaSurface.Cove) < 0) outward = -outward;
            p += outward * 2.5f;
            deep[i] = new Vector3(p.x, 0, p.y);
        }
        for (int i = 0; i < n; i++)
        {
            Vector3 a = deep[i], b = deep[(i + 1) % n];
            var wall = new GameObject("Edge") { layer = GameLayers.Edge };
            wall.transform.SetParent(root, false);
            wall.transform.SetPositionAndRotation((a + b) / 2, Quaternion.LookRotation(b - a));
            var box = wall.AddComponent<BoxCollider>();
            box.size = new Vector3(.5f, 12, (b - a).magnitude + .5f);
            jetty.OpenWall(box);
        }
    }
}
