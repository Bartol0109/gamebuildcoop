using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Fries, from the bag to the carton: turn the bag over a basket, let the basket down into the oil, hang it on the rail
/// when they are golden, let the oil run off and scoop up a portion. The AI chef does it with the same steps.
public class FryerStation : Station
{
    [Header("Fries")]
    public Recipe recipe;
    public Ingredient fries;
    public FryBasket[] baskets;
    [Tooltip("How many make a portion.")]
    public int portion = 18;
    public KitchenPass pass;
    [Tooltip("Finished cartons stand here when the pass is full.")]
    public Transform spare;

    [Header("The bag")]
    public Transform bag;
    public float bagHeight = .31f;
    [Tooltip("How far it can be turned over, in degrees.")]
    public float turnedOver = 158;
    [Tooltip("How far the mouse has to be pulled down for that, as a part of the screen.")]
    public float pull = .26f;
    [Tooltip("Fries per second, when it is upside down.")]
    public float flow = 26;

    [Header("Cartons")]
    public Transform cartons;

    [Header("Oil")]
    public AudioClip sizzle;
    public ParticleSystem steam, drops;
    public Color steamColor = new Color(1, 1, 1, .34f), smokeColor = new Color(.25f, .23f, .22f, .5f), oilColor = new Color(1, .83f, .38f, .95f);

    class Falling { public Transform fry; public Vector3 speed, spin; public FryBasket into; public float age, size; }

    readonly List<Falling> falling = new List<Falling>();
    AudioSource sound;
    Vector3 bagHome, bagGoal;
    Quaternion bagTurn;
    Coroutine returning;
    float hiss, rustle, poured, tip, puff;
    float[] bubbles;

    // what the mouse is doing
    FryBasket over, pulled;
    FriesBox box;
    float from, startLevel, scooped;
    Vector3 last;

    void Awake()
    {
        sound = GameAudio.Loop(gameObject, sizzle);
        bagHome = bag.position;
        bagTurn = bag.rotation;
        bubbles = new float[baskets.Length];
        foreach (var b in baskets) b.Sank += Sizzle;
    }

    /// In the game of a friend: what the host says about a basket. New fries come out of the bag if that is turned over.
    public void Told(int i, int count, float heat, float level, float wet, bool up)
    {
        var b = baskets[i];
        int more = count - Coming(b);
        bool pouring = Vector3.Dot(bag.up, Vector3.up) < .2f;
        for (int k = 0; pouring && k < more; k++)
        {
            Vector3 mouth = bag.TransformPoint(Vector3.up * bagHeight), side = Random.insideUnitSphere * .055f;
            var f = Instantiate(fries.piece, mouth + new Vector3(side.x, side.y * .4f, side.z), Random.rotation).transform;
            falling.Add(new Falling { fry = f, into = b, speed = bag.up * Random.Range(.25f, .7f), spin = Random.insideUnitSphere * 300, size = f.localScale.x });
        }
        b.Told(pouring ? Mathf.Min(count, b.Count) : count, heat, level, wet, up);
    }

    float Top => worktop.position.y;
    static Vector3 Flatten(Vector3 v) => new Vector3(v.x, 0, v.z);

    // ------------------------------------------------------------------ shared by the player and the AI chef
    /// How many are in this basket, or on their way into it.
    public int Coming(FryBasket b) { int n = b.Count; foreach (var f in falling) if (f.into == b) n++; return n; }

    /// Holds the bag over a basket, turned over that far (0 - 1), or upright anywhere else.
    public void PoseBag(FryBasket at, Vector3 free, float turned)
    {
        if (returning != null) { StopCoroutine(returning); returning = null; }
        float k = 1 - Mathf.Exp(-13 * Time.deltaTime);
        tip = Mathf.Lerp(tip, at ? turned : 0, k);
        Quaternion turn = Quaternion.AngleAxis(tip * turnedOver, worktop.forward) * bagTurn;
        if (at)
        {
            // it comes from the right and is tipped over to the left; the opening stays above the basket
            Vector3 b = at.up.position;
            Vector3 mouth = new Vector3(b.x + Mathf.Lerp(.15f, .035f, tip), Top + Mathf.Lerp(.6f, .37f, tip), b.z - .03f);
            bagGoal = mouth - turn * Vector3.up * bagHeight;
        }
        else bagGoal = free;
        bag.SetPositionAndRotation(Vector3.Lerp(bag.position, bagGoal, at && tip > .1f ? 1 - Mathf.Exp(-26 * Time.deltaTime) : k), turn);
    }

    /// Fries slide out as soon as the bag is turned over far enough; shaking helps.
    public void Pour(FryBasket into, float shaking = 0)
    {
        float open = Mathf.InverseLerp(.45f, .85f, tip);
        if (open <= 0) return;
        poured += (flow * open + shaking) * Time.deltaTime;
        for (; poured >= 1; poured--)
        {
            if (!StockManager.Use(fries)) { poured = 0; return; }       // the bag is empty
            Vector3 mouth = bag.TransformPoint(Vector3.up * bagHeight), side = Random.insideUnitSphere * .055f;
            var f = Instantiate(fries.piece, mouth + new Vector3(side.x, side.y * .4f, side.z), Random.rotation).transform;
            falling.Add(new Falling { fry = f, into = Coming(into) < into.capacity ? into : null, speed = bag.up * Random.Range(.25f, .7f) + Random.insideUnitSphere * .12f, spin = Random.insideUnitSphere * 400, size = f.localScale.x });
            if ((rustle -= 1) <= 0) { rustle = 3; GameAudio.Play(Sfx.Fries, mouth); }
        }
    }

    public void ReturnBag()
    {
        if (returning != null) StopCoroutine(returning);
        returning = StartCoroutine(Return());
    }

    IEnumerator Return()
    {
        Vector3 a = bag.position;
        Quaternion r = bag.rotation;
        for (float t = 0; t < 1; t += Time.deltaTime / .38f)
        {
            float s = Mathf.SmoothStep(0, 1, t);
            bag.SetPositionAndRotation(Vector3.Lerp(a, bagHome, s) + Vector3.up * (.08f * Mathf.Sin(t * Mathf.PI)), Quaternion.Slerp(r, bagTurn, Mathf.Min(1, s * 1.5f)));
            yield return null;
        }
        BagHome();
        GameAudio.Play(Sfx.Place, bagHome);
    }

    void BagHome()
    {
        bag.SetPositionAndRotation(bagHome, bagTurn);
        tip = poured = 0;
        returning = null;
    }

    /// An empty carton from the pile.
    public FriesBox TakeCarton()
    {
        var b = Instantiate(fries.model, cartons.position + Vector3.up * .03f, worktop.rotation).AddComponent<FriesBox>();
        b.name = "Carton";
        return b;
    }

    /// Up to n fries out of the basket into the carton.
    public void Scoop(FriesBox b, FryBasket basket, int n)
    {
        n = Mathf.Min(n, portion - b.Count);
        float heat = basket.Heat, wet = basket.Wet;
        n = basket.Take(n);
        b.Add(n, heat, wet, portion, fries.cooking);
        if (n > 0 && (rustle -= n) <= 0) { rustle = 5; GameAudio.Play(Sfx.Fries, b.transform.position); }
    }

    /// A full carton becomes a portion of fries and goes to the pass, or onto the table while that is full.
    public void Finish(FriesBox b, Object who)
    {
        var task = OrderManager.Instance.TaskOf(who, true);
        var made = Instantiate(recipe.result.prefab, b.transform.position, Quaternion.identity);
        made.name = recipe.result.displayName;
        var dish = made.GetComponent<Dish>();
        dish.recipe = recipe;
        dish.Build(new[] { new DishLayer { ingredient = fries, heat = b.Heat, grease = b.Wet } });
        Destroy(b.gameObject);
        bool there = pass.Put(made);
        if (!there)
        {
            Vector3 spot = spare.position;
            for (int i = 1; i < 6 && !IsFree(spot, made.radius, made); i++) spot = spare.position + worktop.right * (i % 3 * .13f) + worktop.forward * (i / 3 * -.14f);
            LayDown(made, spot);
        }
        var line = OrderManager.Instance.Prepared(made.GetComponent<Servable>(), task);
        GameAudio.Play(Sfx.Done);
        GameUI.Say(!there ? "The Kitchen Pass is full, the fries wait here" : line != null ? $"Fries Ready \u2013 Table {line.order.table:00}" : $"{made.name} are on the Kitchen Pass");
    }

    /// Nobody wants to eat these any more.
    public bool HasWaste { get { foreach (var b in baskets) if (b.Hanging && b.Spoiled) return true; return false; } }

    public void Discard()
    {
        if (Dragging) return;
        bool any = false;
        foreach (var b in baskets) if (b.Hanging && b.Spoiled) { b.Empty(); any = true; }
        if (!any) return;
        GameAudio.Play(Sfx.Trash, transform.position);
        GameUI.Say("Thrown away");
    }

    // ------------------------------------------------------------------ working with the mouse
    protected override bool Accepts(Carryable item) => false;
    protected override bool HasRoom(Carryable item) => false;
    protected override void PutAway(Carryable item) { }
    protected override void Entered() => OrderManager.Instance.Claim(Player, true);

    protected override void Offers(List<Offer> list)
    {
        OfferItems(list);
        foreach (var b in baskets)
        {
            list.Add(new Offer { what = b, centre = b.handle.position, radius = .1f });
            list.Add(new Offer { what = b, centre = b.Spot(b.capacity / 2), radius = .15f });
        }
        if (returning == null) list.Add(new Offer { what = bag, centre = bag.position + Vector3.up * .15f, radius = .18f });
        list.Add(new Offer { what = cartons, centre = cartons.position + Vector3.up * .08f, radius = .11f, box = 1 });
    }

    protected override void PickUp(Offer o)
    {
        over = pulled = null;
        box = null;
        from = PointerHeight;
        if (o.what is FryBasket b)
        {
            pulled = b;
            startLevel = b.Level;
            Grip(b.transform, null);
        }
        else if (o.what == bag) { Grip(bag, null); tip = 0; }
        else if (o.box > 0) { box = TakeCarton(); scooped = 0; Grip(box.transform, null); }
        else Grip(o.what.transform, (Carryable)o.what);
    }

    protected override bool Snap(Vector3 point, out Vector3 spot) { spot = point; return false; }

    static Vector3 At(Ray ray, float height) => new Plane(Vector3.up, new Vector3(0, height, 0)).Raycast(ray, out float d) ? ray.GetPoint(d) : ray.GetPoint(1);

    Vector3 Inside(Vector3 p)
    {
        Vector3 q = worktop.InverseTransformPoint(p);
        q.x = Mathf.Clamp(q.x, -worktopSize.x / 2 + .1f, worktopSize.x / 2 - .1f);
        q.z = Mathf.Clamp(q.z, -worktopSize.y / 2 + .05f, worktopSize.y / 2 - .12f);
        return worktop.TransformPoint(q);
    }

    protected override bool Steer(Ray ray, float dt)
    {
        float y = PointerHeight;
        if (pulled) { pulled.Hold(startLevel + (y - from) / .2f); return true; }
        if (Held == bag) { SteerBag(Inside(At(ray, Top + .28f)), y); return true; }
        if (box) { SteerBox(ray, dt); return true; }
        return false;
    }

    /// Over a basket, pulling the mouse down turns the bag over; pushing it up again turns it back.
    void SteerBag(Vector3 aim, float y)
    {
        if (!over)
        {
            foreach (var b in baskets) if (Mathf.Abs(aim.x - b.up.position.x) < .17f) { over = b; from = y; }
        }
        float before = tip, want = 0;
        if (over)
        {
            from = Mathf.Max(from, y);
            want = Mathf.Clamp01((from - y) / pull);
            if (want < .14f && Mathf.Abs(aim.x - over.up.position.x) > .21f) over = null;
        }
        PoseBag(over, aim, want);
        if (over) Pour(over, Mathf.Abs(tip - before) / Mathf.Max(Time.deltaTime, .001f) * 9);
    }

    /// The carton follows the mouse; moved about in a basket that hangs on the rail, it fills up.
    void SteerBox(Ray ray, float dt)
    {
        Vector3 aim = Inside(At(ray, Top + .16f));
        FryBasket b = null;
        foreach (var o in baskets)
        {
            Vector3 d = worktop.InverseTransformVector(aim - o.up.position);
            if (o.Hanging && (o.Count > 0 || o == over) && Mathf.Abs(d.x) < .17f && Mathf.Abs(d.z) < .22f) b = o;
        }
        over = b;
        bool full = box.Count >= portion;
        Vector3 to = aim;
        Quaternion turn = worktop.rotation;
        if (b && !full)
        {
            to = b.up.position + Vector3.ClampMagnitude(Flatten(aim - b.up.position), .085f);
            to.y = Mathf.Max(b.Top.y - .01f, b.up.position.y + .03f);
            turn *= Quaternion.Euler(58, 0, 0);       // its opening digs in, away from the cook
            to -= turn * Vector3.up * .06f;
            float moved = Flatten(aim - last).magnitude;
            scooped += dt * 7 + Mathf.Min(moved, .1f) * 75;
            int n = (int)scooped;
            scooped -= n;
            if (n > 0) Scoop(box, b, n);
        }
        else if (b) to.y = b.Top.y + .14f;
        last = aim;
        float k = 1 - Mathf.Exp(-17 * dt);
        Held.SetPositionAndRotation(Vector3.Lerp(Held.position, to, k), Quaternion.Slerp(Held.rotation, turn, 1 - Mathf.Exp(-12 * dt)));
    }

    protected override void Released(Transform thing, Carryable item, bool snapped, Vector3 spot)
    {
        if (pulled) { pulled.LetGo(); pulled = null; return; }
        if (thing == bag) { bag.rotation = Quaternion.AngleAxis(tip * turnedOver, worktop.forward) * bagTurn; over = null; ReturnBag(); return; }
        if (box)
        {
            if (box.Count >= portion) { Finish(box, Player); OrderManager.Instance.Claim(Player, true); }
            else GiveBack(box);
            box = null;
            over = null;
            return;
        }
        if (item.TryGetComponent(out Dish _) && pass.Put(item)) return;
        LayDown(item, spot);
    }

    /// Not a whole portion: what is in it goes back into a basket.
    public void GiveBack(FriesBox b)
    {
        if (b.Count > 0)
        {
            FryBasket near = null;
            foreach (var o in baskets) if (o.Hanging && (!near || Flat(o.transform.position - b.transform.position) < Flat(near.transform.position - b.transform.position))) near = o;
            if (near) near.PutBack(b.Count, b.Heat);
            if (Engaged) GameUI.Say("Not enough for a whole portion");
        }
        GameAudio.Play(Sfx.Place, b.transform.position);
        Destroy(b.gameObject);
    }

    // ------------------------------------------------------------------ falling fries, hot oil
    void Sizzle(FryBasket b)
    {
        hiss = 1;
        for (int i = 0; i < 12; i++) Bubble(b, .5f);
    }

    protected override void Update()
    {
        base.Update();
        float dt = Time.deltaTime;
        if (dt == 0) return;
        for (int i = falling.Count - 1; i >= 0; i--) if (!Fall(falling[i], dt)) falling.RemoveAt(i);

        int hot = 0;
        for (int i = 0; i < baskets.Length; i++)
        {
            var b = baskets[i];
            if (b.Frying) { hot += b.Count; for (bubbles[i] += dt * (14 + b.Count * .5f); bubbles[i] > 1; bubbles[i]--) Bubble(b, .12f); }
            else if (!b.InOil && b.Wet > 0 && b.Count > 0 && Random.value < dt * 26 * b.Wet) Drip(b);
        }
        hiss = Mathf.MoveTowards(hiss, 0, dt * .8f);
        sound.volume = Mathf.MoveTowards(sound.volume, hot == 0 ? 0 : GameSettings.Effects * Mathf.Min(1, .28f + hot * .006f + hiss * .6f), Time.unscaledDeltaTime * 3);
        sound.pitch = 1.12f + hiss * .16f;
        puff -= dt * hot / 18f;
        if (puff > 0 || hot == 0) return;
        puff = Random.Range(.14f, .26f);
        var any = baskets[Random.Range(0, baskets.Length)];
        if (!any.Frying) return;
        float burn = Mathf.InverseLerp(any.profile.overcookedAt * .9f, any.profile.burntAt, any.Heat);
        Vector3 at = OilSpot(any);
        steam.Emit(new ParticleSystem.EmitParams
        {
            position = at + Vector3.up * .05f, velocity = new Vector3(Random.Range(-.04f, .04f), Random.Range(.24f, .38f), Random.Range(-.04f, .04f)),
            startSize = Random.Range(.06f, .1f) * (1 + burn * .7f), startLifetime = Random.Range(1.1f, 1.8f), startColor = Color.Lerp(steamColor, smokeColor, burn),
        }, 1);
    }

    static Vector3 OilSpot(FryBasket b) => b.oil.position + new Vector3(Random.Range(-.15f, .15f), .004f, Random.Range(-.2f, .2f));

    void Bubble(FryBasket b, float jump) => drops.Emit(new ParticleSystem.EmitParams
    {
        position = OilSpot(b), velocity = new Vector3(Random.Range(-.1f, .1f) * jump, Random.Range(.3f, 1) * jump, Random.Range(-.1f, .1f) * jump),
        startSize = Random.Range(.012f, .03f), startLifetime = Random.Range(.18f, .42f), startColor = oilColor,
    }, 1);

    /// A drop from the bottom of the basket back into the oil.
    void Drip(FryBasket b)
    {
        Vector3 p = b.transform.TransformPoint(Random.Range(-.12f, .12f), 0, Random.Range(-.15f, .15f));
        float height = Mathf.Max(.02f, p.y - b.oil.position.y);
        drops.Emit(new ParticleSystem.EmitParams { position = p, velocity = Vector3.down * .45f, startSize = .011f, startLifetime = height / .45f, startColor = oilColor }, 1);
    }

    /// One fry on its way down. False when it needs no more looking after.
    bool Fall(Falling f, float dt)
    {
        if (!f.fry) return false;
        f.age += dt;
        f.speed += Vector3.down * (7.5f * dt);
        Vector3 p = f.fry.position + f.speed * dt;
        f.fry.Rotate(f.spin * dt, Space.World);
        if (f.into)
        {
            Vector3 to = f.into.Top;
            float k = 1 - Mathf.Exp(-5 * dt);
            p.x = Mathf.Lerp(p.x, Mathf.Clamp(p.x, to.x - .1f, to.x + .1f), k);
            p.z = Mathf.Lerp(p.z, Mathf.Clamp(p.z, to.z - .12f, to.z + .12f), k);
            if (p.y <= to.y)
            {
                if (f.into.Add(f.fry)) return false;
                f.into = null;
            }
        }
        // the basket is full: it jumps off the pile and is gone
        else if (f.speed.y < 0 && p.y < Top + .28f && f.age < .9f)
        {
            Vector2 out_ = Random.insideUnitCircle.normalized * Random.Range(.6f, 1.1f);
            f.speed = new Vector3(out_.x, Random.Range(.8f, 1.3f), -Mathf.Abs(out_.y));
            f.age = 1;
        }
        f.fry.position = p;
        if (f.age > 1.35f) f.fry.localScale = Vector3.one * (f.size * Mathf.Max(0, 1 - (f.age - 1.35f) / .25f));
        if (f.age < 1.6f || f.into) return true;
        Destroy(f.fry.gameObject);
        return false;
    }

    public override void Clear()
    {
        Leave();
        foreach (var f in falling) if (f.fry) Destroy(f.fry.gameObject);
        falling.Clear();
        foreach (var b in baskets) { b.Empty(); b.Raise(); }
        if (returning != null) StopCoroutine(returning);
        BagHome();
        foreach (var c in Carryable.All.ToArray()) if (c.IsFree && Over(c.transform.position)) Destroy(c.gameObject);
    }
}
