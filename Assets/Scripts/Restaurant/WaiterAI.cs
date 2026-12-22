using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

public enum WaiterState { Idle, TakingOrder, CollectingFood, CollectingDrinks, Serving, ReturningLeftovers, ReturningToIdle, HandingOverRole, Recovering }

/// Looks after the guests when no player wants to: greets them, takes their orders, fetches food from the pass and drinks
/// from the bar, and brings everything to the right table. Asks and serves through the same CustomerController a player uses.
[DefaultExecutionOrder(34)]
public class WaiterAI : StaffAI
{
    [Header("Where things are fetched")]
    public KitchenPass pass;
    public PassShelf bar;
    public TrayMat mat;
    public HandTray tray;
    [Tooltip("Waits here instead of at the door while something is being made.")]
    public Transform waitSpot;

    [Header("Guests")]
    [Tooltip("Greets guests who come in up to this far away.")]
    public float greetFrom = 6;
    [Tooltip("Writing an order down.")]
    public Vector2 writeTime = new Vector2(1.6f, 2.4f);
    [Tooltip("With food on the tray, guests up to this far away are still asked on the way.")]
    public float onTheWay = 4.5f;
    [Tooltip("How much faster everything goes when many guests are waiting.")]
    public float hurryUp = 1.35f;
    [Tooltip("This many guests waiting for the waiter means full speed.")]
    public int rushAt = 5;

    public string[] welcomes = { "Welcome! Sit anywhere you like.", "Hi there! Come on in!", "Welcome to the beach!", "Hello! Best seats are still free." };
    public string[] questions = { "What can I get you?", "Ready to order?", "Hi! What will it be?", "Hungry? Thirsty? Both?" };
    public string[] noted = { "Got it!", "Coming right up!", "Great choice!", "Won't be long!" };
    public string[] serves = { "Here you go!", "Enjoy!", "Fresh from the kitchen!", "Careful, it's good." };

    WaiterState state;
    public WaiterState State => Recovering ? WaiterState.Recovering : state;
    public override string Doing => State.ToString();
    public override PlayerRole Role => PlayerRole.DefaultPlayer;

    float tempo = 1, greetIn, waving;
    protected override float Own => tempo;

    readonly Dictionary<Object, float> notBefore = new Dictionary<Object, float>();

    void Set(WaiterState s) => state = s;

    // ------------------------------------------------------------------ the robot that may have this job
    [Header("As a robot")]
    [Tooltip("While a player waits on tables in the restaurant, guests and food are his for this many seconds.")]
    public float politeness = 12;
    [Tooltip("The restaurant is this far around the waiting place.")]
    public float nearby = 13;

    /// The robot that does this instead of a person.
    public WaiterRobot Robot { get; private set; }
    protected override bool Arms => !Robot;
    /// Switched off, or the battery is low: what is on the trays is still brought, then it goes home.
    bool Finishing => Robot && !Robot.Works;
    public override bool OnDuty => base.OnDuty || Finishing && (carried || tray.Count > 0);

    /// From now on a robot works here.
    public void Become(WaiterRobot robot)
    {
        PutEverythingBack();
        robot.Shelves.pad = tray.pad;
        robot.Shelves.pencil = tray.pencil;
        Write(false);
        tray.gameObject.SetActive(false);
        tray = robot.Shelves;
        Robot = robot;
        above = 2.3f - (Body.head.position.y - transform.position.y);
        turned = 0;
        walkSpeed = Body.walkSpeed = 1.3f;
        questions = new[] { "BEEP. YOUR ORDER, PLEASE.", "HELLO, HUMAN. FOOD?", "READY TO TAKE ORDER." };
        noted = new[] { "ORDER SAVED.", "BEEP BOOP. NOTED.", "PROCESSING." };
        serves = new[] { "ENJOY YOUR CALORIES.", "DELIVERY COMPLETE.", "PLEASE TAKE FOOD. BEEP." };
        Restart();
    }

    /// How long something has to be left to the player.
    float Lead => Robot && StaffManager.Instance.HasPlayer(Role) && Room.PlayerDistance((waitSpot ? waitSpot : idleSpot).position) < nearby ? politeness : 0;
    /// The player isn't just talking to them.
    bool MayAsk(CustomerController c) => c.CanOrder && !Later(c) && (!Robot || c.WaitedToOrder >= Lead && !(GameUI.Instance.order.IsOpen && GameUI.Instance.order.Shown == c.Order));

    /// Whose order it is after; for tests.
    public CustomerController After { get; private set; }

    /// Somebody else has taken the order, or the player is just talking to them.
    bool Taken(CustomerController c) => !c || !c.CanOrder || Robot && GameUI.Instance.order.IsOpen && GameUI.Instance.order.Shown == c.Order;

    protected override void Awake()
    {
        base.Awake();
        Room.Hire(Body);        // guests have to walk round this one
        Body.HoldTray(tray.transform);
        Write(false);
    }

    protected override void Fresh()
    {
        Set(WaiterState.Idle);
        low = false;
        waving = 0;
        notBefore.Clear();
        if (Robot) Body.Appear(Robot.Dock.position, Robot.Dock.position + Robot.Dock.forward);
        Write(false);
        Carry(true);
    }

    protected override void PutEverythingBack()
    {
        var hand = carried;
        carried = null;
        if (hand) PutBack(hand);
        if (!tray) return;
        foreach (var item in tray.Items) { tray.Take(item); PutBack(item); }
        Write(false);
    }

    /// Nothing that was made for somebody may get lost; without a free place it has to be made again.
    void PutBack(Carryable item)
    {
        var shelf = item.GetComponent<Cup>() ? bar : pass;
        if (!shelf || !shelf.Put(item)) Destroy(item.gameObject);
    }

    // ------------------------------------------------------------------ what next?
    protected override IEnumerator Live()
    {
        yield return null;
        while (true)
        {
            if (!OnDuty)
            {
                if (carried || tray.Count > 0) yield return HandOver();
                yield return Rest();
                continue;
            }
            if (carried) { yield return Settle(); continue; }
            var job = Next();
            if (job != null) { yield return job(); continue; }
            if (Finishing && tray.Count > 0) { yield return HandOver(); continue; }
            yield return Rest();
        }
    }

    bool Later(Object what) => notBefore.TryGetValue(what, out float at) && Time.time < at;
    void Postpone(Object what, float seconds) => notBefore[what] = Time.time + seconds;

    static Order.Line For(Carryable item) => item && item.TryGetComponent(out Servable s) ? s.For : null;

    /// What is on the tray for guests who are still there, oldest order first.
    IEnumerable<Order.Line> Load => tray.Items.Select(For).Where(l => l != null && l.order.customer.CanBeServed && !Later(l.order.customer)).OrderBy(l => l.order.acceptedAt);

    /// Finished things standing where a waiter can take them, oldest order first.
    IEnumerable<Servable> Ready
    {
        get
        {
            foreach (var o in OrderManager.Instance.Active)
                foreach (var l in o.lines)
                    foreach (var s in l.ready)
                        if (s && s.Item.IsFree && !Later(s) && (!Robot || Time.time - s.ReadyAt >= Lead) && Reachable(s, out _, out _, out _)) yield return s;
        }
    }

    /// The guest who should be asked next: angry ones first, then whoever has waited longest.
    CustomerController Asking => Room.Customers.Where(MayAsk).OrderByDescending(Urgency).FirstOrDefault();

    static float Urgency(CustomerController c) => c.WaitedToOrder + (c.Feeling == Feeling.Angry ? 25 : 0) + (c.State == CustomerState.CallingWaiter ? 6 : 0);

    /// The most urgent thing to do, or nothing.
    Func<IEnumerator> Next()
    {
        var load = Load.FirstOrDefault();
        if (load != null)
        {
            if (Finishing) return () => Serve(load.order.customer);
            // somebody close by has been waiting to order; that takes only a moment
            var near = Room.Customers.Where(c => MayAsk(c) && Urgency(c) > 8 && (c.transform.position - transform.position).magnitude < onTheWay).OrderByDescending(Urgency).FirstOrDefault();
            if (near) return () => TakeOrder(near);
            // the rest of the same order, if it is ready and there is still room for it
            var rest = Ready.FirstOrDefault(s => Load.Any(l => l.order == s.For.order) && tray.Free(s.Item, out _));
            if (rest) return () => Collect(rest);
            return () => Serve(load.order.customer);
        }
        if (Finishing) { var old = tray.Items.FirstOrDefault(i => For(i) == null); return old ? () => Return(old) : null; }
        var asks = Asking;
        var ready = Ready.FirstOrDefault(s => tray.Free(s.Item, out _));
        if (asks && (!ready || Urgency(asks) > (Time.time - ready.ReadyAt) * 1.5f + 4)) return () => TakeOrder(asks);
        if (ready) return () => Collect(ready);
        var left = tray.Items.FirstOrDefault(i => For(i) == null);
        if (left) return () => Return(left);
        return null;
    }

    /// Where to stand to take it, and whether that is at the pass. False when it is somewhere else, such as in a machine.
    bool Reachable(Servable s, out Vector3 stand, out float face, out bool kitchen)
    {
        kitchen = At(pass.middle, s.transform.position, 1.2f, .45f, .68f, out stand, out face);
        return kitchen || At(mat.counter, s.transform.position, mat.size.x / 2, mat.size.y / 2 + .05f, .74f, out stand, out face);
    }

    bool At(Transform top, Vector3 p, float halfWidth, float halfDepth, float back, out Vector3 stand, out float face)
    {
        Vector3 q = top.InverseTransformPoint(p);
        stand = top.position + top.right * q.x - top.forward * (Robot ? back + .08f : back);
        stand.y = idleSpot.position.y;
        face = top.eulerAngles.y;
        return Mathf.Abs(q.x) < halfWidth && Mathf.Abs(q.z) < halfDepth && Mathf.Abs(q.y) < .4f;
    }

    // ------------------------------------------------------------------ at the table
    /// A free spot on the floor beside the guest, close enough to hand something over.
    bool Beside(CustomerController c, out Vector3 at, out float face)
    {
        var seat = c.Body.Seat;
        at = default;
        face = 0;
        if (!seat) return false;
        foreach (var (outward, ahead) in new[] { (.84f, .22f), (.84f, 0f), (.82f, -.3f), (.78f, -.58f) })
        {
            if (!NavMesh.SamplePosition(seat.Point(outward, ahead), out var hit, .25f, NavMesh.AllAreas)) continue;
            at = new Vector3(hit.position.x, idleSpot.position.y, hit.position.z);
            Vector3 to = seat.Point(0, Seat.Edge * .5f) - at;
            face = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - turned;
            return true;
        }
        return false;
    }

    IEnumerator TakeOrder(CustomerController c)
    {
        Set(WaiterState.TakingOrder);
        After = c;
        if (Beside(c, out Vector3 at, out float face)) yield return Go(at, face, () => Taken(c)); else there = gaveUp = false;
        if (gaveUp) yield break;       // on to the next thing at once
        if (!there) { Postpone(c, 5); yield break; }
        if (Taken(c) || !OnDuty) yield break;

        Vector3 eyes = c.Body.EyePosition;
        c.Body.LowerArms();
        c.Body.LookAt(Body.EyePosition, 4);
        Say(questions, eyes);
        // a full tray stays on the shoulder, and the order in the head
        bool paper = tray.Count == 0 && !Robot;
        low = paper;
        Write(paper);
        float time = Random.Range(writeTime.x, writeTime.y) / tempo * (paper ? 1 : .7f);
        bool told = false;
        for (float t = 0; t < time + .5f && !Taken(c) && OnDuty; t += Time.deltaTime)
        {
            if (t > .5f && !told) { told = true; c.Body.Talk(Body.EyePosition, time); }
            // eyes on the guest, then on the paper
            Body.LookAt(!paper || Mathf.Repeat(t, 1.3f) < .55f ? eyes : tray.pad.position, .3f);
            if (paper) Scribble(t);
            yield return null;
        }
        if (Taken(c) || !OnDuty) { Write(false); low = false; Straighten(); yield break; }
        var table = c.Body.Seat ? c.Body.Seat.table : null;
        if (Robot) c.MeetRobot();
        c.Accept();
        Body.Nod();
        if (table) yield return RestOfTable(table, paper);
        Write(false);
        low = false;
        Straighten();
        if (Random.value < .6f) Say(noted, eyes);
        yield return For(pause);
    }

    [Tooltip("Seconds for each of the others at the table, who order right after the first one.")]
    public float eachOther = .65f;

    /// Everybody else there orders at once, without the waiter walking round the table.
    IEnumerator RestOfTable(Transform table, bool paper)
    {
        bool There(CustomerController c) => c && c.Body.Seat && c.Body.Seat.table == table;
        for (float wait = 0; OnDuty;)
        {
            var next = Room.Customers.Where(c => There(c) && !Taken(c)).OrderBy(c => (c.transform.position - transform.position).sqrMagnitude).FirstOrDefault();
            if (!next)
            {
                // somebody is just sitting down: they are worth a moment
                if (wait > 2.5f || !Room.Customers.Any(c => There(c) && c.State == CustomerState.SittingDown)) yield break;
                wait += Time.deltaTime;
                yield return null;
                continue;
            }
            next.Body.LowerArms();
            next.Body.LookAt(Body.EyePosition, 2);
            next.Body.Talk(Body.EyePosition, eachOther);
            float time = eachOther / tempo;
            for (float t = 0; t < time && !Taken(next) && OnDuty; t += Time.deltaTime)
            {
                Body.LookAt(!paper || t < time * .55f ? next.Body.EyePosition : tray.pad.position, .3f);
                if (paper) Scribble(t);
                yield return null;
            }
            if (!OnDuty || Taken(next)) continue;
            if (Robot) next.MeetRobot();
            next.Accept();
            Body.Nod();
        }
    }

    /// Line after line, with a small pause between the words.
    void Scribble(float t)
    {
        float line = Mathf.Repeat(t * .9f, 1), word = Mathf.Sin(t * 5) > -.75f ? 1 : 0;
        Vector3 tip = tray.pad.TransformPoint(Mathf.Lerp(-.045f, .045f, line), .021f + (1 - word) * .012f, .04f - Mathf.Floor(t * .9f) * .02f + Mathf.Sin(t * 31) * .005f * word);
        tray.pencil.SetPositionAndRotation(tip, tray.transform.rotation * Quaternion.Euler(28 + Mathf.Sin(t * 31) * 4, 0, -24));
        Body.ReachOut(tip + tray.pencil.up * .085f);
    }

    void Write(bool on)
    {
        if (!tray) return;
        tray.pad.localPosition = new Vector3(.19f, tray.surface, -.07f);        // near the edge, so the arm stays above the tray
        tray.pad.gameObject.SetActive(on);
        tray.pencil.gameObject.SetActive(on);
    }

    IEnumerator Serve(CustomerController c)
    {
        Set(WaiterState.Serving);
        if (Beside(c, out Vector3 at, out float face)) yield return Go(at, face, () => !c || !c.CanBeServed || !tray.Items.Any(i => For(i)?.order == c.Order)); else there = gaveUp = false;
        if (gaveUp) yield break;
        if (!there) { Postpone(c, 4); yield break; }
        low = true;
        c.Body.LookAt(Body.EyePosition, 2);
        bool spoke = false;
        foreach (var item in tray.Items)
        {
            if (!OnDuty || !c.CanBeServed || For(item)?.order != c.Order) continue;
            yield return Reach(item.transform.position);
            if (!item || For(item)?.order != c.Order || !c.CanBeServed) { Straighten(); continue; }
            tray.Take(item);
            yield return Lift(item);
            if (Robot && item) { yield return Move(item.transform, Robot.Shelves.InFront(Robot.transform.InverseTransformPoint(item.transform.position)), 0); c.MeetRobot(); }
            if (!item || !c.Bring(item.GetComponent<Servable>()))
            {
                if (item) { Postpone(c, 5); yield return Settle(); }        // no room on the table, or somebody was quicker
                break;
            }
            // the hand goes along until it stands on the table
            carried = null;
            Body.LookAt(c.Body.Seat.Point(0, Seat.Edge) + Vector3.up * Seat.TableTop, 1);
            Body.Lean(17);
            if (!spoke && Random.value < .7f) Say(serves, c.Body.EyePosition);
            spoke = true;
            yield return new WaitForSeconds(.48f);
            Straighten();
            yield return For(pause);
        }
        low = false;
        Straighten();
    }

    // ------------------------------------------------------------------ at the pass and at the bar
    /// Everything that is ready there, as long as there is room on the tray.
    IEnumerator Collect(Servable first)
    {
        if (!Reachable(first, out Vector3 stand, out float face, out bool kitchen)) yield break;
        Set(kitchen ? WaiterState.CollectingFood : WaiterState.CollectingDrinks);
        yield return Go(stand, face, () => !first || !first.Item.IsFree);
        if (gaveUp) yield break;
        if (!there) { if (first) Postpone(first, 5); yield break; }
        low = true;
        while (OnDuty && !Finishing)
        {
            yield return null;
            Servable next = null;
            float near = 99;
            foreach (var s in Ready)
            {
                if (!Reachable(s, out Vector3 p, out _, out bool here) || here != kitchen || !tray.Free(s.Item, out _)) continue;
                float way = (p - transform.position).magnitude;
                if (way >= near) continue;
                near = way;
                next = s;
                stand = p;
            }
            if (!next) break;
            if (near > .3f) { yield return Go(stand, face); if (!there) { if (next) Postpone(next, 5); break; } }
            if (!next || !next.Item.IsFree) continue;
            yield return Reach(next.transform.position);
            if (!next || !next.Item.IsFree) { Straighten(); continue; }
            next.Item.Pin(true);
            yield return Lift(next.Item);
            yield return Settle();
        }
        low = false;
        Straighten();
    }

    /// What is in the hand goes onto the tray.
    IEnumerator Settle()
    {
        if (!carried) { carried = null; yield break; }
        if (!tray.Free(carried, out Vector3 at)) { var item = carried; carried = null; PutBack(item); Straighten(); yield break; }
        bool was = low;
        low = true;
        Vector3 from = carried.transform.position;
        float seconds = Random.Range(handTime.x, handTime.y) / tempo;
        for (float k = 0; k < 1 && carried; k += Time.deltaTime / seconds)
        {
            Vector3 to = tray.transform.TransformPoint(at);
            Body.LookAt(to, .3f);
            float s = Mathf.SmoothStep(0, 1, k);
            if (Robot)
            {
                // down in front of the robot, and from there between the trays
                Vector3 door = Robot.Shelves.InFront(at);
                carried.transform.position = s < .6f ? Vector3.Lerp(from, door, s / .6f) + Vector3.up * (.06f * Mathf.Sin(s / .6f * Mathf.PI)) : Vector3.Lerp(door, to, (s - .6f) / .4f);
            }
            else carried.transform.position = Vector3.Lerp(from, to, s) + Vector3.up * (.1f * Mathf.Sin(k * Mathf.PI));
            yield return null;
        }
        if (carried) tray.Add(carried, at);
        carried = null;
        low = was;
        Straighten();
        yield return For(pause);
    }

    /// The guest has left. It goes back, perhaps the next one wants the same.
    IEnumerator Return(Carryable item)
    {
        Set(WaiterState.ReturningLeftovers);
        PassShelf shelf = item.GetComponent<Cup>() ? bar : pass;
        Transform top = shelf.middle;
        if (!shelf.Free(out Vector3 spot)) spot = top.position;
        At(shelf == pass ? top : mat.counter, spot, 9, 9, shelf == pass ? .68f : .74f, out Vector3 stand, out float face);
        yield return Go(stand, face);
        if (!there || !item || For(item) != null) yield break;
        low = true;
        yield return Reach(item.transform.position);
        if (!item) { low = false; Straighten(); yield break; }
        tray.Take(item);
        yield return Lift(item);
        if (item && shelf.Free(out spot)) yield return Move(item.transform, spot, .08f);
        carried = null;
        if (item) PutBack(item);
        low = false;
        Straighten();
        yield return For(pause);
    }

    // ------------------------------------------------------------------ the tray
    bool low;
    Vector3 hold, holdSpeed;
    Quaternion turn = Quaternion.identity;
    [Header("Where the tray is")]
    [Tooltip("On the way, full or empty: on the palm, measured from the left shoulder.")]
    public Vector3 trayUp = new Vector3(-.365f, .11f, .31f);
    [Tooltip("While loading, serving and writing: in front. Height from the hips.")]
    public Vector3 trayDown = new Vector3(-.16f, .36f, .58f);

    [Tooltip("Degrees turned away from the guest at the table: the free hand is next to them, and the tray is clear of their head.")]
    public float turned = 45;

    /// It rides on the palm beside the shoulder, full or empty; for loading, serving and writing it comes down in front.
    void Carry(bool now)
    {
        Vector3 shoulder = Quaternion.Inverse(Body.Facing) * (Body.LeftShoulder - transform.position);
        bool down = low || tray.pad.gameObject.activeSelf;
        Vector3 want = down ? new Vector3(shoulder.x * .5f + trayDown.x, Body.hipHeight + trayDown.y, trayDown.z) : shoulder + trayUp;
        if (Arms && !down)
        {
            float lift = Body.OverHeads(Room, transform.position + Body.Facing * want, tray.radius) - transform.position.y - want.y, high = Mathf.InverseLerp(0, .6f, lift);
            want += new Vector3(.08f * high, lift, -.2f * high);       // straight above the shoulder, the arm is not longer than that
        }
        float speed = Body.Velocity.magnitude, swing = Time.time * 7;
        Quaternion lean = Quaternion.Euler(Mathf.Sin(swing) * 1.6f * speed, 0, Mathf.Sin(swing * .5f) * 2 * speed);
        if (now) { hold = want; holdSpeed = Vector3.zero; turn = lean; }
        hold = Vector3.SmoothDamp(hold, want, ref holdSpeed, .13f, 6);
        turn = Quaternion.Slerp(turn, lean, 1 - Mathf.Exp(-9 * Time.deltaTime));

        Vector3 at = transform.position + Body.Facing * hold;
        tray.Hold(Arms ? Body.Beside(Room, at, tray.radius) : at, Body.Facing * turn);
    }

    void Update()
    {
        Carry(false);
        if (waving > 0 && (waving -= Time.deltaTime) <= 0 && !carried && !low) Body.LetGo();
        if (!OnDuty) return;
        int waiting = Room.Customers.Count(c => c.CanOrder) + Ready.Count();
        tempo = Mathf.MoveTowards(tempo, Mathf.Lerp(1, hurryUp, Mathf.InverseLerp(1, rushAt, waiting)), Time.deltaTime * .4f);
        if ((greetIn -= Time.deltaTime) <= 0) { greetIn = .3f; Welcome(); }
    }

    /// Whoever comes in hears a hello, whatever is being done at the moment.
    void Welcome()
    {
        if (Robot) return;      // a robot has no manners
        foreach (var c in Room.Customers)
        {
            if (!c.CanGreet || (c.transform.position - transform.position).magnitude > greetFrom || !c.Greet(Body.EyePosition)) continue;
            Say(welcomes, c.Body.EyePosition);
            greetIn = 1.2f;
            if (carried || low) return;
            Body.WaveRight(c.Body.EyePosition, 1.4f);
            waving = 1.4f;
            return;
        }
    }

    // ------------------------------------------------------------------ between two jobs
    /// At the door; while something is being made, closer to where it will be ready.
    Transform Place => Finishing ? Robot.Dock : OnDuty && waitSpot && OrderManager.Instance.Active.Count > 0 ? waitSpot : idleSpot;

    IEnumerator Rest()
    {
        var place = Place;
        if ((transform.position - place.position).sqrMagnitude > .2f)
        {
            Set(WaiterState.ReturningToIdle);
            bool duty = OnDuty;
            Body.Pace = 1;
            Body.WorkAt(place.position, place.eulerAngles.y);
            for (float t = 0; Body.Busy && t < 25; t += Time.deltaTime) { if (OnDuty != duty || Place != place || OnDuty && Next() != null) { Body.StopWalking(); yield break; } yield return null; }
        }
        Set(WaiterState.Idle);
        for (float t = 0, next = 0; t < 3 && !hurry && Place == place && !(OnDuty && Next() != null); t += Time.deltaTime)
        {
            if ((next -= Time.deltaTime) < 0) { next = Random.Range(2f, 5f); Body.LookAround(2); }
            yield return null;
        }
        hurry = false;
    }

    IEnumerator HandOver()
    {
        Set(WaiterState.HandingOverRole);
        PutEverythingBack();
        low = false;
        Straighten();
        Body.Nod();
        yield return For(pause);
    }
}
