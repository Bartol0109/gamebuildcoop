using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// The big beach in the west with its loungers for rent. People of the island (IslandLife) come to the stand, pay and lie down.
/// The money goes to the man at the stand until the player buys the business from him (BeachSeller).
/// One prefab (Resources/Beach Club, made by Editor/BeachClubBuilder) that comes into the restaurant scene by itself.
[DefaultExecutionOrder(-10)]
public class BeachClub : MonoBehaviour
{
    const string Prefab = "Beach Club";

    public static BeachClub Instance { get; private set; }

    [Header("Business")]
    public float price = 8000;
    [Tooltip("What one lounger with its umbrella costs.")]
    public float fee = 10;
    [Tooltip("More than this are never rented in one day, so a day brings 300 at most.")]
    public int perDay = 30;
    [Tooltip("From the first to the last guest of the day.")]
    public Vector2 hours = new Vector2(9.6f, 18.5f);
    [Tooltip("Seconds in the sun.")]
    public Vector2 stay = new Vector2(150, 260);
    [Tooltip("So many more people are out on the island.")]
    public int morePeople = 6;

    [Header("Parts")]
    public BeachSeller seller;
    public Transform desk;
    public Transform[] loungers = new Transform[0];
    public Text today, earned;
    public NavMeshData floor;
    [Tooltip("Where this sand and the old beach meet: pairs of a place there and a place here.")]
    public Vector3[] bridges = new Vector3[0];

    public bool Owned { get; private set; }
    /// Rented today.
    public int Rented { get; private set; }
    /// What the player got out of it today.
    public float Earned { get; private set; }
    public int Lying => taken.Count;
    public Vector3 Desk => desk.position;

    readonly HashSet<Transform> taken = new HashSet<Transform>();
    readonly List<NavMeshLinkInstance> links = new List<NavMeshLinkInstance>();
    NavMeshDataInstance ground;
    int coming, day;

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
        if (FindAnyObjectByType<BeachClub>() || !GameObject.Find("Beach Market")) return;
        var prefab = Resources.Load<BeachClub>(Prefab);
        if (prefab) Instantiate(prefab).name = Prefab;
    }

    void Awake() => Instance = this;

    void OnEnable()
    {
        if (floor) ground = NavMesh.AddNavMeshData(floor);
        for (int i = 0; i + 1 < bridges.Length; i += 2)
            links.Add(NavMesh.AddLink(new NavMeshLinkData { startPosition = bridges[i], endPosition = bridges[i + 1], width = 2.6f, bidirectional = true, costModifier = -1 }));
    }

    void OnDisable()
    {
        foreach (var l in links) NavMesh.RemoveLink(l);
        links.Clear();
        ground.Remove();
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        MoveEdge();
        day = DayCycle.Instance ? DayCycle.Instance.Day : 1;
        Write();
    }

    /// The invisible wall in the water goes round the new sand as well.
    void MoveEdge()
    {
        var edge = GameObject.Find("World edge");
        if (!edge) return;
        foreach (Transform old in edge.transform) old.gameObject.SetActive(false);
        var shore = SeaSurface.Shore(false);
        int n = shore.Count / 5;
        var deep = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 p = shore[i * 5];
            Vector2 along = (shore[(i * 5 + 1) % shore.Count] - shore[(i * 5 + shore.Count - 1) % shore.Count]).normalized, outward = new Vector2(along.y, -along.x);
            p += outward * 2.6f;
            deep[i] = new Vector3(p.x, 0, p.y);
        }
        for (int i = 0; i < n; i++)
        {
            Vector3 a = deep[i], b = deep[(i + 1) % n];
            var wall = new GameObject("Edge") { layer = GameLayers.Edge };
            wall.transform.SetParent(edge.transform, false);
            wall.transform.SetPositionAndRotation((a + b) / 2, Quaternion.LookRotation(b - a));
            var box = wall.AddComponent<BoxCollider>();
            box.size = new Vector3(.5f, 12, (b - a).magnitude + .5f);
            if (FishIsland.Instance) FishIsland.Instance.home.OpenWall(box);
        }
    }

    void Update()
    {
        var clock = DayCycle.Instance;
        if (!clock || clock.Day == day) return;
        day = clock.Day;
        Rented = 0;
        Earned = 0;
        Write();
    }

    // ------------------------------------------------------------------ guests
    /// They come spread over the day. What the rain took away comes later, as long as there is still sun.
    public bool Wanted
    {
        get
        {
            var clock = DayCycle.Instance;
            if (!clock || Weather.Raining || clock.Hour < hours.x || clock.Hour > hours.y + .7f || taken.Count >= loungers.Length) return false;
            float due = perDay * Mathf.InverseLerp(hours.x, hours.y, clock.Hour);
            return Rented + coming < Mathf.Min(perDay, Mathf.CeilToInt(due));
        }
    }

    public bool Reserve(out Transform lounger)
    {
        lounger = null;
        int from = Random.Range(0, loungers.Length);
        for (int i = 0; i < loungers.Length && !lounger; i++)
        {
            var t = loungers[(from + i) % loungers.Length];
            if (!taken.Contains(t)) lounger = t;
        }
        if (!lounger) return false;
        taken.Add(lounger);
        coming++;
        return true;
    }

    /// Somebody at the stand pays for the lounger he reserved.
    public void Pay()
    {
        coming--;
        Rented++;
        if (Owned)
        {
            Earned += fee;
            RestaurantEconomy.Instance.Add(fee);
            GameAudio.Play(Sfx.Cash, Desk);
            if (Rented == perDay) GameUI.Say($"Beach sold out for today: {Whole(Earned)}");
        }
        Write();
    }

    /// Somebody who had paid already lies on it again, in a game that was just loaded.
    public void Occupy(Transform lounger) => taken.Add(lounger);
    public bool Taken(Transform lounger) => taken.Contains(lounger);

    public void Leave(Transform lounger, bool paid)
    {
        taken.Remove(lounger);
        if (!paid) coming--;
    }

    // ------------------------------------------------------------------ the business
    public bool Buy()
    {
        if (Owned || RestaurantEconomy.Instance.Balance < price) return false;
        RestaurantEconomy.Instance.Add(-price);
        Owned = true;
        Write();
        return true;
    }

    public void Restore(bool owned, int rented, float earnedToday)
    {
        (Owned, Rented, Earned) = (owned, rented, earnedToday);
        Write();
    }

    public static string Whole(float amount) => "€" + amount.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);

    void Write()
    {
        if (today) today.text = Rented >= perDay ? "SOLD OUT TODAY" : $"Rented today: {Rented}";
        if (earned) earned.text = Owned ? $"Earned: {Whole(Earned)}" : "BUSINESS FOR SALE";
    }
}
