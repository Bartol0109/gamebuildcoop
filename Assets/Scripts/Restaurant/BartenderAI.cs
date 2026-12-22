using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

public enum BartenderState
{
    Idle, GettingCup, MakingJuice, PouringBeer, GrindingCoffee, MakingCoffee, PuttingDrinkOnBar, LoadingTray, CallingForTray, WatchingMachines, CleaningBar, ReturningToIdle, HandingOverRole, Recovering, GettingBottle,
}

/// Makes the drinks when no player wants to, with the same cups and machines a player uses. Finished drinks go onto the
/// waiter's tray. Without a tray on the bar they wait there, and everybody hears about it.
[DefaultExecutionOrder(34)]
public class BartenderAI : StaffAI
{
    [Header("The bar")]
    public CupDispenser juiceCups;
    public CupDispenser coffeeCups;
    public CupDispenser mugs;
    public DrinkStation juice;
    public DrinkStation beer;
    public EspressoMachine coffee;
    public CoffeeGrinder mill;
    [Tooltip("Drinks wait here while there is no tray.")]
    public PassShelf shelf;
    public TrayMat mat;
    public Transform bell, cloth;

    [Header("Where is that tray?")]
    [Tooltip("Seconds a finished drink may stand there before the first shout.")]
    public float firstShout = 1.2f;
    [Tooltip("Seconds between shouts, from - to.")]
    public Vector2 shoutEvery = new Vector2(7, 11);
    [Tooltip("Farther away than this the player gets a note on the screen as well.")]
    public float earshot = 9;
    public string[] calls =
    {
        "Hey! Bring me a tray!", "Where's my tray?!", "These drinks won't walk by themselves!", "Tray! Now! Please!", "I only have two fins! Tray!", "It's getting warm! TRAY!", "Hello?! Anybody with a tray?",
    };
    public string[] thanks = { "Finally!", "About time!", "There it is!", "A tray! I nearly cried." };
    public string[] loaded = { "All yours. Go, go, go!", "Loaded! Off you go.", "Careful, that's my best work.", "Don't spill it!" };
    public string[] more = { "Wait, there's more coming!", "Hold on, I'm not done yet.", "One moment, more is on the way!" };
    public string[] full = { "That tray is full. Go!", "No more room on there!" };
    public string[] orders = { "Coming right up!", "On it!", "Drinks? My favourite.", "Give me a minute!" };

    BartenderState state;
    public BartenderState State => Recovering ? BartenderState.Recovering : state;
    public override string Doing => State.ToString();
    public override PlayerRole Role => PlayerRole.Bartender;
    /// Angry, because there is nowhere to put the drinks.
    public bool Upset { get; private set; }

    float nextShout = -1, shoutAt = -99, nextReply, happyFor;
    int lastMissing;
    bool trayLoaded;

    /// An AI waiter fetches the drinks from the bar and brings a tray along, so there is nothing to shout about.
    static bool Fetched => StaffManager.Instance.AiMayWork(PlayerRole.DefaultPlayer);
    bool TrayHere => !Fetched && mat.Here;

    void Set(BartenderState s) => state = s;

    protected override void Fresh()
    {
        Set(BartenderState.Idle);
        nextShout = -1;
        Calm();
    }

    void Calm()
    {
        Upset = false;
        Body.Feel(Feeling.Neutral);
    }

    protected override void PutEverythingBack()
    {
        var right = carried;
        var left = second;
        carried = second = null;
        Body.KeepInLeft(null);
        if (right) PutBack(right);
        if (left) PutBack(left);
    }

    void PutBack(Carryable item)
    {
        if (item.TryGetComponent(out Portafilter f)) (coffee.dock.Filter || coffee.dock.Moving ? mill.dock : coffee.dock).Insert(f, true);
        else if (FridgeOf(item) is { } f2 && f2 && !(shelf && shelf.Put(item))) f2.PutBack(item);
        else if (item.GetComponent<Cup>() is { } b && b && b.bottled) return;
        else if (!item.TryGetComponent(out Cup c) || !c.Full || !shelf || !shelf.Put(item)) Destroy(item.gameObject);
    }

    // ------------------------------------------------------------------ what next?
    protected override IEnumerator Live()
    {
        while (true)
        {
            yield return null;
            if (!carried && second) SwapHands();
            if (!OnDuty)
            {
                if (carried) yield return HandOver();
                yield return Rest();
                continue;
            }
            if (carried) { yield return PutAway(); continue; }
            var job = Next();
            if (job != null) { yield return job(); continue; }
            if (!TrayHere && !Fetched && Finished.Any()) { yield return Call(); continue; }
            if (Pouring) { yield return Watch(); continue; }
            yield return Rest();
        }
    }

    /// Drinks on the bar that somebody is waiting for.
    IEnumerable<Carryable> Finished => shelf.Standing.Where(c => c.TryGetComponent(out Servable s) && s.Cup && s.Cup.Full && s.For != null);

    /// Its guest has left. It may wait for the next one who wants the same, as long as there is room.
    Carryable Unwanted
    {
        get
        {
            foreach (var c in shelf.Standing) if (c.TryGetComponent(out Servable s) && s.Cup && s.For == null) return c;
            return null;
        }
    }

    Carryable ForTray()
    {
        if (!TrayHere) return null;
        foreach (var c in Finished) if (mat.Tray.FreeSpot(c, out _)) return c;
        return null;
    }

    /// How many somebody is waiting for and there is something left to make them of. Coffee may be ground already.
    static int Missing(CupMachine m) => !m.Supplied ? 0 : Mathf.Min(OrderManager.Instance.Missing(m.drink.product), (m is DrinkStation d && d.Keg ? d.Keg.Pours : StockManager.Count(m.drink.product)) + (m is EspressoMachine e && e.filter.Full ? 1 : 0));
    static BottleFridge[] Fridges => DrinksBar.Instance ? DrinksBar.Instance.small : Array.Empty<BottleFridge>();
    static int Missing(BottleFridge f) => Mathf.Min(OrderManager.Instance.Missing(f.Drink), f.Left);
    /// Where this bottle came from; null for everything else.
    static BottleFridge FridgeOf(Carryable item) => DrinksBar.Instance && item && item.TryGetComponent(out Cup c) && c.bottled ? DrinksBar.Instance.For(item.GetComponent<Servable>().product) : null;
    int MissingDrinks => Missing(juice) + Missing(beer) + Missing(coffee) + Fridges.Sum(Missing);
    bool Pouring => juice.Running || beer.Running || coffee.Running || mill.Running;
    CupMachine[] Machines => new CupMachine[] { beer, juice, coffee };
    CupMachine MachineFor(Cup c) => c.size == coffee.size ? coffee : c.size == beer.size ? beer : juice;
    CupDispenser PileOf(CupMachine m) => m == coffee ? coffeeCups : m == beer ? mugs : juiceCups;
    BartenderState Making(CupMachine m) => m == coffee ? BartenderState.MakingCoffee : m == beer ? BartenderState.PouringBeer : BartenderState.MakingJuice;

    /// The most urgent thing to do, or nothing. Coffee takes longest, so it is started first and the juice runs meanwhile.
    Func<IEnumerator> Next()
    {
        var ready = ForTray();
        if (ready) return () => TakeFromBar(ready);
        bool room = shelf.HasRoom;
        if (!room && Unwanted is { } old) return () => Discard(old);
        foreach (var m in Machines) if (m.Ready && (room || TrayHere && mat.Tray.FreeSpot(m.Inside.Item, out _))) return () => Collect(m);
        if (room || TrayHere) foreach (var f in Fridges) if (Missing(f) > 0) return () => GetBottle(f);
        if (Missing(coffee) > 0 && Brew() is { } step) return step;
        if (Missing(beer) > 0 && beer.Vacant) return () => PlaceCup(mugs, beer, BartenderState.PouringBeer);     // it pours by itself
        if (Missing(juice) > 0 && juice.Vacant) return Squeeze;
        if (Missing(juice) > 0 && juice.Unstarted) return Press;
        return null;
    }

    /// The next step towards an espresso, wherever the cup and the portafilter happen to be.
    Func<IEnumerator> Brew()
    {
        if (coffee.Vacant) return () => PlaceCup(coffeeCups, coffee, BartenderState.MakingCoffee);
        if (coffee.Running || coffee.Ready || coffee.dock.Moving || mill.dock.Moving) return null;
        var f = coffee.filter;
        if (coffee.dock.Filter) return f.Full || mill.dock.Filter ? null : ToMill;
        if (mill.dock.Filter) return mill.Running ? null : f.Full ? FromMill : Grind;
        return f.Item.IsFree ? FindFilter : null;
    }

    // ------------------------------------------------------------------ making drinks
    IEnumerator PlaceCup(CupDispenser pile, CupMachine machine, BartenderState what)
    {
        Set(BartenderState.GettingCup);
        yield return Go(Before(pile.transform), 0);
        if (!there || !OnDuty) yield break;
        yield return Reach(pile.Focus);
        var cup = pile.Take();
        cup.Pin(true);
        yield return Lift(cup);
        Set(what);
        yield return Insert(machine);
    }

    /// The cup in the hand goes under the tap.
    IEnumerator Insert(CupMachine machine)
    {
        yield return Go(Before(machine.transform), 0);
        if (!there || !carried || !machine.Insert(carried.GetComponent<Cup>())) yield break;
        carried = null;
        Body.LookAt(machine.slot.position, 1);
        Body.ReachOut(machine.slot.position + Vector3.up * .06f);
        yield return new WaitForSeconds(.4f);
        Straighten();
    }

    Vector3 AtFridge(BottleFridge f)
    {
        Vector3 p = f.transform.position + f.transform.forward * .52f;
        p.y = idleSpot.position.y;
        return p;
    }

    /// Out of the small fridge under the bar, and up onto it.
    IEnumerator GetBottle(BottleFridge f)
    {
        Set(BartenderState.GettingBottle);
        yield return Go(AtFridge(f), 180);
        if (!there || !OnDuty) yield break;
        f.Open(1.6f);
        yield return Reach(f.hand.position);
        var bottle = Missing(f) > 0 ? f.Take() : null;
        if (!bottle) { Straighten(); yield break; }
        bottle.Pin(true);
        yield return Lift(bottle);
        yield return Deliver();
    }

    IEnumerator Squeeze()
    {
        yield return PlaceCup(juiceCups, juice, BartenderState.MakingJuice);
        if (there && juice.Unstarted) yield return Press();
    }

    IEnumerator Press()
    {
        Set(BartenderState.MakingJuice);
        yield return Go(Before(juice.transform), 0);
        if (!there) yield break;
        yield return Reach(juice.tap.position + Vector3.up * .08f);
        juice.Begin();
        Straighten();
        yield return For(pause);
    }

    /// Picks the portafilter out of one machine and locks it into the other.
    IEnumerator Carry(Transform from, FilterDock source, Transform to, FilterDock target, BartenderState what)
    {
        Set(what);
        yield return Go(Before(from), 0);
        if (!there || !source.Filter || !OnDuty) yield break;
        yield return Reach(source.place.position);
        var f = source.Eject();
        if (!f) { Straighten(); yield break; }
        f.Item.Pin(true);
        yield return Lift(f.Item);
        yield return Lock(to, target);
    }

    IEnumerator Lock(Transform to, FilterDock target)
    {
        yield return Go(Before(to), 0);
        if (!there || !carried || target.Filter || target.Moving) yield break;
        var f = carried.GetComponent<Portafilter>();
        carried = null;
        Body.LookAt(target.place.position, 1);
        target.Insert(f);
        for (float t = 0; target.Moving && t < 2; t += Time.deltaTime) yield return null;     // the hand stays on it while it turns
        Straighten();
    }

    IEnumerator ToMill()
    {
        yield return Carry(coffee.transform, coffee.dock, mill.transform, mill.dock, BartenderState.GrindingCoffee);
        if (there && mill.dock.Filter) yield return Grind();
    }

    IEnumerator Grind()
    {
        Set(BartenderState.GrindingCoffee);
        yield return Go(Before(mill.transform), 0);
        if (!there) yield break;
        yield return Reach(mill.Focus + Vector3.up * .1f);
        mill.Begin();
        Straighten();
        yield return For(pause);
    }

    IEnumerator FromMill() => Carry(mill.transform, mill.dock, coffee.transform, coffee.dock, BartenderState.MakingCoffee);

    /// Somebody left it lying about. From far away it is simply the spare one from under the counter.
    IEnumerator FindFilter()
    {
        Set(BartenderState.GrindingCoffee);
        var f = coffee.filter;
        Vector3 at = f.transform.position, way = at - mat.transform.position;
        bool near = Mathf.Abs(way.x) < 3 && at.y > .8f && way.z > -.4f && way.z < 3.4f;
        bool front = way.z < 1.4f;
        yield return near ? Go(front ? AtBar(at.x) : new Vector3(at.x, idleSpot.position.y, Before(mill.transform).z), front ? 180 : 0) : Go(Before(mill.transform), 0);
        if (!there || !f.Item.IsFree) { yield return For(pause); yield break; }
        if (near) yield return Reach(f.transform.position);
        if (!f.Item.IsFree) { Straighten(); yield break; }
        f.Item.Pin(true);
        if (!near) f.transform.position = Before(mill.transform, .1f, -.3f) + Vector3.up * .6f;
        yield return Lift(f.Item);
        if (f.Full) yield return Lock(coffee.transform, coffee.dock); else yield return Lock(mill.transform, mill.dock);
    }

    // ------------------------------------------------------------------ handing them out
    Vector3 AtBar(float x)
    {
        // a little farther back where the small fridges are
        Vector3 p = Before(mat.transform, 0, x > 7.35f && DrinksBar.Instance ? .85f : .69f);
        p.x = x;
        return p;
    }

    IEnumerator Collect(CupMachine machine)
    {
        Set(Making(machine));
        yield return Go(Before(machine.transform), 0);
        if (!there || !machine.Ready) yield break;
        yield return Reach(machine.slot.position + Vector3.up * .05f);
        var cup = machine.Remove();
        if (!cup) { Straighten(); yield break; }
        cup.Pin(true);
        yield return Lift(cup);
        yield return Deliver();
    }

    IEnumerator TakeFromBar(Carryable cup)
    {
        Set(BartenderState.LoadingTray);
        yield return Go(AtBar(cup.transform.position.x), 180);
        if (!there || !cup || !cup.IsFree || cup.IsOnTray || !TrayHere) yield break;
        yield return Reach(cup.transform.position);
        if (!cup || !cup.IsFree) { Straighten(); yield break; }
        cup.Pin(true);
        yield return Lift(cup);

        // one for the other hand
        var other = Finished.OrderBy(c => Mathf.Abs(c.transform.position.x - transform.position.x)).FirstOrDefault();
        if (other && TrayHere)
        {
            second = carried;
            carried = null;
            Body.KeepInLeft(second.transform, second.Girth, second.height / 2);
            yield return Go(AtBar(other.transform.position.x), 180);
            if (there && other && other.IsFree && !other.IsOnTray)
            {
                yield return Reach(other.transform.position);
                if (other && other.IsFree) { other.Pin(true); yield return Lift(other); } else Straighten();
            }
            if (!carried) SwapHands();
        }
        yield return Deliver();
    }

    Carryable second;

    /// What the left hand was keeping is now the thing to be dealt with.
    void SwapHands()
    {
        carried = second;
        second = null;
        Body.KeepInLeft(null);
        if (carried) Body.Grasp(carried.transform, carried.Girth, carried.height / 2, false);
    }

    /// A full cup goes onto the tray, or waits on the bar until there is one.
    IEnumerator Deliver()
    {
        bool wanted = carried && carried.GetComponent<Servable>().For != null;
        if (wanted && TrayHere && mat.Tray.FreeSpot(carried, out Vector3 spot))
        {
            Set(BartenderState.LoadingTray);
            yield return Go(AtBar(Mathf.Lerp(mat.Tray.transform.position.x, spot.x, .5f)), 180);
            if (!there || !carried || !TrayHere || !mat.Tray.FreeSpot(carried, out spot)) { yield return null; yield break; }
            Vector3 tray = mat.Tray.transform.position;
            yield return Move(carried.transform, spot + Vector3.up * .01f, .12f);
            if (!carried || !mat.Here || (mat.Tray.transform.position - tray).magnitude > .01f) yield break;     // pulled away under the cup: it stays in the hand
            LetStand(carried);
            carried = null;
            Straighten();
            trayLoaded = true;
            yield return For(pause);
            if (mat.Here && !second) Report();
            yield break;
        }
        if (shelf.Free(out spot))
        {
            Set(BartenderState.PuttingDrinkOnBar);
            yield return Go(AtBar(spot.x), 180);
            if (!there || !carried || !shelf.Free(out spot)) { yield return null; yield break; }
            yield return Move(carried.transform, spot, .08f);
            if (!carried || !shelf.Put(carried)) yield break;
            carried = null;
            Straighten();
            yield return For(pause);
            yield break;
        }
        if (wanted && Fetched) yield return For(new Vector2(.6f, 1)); else yield return wanted ? Call() : ThrowOut();
    }

    IEnumerator Discard(Carryable cup)
    {
        Set(BartenderState.CleaningBar);
        yield return Go(AtBar(cup.transform.position.x), 180);
        if (!there || !cup || !cup.IsFree) yield break;
        yield return Reach(cup.transform.position);
        if (!cup || !cup.IsFree) { Straighten(); yield break; }
        cup.Pin(true);
        yield return Lift(cup);
        yield return ThrowOut();
    }

    /// Poured away, and the cup goes back where the cups are. A bottle nobody wanted goes back into its fridge.
    IEnumerator ThrowOut()
    {
        if (FridgeOf(carried) is { } fridge && fridge)
        {
            yield return Go(AtFridge(fridge), 180);
            if (!carried) yield break;
            fridge.Open(1.2f);
            yield return Move(carried.transform, fridge.hand.position, .02f);
            if (carried) fridge.PutBack(carried);
            carried = null;
            Straighten();
            yield break;
        }
        yield return Go(Before(PileOf(MachineFor(carried.GetComponent<Cup>())).transform), 0);
        if (!carried) yield break;
        GameAudio.Play(Sfx.Cup, carried.transform.position);
        Destroy(carried.gameObject);
        carried = null;
        Straighten();
    }

    static void LetStand(Carryable item)
    {
        item.Pin(false);
        item.Squash(1.5f);
        GameAudio.Play(Sfx.Cup, item.transform.position);
    }

    /// Everything that was ready is on the tray.
    void Report()
    {
        if (ForTray() || juice.Ready || beer.Ready || coffee.Ready) { if (Finished.Any() && !ForTray()) Say(full); return; }
        bool coming = MissingDrinks > 0;
        Say(coming ? more : loaded);
        if (coming) return;
        Body.Nod();
        Body.Feel(Feeling.Happy);
        happyFor = 6;
        GameAudio.Play(Sfx.Bell, mat.transform.position);
    }

    /// Whatever is in the hand goes where it belongs.
    IEnumerator PutAway()
    {
        if (carried.TryGetComponent(out Portafilter f))
        {
            bool toCoffee = f.Full && !coffee.dock.Filter || mill.dock.Filter;
            yield return Lock(toCoffee ? coffee.transform : mill.transform, toCoffee ? coffee.dock : mill.dock);
        }
        else if (carried.TryGetComponent(out Cup c) && c.Full) yield return Deliver();
        else if (c)
        {
            CupMachine machine = MachineFor(c);
            yield return machine.Vacant && c.Empty && Missing(machine) > 0 ? Insert(machine) : ThrowOut();
        }
        if (carried && !there) yield return For(new Vector2(.4f, .8f));
    }

    // ------------------------------------------------------------------ the tray
    void Update()
    {
        if (second)
        {
            float k = 1 - Mathf.Exp(-12 * Time.deltaTime);
            second.transform.SetPositionAndRotation(Vector3.Lerp(second.transform.position, Body.LeftHoldPoint, k), Quaternion.Slerp(second.transform.rotation, Quaternion.Euler(0, second.transform.eulerAngles.y, 0), k));
        }
        if (!OnDuty) { if (Upset) Calm(); return; }
        if (happyFor > 0 && (happyFor -= Time.deltaTime) <= 0 && !Upset) Body.Feel(Feeling.Neutral);
        if (!mat.Here) trayLoaded = false;

        int missing = MissingDrinks;
        if (missing > lastMissing && !Upset && Time.time > nextReply) { nextReply = Time.time + 14; Body.Nod(); Say(orders); }
        lastMissing = missing;

        if (TrayHere || Fetched)
        {
            nextShout = -1;
            if (!Upset) return;
            Calm();
            if (TrayHere) Say(thanks);
            return;
        }
        if (!Finished.Any() && !(carried && carried.TryGetComponent(out Cup c) && c.Full && !shelf.HasRoom)) { nextShout = -1; if (Upset) Calm(); return; }
        if (nextShout < 0) nextShout = Time.time + firstShout;
        if (Time.time >= nextShout) Shout();
    }

    /// Heard whatever else is being done at the moment.
    void Shout()
    {
        nextShout = Time.time + Random.Range(shoutEvery.x, shoutEvery.y);
        shoutAt = Time.time;
        Upset = true;
        happyFor = 0;
        Body.Feel(Feeling.Angry);
        Say(calls);
        if ((Room.PlayerEye - transform.position).magnitude > earshot) GameUI.Say("The bartender needs a tray!");
    }

    /// Nothing else to do than to make a scene: waves with both arms, rings the bell, slaps the bar.
    IEnumerator Call()
    {
        Set(BartenderState.CallingForTray);
        yield return Go(AtBar(bell.position.x), 180);
        float done = Time.time - shoutAt < 3 ? -1 : shoutAt;       // what was shouted on the way here still deserves a wave
        bool free = !carried;
        if (free) Body.LetGo(true);
        for (float t = 0; t < 14 && OnDuty && !Fetched && !mat.Here && (free ? Next() == null && Finished.Any() : !shelf.HasRoom); t += Time.deltaTime)
        {
            Body.LookAt(Room.PlayerEye, .5f);
            if (shoutAt <= done || !free) { yield return null; continue; }
            done = shoutAt;
            Body.Beckon(Room.PlayerEye, 1.7f);
            yield return new WaitForSeconds(1.8f);
            if (mat.Here) break;
            if (Random.value < .65f) yield return Ring(); else yield return Slap();
            Body.LetGo(true);
        }
        if (free) Straighten();
    }

    IEnumerator Ring()
    {
        Vector3 top = bell.position + Vector3.up * .11f;
        for (int i = 0; i < 3; i++)
        {
            Body.ReachOut(top + Vector3.up * .07f);
            yield return new WaitForSeconds(i == 0 ? .5f : .13f);
            Body.ReachOut(top);
            GameAudio.Play(Sfx.Bell, bell.position);
            for (float k = 0; k < 1; k += Time.deltaTime / .14f) { bell.localScale = new Vector3(1, 1 - .12f * Mathf.Sin(k * Mathf.PI), 1); yield return null; }
            bell.localScale = Vector3.one;
        }
    }

    IEnumerator Slap()
    {
        Vector3 at = AtBar(bell.position.x + .34f) - Vector3.forward * .42f;
        at.y = mat.transform.position.y + .05f;
        Body.Lean(8);
        Body.ReachOut(at + Vector3.up * .16f);
        yield return new WaitForSeconds(.5f);
        for (int i = 0; i < 3; i++)
        {
            for (float k = 0; k < 1; k += Time.deltaTime / .24f) { Body.ReachOut(at + Vector3.up * (.16f * (1 - Mathf.Sin(k * Mathf.PI)))); yield return null; }
            GameAudio.Play(Sfx.Place, at);
        }
        Body.ShakeHead();
        Body.Lean(0);
    }

    // ------------------------------------------------------------------ between orders
    bool Work => OnDuty && (Next() != null || !Fetched && !mat.Here && Finished.Any());

    /// The machines are busy; stays close and keeps an eye on them.
    IEnumerator Watch()
    {
        Set(BartenderState.WatchingMachines);
        Transform at = mill.Running ? mill.transform : coffee.Running ? coffee.transform : beer.Running ? beer.transform : juice.transform;
        if (Mathf.Abs(transform.position.x - at.position.x) > 1.1f || Mathf.Abs(transform.position.z - Before(at).z) > .5f) yield return Go(Before(at, 0, -.72f), 0);
        Body.LetGo(true);
        for (float t = 0; t < 3 && !Work && OnDuty && Pouring; t += Time.deltaTime)
        {
            Body.LookAt(at.position + Vector3.up * .15f, .4f);
            yield return null;
        }
        Straighten();
    }

    IEnumerator Rest()
    {
        if ((transform.position - idleSpot.position).sqrMagnitude > .2f)
        {
            Set(BartenderState.ReturningToIdle);
            bool duty = OnDuty;
            Body.LetGo();
            Body.WorkAt(idleSpot.position, idleSpot.eulerAngles.y);
            for (float t = 0; Body.Busy && t < 15; t += Time.deltaTime) { if (OnDuty != duty || Work) { Body.StopWalking(); yield break; } yield return null; }
            Body.LetGo(Random.value < .6f);
        }
        Set(BartenderState.Idle);
        for (float t = 0, next = 0; t < 5 && !hurry && !Work; t += Time.deltaTime)
        {
            if ((next -= Time.deltaTime) < 0) { next = Random.Range(2f, 5f); if (Random.value < .3f) Body.LookAt(Room.PlayerEye, 2); else Body.LookAround(2); }
            yield return null;
        }
        hurry = false;
        if (OnDuty && !Work && Random.value < .55f) yield return Clean();
    }

    /// The end of the bar that is never clean enough.
    IEnumerator Clean()
    {
        if (!cloth) yield break;
        Set(BartenderState.CleaningBar);
        // only as far as the arm reaches, and between the last coaster and the till
        Vector3 from = cloth.position, middle = from;
        float x = mat.transform.position.x;
        middle.x = Mathf.Clamp(from.x + Random.Range(-.15f, .15f), x + 3.15f, x + 3.42f);
        middle.z = mat.transform.position.z + .19f;
        yield return Go(AtBar(middle.x + .2f), 180);
        if (!there || Work || mat.Here && Mathf.Abs(mat.Tray.transform.position.x - cloth.position.x) < .8f) yield break;
        Body.LookAt(from, 1.2f);
        Body.Lean(5);
        for (float t = 0; t < 1.2f && !Body.HandOnCloth; t += Time.deltaTime) { Body.Wipe(cloth, from); yield return null; }
        float turns = Random.Range(5f, 7.5f);
        for (float t = 0; t < turns && !Work && OnDuty; t += Time.deltaTime)
        {
            // long strokes from side to side, each a little nearer than the last; then that one stubborn spot, in small circles
            float scrub = Mathf.SmoothStep(0, 1, (t - turns * .6f) / .5f), far = Mathf.Cos(t / turns * Mathf.PI * 1.6f);
            Vector3 stroke = new Vector3(Mathf.Sin(t * 4.4f) * .15f, 0, -far * .06f), circle = new Vector3(Mathf.Sin(t * 8.5f) * .05f, 0, Mathf.Cos(t * 8.5f) * .035f);
            Body.Wipe(cloth, Vector3.Lerp(from, middle + Vector3.Lerp(stroke, circle, scrub), Mathf.SmoothStep(0, 1, t * 1.6f)));
            Body.Lean(Mathf.Lerp(5 + far * 2, 7, scrub));
            Body.LookAt(cloth.position, .3f);
            yield return null;
        }
        Straighten();
        yield return For(pause);
    }

    IEnumerator HandOver()
    {
        Set(BartenderState.HandingOverRole);
        PutEverythingBack();
        Straighten();
        Body.Nod();
        yield return For(pause);
    }
}
