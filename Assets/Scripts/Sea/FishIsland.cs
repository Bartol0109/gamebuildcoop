using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// The little island where fish is sold, with both jetties and the boat. One prefab (Resources/Fish Island, made by Editor/FishIslandBuilder)
/// that comes into the restaurant scene by itself, so that scene doesn't have to be rebuilt for it.
[DefaultExecutionOrder(-20)]
public class FishIsland : MonoBehaviour
{
    const string Prefab = "Fish Island";

    public static FishIsland Instance { get; private set; }

    public Supply fish;
    public Jetty home, islet;
    public MotorBoat boat;
    /// The jetty of the cove, when CafeIsland is there.
    [System.NonSerialized] public Jetty cove;

    WaiterMotor player;
    float look;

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
        if (FindAnyObjectByType<FishIsland>() || !GameObject.Find("Beach Market")) return;
        var prefab = Resources.Load<FishIsland>(Prefab);
        if (prefab) Instantiate(prefab).name = Prefab;
    }

    void Awake()
    {
        Instance = this;
        player = FindAnyObjectByType<WaiterMotor>();
        var edge = GameObject.Find("World edge");
        if (edge) foreach (var wall in edge.GetComponentsInChildren<BoxCollider>())
        {
            wall.gameObject.layer = GameLayers.Edge;       // it has to stop him without a tray in his hand as well
            home.OpenWall(wall);
        }
        BuildEdge();
        StockManager.Instance.AddKind(fish);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    /// Ankle deep is as far as a waiter goes, here as well.
    void BuildEdge()
    {
        var root = new GameObject("Islet edge").transform;
        root.SetParent(transform, false);
        var shore = SeaSurface.Shore(true);
        int n = shore.Count / 5;
        var deep = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 p = shore[i * 5], along = (shore[(i * 5 + 1) % shore.Count] - shore[(i * 5 + shore.Count - 1) % shore.Count]).normalized, outward = new Vector2(along.y, -along.x);
            if (Vector2.Dot(outward, p - SeaSurface.Islet) < 0) outward = -outward;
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
            islet.OpenWall(box);
        }
    }

    public Jetty NearestJetty(Vector2 p)
    {
        var best = (home.Nearest(p) - p).sqrMagnitude < (islet.Nearest(p) - p).sqrMagnitude ? home : islet;
        return cove && (cove.Nearest(p) - p).sqrMagnitude < (best.Nearest(p) - p).sqrMagnitude ? cove : best;
    }

    Jetty Of(int island) => island == 2 && cove ? cove : island == 1 ? islet : home;

    void Update()
    {
        if ((look -= Time.deltaTime) > 0 || !player) return;
        look = .5f;
        if (Coop.IsGuest) return;       // the host keeps an eye on that
        // nobody is ever stranded: the boat comes after its owner
        if (boat.Owned && !boat.Taken)
        {
            Vector2 at = new Vector2(player.transform.position.x, player.transform.position.z), there = new Vector2(boat.transform.position.x, boat.transform.position.z);
            int here = SeaSurface.Nearest(at);
            // playing together it only leaves an island where nobody is
            bool needed = RemotePlayer.All.Exists(r => SeaSurface.Nearest(new Vector2(r.transform.position.x, r.transform.position.z)) == SeaSurface.Nearest(there));
            if (here != SeaSurface.Nearest(there) && !needed) boat.MoorAt(Of(here));
        }
        // shopping that fell into the water is fished out again
        foreach (var c in Carryable.All.ToArray())
        {
            if (!c.IsFree || !c.bulky || c.transform.position.y > -.75f) continue;
            var p = NearestJetty(new Vector2(c.transform.position.x, c.transform.position.z)).transform.TransformPoint(0, Jetty.Top + .05f, 4);
            c.Body.position = c.transform.position = p;
            c.Body.rotation = c.transform.rotation = Quaternion.identity;
            c.Body.linearVelocity = c.Body.angularVelocity = Vector3.zero;
            Puffs.Splash(p, 12);
        }
    }
}
