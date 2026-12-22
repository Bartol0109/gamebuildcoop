using UnityEngine;
using UnityEngine.SceneManagement;

/// The shop for scooters and robots. One prefab (Resources/Tech Market, made by Editor/TechMarketBuilder) that takes the place of
/// one pink house when the restaurant scene starts, so that scene doesn't have to be rebuilt for it.
[DefaultExecutionOrder(-20)]
public class TechMarket : MonoBehaviour
{
    const string Prefab = "Tech Market", House = "HouseD";

    /// Where that house stands, if it can't be found.
    public static readonly Vector3 Place = new Vector3(23.0625f, 0, -17.6625f);
    public const float Yaw = 170;

    public static TechMarket Instance { get; private set; }

    [Tooltip("The scooter that is for sale here.")]
    public ScooterShopDisplay scooter;
    [Tooltip("Where the next ones can stand. Their signs say that they come soon.")]
    public Transform[] scooterPlaces = new Transform[0], robotPlaces = new Transform[0];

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
        if (FindAnyObjectByType<TechMarket>() || !GameObject.Find("Beach Market")) return;
        var prefab = Resources.Load<TechMarket>(Prefab);
        if (!prefab) return;
        var house = OldHouse();
        Instantiate(prefab, house ? house.position : Place, house ? house.rotation : Quaternion.Euler(0, Yaw, 0)).name = Prefab;
        if (house) house.gameObject.SetActive(false);
    }

    /// The house that makes room.
    public static Transform OldHouse()
    {
        foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include))
            // a piece of the model has the same name as the whole house
            if (t.name == House && (!t.parent || t.parent.name != House) && (t.position - Place).sqrMagnitude < 9) return t;
        return null;
    }

    void Awake()
    {
        Instance = this;
        // scooters are sold here now and no longer in the Beach Market
        foreach (var d in FindObjectsByType<ScooterShopDisplay>(FindObjectsInactive.Include))
            if (!d.transform.IsChildOf(transform)) { d.gameObject.SetActive(false); Destroy(d.gameObject); }
        EnsureAllScooterVariants();
        SellRobots();
    }

    /// The robots on their stands are for sale, and batteries for them on the counter.
    void SellRobots()
    {
        var signs = System.Array.FindAll(GetComponentsInChildren<UnityEngine.UI.Text>(true), t => t.name == "Money");
        Transform copy = null;
        for (int i = 0; i < robotPlaces.Length && i < WaiterRobot.Names.Length; i++)
        {
            var show = robotPlaces[i].GetComponentInChildren<ShowPiece>(true);
            if (!show) continue;
            var sale = show.gameObject.AddComponent<RobotShopDisplay>();
            (sale.focus, sale.focusRadius, sale.reach, sale.glowing) = (show.focus, show.focusRadius, show.reach, show.glowing);
            DestroyImmediate(show);
            sale.variant = i;
            sale.keeper = scooter ? scooter.keeper : null;
            System.Array.Sort(signs, (a, b) => (a.transform.position - sale.transform.position).sqrMagnitude.CompareTo((b.transform.position - sale.transform.position).sqrMagnitude));
            if (signs.Length == 0) continue;
            sale.price = signs[0];
            sale.price.text = BeachClub.Whole(sale.cost);
            sale.price.fontSize = 88;
            copy = sale.price.transform.parent;
        }
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == "Tech Counter") { BatteryStand.Create(t, new Vector3(-.45f, .95f, 0), copy).keeper = scooter ? scooter.keeper : null; break; }
    }

    /// Populates the 2nd and 3rd Tech Market scooter pads at runtime if the saved Tech Market prefab
    /// has not been rebuilt via Tools/Beach Restaurant/Rebuild tech market yet.
    void EnsureAllScooterVariants()
    {
        if (scooterPlaces == null || scooterPlaces.Length < 3) return;
        ScooterVariant[] variants = { ScooterVariant.OriginalTeal, ScooterVariant.RacingRed, ScooterVariant.MidnightGold };
        var allTexts = GetComponentsInChildren<UnityEngine.UI.Text>(true);

        for (int i = 0; i < 3; i++)
        {
            var pad = scooterPlaces[i];
            if (!pad) continue;
            var existing = pad.GetComponentInChildren<ScooterShopDisplay>(true);
            if (existing)
            {
                existing.variant = variants[i];
                existing.scooterPrice = ScooterVisuals.DefaultPrice(variants[i]);
                existing.displayName = ScooterVisuals.FriendlyName(variants[i]);
                existing.parkSlotIndex = i;
                continue;
            }

            // Find the matching wall sign closest to this scooter pad (for "Money" and "Name" Text nodes)
            UnityEngine.UI.Text moneyText = null;
            UnityEngine.UI.Text nameText = null;
            float bestDist = float.MaxValue;
            foreach (var txt in allTexts)
            {
                if (txt.name != "Money") continue;
                float d = Vector3.Distance(txt.transform.position, pad.position);
                if (d < bestDist && d < 3.0f)
                {
                    bestDist = d;
                    moneyText = txt;
                    var parent = txt.transform.parent;
                    if (parent)
                    {
                        var n = parent.Find("Name");
                        if (n) nameText = n.GetComponent<UnityEngine.UI.Text>();
                    }
                }
            }

            float cost = ScooterVisuals.DefaultPrice(variants[i]);
            if (nameText) nameText.text = ScooterVisuals.SignTitle(variants[i]);
            if (moneyText)
            {
                moneyText.text = "€" + Mathf.RoundToInt(cost);
                moneyText.fontSize = 88;
            }

            var stand = new GameObject("Scooter Shop Display " + variants[i]);
            stand.layer = GameLayers.World;
            stand.transform.SetParent(pad, false);
            stand.SetActive(false); // configure fields before Awake builds visuals
            var sale = stand.AddComponent<ScooterShopDisplay>();
            sale.variant = variants[i];
            sale.scooterPrice = cost;
            sale.displayName = ScooterVisuals.FriendlyName(variants[i]);
            sale.parkSlotIndex = i;
            sale.price = moneyText;
            if (scooter)
            {
                sale.park = scooter.park;
                sale.where = scooter.where;
                sale.keeper = scooter.keeper;
            }
            stand.SetActive(true);
        }
    }

    void OnDestroy() { if (Instance == this) Instance = null; }
}
