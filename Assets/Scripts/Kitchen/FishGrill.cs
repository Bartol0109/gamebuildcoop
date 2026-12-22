using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Where fish is grilled, by hand like the meat: off the ice onto the bars, turned once with a click, and onto the plate before it burns.
/// The plate goes to the Kitchen Pass. The AI chef does the same while no player is the chef.
/// All the fish is in the fridge in the store room (FishFridge); what is on the ice here comes from there.
/// One prefab (Resources/Fish Grill, made by Editor/FishingBuilder) with both that comes into the restaurant by itself, takes the place of the table with the spices and puts its dishes on the menu.
public class FishGrill : Station
{
    const string Prefab = "Fish Grill";

    public static FishGrill Instance { get; private set; }

    [Header("Fish")]
    [Tooltip("The fish guests can eat.")]
    public FishSpecies[] species;
    public Carryable rawFish;
    [Tooltip("Where each kind lies on the ice, and the signs beside them.")]
    public Transform[] ice;
    public Text[] labels;
    [Tooltip("Places on the bars.")]
    public Transform[] spots;
    public Transform fire, plate, waste;
    public Light glow;
    public AudioClip sizzle;
    public ParticleSystem steam;
    public Color steamColor = new Color(1, 1, 1, .3f), smokeColor = new Color(.25f, .23f, .22f, .45f);
    public Color plain = new Color(.98f, .96f, .9f), ordered = new Color(1, .8f, .25f);

    KitchenPass pass;
    AudioSource sound;
    GrillFish[] on;
    float puff, hiss, pickedAt;
    int home;
    Vector3 pickedFrom;

    // ------------------------------------------------------------------ coming into the restaurant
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
        if (FindAnyObjectByType<FishGrill>() || !GameObject.Find("Beach Market") || !FindAnyObjectByType<KitchenPass>()) return;
        var prefab = Resources.Load<FishGrill>(Prefab);
        if (prefab) Instantiate(prefab).name = Prefab;
    }

    void Awake()
    {
        Instance = this;
        on = new GrillFish[spots.Length];
        pass = FindAnyObjectByType<KitchenPass>();
        // the table with the spices stood here, and nobody used it
        var old = GameObject.Find("AssemblyTable");
        if (old && Flat(old.transform.position - transform.position) < 1) old.SetActive(false);
        var book = RecipeManager.Instance;
        var orders = OrderManager.Instance;
        foreach (var s in species)
        {
            StockManager.Instance.AddKind(s.supply);
            if (!book.recipes.Contains(s.recipe)) book.recipes = book.recipes.Append(s.recipe).ToArray();
            if (!orders.menu.Any(m => m.product == s.dish)) orders.menu = orders.menu.Append(new OrderManager.MenuItem { product = s.dish, chance = 0, most = 1 }).ToArray();
        }
        StockManager.Instance.Changed += Refresh;
        orders.Changed += Refresh;
    }

    void Start()
    {
        sound = GameAudio.Loop(fire.gameObject, sizzle);
        sound.maxDistance = 9;
        for (int i = 0; i < species.Length; i++) Lay(species[i], ice[i], .34f);
        Refresh();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (StockManager.Instance) StockManager.Instance.Changed -= Refresh;
        if (OrderManager.Instance) OrderManager.Instance.Changed -= Refresh;
    }

    // ------------------------------------------------------------------ the fish there is
    static int Left(FishSpecies s) => StockManager.Instance.Portions(s.supply);

    /// How many of this kind guests are waiting for and nobody has made yet.
    static int Ordered(FishSpecies s) => OrderManager.Instance.Missing(s.dish);

    void Refresh()
    {
        for (int i = 0; i < species.Length; i++)
        {
            int left = Left(species[i]), want = Ordered(species[i]);
            ice[i].gameObject.SetActive(left > 0);
            labels[i].text = want > 0 ? $"{species[i].displayName}\n{want} ordered" : $"{species[i].displayName}\n{left} left";
            labels[i].transform.parent.GetComponentInChildren<Image>().color = want > 0 ? ordered : plain;
        }
    }

    int Edible => FishingGear.Instance ? species.Sum(FishingGear.Instance.Catch) : 0;

    /// He steps off the boat with what he caught in a box. The exotic ones stay on the ice in the boat, for the fishmonger.
    public void PackCatch(PlayerInteractor p)
    {
        if (Edible == 0) return;
        var box = Instantiate(DeliveryManager.Instance.box, p.transform.position + p.transform.forward * .4f + Vector3.up * .5f, p.transform.rotation);
        box.name = "Fish Box";
        foreach (var s in species) if (FishingGear.Instance.TakeCatch(s) is var n && n > 0) Cargo.Add(box.cargo, s.supply, n);
        p.Give(box.Item);       // otherwise it stands in front of him
        GameAudio.Play(Sfx.Box, box.transform.position);
        GameUI.Say("Carry your fish to the fridge in the store room");
    }

    /// When a saved game starts at home, the catch is in the fridge already, like all shopping that was on its way.
    public void BringIn()
    {
        if (Edible == 0) return;
        foreach (var s in species) StockManager.Instance.AddPortions(s.supply, FishingGear.Instance.TakeCatch(s));
    }

    /// A whole fish on its side, smaller if it wouldn't fit.
    public static Transform Lay(FishSpecies s, Transform on, float longest)
    {
        var f = Instantiate(s.model, on).transform;
        f.localPosition = Vector3.zero;
        f.localRotation = Quaternion.Euler(90, 0, 0);
        f.localScale *= Mathf.Min(1, longest / s.length);
        return f;
    }

    // ------------------------------------------------------------------ shared by the player and the AI chef
    public Transform IceOf(FishSpecies s) => ice[System.Array.IndexOf(species, s)];

    /// One off the ice, in the hand of whoever asked. Null when there is none left.
    public GrillFish TakeRaw(FishSpecies s)
    {
        if (!StockManager.Use(s.supply)) return null;
        var item = Instantiate(rawFish, IceOf(s).position, transform.rotation);
        item.Pin(true);
        var f = item.GetComponent<GrillFish>();
        f.Become(s);
        return f;
    }

    public int FreeSpot => System.Array.FindIndex(on, f => !f);
    public IEnumerable<GrillFish> OnGrill => on.Where(f => f);

    public void LayOnGrill(GrillFish f, int spot)
    {
        on[spot] = f;
        f.Item.Pin(true);
        f.transform.SetPositionAndRotation(spots[spot].position, transform.rotation);
        f.Item.Squash(1.2f);
        GameAudio.Play(Sfx.Place, spots[spot].position);
        hiss = 1;
    }

    public void TakeOff(GrillFish f) { int i = System.Array.IndexOf(on, f); if (i >= 0) on[i] = null; }

    /// The kind that was ordered first and isn't on the bars yet.
    public FishSpecies Wanted
    {
        get
        {
            foreach (var l in OrderManager.Instance.Kitchen)
            {
                if (!l.product.fish || l.Unmade <= 0) continue;
                var s = species.First(x => x.dish == l.product);
                if (Left(s) > 0 && Ordered(s) > on.Count(f => f && f.Species == s)) return s;
            }
            return null;
        }
    }

    public bool PassFull => !pass.HasRoom;

    /// Onto a plate and over to the Kitchen Pass. False, and nothing happens, if that can't be done.
    public bool Serve(GrillFish f)
    {
        if (f.Verdict <= 0) { GameUI.Say("Grill both sides first"); GameAudio.Play(Sfx.No); return false; }
        if (PassFull) { GameUI.Say("The Kitchen Pass is full"); GameAudio.Play(Sfx.No); return false; }
        var s = f.Species;
        var made = Instantiate(s.dish.prefab, pass.transform.position, Quaternion.identity);
        made.name = s.dish.displayName;
        var dish = made.GetComponent<Dish>();
        dish.recipe = s.recipe;
        dish.Build(new[] { new DishLayer { ingredient = s.recipe.steps[0], heat = f.Verdict } });
        TakeOff(f);
        Destroy(f.gameObject);
        pass.Put(made);
        var line = OrderManager.Instance.Prepared(made.GetComponent<Servable>(), OrderManager.Instance.Kitchen.FirstOrDefault(l => l.product == s.dish && l.Unmade > 0));
        GameAudio.Play(Sfx.Done);
        GameUI.Say(line != null ? $"Order Ready \u2013 Table {line.order.table:00}" : $"{made.name} is on the Kitchen Pass");
        return true;
    }

    // ------------------------------------------------------------------ working with the mouse
    protected override bool Accepts(Carryable item) => false;
    protected override bool HasRoom(Carryable item) => false;
    protected override void PutAway(Carryable item) { }

    protected override void Offers(List<Offer> list)
    {
        foreach (var f in OnGrill) if (!f.Turning) list.Add(new Offer { what = f.Item, centre = f.transform.position + Vector3.up * .03f, radius = .12f });
        for (int i = 0; i < species.Length; i++) if (Left(species[i]) > 0) list.Add(new Offer { what = ice[i], centre = ice[i].position, radius = .11f, box = i + 1 });
    }

    protected override void PickUp(Offer o)
    {
        home = -1;
        var f = o.box > 0 ? TakeRaw(species[o.box - 1]) : ((Carryable)o.what).GetComponent<GrillFish>();
        if (!f) return;
        home = System.Array.IndexOf(on, f);
        TakeOff(f);
        pickedAt = Time.unscaledTime;
        pickedFrom = f.transform.position;
        Grip(f.transform, f.Item);
    }

    bool Near(Vector3 p, Transform place, float radius) => Flat(p - place.position) < radius;

    /// The free place on the bars this is nearest to.
    int SpotAt(Vector3 p)
    {
        Vector3 q = fire.InverseTransformPoint(p);
        if (Mathf.Abs(q.x) > .34f || Mathf.Abs(q.z) > .34f) return -1;
        int best = -1;
        for (int i = 0; i < spots.Length; i++) if (!on[i] && (best < 0 || Flat(p - spots[i].position) < Flat(p - spots[best].position))) best = i;
        return best;
    }

    protected override bool Snap(Vector3 point, out Vector3 spot)
    {
        spot = point;
        if (Near(point, plate, .17f)) { spot = plate.position; return true; }
        if (Near(point, waste, .12f)) { spot = waste.position; return true; }
        int i = SpotAt(point);
        if (i < 0) return false;
        spot = spots[i].position;
        return true;
    }

    protected override void Released(Transform thing, Carryable item, bool snapped, Vector3 spot)
    {
        var f = item.GetComponent<GrillFish>();
        if (home >= 0 && Time.unscaledTime - pickedAt < .3f && Flat(spot - pickedFrom) < .1f)       // only a click
        {
            LayOnGrill(f, home);
            f.Turn();
            return;
        }
        if (Near(spot, waste, .12f))
        {
            GameAudio.Play(Sfx.Trash, spot);
            Destroy(thing.gameObject);
            return;
        }
        if (Near(spot, plate, .17f)) { if (!Serve(f)) Back(f); return; }
        int at = snapped ? SpotAt(spot) : -1;
        if (at >= 0) LayOnGrill(f, at); else Back(f);
    }

    /// To where it was taken from.
    void Back(GrillFish f)
    {
        if (home >= 0) { LayOnGrill(f, home); return; }
        GameAudio.Play(Sfx.Place, f.transform.position);
        StockManager.Instance.AddPortions(f.Species.supply, 1);
        Destroy(f.gameObject);
    }

    protected override void Update()
    {
        base.Update();
        float dt = Time.deltaTime;
        int hot = 0;
        GrillFish any = null;
        if (Coop.IsGuest) for (int i = 0; i < on.Length; i++) on[i] = GrillFish.All.Find(f => f.Item && f.Item.Distant && (f.transform.position - spots[i].position).sqrMagnitude < .004f);
        foreach (var f in on)
        {
            if (!f) continue;
            f.Cook(dt);
            hot++;
            if (!any || Random.value < 1f / hot) any = f;
        }
        hiss = Mathf.MoveTowards(hiss, 0, dt * 1.2f);
        sound.volume = Mathf.MoveTowards(sound.volume, hot == 0 ? 0 : GameSettings.Effects * Mathf.Min(1, .3f + hot * .12f + hiss * .5f), Time.unscaledDeltaTime * 3);
        glow.intensity = Mathf.MoveTowards(glow.intensity, hot > 0 ? .3f + Mathf.PerlinNoise(Time.time * 7, 0) * .15f : .1f, dt * 3);
        puff -= dt * hot;
        if (puff > 0 || !any) return;
        puff = Random.Range(.16f, .3f);
        float burn = Mathf.InverseLerp(any.profile.overcookedAt * .9f, any.profile.burntAt, any.Heat);
        Vector2 side = Random.insideUnitCircle * .08f;
        steam.Emit(new ParticleSystem.EmitParams
        {
            position = any.transform.position + new Vector3(side.x, .05f, side.y),
            velocity = new Vector3(side.x * .6f, Random.Range(.22f, .34f), side.y * .6f),
            startSize = Random.Range(.05f, .085f) * (1 + burn * .7f),
            startLifetime = Random.Range(1.1f, 1.7f),
            startColor = Color.Lerp(steamColor, smokeColor, burn),
        }, 1);
    }

    public override void Clear()
    {
        Leave();
        foreach (var f in OnGrill.ToArray()) Destroy(f.gameObject);
    }
}
