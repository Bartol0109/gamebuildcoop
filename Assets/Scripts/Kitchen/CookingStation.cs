using System.Collections.Generic;
using UnityEngine;

/// The grill. Meat cooks because it lies on the heat, not because the station is being used, so it goes on
/// cooking while the chef does something else.
public class CookingStation : Station
{
    [Header("Grill")]
    public Carryable rawPatty;
    [Tooltip("What a raw patty is in the store room.")]
    public Ingredient meat;
    [Tooltip("Where raw meat is taken from, and where it can be put back.")]
    public Transform rawBox;
    [Tooltip("The hot area: its middle at the height of the bars, and its size.")]
    public Transform fire;
    public Vector2 fireSize = new Vector2(1.06f, .6f);
    public Transform[] grillSpots;
    [Tooltip("Where meat is put when it comes off.")]
    public PattyRack rack;
    public ParticleSystem steam;
    public AudioClip sizzle;
    public Color steamColor = new Color(1, 1, 1, .3f), smokeColor = new Color(.25f, .23f, .22f, .45f);

    AudioSource sound;
    float puff, hiss;
    Vector3 home;

    void Awake() => sound = GameAudio.Loop(fire.gameObject, sizzle);

    // ------------------------------------------------------------------ shared by the player and the AI chef
    /// A new piece from the box, in the hand of whoever asked. Null when there is none left.
    public Patty TakeRaw()
    {
        if (!StockManager.Use(meat)) return null;
        var item = Instantiate(rawPatty, rawBox.position, Quaternion.Euler(0, Random.Range(0f, 360f), 0));
        item.name = rawPatty.name;
        item.Pin(true);
        return item.GetComponent<Patty>();
    }

    public bool FreeGrill(out Vector3 spot, Carryable except = null)
    {
        foreach (var s in grillSpots) if (IsFree(s.position, rawPatty.radius, except)) { spot = s.position; return true; }
        spot = default;
        return false;
    }

    public void LayOnGrill(Patty p, Vector3 spot)
    {
        LayDown(p.Item, new Vector3(spot.x, fire.position.y, spot.z));
        hiss = 1;
    }

    /// Everything lying on the heat.
    public IEnumerable<Patty> OnGrill { get { foreach (var p in Patty.All) if (p.Item.IsFree && Hot(p.transform.position)) yield return p; } }

    /// Is this point on the hot bars?
    public bool Hot(Vector3 p)
    {
        Vector3 q = fire.InverseTransformPoint(p);
        return Mathf.Abs(q.x) < fireSize.x / 2 && Mathf.Abs(q.z) < fireSize.y / 2 && q.y > -.05f && q.y < .07f;
    }

    // ------------------------------------------------------------------ working with the mouse
    protected override bool Accepts(Carryable item) => item.GetComponent<Patty>();
    protected override string NoRoom => "Both patty stacks are full";
    protected override bool HasRoom(Carryable item) => rack.HasRoom;
    protected override void PutAway(Carryable item) => rack.Add(item.GetComponent<Patty>());

    /// Whoever starts to cook takes the oldest order.
    protected override void Entered() => OrderManager.Instance.Claim(Player);

    protected override void Offers(List<Offer> list)
    {
        OfferItems(list);
        OfferStacks(list, rack);
        if (StockManager.Has(meat)) list.Add(new Offer { what = rawBox, centre = rawBox.position, radius = .17f, box = 1 });
    }

    protected override void PickUp(Offer o)
    {
        var item = o.box == 0 ? (Carryable)o.what : TakeRaw()?.Item;
        if (!item) return;
        home = item.transform.position;
        rack.Remove(item.GetComponent<Patty>());
        Grip(item.transform, item);
    }

    bool OverBox(Vector3 p) => Flat(p - rawBox.position) < .2f;

    protected override bool Snap(Vector3 point, out Vector3 spot)
    {
        spot = point;
        if (!Held.GetComponent<Patty>()) return false;
        var places = new List<Vector3>();
        foreach (var g in grillSpots) if (IsFree(g.position, HeldItem.radius, HeldItem)) places.Add(g.position);
        for (int i = 0; i < rack.places.Length; i++) if (rack.Next(i, out Vector3 next)) places.Add(next);
        float best = .17f;
        foreach (var p in places) if (Flat(point - p) < best) { best = Flat(point - p); spot = p; }
        return best < .17f;
    }

    protected override void Released(Transform thing, Carryable item, bool snapped, Vector3 spot)
    {
        var patty = item.GetComponent<Patty>();
        if (!patty) { LayDown(item, spot); return; }
        if (!snapped && patty.State == PattyState.Raw && OverBox(spot))
        {
            GameAudio.Play(Sfx.Place, spot);
            StockManager.Return(meat);
            Destroy(thing.gameObject);
            return;
        }
        if (Hot(new Vector3(spot.x, fire.position.y, spot.z)) && IsFree(new Vector3(spot.x, fire.position.y, spot.z), item.radius, item)) { LayOnGrill(patty, spot); return; }
        // anywhere else means the stacks; the nearer one if there is a choice
        int near = 0;
        for (int i = 1; i < rack.places.Length; i++) if (Flat(spot - rack.places[i].position) < Flat(spot - rack.places[near].position)) near = i;
        if (rack.Add(patty, snapped ? near : -1)) return;
        GameUI.Say(NoRoom);
        GameAudio.Play(Sfx.No);
        if (Hot(new Vector3(home.x, fire.position.y, home.z)) && IsFree(home, item.radius, item)) LayOnGrill(patty, home);
        else if (patty.State == PattyState.Raw) { StockManager.Return(meat); Destroy(thing.gameObject); }
        else if (FreeGrill(out Vector3 other, item)) LayOnGrill(patty, other);
        else LayDown(item, spot);
    }

    protected override void Update()
    {
        base.Update();
        float dt = Time.deltaTime;
        int hot = 0;
        Patty any = null;
        foreach (var p in OnGrill)
        {
            p.Cook(dt);
            hot++;
            if (!any || Random.value < 1f / hot) any = p;
        }
        hiss = Mathf.MoveTowards(hiss, 0, dt * 1.2f);
        sound.volume = Mathf.MoveTowards(sound.volume, hot == 0 ? 0 : GameSettings.Effects * Mathf.Min(1, .3f + hot * .12f + hiss * .5f), Time.unscaledDeltaTime * 3);
        sound.pitch = 1 + hiss * .12f;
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
        rack.Clear();
        foreach (var p in Patty.All.ToArray()) if (p.Item.IsFree && Over(p.transform.position)) Destroy(p.gameObject);
    }
}
