using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

/// The bar on the cafe island. It only serves drinks: the waiter asks whoever sits down on the terrace (CoveLife), the bartender makes it,
/// the waiter brings it and clears the table. The player can buy it; then every day brings money, less the wages of the two.
/// It has nothing to do with the stock and the orders of the restaurant. Made by Editor/CafeIslandBuilder.
[DefaultExecutionOrder(37)]
public class CoveBar : MonoBehaviour
{
    public static CoveBar Instance { get; private set; }

    [Header("Business")]
    public float price = 10000;
    [Tooltip("What a whole day brings, and what each of the two who work here costs a day.")]
    public float income = 500, wage = 70;

    /// Where one kind of drink comes from.
    [Serializable]
    public class Source
    {
        public Product product;
        [Tooltip("Only for drinks that are poured, with the cups they go into.")]
        public Drink drink;
        public Transform cups;
        [Tooltip("The machine or the fridge; one stands behind it, looking its way.")]
        public Transform stand;
        [Tooltip("Where the cup stands, where the drink comes out; or where the bottles are.")]
        public Transform slot, tap, stream;
        public float thickness = .0075f, back = -.63f;
        public Transform door;
        public AudioClip sound;
        public float chance = 1;
    }

    public enum Step { Wants, Told, Making, Ready, Carried, Drinking, Empty }

    /// One drink, from the wish to the empty glass.
    public class Order
    {
        public Guest guest;
        public Seat seat;
        public Source source;
        public Step step;
        public Carryable item;
        public int place = -1;
        public float since, notBefore;
        /// The guest is sitting there: not on the way to the chair, which is taken from the moment they set off, and not getting up.
        public bool Alive => guest && seat.Taken == guest && guest.Current == Guest.State.Seated;
    }

    [Header("Parts")]
    public Source[] sources = new Source[0];
    [Tooltip("Finished drinks wait here for the waiter.")]
    public Transform[] pass = new Transform[0];
    [Tooltip("Behind the bar, where empty glasses go.")]
    public Transform wash;
    public CoveBartender bartender;
    public CoveWaiter waiter;
    public Text state;

    public bool Owned { get; private set; }
    /// The hour when it was bought, on the first day; that day brings and costs only its part.
    public float From { get; private set; }

    public readonly List<Order> orders = new List<Order>();
    readonly Dictionary<Guest, float> satDown = new Dictionary<Guest, float>();
    readonly HashSet<Guest> hadOne = new HashSet<Guest>();
    readonly Dictionary<Transform, float> doorUntil = new Dictionary<Transform, float>(), doorOpen = new Dictionary<Transform, float>();
    float tick;
    bool open;

    /// For tests.
    public int Served { get; private set; }
    public string Report { get { var s = $"served {Served}: "; foreach (var o in orders) s += $"{(o.guest ? o.guest.name : "-")}:{o.source.product.displayName}:{o.step} "; return s; } }

    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        foreach (var s in sources)
        {
            if (s.door) doorOpen[s.door] = doorUntil[s.door] = 0;
            if (!s.stream) continue;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", s.drink.color);
            foreach (var r in s.stream.GetComponentsInChildren<Renderer>(true)) r.SetPropertyBlock(block);
            s.stream.gameObject.SetActive(false);
        }
        Write();
    }

    void Update()
    {
        Doors();
        var life = CoveLife.Instance;
        if (!life || (tick -= Time.deltaTime) > 0) return;
        tick = .25f;
        if (life.Here != open)
        {
            open = life.Here;
            if (open) { Prefill(life); bartender.Restart(); waiter.Restart(); }
            else { bartender.gameObject.SetActive(false); waiter.gameObject.SetActive(false); Clear(); }
        }
        if (open) Look(life);
    }

    // ------------------------------------------------------------------ the guests
    void Look(CoveLife life)
    {
        foreach (var s in life.Seats)
        {
            var g = s.Taken;
            if (!g || g.Current != Guest.State.Seated || hadOne.Contains(g)) continue;
            if (!satDown.TryGetValue(g, out float at)) { satDown[g] = Time.time + Random.Range(1.5f, 5); continue; }
            if (Time.time < at) continue;
            hadOne.Add(g);
            orders.Add(new Order { guest = g, seat = s, source = Pick(), since = Time.time });
        }
        hadOne.RemoveWhere(g => !g || g.Current != Guest.State.Seated && Remember(g));
        for (int i = orders.Count - 1; i >= 0; i--)
        {
            var o = orders[i];
            if (o.step == Step.Drinking && (!o.Alive || !o.guest.Busy)) o.step = Step.Empty;
            else if (!o.Alive && o.step is Step.Wants or Step.Told && !o.Alive) orders.RemoveAt(i);
            else if (!o.Alive && o.step == Step.Ready) o.step = Step.Empty;       // nobody wants it any more
            if (o.step > Step.Making && !o.item) orders.Remove(o);
        }
    }

    bool Remember(Guest g) { satDown.Remove(g); return true; }

    Source Pick()
    {
        float all = 0;
        foreach (var s in sources) all += s.chance;
        float r = Random.value * all;
        foreach (var s in sources) if ((r -= s.chance) <= 0) return s;
        return sources[0];
    }

    /// Nobody gets up while their drink is on its way or in their hand; after a long wait they do.
    public bool Keeps(Guest g)
    {
        foreach (var o in orders) if (o.guest == g && o.step < Step.Empty) return o.step == Step.Drinking || Time.time - o.since < 150;
        return false;
    }

    /// Some have been sitting there for a while when the player comes.
    void Prefill(CoveLife life)
    {
        Clear();
        foreach (var s in life.Seats)
        {
            if (!s.Taken || s.Taken.Current != Guest.State.Seated || Random.value < .35f) continue;
            var o = new Order { guest = s.Taken, seat = s, source = Pick(), since = Time.time };
            o.item = Make(o.source, Vector3.zero);
            if (o.source.drink) o.item.GetComponent<Cup>().Fill(o.source.drink, 1);
            o.item.transform.position = OnTable(o);
            orders.Add(o);
            hadOne.Add(o.guest);
            Drink(o);
        }
    }

    void Clear()
    {
        foreach (var o in orders) if (o.item) Destroy(o.item.gameObject);
        orders.Clear();
        satDown.Clear();
        hadOne.Clear();
        foreach (var s in sources) if (s.stream) s.stream.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ the drinks
    /// A cup from the stack, or a bottle; nobody but the people here can take it.
    public Carryable Make(Source s, Vector3 at)
    {
        var item = Instantiate(s.product.prefab, at, transform.rotation);
        item.name = s.product.displayName;
        item.returnDelay = 0;
        item.Pin(true);
        return item;
    }

    public void Drink(Order o)
    {
        o.step = Step.Drinking;
        Served++;
        o.guest.Feel(Feeling.Happy);
        o.guest.Eat(new List<Servable> { o.item.GetComponent<Servable>() }, Random.Range(26, 44));
    }

    /// In front of the guest, a little to the side, where nothing stands yet.
    public Vector3 OnTable(Order o)
    {
        Vector3 spot = default;
        foreach (var (side, ahead) in new[] { (-.14f, .1f), (.14f, .1f), (0f, .13f), (-.05f, .22f) })
        {
            spot = o.seat.Point(side, Seat.Edge + ahead + .05f);
            spot.y = o.seat.table.position.y + Seat.TableTop + .002f;
            bool free = true;
            foreach (var c in Carryable.All) if (c != o.item && (c.transform.position - spot).magnitude < c.radius + o.item.radius) free = false;
            if (free) break;
        }
        return spot;
    }

    /// The next place on the bar where a drink can be put.
    public int FreePlace()
    {
        for (int i = 0; i < pass.Length; i++) if (!orders.Exists(o => o.place == i)) return i;
        return -1;
    }

    /// How the drink runs into the cup: from the tap to its surface.
    public void Stream(Source s, Cup cup, bool on)
    {
        if (!s.stream) return;
        if (s.stream.gameObject.activeSelf != on) s.stream.gameObject.SetActive(on);
        if (!on) return;
        Vector3 a = s.tap.position, b = cup.Surface;
        s.stream.position = (a + b) / 2;
        s.stream.localScale = new Vector3(s.thickness, Mathf.Max(.001f, (a.y - b.y) / 2), s.thickness);
    }

    public void OpenDoor(Source s, float seconds)
    {
        if (!s.door) return;
        if (doorOpen[s.door] <= 0) GameAudio.Play(Sfx.Snap, s.door.position);
        doorUntil[s.door] = Time.time + seconds;
    }

    void Doors()
    {
        foreach (var s in sources)
        {
            if (!s.door || !doorOpen.TryGetValue(s.door, out float now)) continue;
            bool want = Time.time < doorUntil[s.door];
            if (!want && now <= 0) continue;
            doorOpen[s.door] = now = Mathf.MoveTowards(now, want ? 1 : 0, Time.deltaTime / .35f / 2);      // two drinks share a door, so it is moved twice
            s.door.localRotation = Quaternion.Euler(0, 100 * Mathf.SmoothStep(0, 1, now), 0);
        }
    }

    // ------------------------------------------------------------------ the business
    static float Opens => DayCycle.Instance.opens;
    static float Closes => DayCycle.Instance.closes;

    public bool Buy()
    {
        if (Owned || RestaurantEconomy.Instance.Balance < price) return false;
        RestaurantEconomy.Instance.Add(-price);
        Owned = true;
        From = DayCycle.Instance.Hour;
        Write();
        return true;
    }

    /// The part of this day up to an hour that belongs to the player.
    float Part(float until) => Mathf.Clamp01((Mathf.Min(until, Closes) - Mathf.Max(From, Opens)) / (Closes - Opens));

    /// What has come in today so far.
    public float Today => Owned ? Mathf.Round(income * Part(DayCycle.Instance.Hour)) : 0;

    /// At the end of the day: the money comes, and the two get their wages. Returns what to say about it.
    public string Settle()
    {
        if (!Owned) return null;
        float part = Part(Closes), brought = Mathf.Round(income * part), wages = Mathf.Round(wage * part) * 2;
        From = 0;
        if (brought > wages) RestaurantEconomy.Instance.Add(brought - wages);
        return $"Cove Bar: {BeachClub.Whole(brought)} - {BeachClub.Whole(wages)} wages = {BeachClub.Whole(brought - wages)}";
    }

    public void Restore(bool owned, float from)
    {
        (Owned, From) = (owned, from);
        Write();
    }

    void Write() { if (state) state.text = Owned ? "YOURS" : $"FOR SALE: {BeachClub.Whole(price)}"; }
}
