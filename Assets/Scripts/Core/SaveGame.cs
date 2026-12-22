using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Keeps the progress in one file: money, day, reputation, stock and everything that was bought. It saves by itself
/// every half minute, after a purchase, every morning and on the way out. The waiter comes back where he stood, the tray where
/// it was left, and the people on the island and at the tables where they were, with what they had ordered.
public class SaveGame : MonoBehaviour
{
    [Serializable]
    public class Data
    {
        public int version = 1, day;
        [Tooltip("When it was written, in ticks, and the job of the player: -1 in a game from before that was kept.")]
        public long saved;
        public int role = -1;
        public PlayerRole Role => Enum.IsDefined(typeof(PlayerRole), role) ? (PlayerRole)role : PlayerRole.DefaultPlayer;
        public float hour;
        public WeatherKind weather;
        public DayScreen.Result today;
        public int cents, tipCents;
        public float reputation;
        [Tooltip("The reputation at the end of the day before, -1 in a game from before that counted.")]
        public float yesterday = -1;
        public int happy, neutral, angry, walkedOut;
        public List<Stock> stock = new List<Stock>();
        [Tooltip("Beers left in the keg under the tap, -1 without a keg.")]
        public int keg = -1;
        public bool boat, beach;
        public int beachRented;
        public float beachEarned;
        [Tooltip("The bar on the cafe island, and the hour when it was bought if that was today.")]
        public bool coveBar;
        public float coveBarFrom;
        public List<Scooter> scooters = new List<Scooter>();

        [Tooltip("Which colour, -1 without a robot.")]
        public int robot = -1;
        public bool robotOn;
        public float robotCharge;
        public int batteries;

        public List<string> rods = new List<string>();
        public List<Stock> baits = new List<Stock>(), fish = new List<Stock>();

        [Tooltip("False in a game saved before the waiter and the people were kept.")]
        public bool world;
        public Vector3 player, tray;
        public float yaw, pitch;
        public bool trayDown;
        public List<IslandLife.Out> outside = new List<IslandLife.Out>();
        public List<CustomerController.Saved> diners = new List<CustomerController.Saved>();

        [Tooltip("Everybody who has played along, with the job and the place he had last.")]
        public List<Friend> friends = new List<Friend>();

        public float Money => cents / 100f;
    }

    /// By the name of the asset, and in pieces.
    [Serializable] public class Stock { public string supply; public int pieces; }
    [Serializable] public class Scooter { public ScooterVariant variant; public Vector3 position; public float yaw; }

    [Serializable] public class Friend { public string id, name; public int role; public bool placed; public Vector3 position; public float yaw; }

    /// The friends of the game that is running.
    readonly List<Friend> friends = new List<Friend>();
    const int MostFriends = 24;

    /// The one with this key, or null when he has never played along.
    public static Friend Known(string id) => instance && !string.IsNullOrEmpty(id) ? instance.friends.Find(f => f.id == id) : null;

    /// What a friend is doing right now, for the next time he comes.
    public static void Remember(Coop.Mate m)
    {
        if (!instance || !instance.ready || string.IsNullOrEmpty(m.key) || !m.ready || !m.body) return;
        var f = Known(m.key) ?? new Friend { id = m.key };
        instance.friends.Remove(f);
        instance.friends.Add(f);         // the last one seen is the last one forgotten
        if (instance.friends.Count > MostFriends) instance.friends.RemoveAt(0);
        (f.name, f.role) = (m.name, (int)m.role);
        if (m.foot is { } at) (f.placed, f.position, f.yaw) = (true, at, m.yaw);
    }

    const float Every = 30;

    static SaveGame instance;
    static bool fresh;
    /// The place the next restaurant is loaded from; 0 is the autosave.
    static int pick;

    /// Places to save a game by hand. The game itself always goes on in the autosave, so these stay as they were.
    public const int Slots = 5;

    static string At(string file) => Path.Combine(Application.persistentDataPath, file);
    static string Main => At("save.json");
    static string Backup => At("save-backup.json");
    static string Previous => At("save-previous.json");

    Data data;
    bool ready;
    WaiterMotor walker;
    /// The last place the waiter stood on his own feet: on the boat or a scooter he is saved there.
    Vector3? foot;
    float wait = Every;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget() { instance = null; fresh = false; pick = 0; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
        Install(SceneManager.GetActiveScene());
    }

    static void Loaded(Scene scene, LoadSceneMode mode) => Install(scene);

    static void Install(Scene scene)
    {
        if (Coop.IsGuest) return;       // it is the host's game, and he saves it
        if (instance || scene.name != SceneLoader.Restaurant || !DayCycle.Instance) return;
        instance = new GameObject("Save Game").AddComponent<SaveGame>();
        instance.Begin();
    }

    // ------------------------------------------------------------------ the file
    /// The saved game, or null. If the file is damaged, the one before it is used.
    public static Data Peek() => Read(Main) ?? Read(Backup);
    public static Data Peek(int slot) => slot == 0 ? Peek() : Read(Slot(slot));

    static string Slot(int slot) => At($"save-slot-{slot}.json");

    public static bool Running => instance;

    public static bool Any()
    {
        for (int i = 0; i <= Slots; i++) if (Peek(i) != null) return true;
        return false;
    }

    /// When it was saved; for older games the time of the file.
    public static DateTime When(int slot, Data d) => d.saved > 0 ? new DateTime(d.saved) : File.GetLastWriteTime(slot > 0 ? Slot(slot) : File.Exists(Main) ? Main : Backup);

    /// Whether the autosave is further than everything in the slots.
    public static bool OnlyInAutosave()
    {
        var d = Peek();
        if (d == null) return false;
        var at = When(0, d);
        for (int i = 1; i <= Slots; i++) if (Peek(i) is { } s && When(i, s) >= at) return false;
        return true;
    }

    /// The next restaurant is this one, with the job the player had in it.
    public static void Open(int slot)
    {
        fresh = false;
        pick = slot;
        PlayerRoles.Chosen = Peek(slot)?.Role;
    }

    /// Saves into one of the slots. False when that isn't possible at the moment.
    public static bool To(int slot)
    {
        if (!instance || !instance.ready || Halfway) return false;
        try
        {
            Now();
            string next = Slot(slot) + ".new";
            File.WriteAllText(next, JsonUtility.ToJson(instance.Collect(), true));
            if (File.Exists(Slot(slot))) File.Replace(next, Slot(slot), null); else File.Move(next, Slot(slot));
            return true;
        }
        catch (Exception e) { Debug.LogWarning("Not saved: " + e.Message); return false; }
    }

    static Data Read(string path)
    {
        try
        {
            var d = File.Exists(path) ? JsonUtility.FromJson<Data>(File.ReadAllText(path)) : null;
            return d != null && d.version >= 1 && d.day >= 1 ? d : null;
        }
        catch (Exception e) { Debug.LogWarning($"{path} can't be read: {e.Message}"); return null; }
    }

    /// Whether the restaurant starts from the beginning next time. The old game is put aside as save-previous.json.
    public static void StartNew(bool yes) { fresh = yes; pick = 0; }

    /// Saves right now, if a game is running and nothing is halfway from one place to another.
    /// True when it is on the disk.
    public static bool Now(bool tell = false)
    {
        if (!instance || !instance.ready || Halfway) return false;
        instance.wait = Every;
        try
        {
            string next = Main + ".new";
            File.WriteAllText(next, JsonUtility.ToJson(instance.Collect(), true));
            if (File.Exists(Main)) File.Replace(next, Main, Backup); else File.Move(next, Main);
            if (tell) GameUI.Say("Game saved");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("Not saved: " + e.Message);
            GameUI.Say("The game could not be saved!");
            return false;
        }
    }

    /// Shopping that is being packed or put away would be counted twice or not at all; it was saved just before.
    static bool Halfway => DayCycle.Instance.Turning || SupplyRack.Unpacking || FindObjectsByType<ShopTill>().Any(t => t.Busy);

    // ------------------------------------------------------------------ starting
    /// Before anything has started, so that every display begins with the right numbers.
    void Begin()
    {
        if ((fresh || pick > 0) && File.Exists(Main)) try { File.Copy(Main, Previous, true); } catch (Exception e) { Debug.LogWarning(e.Message); }
        data = fresh ? null : Peek(pick);
        if (data?.friends != null) friends.AddRange(data.friends);
        fresh = false;
        pick = 0;
        RestaurantEconomy.Instance.Changed += Moved;
        if (data == null) return;
        if (data.role >= 0)
        {
            PlayerRoles.Chosen = data.Role;
            if (PlayerRoles.All.Count > 0) PlayerRoles.All[0].Set(data.Role);
        }
        RestaurantEconomy.Instance.Restore(data.cents, data.tipCents);
        RestaurantReputation.Instance.Restore(data.reputation, data.happy, data.neutral, data.angry, data.walkedOut);
        RestaurantManager.Instance.Begin(data.yesterday < 0 && data.day > 1 ? data.reputation : data.yesterday);
        DayCycle.Instance.Restore(data.day, data.hour, data.today);
        DayCycle.Instance.weather.Set(data.weather, true);
    }

    /// The rest, as soon as the shops, the boat and the keg are there.
    IEnumerator Start()
    {
        walker = FindAnyObjectByType<WaiterMotor>();
        yield return null;
        if (data != null) Restore(data);
        data = null;
        ready = true;
        Now();
    }

    void OnDestroy() { if (RestaurantEconomy.Instance) RestaurantEconomy.Instance.Changed -= Moved; }
    void OnApplicationQuit() => Now();

    void Moved(float by, OrderRecord from) { if (by < 0) wait = Mathf.Min(wait, 1); }

    void Update()
    {
        if (walker && walker.Ride == null && walker.Grounded) foot = walker.transform.position;
        if (ready && (wait -= Time.unscaledDeltaTime) <= 0) Now();
    }

    // ------------------------------------------------------------------ what is in it
    Data Collect()
    {
        var days = DayCycle.Instance;
        var rep = RestaurantReputation.Instance;
        var d = new Data
        {
            saved = DateTime.Now.Ticks, role = PlayerRoles.All.Count > 0 ? (int)PlayerRoles.All[0].Current : -1,
            day = days.Day, hour = days.Hour, weather = days.weather.Kind, today = days.Today(),
            cents = RestaurantEconomy.Instance.Cash, tipCents = RestaurantEconomy.Instance.TipCash,
            reputation = rep.Score, yesterday = RestaurantManager.Instance.Rating, happy = rep.Happy, neutral = rep.Neutral, angry = rep.Angry, walkedOut = rep.WalkedOut,
        };

        if (Coop.IsHost) foreach (var m in Coop.Instance.Mates) Remember(m);
        d.friends.AddRange(friends);

        // whatever was paid for and isn't on the racks yet is there next time
        var all = StockManager.Instance.Pieces.ToDictionary(p => p.Key, p => p.Value);
        void Count(Supply s, int pieces) { if (s && all.ContainsKey(s)) all[s] += pieces; }
        void CountAll(List<Cargo> list) { foreach (var c in list) if (c.supply) Count(c.supply, c.packs * c.supply.perPack * c.supply.pieces); }
        foreach (var b in FindObjectsByType<SupplyBox>()) CountAll(b.cargo);
        if (DeliveryManager.Instance) foreach (var p in DeliveryManager.Instance.Coming) CountAll(p);
        var bay = KegBay.Instance;
        if (bay)
        {
            foreach (var k in FindObjectsByType<BeerKeg>()) if (k != bay.SeatedKeg && bay.beerSupply) Count(bay.beerSupply, k.pours * bay.beerSupply.pieces);
            d.keg = bay.SeatedKeg ? bay.SeatedKeg.pours : -1;
        }
        foreach (var p in all) d.stock.Add(new Stock { supply = p.Key.name, pieces = p.Value });

        d.boat = FishIsland.Instance && FishIsland.Instance.boat.Owned;
        if (BeachClub.Instance is { } beach && beach) (d.beach, d.beachRented, d.beachEarned) = (beach.Owned, beach.Rented, beach.Earned);
        if (CoveBar.Instance is { } cove && cove) (d.coveBar, d.coveBarFrom) = (cove.Owned, cove.From);
        foreach (var s in FindObjectsByType<RideableScooter>()) d.scooters.Add(new Scooter { variant = s.variant, position = s.transform.position, yaw = s.transform.eulerAngles.y });
        if (WaiterRobot.Instance is { } robot && robot) (d.robot, d.robotOn, d.robotCharge, d.batteries) = (robot.Variant, robot.On, robot.Charge, robot.Batteries);
        if (FishingGear.Instance is { } gear && gear)
        {
            d.rods.AddRange(gear.Rods);
            foreach (var b in gear.Baits) d.baits.Add(new Stock { supply = b.Key, pieces = b.Value });
            foreach (var f in gear.Fish) d.fish.Add(new Stock { supply = f.Key, pieces = f.Value });
        }
        if (walker)
        {
            d.world = true;
            (d.player, d.yaw, d.pitch) = (foot ?? walker.transform.position, walker.Yaw, walker.Pitch);
            var tray = FindAnyObjectByType<ServingTray>();
            if (tray && (tray.Current is ServingTray.State.Resting or ServingTray.State.PuttingDown or ServingTray.State.Falling)) (d.trayDown, d.tray) = (true, tray.transform.position);
            if (IslandLife.Instance) d.outside = IslandLife.Instance.Save();
            if (FindAnyObjectByType<GuestRoom>() is { } room && room) foreach (var c in room.Customers) if (c.Save() is { } s) d.diners.Add(s);
        }
        return d;
    }

    void Restore(Data d)
    {
        DayCycle.Instance.weather.Set(d.weather, true);
        DayCycle.Instance.OpenIfTime();
        foreach (var s in d.stock) StockManager.Instance.Restore(s.supply, s.pieces);
        if (KegBay.Instance) KegBay.Instance.Restore(d.keg);
        if (d.boat && FishIsland.Instance) FishIsland.Instance.boat.Own();
        if (BeachClub.Instance) BeachClub.Instance.Restore(d.beach, d.beachRented, d.beachEarned);
        if (CoveBar.Instance) CoveBar.Instance.Restore(d.coveBar, d.coveBarFrom);
        if (d.robot >= 0 && FindObjectsByType<RobotShopDisplay>().FirstOrDefault(x => x.variant == d.robot) is { } sale && sale.Deliver() is { } robot && robot) robot.Restore(d.robotOn, d.robotCharge, d.batteries);
        if (FishingGear.Instance) FishingGear.Instance.Restore(d.rods, d.baits, d.fish);
        if (FishGrill.Instance) FishGrill.Instance.BringIn();       // he starts at home
        var shops = FindObjectsByType<ScooterShopDisplay>();
        foreach (var s in d.scooters)
        {
            var shop = shops.FirstOrDefault(x => x.variant == s.variant && !x.Sold);
            if (shop) shop.MarkSold();
            RideableScooter.Create(s.position, Quaternion.Euler(0, s.yaw, 0), s.variant);
        }
        if (!d.world) return;

        if (walker)
        {
            walker.Teleport(d.player);
            walker.SetView(d.yaw, d.pitch);
            foot = d.player;
        }
        if (FindAnyObjectByType<ServingTray>() is { } tray && tray) { if (d.trayDown) tray.Rest(d.tray); else tray.Snap(); }
        if (FindAnyObjectByType<GuestRoom>() is { } room && room)
        {
            room.Clear();
            var seats = FindObjectsByType<Seat>();
            var everyone = room.GetComponentsInChildren<CustomerController>(true);
            var back = new Dictionary<string, CustomerController>();
            foreach (var s in d.diners)
            {
                var c = everyone.FirstOrDefault(x => x.name == s.who);
                if (!c || back.ContainsKey(s.who) || !room.Bring(c)) continue;
                var seat = s.seated ? seats.FirstOrDefault(x => !x.Taken && (x.Point(0, 0) - s.seat).sqrMagnitude < .05f) : null;
                c.Resume(s, seat);
                back[s.who] = c;
            }
            foreach (var s in d.diners)
                if (s.friend != "" && back.TryGetValue(s.who, out var c) && !c.Friend && back.TryGetValue(s.friend, out var f) && !f.Friend) c.ComeWith(f);
        }
        if (IslandLife.Instance) IslandLife.Instance.Restore(d.outside);
    }
}
