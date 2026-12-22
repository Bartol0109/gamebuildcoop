using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Everything for the bottled drinks: a small fridge for each under the bar, the three big ones for the store, the crates in the shop and on the computer.
/// One prefab (Resources/Drinks Bar, made by Editor/DrinksBuilder) that comes into the restaurant by itself and takes the place of the old fridges.
public class DrinksBar : MonoBehaviour
{
    const string Prefab = "Drinks Bar";

    public static DrinksBar Instance { get; private set; }

    [System.Serializable]
    public class Drink
    {
        public Supply supply;
        [Range(0, 1), Tooltip("How many guests want one.")]
        public float chance = .2f;
        [Tooltip("Bottles on the first day.")]
        public int start = 18;
    }

    public Drink[] drinks;
    public BottleFridge[] small;
    [Tooltip("What drinks are delivered in.")]
    public SupplyBox crate;

    [Header("The big fridges")]
    public SupplyRack store;
    [Tooltip("One for each fridge, in the order of the places of the rack. The last place, the wine, is at the bottom of all of them.")]
    public Transform[] doors;
    public Text[] labels;
    public float opens = 2.6f, angle = 100;

    [Header("In the shop")]
    public Transform shelf;
    [Tooltip("Where it stands, as seen from the middle of the shop.")]
    public Vector3 shelfPlace = new Vector3(3.786f, .004f, -2.46f);
    public float shelfTurn = -90;

    float[] open;
    bool[] wide;
    PlayerInteractor player;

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
        if (FindAnyObjectByType<DrinksBar>() || !GameObject.Find("Beach Market") || !FindAnyObjectByType<BartenderAI>(FindObjectsInactive.Include)) return;
        var prefab = Resources.Load<DrinksBar>(Prefab);
        if (prefab) Instantiate(prefab).name = Prefab;
    }

    void Awake()
    {
        Instance = this;
        open = new float[doors.Length];
        wide = new bool[doors.Length];
        // the old fridges were only for show
        foreach (var t in FindObjectsByType<Transform>())
            if ((t.name == "BottleFridge" || t.name == "ColaFridge") && t.parent && t.parent.name == "Bar") t.gameObject.SetActive(false);

        var orders = OrderManager.Instance;
        foreach (var d in drinks)
        {
            StockManager.Instance.AddKind(d.supply, d.start, true);
            if (!orders.menu.Any(m => m.product == d.supply.drink)) orders.menu = orders.menu.Append(new OrderManager.MenuItem { product = d.supply.drink, chance = d.chance, most = 1 }).ToArray();
        }
        foreach (var web in FindObjectsByType<WebShop>(FindObjectsInactive.Include)) web.Add(drinks.Select(d => d.supply));

        // the bay of the shop that was still empty
        var shop = GameObject.Find("Beach Market").transform;
        var inside = shop.Find("Inside");
        var goods = inside.Find("Goods");
        if (goods.Find("Soon") is { } soon && soon) soon.gameObject.SetActive(false);
        shelf.SetParent(goods, false);
        shelf.SetPositionAndRotation(inside.TransformPoint(shelfPlace), inside.rotation * Quaternion.Euler(0, shelfTurn, 0));

        StockManager.Instance.Changed += Count;
        Count();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (StockManager.Instance) StockManager.Instance.Changed -= Count;
    }

    public BottleFridge For(Product drink) => small.FirstOrDefault(f => f.Drink == drink);

    void Count()
    {
        for (int i = 0; i < labels.Length; i++)
        {
            var s = store.places[Mathf.Min(i, store.places.Length - 1)].supply;
            labels[i].text = $"{s.displayName}  {StockManager.Instance.Portions(s)}";
        }
    }

    void Update()
    {
        if (!player && !(player = FindAnyObjectByType<PlayerInteractor>())) return;
        Vector3 to = store.transform.InverseTransformPoint(player.transform.position);
        var box = to.z > 0 && to.magnitude < opens ? player.Holds<SupplyBox>() : null;
        var wine = store.places[store.places.Length - 1].supply;
        for (int i = 0; i < doors.Length; i++)
        {
            var mine = store.places[i].supply;
            bool want = Wanted(mine) || Wanted(wine);
            if (want != wide[i]) { wide[i] = want; GameAudio.Play(want ? Sfx.Snap : Sfx.Place, doors[i].position + Vector3.up); }
            if (!want && open[i] <= 0) continue;
            open[i] = Mathf.MoveTowards(open[i], want ? 1 : 0, Time.deltaTime / .45f);
            doors[i].localRotation = Quaternion.Euler(0, angle * Mathf.SmoothStep(0, 1, open[i]), 0);
        }
        bool Wanted(Supply s) => SupplyRack.Unpacks(s) || box && box.cargo.Any(c => c.supply == s);
    }
}
