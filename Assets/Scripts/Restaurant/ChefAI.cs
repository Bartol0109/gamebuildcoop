using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

public enum ChefState
{
    Idle, CheckingOrders, ReservingOrder, CheckingIngredients, CollectingRawPatty, WalkingToCookingStation, PlacingPatty, Cooking, CollectingCookedPatty, StoringPatty,
    WalkingToAssemblyStation, AssemblingBurger, CompletingOrder, WaitingForKitchenPassSpace, DisposingWaste, ReturningToIdle, HandingOverRole, Recovering,
    FillingFryBasket, LoweringFryBasket, WatchingFries, LiftingFryBasket, ScoopingFries, GrillingFish, TurningFish, PlatingFish,
}

/// The cook who takes over when no player wants to. Decides what to do next and walks there; every step of the work itself
/// is done by the same stations, stacks and recipes a player uses. The body is the same as a guest's.
[DefaultExecutionOrder(34)]
public class ChefAI : StaffAI
{
    [Header("Cooking")]
    [Tooltip("Reading the order board.")]
    public Vector2 readTime = new Vector2(1, 1.8f);
    [Tooltip("How long after it is done meat stays on the grill.")]
    public Vector2 doneMargin = new Vector2(.4f, 1.4f);
    [Tooltip("Meat is taken off first if it would not survive a burger being made, which takes about this long at normal speed.")]
    public float burgerTime = 24;

    [Header("Rush")]
    [Tooltip("How much faster than the tempo above: with one burger to make, and with a kitchen full of orders.")]
    public Vector2 speedUp = new Vector2(1.4f, 1.95f);
    [Tooltip("This many burgers waiting to be made is a full rush.")]
    public int rushAt = 4;
    [Tooltip("While the restaurant is open and it is quiet, this much meat is cooked ahead and kept on the stacks.")]
    public int spareMeat = 2;

    float tempo = 1;
    protected override float Own => tempo;

    /// The more burgers are waiting, the faster. Changes gradually, so it looks like hurrying and not like a switch.
    void Update()
    {
        int waiting = OrderManager.Instance ? OrderManager.Instance.Kitchen.Sum(l => l.Unmade) : 0;
        tempo = Mathf.MoveTowards(tempo, Mathf.Lerp(speedUp.x, speedUp.y, Mathf.InverseLerp(1, rushAt, waiting)), Time.deltaTime * .4f);
    }

    /// From this heat on the chef gets ready to take a piece off.
    float DueAt(Patty p) => p.profile.cookedAt - 3 / tempo;

    ChefState state;
    public ChefState State => Recovering ? ChefState.Recovering : state;
    public Order.Line Task { get; private set; }
    public override string Doing => State.ToString();
    public override PlayerRole Role => PlayerRole.Chef;

    CookingStation grill;
    AssemblyStation table;
    FryerStation fryer;
    PattyRack rack;
    KitchenPass pass;
    TrashBin bin;
    OrderBoard board;
    readonly List<Patty> onPlatter = new List<Patty>();
    readonly Dictionary<Patty, float> margins = new Dictionary<Patty, float>();

    protected override void Awake()
    {
        base.Awake();
        grill = FindAnyObjectByType<CookingStation>();
        table = FindAnyObjectByType<AssemblyStation>();
        fryer = FindAnyObjectByType<FryerStation>();
        rack = FindAnyObjectByType<PattyRack>();
        pass = FindAnyObjectByType<KitchenPass>();
        board = FindAnyObjectByType<OrderBoard>();
        bin = FindObjectsByType<TrashBin>(FindObjectsInactive.Exclude).OrderBy(b => (b.transform.position - table.transform.position).sqrMagnitude).First();
    }

    protected override void Fresh() => state = ChefState.Idle;

    protected override void PutEverythingBack()
    {
        if (carried && carried.TryGetComponent(out Patty p)) { if (p.TryGetComponent(out IngredientPiece piece)) Destroy(piece); table.Loose(p); }
        else if (carried) Destroy(carried.gameObject);
        if (loose) { StockManager.Return(loose.ingredient); Destroy(loose.gameObject); }
        if (carton) fryer.GiveBack(carton);
        if (holdsBag) fryer.ReturnBag();
        if (fryer && fryer.User == this) foreach (var b in fryer.baskets) b.LetGo();
        if (fryer) fryer.Release(this);
        carton = null;
        holdsBag = false;
        carried = null;
        loose = null;
        foreach (var m in onPlatter) if (m) table.Loose(m);
        onPlatter.Clear();
        if (table && table.User == this && !table.Waiting) table.Dismantle();
        if (table) table.Release(this);
        if (grill) grill.Release(this);
        if (Fish) Fish.Release(this);
        if (OrderManager.Instance) OrderManager.Instance.Release(this);
        Task = null;
    }

    // ------------------------------------------------------------------ what next?
    protected override IEnumerator Live()
    {
        while (true)
        {
            yield return null;
            if (!OnDuty)
            {
                if (carried || Task != null || onPlatter.Count > 0 || grill.User == this || table.User == this || fryer.User == this || Fish && Fish.User == this || OrderManager.Instance.TaskOf(this, true) != null) yield return HandOver();
                yield return Rest();
                continue;
            }
            if (carried) { yield return Store(); continue; }

            // meat can't wait, everything else can
            var due = grill.OnGrill.Where(p => p.Heat > DueAt(p)).OrderByDescending(p => p.Heat).FirstOrDefault();
            if (due) { yield return TakeOff(due); continue; }

            if (Golden) { yield return LiftBasket(Golden); continue; }
            if (DueFish is { } hot && hot) { yield return TendFish(hot); continue; }

            var waste = rack.Patties.FirstOrDefault(p => p.State is PattyState.Overcooked or PattyState.Burnt);
            if (waste) { yield return Dispose(waste); continue; }
            if (fryer.HasWaste) { yield return ThrowFries(); continue; }
            if (!pass.HasRoom && CanClear) { yield return ClearPass(); continue; }

            // fries need no looking after, so they are always started first
            int portions = Portions;
            if (portions > 0)
            {
                var ready = fryer.baskets.FirstOrDefault(b => b.Ready && b.Count >= fryer.portion);
                if (ready && pass.HasRoom) { yield return ScoopFries(ready); continue; }
                bool meatSoon = grill.OnGrill.Any(p => p.Heat > DueAt(p) - 7);
                if (!meatSoon)
                {
                    var pale = fryer.baskets.FirstOrDefault(b => b.Hanging && b.Count >= fryer.portion && b.State is PattyState.Raw or PattyState.Cooking);
                    if (pale && pale.Hanging && pale.Count > 0) { yield return LowerBasket(pale); continue; }
                    int started = fryer.baskets.Where(b => !b.Spoiled && b.Count >= fryer.portion).Sum(b => b.Count / fryer.portion);
                    var empty = fryer.baskets.Where(b => b.Hanging && b.Count < fryer.portion && b.Count + StockManager.Count(fryer.fries) >= fryer.portion).OrderByDescending(b => b.Count).FirstOrDefault();
                    if (started < portions && empty) { yield return FillBasket(empty, Mathf.Min(portions - started, empty.capacity / fryer.portion)); continue; }
                }
            }

            if (Fish && Fish.Wanted && Fish.FreeSpot >= 0 && !Fish.PassFull && !grill.OnGrill.Any(p => p.Heat > DueAt(p) - 7)) { yield return GrillFish(Fish.Wanted); continue; }

            Task = OrderManager.Instance.TaskOf(this);       // may have been served or cancelled meanwhile
            if (Task == null && Burgers.Any(l => l.Unmade > 0 && !l.worker && Possible(l))) { yield return TakeOrder(); continue; }

            if (Task != null || grill.OnGrill.Any())
            {
                int missing = MeatNeeded() - Good() - grill.OnGrill.Count();
                missing = Mathf.Min(missing, rack.Capacity - Good() - grill.OnGrill.Count());
                if (missing > 0 && RawLeft && grill.FreeGrill(out _)) { yield return Cook(); continue; }
                // no burger while the fries would go dark in the meantime
                bool dark = fryer.baskets.Any(b => b.Frying && b.Heat + burgerTime / tempo + 6 > b.profile.overcookedAt);
                bool risky = dark || FishOn.Any(f => f.Heat + burgerTime / tempo > f.profile.overcookedAt) || grill.OnGrill.Any(p => p.Heat + burgerTime / tempo > p.profile.overcookedAt);
                // the last piece of meat has to do, even for a double
                int enough = RawLeft || grill.OnGrill.Any() ? MeatIn(Task) : Mathf.Min(MeatIn(Task), Mathf.Max(1, Good()));
                if (Task != null && !risky && Good() >= enough && Possible(Task)) { yield return MakeBurger(); continue; }
                if (CooksAhead) { yield return Cook(); continue; }
                if (grill.OnGrill.Any()) { yield return Watch(); continue; }
            }
            if (CanClear) { yield return ClearPass(); continue; }
            if (FishOn.Any()) { yield return WatchFish(); continue; }
            if (CooksAhead) { yield return Cook(); continue; }
            if (Frying) { yield return WatchFries(); continue; }
            yield return Rest();
        }
    }

    static IEnumerable<Order.Line> Burgers => OrderManager.Instance.Kitchen.Where(l => !l.product.fried && !l.product.fish);

    /// Meat that still has to be cooked.
    bool RawLeft => StockManager.Has(grill.meat) || rack.Patties.Any(p => p.State is PattyState.Raw or PattyState.Cooking);
    /// Without a bun or any meat at all nobody can make a burger. Anything else is simply left out.
    bool Possible(Order.Line l) => StockManager.HasBun(l.Recipe) && (RawLeft || Good() > 0 || grill.OnGrill.Any());

    // ------------------------------------------------------------------ fries
    FriesBox carton;
    bool holdsBag;

    /// Portions somebody is waiting for and no other cook is making, as far as there are fries.
    int Portions
    {
        get
        {
            int wanted = OrderManager.Instance.Kitchen.Where(l => l.product.fried && l.Unmade > 0 && (!l.worker || l.worker == this)).Sum(l => l.Unmade);
            if (wanted == 0) return 0;
            var fine = fryer.baskets.Where(b => !b.Spoiled);
            int rest = fine.Select(b => b.Count < fryer.portion ? b.Count : 0).DefaultIfEmpty(0).Max();
            return Mathf.Min(wanted, fine.Sum(b => b.Count / fryer.portion) + (rest + StockManager.Count(fryer.fries)) / fryer.portion);
        }
    }
    /// A basket that has to come out of the oil now.
    FryBasket Golden => fryer.baskets.FirstOrDefault(b => b.Frying && b.Heat > b.profile.cookedAt - 1.6f / tempo);
    bool Frying => Portions > 0 || fryer.HasWaste || fryer.baskets.Any(b => b.Frying);

    /// So far to the left of a handle that the right arm goes straight to it, beside the face and not across it.
    const float BesideHandle = .2f;

    Vector3 AtFryer(float x) => Before(fryer.transform, x - fryer.transform.position.x, -.74f);

    IEnumerator PullBasket(FryBasket b, float to)
    {
        yield return Reach(b.handle.position - Vector3.up * .05f);
        Body.Grasp(b.handle, -.005f, 0, false);
        Body.LookAt(b.transform.position, 1);
        float from = b.Level, seconds = Random.Range(handTime.x, handTime.y) * 1.3f / Tempo;
        for (float k = 0; k < 1; k += Time.deltaTime / seconds) { b.Hold(Mathf.Lerp(from, to, Mathf.SmoothStep(0, 1, k))); yield return null; }
        b.Hold(to);
        b.LetGo();
        yield return For(pause);
    }

    IEnumerator LiftBasket(FryBasket b)
    {
        Set(ChefState.LiftingFryBasket);
        yield return Reserve(fryer);
        if (fryer.User != this) yield break;
        yield return Go(AtFryer(b.handle.position.x - BesideHandle), 0);
        while (there && b.Frying && b.State == PattyState.Cooking && OnDuty) { Body.LookAt(b.transform.position, .5f); yield return null; }
        if (there && b.Frying) yield return PullBasket(b, 1);
        Straighten();
        fryer.Release(this);
    }

    IEnumerator LowerBasket(FryBasket b)
    {
        Set(ChefState.LoweringFryBasket);
        yield return Reserve(fryer);
        if (fryer.User != this) yield break;
        yield return Go(AtFryer(b.handle.position.x - BesideHandle), 0);
        if (there && b.Hanging) yield return PullBasket(b, 0);
        Straighten();
        fryer.Release(this);
    }

    /// Turns the bag over the basket until enough has fallen out, and lets it down into the oil.
    IEnumerator FillBasket(FryBasket b, int portions)
    {
        Set(ChefState.FillingFryBasket);
        yield return Reserve(fryer);
        if (fryer.User != this) yield break;
        OrderManager.Instance.Claim(this, true);
        yield return Go(AtFryer(fryer.bag.position.x), 0);
        if (!there || !OnDuty) { fryer.Release(this); yield break; }
        yield return Reach(fryer.bag.position + Vector3.up * .15f);
        holdsBag = true;
        GameAudio.Play(Sfx.Pick, fryer.bag.position);
        Body.Grasp(fryer.bag, .13f, .14f, true);
        Body.Lean(0);
        Vector3 up = fryer.bag.position + new Vector3(-.1f, .24f, -.12f);
        for (float t = 0; t < .35f; t += Time.deltaTime * Tempo) { fryer.PoseBag(null, up, 0); yield return null; }
        // the bag goes along on the way to the basket
        Body.WorkAt(AtFryer(b.up.position.x + .16f), 0);
        for (float t = 0; Body.Busy && t < 4; t += Time.deltaTime)
        {
            Body.Pace = Tempo;
            fryer.PoseBag(null, new Vector3(Body.HoldPoint.x, up.y, up.z), 0);
            yield return null;
        }
        int wanted = portions * fryer.portion;
        Body.LookAt(b.up.position, 3);
        for (float t = 0, turned = 0; t < 8 && fryer.Coming(b) < wanted && StockManager.Has(fryer.fries); t += Time.deltaTime)
        {
            turned = Mathf.MoveTowards(turned, 1, Time.deltaTime * 1.5f * Tempo);
            fryer.PoseBag(b, default, turned + Mathf.Sin(t * 22) * .035f * turned);
            fryer.Pour(b);
            yield return null;
        }
        for (float t = 0; t < .3f; t += Time.deltaTime * Tempo) { fryer.PoseBag(b, default, 0); yield return null; }
        fryer.ReturnBag();
        holdsBag = false;
        Straighten();
        for (float t = 0; t < 1.2f && b.Count < fryer.Coming(b); t += Time.deltaTime) yield return null;
        yield return Go(AtFryer(b.handle.position.x), 0);
        if (there && b.Hanging && b.Count > 0) { Set(ChefState.LoweringFryBasket); yield return PullBasket(b, 0); }
        Straighten();
        fryer.Release(this);
    }

    /// One portion out of a basket that has dripped dry.
    IEnumerator ScoopFries(FryBasket b)
    {
        Set(ChefState.ScoopingFries);
        yield return Reserve(fryer);
        if (fryer.User != this) yield break;
        OrderManager.Instance.Claim(this, true);
        Vector3 pile = fryer.cartons.position + Vector3.up * .06f;
        yield return Go(AtFryer((pile.x + b.up.position.x) / 2), 0);
        if (there && OnDuty)
        {
            yield return Reach(pile);
            carton = fryer.TakeCarton();
            GameAudio.Play(Sfx.Pick, pile);
            Body.Grasp(carton.transform, .04f, .05f, false);
            yield return Move(carton.transform, b.Top + new Vector3(0, .09f, -.1f), .08f);
            Quaternion flat = carton.transform.rotation;
            for (float t = 0; t < 3 && carton.Count < fryer.portion && b.Count > 0; t += Time.deltaTime * Tempo)
            {
                float stroke = Mathf.Sin(t * 9);
                carton.transform.SetPositionAndRotation(b.Top + new Vector3(stroke * .03f, .03f + .02f * Mathf.Cos(t * 9), -.07f + stroke * .05f), Quaternion.Slerp(carton.transform.rotation, flat * Quaternion.Euler(52, 0, 0), 1 - Mathf.Exp(-12 * Time.deltaTime)));
                if ((int)(t * 22) > carton.Count) fryer.Scoop(carton, b, 1);
                yield return null;
            }
            carton.transform.rotation = flat;
            yield return Move(carton.transform, Body.HoldPoint, .05f);
            if (carton.Count >= fryer.portion) fryer.Finish(carton, this); else fryer.GiveBack(carton);
            carton = null;
            Body.Nod();
        }
        Straighten();
        fryer.Release(this);
        yield return For(pause);
    }

    IEnumerator ThrowFries()
    {
        Set(ChefState.DisposingWaste);
        yield return Reserve(fryer);
        if (fryer.User != this) yield break;
        var b = fryer.baskets.FirstOrDefault(x => x.Hanging && x.Spoiled);
        if (b)
        {
            yield return Go(AtFryer(b.handle.position.x), 0);
            if (there) { yield return Reach(b.handle.position); fryer.Discard(); Body.ShakeHead(); }
        }
        Straighten();
        fryer.Release(this);
        yield return For(pause);
    }

    IEnumerator WatchFries()
    {
        Set(ChefState.WatchingFries);
        var b = fryer.baskets.OrderByDescending(x => x.Frying ? x.Heat : -1).First();
        yield return Go(AtFryer(b.transform.position.x), 0);
        Body.LetGo(Random.value < .6f);
        for (float t = 0; t < 1.5f && OnDuty && !hurry && !Golden && !DueFish; t += Time.deltaTime)
        {
            if (Random.value < Time.deltaTime * .6f) Body.LookAt(Random.value < .7f ? b.transform.position : board.transform.position, 1.2f);
            if (Portions > 0 && fryer.baskets.Any(x => x.Ready && x.Count >= fryer.portion) && pass.HasRoom) break;
            yield return null;
        }
        yield return null;
    }

    // ------------------------------------------------------------------ fish
    static FishGrill Fish => FishGrill.Instance;
    static IEnumerable<GrillFish> FishOn => Fish ? Fish.OnGrill : Enumerable.Empty<GrillFish>();
    /// One that has to be turned or taken off now.
    GrillFish DueFish => FishOn.Where(f => !f.Turning && f.Heat > f.profile.cookedAt - 2.5f / tempo).OrderByDescending(f => f.Heat).FirstOrDefault();

    Vector3 AtFish(Vector3 p) => Before(Fish.transform, Vector3.Dot(p - Fish.transform.position, Fish.transform.right), -.68f);

    /// One off the ice and onto the bars.
    IEnumerator GrillFish(FishSpecies kind)
    {
        Set(ChefState.GrillingFish);
        yield return Reserve(Fish);
        if (Fish.User != this) yield break;
        Vector3 from = Fish.IceOf(kind).position;
        yield return Go(AtFish(from), 0);
        if (there && OnDuty)
        {
            yield return Reach(from);
            var f = Fish.TakeRaw(kind);
            if (f)
            {
                yield return Lift(f.Item);
                int spot = Fish.FreeSpot;
                if (spot >= 0) yield return Go(AtFish(Fish.spots[spot].position), 0);
                if (there && spot >= 0 && Fish.FreeSpot == spot)
                {
                    yield return Move(f.transform, Fish.spots[spot].position + Vector3.up * .02f, .08f);
                    Fish.LayOnGrill(f, spot);
                    carried = null;
                }
            }
        }
        Body.Lean(0);
        if (!carried) Body.LetGo();
        Fish.Release(this);
        yield return For(pause);
    }

    /// Turned when the first side is done, onto the plate after the second, into the bin when it is burnt.
    IEnumerator TendFish(GrillFish f)
    {
        Set(f.Above >= f.profile.cookedAt ? ChefState.PlatingFish : ChefState.TurningFish);
        yield return Reserve(Fish);
        if (Fish.User != this) yield break;
        yield return Go(AtFish(f.transform.position), 0);
        float wait = Random.Range(doneMargin.x, doneMargin.y);
        while (there && f && f.Heat < f.profile.cookedAt + wait && OnDuty) { Body.LookAt(f.transform.position, .5f); yield return null; }
        if (there && f && OnDuty)
        {
            yield return Reach(f.transform.position + Vector3.up * .03f);
            if (f && !f.Burnt && f.Above < f.profile.cookedAt) { f.Turn(); yield return For(pause); }
            else if (f)
            {
                Fish.TakeOff(f);
                yield return Lift(f.Item);
                if (!f.Burnt)
                {
                    yield return Go(AtFish(Fish.plate.position), 0);
                    if (there) yield return Move(f.transform, Fish.plate.position, .06f);
                    for (float t = 0; t < 6 && Fish.PassFull && OnDuty; t += Time.deltaTime) yield return null;
                    if (!Fish.PassFull && Fish.Serve(f)) { carried = null; Body.Nod(); }
                }
            }
        }
        Body.Lean(0);
        if (!carried) Body.LetGo();
        Fish.Release(this);
        if (carried) yield return ToBin();
    }

    IEnumerator WatchFish()
    {
        Set(ChefState.Cooking);
        var f = FishOn.OrderByDescending(x => x.Heat).First();
        yield return Go(AtFish(f.transform.position), 0);
        Body.LetGo(Random.value < .6f);
        for (float t = 0; t < 2 && f && OnDuty && !hurry && !DueFish && !Golden; t += Time.deltaTime)
        {
            if (Random.value < Time.deltaTime * .6f) Body.LookAt(Random.value < .7f ? f.transform.position : board.transform.position, 1.2f);
            yield return null;
        }
        yield return null;
    }

    int Good() => rack.Patties.Count(p => p.State == PattyState.Cooked);
    static int MeatIn(Order.Line l) => l != null && l.Recipe ? l.Recipe.steps.Count(s => s.needsCooking) : 0;
    static int MeatNeeded() => OrderManager.Instance.Kitchen.Where(l => l.Unmade > 0).Sum(l => l.Unmade * MeatIn(l));

    /// Nobody is waiting for this piece yet, but the next order will be ready much sooner.
    bool CooksAhead
    {
        get
        {
            if (!RestaurantManager.Instance.IsOpen || !RawLeft || Burgers.Sum(l => l.Unmade) > 1) return false;
            int cooking = grill.OnGrill.Count();
            return Good() + cooking < MeatNeeded() + spareMeat && rack.Count + cooking < rack.Capacity && grill.FreeGrill(out _);
        }
    }

    void Set(ChefState s) => state = s;

    IEnumerator Reserve(Station s)
    {
        for (float t = 0; !s.Reserve(this) && t < 4 && OnDuty; t += .25f) yield return new WaitForSeconds(.25f);
    }

    // ------------------------------------------------------------------ the jobs
    IEnumerator TakeOrder()
    {
        Set(ChefState.CheckingOrders);
        yield return Go(Before(table.transform, 0, -.95f), 0);
        Body.LookAt(board.transform.position, 2.5f);
        yield return For(readTime);
        if (!OnDuty) yield break;
        Set(ChefState.ReservingOrder);
        Task = OrderManager.Instance.Claim(this);
        Body.Nod();
        yield return For(pause);
        Set(ChefState.CheckingIngredients);
        Body.LookAt(rack.transform.position, 1);
        yield return For(pause);
    }

    /// One raw patty, or one that came off too early, onto the grill.
    IEnumerator Cook()
    {
        yield return Reserve(grill);
        if (grill.User != this) yield break;
        Set(ChefState.CollectingRawPatty);
        var early = rack.Patties.FirstOrDefault(p => p.State is PattyState.Raw or PattyState.Cooking);
        Vector3 from = early ? early.transform.position : grill.rawBox.position;
        yield return Go(Before(grill.transform, from.x - grill.transform.position.x), 0);
        if (there && OnDuty)
        {
            yield return Reach(from);
            if (early && !rack.Has(early)) { Back(); yield break; }
            var patty = early ? early : grill.TakeRaw();
            if (!patty) { Back(); yield break; }
            rack.Remove(patty);
            yield return Lift(patty.Item);
            Set(ChefState.WalkingToCookingStation);
            if (grill.FreeGrill(out Vector3 spot))
            {
                yield return Go(Before(grill.transform, spot.x - grill.transform.position.x), 0);
                if (there && grill.FreeGrill(out spot))
                {
                    Set(ChefState.PlacingPatty);
                    yield return Move(carried.transform, spot + Vector3.up * .02f, .1f);
                    grill.LayOnGrill(patty, spot);
                    carried = null;
                }
            }
        }
        Back();
        yield return For(pause);

        void Back() { Body.Lean(0); if (!carried) Body.LetGo(); grill.Release(this); }
    }

    /// Stands by the grill until the next piece is ready.
    IEnumerator Watch()
    {
        Set(ChefState.Cooking);
        var next = grill.OnGrill.OrderByDescending(p => p.Heat).FirstOrDefault();
        if (!next) yield break;
        yield return Go(Before(grill.transform, next.transform.position.x - grill.transform.position.x, -.72f), 0);
        Body.LetGo(Random.value < .6f);
        for (float t = 0; t < 2.5f && next && OnDuty && !hurry; t += Time.deltaTime)
        {
            if (Random.value < Time.deltaTime * .5f) Body.LookAt(Random.value < .7f ? next.transform.position : board.transform.position, 1.4f);
            if (next.Heat > DueAt(next) || Golden || DueFish) break;
            yield return null;
        }
    }

    IEnumerator TakeOff(Patty p)
    {
        Set(ChefState.CollectingCookedPatty);
        yield return Reserve(grill);
        if (grill.User != this) yield break;
        yield return Go(Before(grill.transform, p.transform.position.x - grill.transform.position.x), 0);
        if (!margins.TryGetValue(p, out float wait)) margins[p] = wait = Random.Range(doneMargin.x, doneMargin.y);
        while (there && p && p.Item.IsFree && p.Heat < p.profile.cookedAt + wait && OnDuty) { Body.LookAt(p.transform.position, .5f); yield return null; }
        if (there && p && p.Item.IsFree && grill.Hot(p.transform.position) && OnDuty)
        {
            margins.Remove(p);
            yield return Reach(p.transform.position + Vector3.up * .03f);
            if (p && p.Item.IsFree) { p.Item.Pin(true); yield return Lift(p.Item); }
        }
        Body.Lean(0);
        grill.Release(this);
        if (carried) yield return Store();
    }

    /// Whatever is in the hand goes where it belongs: good meat to the stacks, the rest into the bin.
    IEnumerator Store()
    {
        var p = carried.GetComponent<Patty>();
        if (!p || p.State is PattyState.Overcooked or PattyState.Burnt) { yield return ToBin(); yield break; }
        Set(ChefState.StoringPatty);
        int place = rack.Next(0, out Vector3 spot) ? 0 : 1;
        if (place == 1) rack.Next(1, out spot);
        yield return Go(Before(grill.transform, spot.x - grill.transform.position.x), 0);
        if (!carried) yield break;
        if (there) yield return Move(carried.transform, spot + Vector3.up * .03f, .08f);
        carried = null;
        table.Loose(p);
        Body.Lean(0);
        Body.LetGo();
        yield return For(pause);
    }

    IEnumerator Dispose(Patty p)
    {
        Set(ChefState.DisposingWaste);
        yield return Go(Before(grill.transform, p.transform.position.x - grill.transform.position.x), 0);
        if (!there || !rack.Has(p)) yield break;
        yield return Reach(p.transform.position);
        if (!rack.Has(p)) yield break;
        rack.Remove(p);
        yield return Lift(p.Item);
        yield return ToBin();
    }

    float nextClear;
    bool CanClear => Time.time >= nextClear && pass.Leftover;

    /// Takes away a burger that was made for somebody who has left.
    IEnumerator ClearPass()
    {
        Set(ChefState.DisposingWaste);
        nextClear = Time.time + 15;     // doesn't keep trying when the way is blocked
        var food = pass.Leftover;
        Transform at = pass.middle;
        yield return Go(at.position + at.right * Vector3.Dot(food.transform.position - at.position, at.right) - at.forward * .68f, at.eulerAngles.y);
        if (!there || !food || pass.Leftover != food) yield break;
        yield return Reach(food.transform.position);
        if (!food || !food.IsFree) { Body.Lean(0); Body.LetGo(); yield break; }
        food.Pin(true);
        yield return Lift(food);
        nextClear = 0;
        yield return ToBin();
    }

    IEnumerator ToBin()
    {
        Set(ChefState.DisposingWaste);
        yield return Go(Before(bin.transform, 0, -.72f), 0);
        if (!carried) yield break;
        bin.Open(1);
        yield return Move(carried.transform, bin.transform.position + Vector3.up * 1.05f - Vector3.forward * .2f, .05f);
        var item = carried;
        carried = null;
        bin.Throw(item);
        Body.Lean(0);
        Body.LetGo();
        yield return For(pause);
    }

    IEnumerator MakeBurger()
    {
        Set(ChefState.WalkingToAssemblyStation);
        yield return Reserve(table);
        if (table.User != this) yield break;
        if (table.Stack.Count > 0)      // somebody's burger is still waiting here
        {
            if (table.Waiting && pass.HasRoom) table.Finish(this); else if (!table.Waiting) table.Dismantle();
            if (table.Stack.Count > 0) { Set(ChefState.WaitingForKitchenPassSpace); yield return For(new Vector2(1, 1.5f)); table.Release(this); yield break; }
        }
        if (table.Begin(this) != Task) { table.Release(this); yield break; }
        var steps = table.recipe.steps;

        // first the meat, off the stacks and onto the platter
        int pieces = steps.Count(s => s.needsCooking);
        if (!RawLeft && !grill.OnGrill.Any()) pieces = Mathf.Min(pieces, Good());
        for (int i = pieces; i > 0 && OnDuty; i--)
        {
            var meat = rack.Best();
            if (!meat) break;
            yield return Go(Before(grill.transform, meat.transform.position.x - grill.transform.position.x), 0);
            if (!there || !rack.Has(meat)) break;
            yield return Reach(meat.transform.position);
            if (!rack.Has(meat)) break;
            rack.Remove(meat);
            yield return Lift(meat.Item);
            yield return Go(Before(table.transform, .2f), 0);
            yield return Move(carried.transform, table.platter.position + Vector3.up * (.01f + onPlatter.Count * .045f), .08f);
            onPlatter.Add(meat);
            carried = null;
            yield return For(pause);
        }

        // then from the bottom up, exactly as the recipe says
        bool whole = pieces > 0 && onPlatter.Count == pieces;
        if (whole && OnDuty)
        {
            Set(ChefState.AssemblingBurger);
            yield return Go(Before(table.transform, 0), 0);
            foreach (var step in steps)
            {
                if (!OnDuty || !there) { whole = false; break; }
                if (step.needsCooking ? onPlatter.Count == 0 : !StockManager.Has(step)) continue;       // there is none left, so it goes without
                IngredientPiece piece;
                if (step.needsCooking)
                {
                    var meat = onPlatter[onPlatter.Count - 1];
                    yield return Reach(meat.transform.position);
                    onPlatter.Remove(meat);
                    piece = table.Make(meat);
                    carried = meat.Item;
                }
                else
                {
                    Vector3 box = table.PlaceOf(step).position;
                    yield return Reach(box);
                    piece = table.Make(step);
                    if (!piece) { Straighten(); continue; }
                    loose = piece;
                }
                GameAudio.Play(Sfx.Pick, piece.transform.position);
                if (piece.InBottle) Body.Grasp(piece.transform, .045f, .13f, false); else Body.Grasp(piece.transform, .12f, .015f, false);
                yield return Move(piece.transform, table.NextSpot + Vector3.up * .035f, .12f);
                table.Add(piece);
                carried = null;
                loose = null;
                while (piece && piece.InBottle) yield return null;      // a good squeeze
                Body.LetGo();
                Body.Lean(3);
                yield return For(pause);
            }
        }
        Body.Lean(0);
        Body.LetGo();
        if (whole && OnDuty)
        {
            Set(ChefState.CompletingOrder);
            Body.LookAt(table.buildSpot.position, 1);
            yield return For(pause);
            while (!table.Finish(this) && OnDuty && !CanClear) { Set(ChefState.WaitingForKitchenPassSpace); Body.LookAt(pass.transform.position, 1); yield return For(new Vector2(.8f, 1.2f)); }
            if (table.Stack.Count == 0) { Task = null; Body.Nod(); Body.LookAt(pass.transform.position + Vector3.up, 1.5f); }
        }
        else
        {
            foreach (var m in onPlatter) table.Loose(m);
            onPlatter.Clear();
            table.Dismantle();
        }
        table.Release(this);
        yield return For(pause);
    }

    IngredientPiece loose;

    IEnumerator HandOver()
    {
        Set(ChefState.HandingOverRole);
        if (carried) yield return Store();
        PutEverythingBack();
        Body.Lean(0);
        Body.LetGo();
        Body.Nod();
        yield return For(pause);
    }

    /// Out of the way, hands on the hips, a look round now and then.
    IEnumerator Rest()
    {
        if ((transform.position - idleSpot.position).sqrMagnitude > .2f)
        {
            Set(ChefState.ReturningToIdle);
            bool duty = OnDuty;
            Body.LetGo();
            Body.WorkAt(idleSpot.position, idleSpot.eulerAngles.y);
            for (float t = 0; Body.Busy && t < 15; t += Time.deltaTime) { if (OnDuty != duty || Work) { Body.StopWalking(); yield break; } yield return null; }
            Body.LetGo(Random.value < .6f);
        }
        Set(ChefState.Idle);
        for (float t = 0, next = 0; t < 3 && !hurry && !(OnDuty && Work); t += Time.deltaTime)
        {
            if ((next -= Time.deltaTime) < 0) { next = Random.Range(2f, 5f); if (Random.value < .25f) Body.LookAt(board.transform.position, 2); else Body.LookAround(2); }
            yield return null;
        }
        hurry = false;
    }

    bool Work => OnDuty && (Frying || FishOn.Any() || Fish && Fish.Wanted && !Fish.PassFull || Burgers.Any(l => l.Unmade > 0 && (!l.worker || l.worker == this) && Possible(l)) || grill.OnGrill.Any() || CanClear || CooksAhead);
}
