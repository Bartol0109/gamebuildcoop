using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// The kitchen and the bar together. They run at the host. A friend is told what he could do with whatever stands around him and asks for it to be done;
/// at a stove his mouse goes to the host, and what happens there comes back.
public partial class CoopCast
{
    public enum Button : byte { Leave, Finish, Discard, ThrowFries }

    public struct Reply { public string prompt; public bool usable, takes; }

    // ================================================================== the same list everywhere
    List<Interactable> shared;
    readonly Dictionary<Interactable, int> places = new Dictionary<Interactable, int>();

    static bool IsShared(Interactable i) => i is Station and not ComputerStation or CupMachine or CoffeeGrinder or BottleFridge or CupDispenser or TrashBin or PattyRack or TableService
        or SupplyRack or KegBay or BoatCargo or MotorBoat or ShopTill or BasketStack or ShopShelf or TackleItem or FishBuyer
        or BatteryStand or RobotShopDisplay or ScooterShopDisplay or CoveOffer or BeachSeller;

    static IOrderedEnumerable<T> Sorted<T>(IEnumerable<T> all) where T : Component => all.OrderBy(i => i.GetType().Name, StringComparer.Ordinal)
        .ThenBy(i => Mathf.Round(i.transform.position.x * 50)).ThenBy(i => Mathf.Round(i.transform.position.z * 50)).ThenBy(i => Mathf.Round(i.transform.position.y * 50)).ThenBy(i => i.name, StringComparer.Ordinal);

    static T[] Every<T>() where T : Component => Sorted(FindObjectsByType<T>(FindObjectsInactive.Include)).ToArray();

    List<Interactable> Shared
    {
        get
        {
            if (shared != null) return shared;
            shared = Every<Interactable>().Where(IsShared).ToList();
            foreach (var b in bodies) if (b.customer) shared.Add(b.customer);
            robotPlace = shared.Count;
            shared.Add(null);
            for (int i = 0; i < shared.Count; i++) if (shared[i]) places[shared[i]] = i;
            return shared;
        }
    }

    // ================================================================== using things
    const float Around = 3.4f;
    float untilPrompts;

    static bool MayServe(CustomerController c, PlayerInteractor p) => c.isActiveAndEnabled && c.CanBeServed && (p.InHand || c.Wanted(p));

    /// The host: what each friend could do with the things near him.
    void TellPrompts()
    {
        if ((untilPrompts -= Time.unscaledDeltaTime) > 0) return;
        untilPrompts = .1f;
        if (WaiterRobot.Instance) SeatRobot(WaiterRobot.Instance);
        foreach (var who in hands.Values)
        {
            var p = who.Proxy;
            for (int i = 0; i < Shared.Count; i++)
            {
                var thing = shared[i];
                if (!thing || !thing.isActiveAndEnabled) continue;
                float near = Mathf.Max(Around, thing.reach + thing.focusRadius + .5f);
                if ((thing.Focus - p.Eye).sqrMagnitude > near * near) continue;
                thing.Miss(p.Eye, p.view.forward);       // some look at where he looks
                (string prompt, bool usable, bool takes) now;
                if (thing is CustomerController c)
                {
                    bool may = MayServe(c, p);
                    now = (may ? "Serve Customer" : null, may, may && p.Hands.Any(c.Takes));
                }
                else
                {
                    string words = thing.Prompt(p);
                    now = (words, words != null && thing.Usable(p), words != null && p.Hands.Any(thing.Takes));
                }
                if (who.Told.TryGetValue(i, out var before) && before == now) continue;
                who.Told[i] = now;
                ushort n = (ushort)i;
                Coop.Instance.Tell(Coop.Kind.Prompt, w =>
                {
                    w.Write((ushort)shared.Count);
                    w.Write(n);
                    w.Write((byte)((now.prompt != null ? 1 : 0) | (now.usable ? 2 : 0) | (now.takes ? 4 : 0)));
                    if (now.prompt != null) w.Write(now.prompt);
                }, true, who.Mate.id);
            }
        }
    }

    void Used(RemoteHands who, BinaryReader r)
    {
        int n = r.ReadUInt16();
        who.See(r.Vector(), r.Vector());
        if (n >= Shared.Count || !shared[n] || !shared[n].isActiveAndEnabled) return;
        var thing = shared[n];
        var p = who.Proxy;
        Coop.Speaker = who.Mate;
        try
        {
            thing.Miss(p.Eye, p.view.forward);
            if (thing is CustomerController c) { if (MayServe(c, p)) { c.Body.LookAt(p.Eye, 3); c.Serve(p); } }
            else if (thing.Prompt(p) != null && thing.Usable(p)) thing.Interact(p);
        }
        finally { Coop.Speaker = null; }
        untilPrompts = 0;
    }

    void Pressed(RemoteHands who, Button what)
    {
        var at = who.At;
        if (!at) return;
        Coop.Speaker = who.Mate;
        try
        {
            if (what == Button.Leave) at.Leave();
            else if (at is AssemblyStation a) { if (what == Button.Finish) a.Finish(who.Proxy); else if (what == Button.Discard) a.Discard(); }
            else if (at is FryerStation f && what == Button.ThrowFries) f.Discard();
        }
        finally { Coop.Speaker = null; }
    }

    // ---- a friend's game
    readonly Dictionary<int, Reply> replies = new Dictionary<int, Reply>();
    float waitUntil;

    /// What the host says about this. False: it is nothing of his, so it is decided here.
    public static bool Answer(Interactable i, out Reply a)
    {
        a = default;
        if (!Coop.IsGuest || !i || Here is not { } c || !c) return false;
        if (c.Shared == null || !c.places.TryGetValue(i, out int n)) return false;
        c.replies.TryGetValue(n, out a);
        // with something in the hand it is about serving, and only the host knows if they want it
        return i is not CustomerController who || a.prompt != null || who.CanBeServed && c.Me && c.Me.InHand;
    }

    /// Asks the host to do it. False: do it here.
    public static bool Use(Interactable i)
    {
        if (!Answer(i, out _)) return false;
        var c = Here;
        if (Time.unscaledTime < c.waitUntil || !c.Me) return true;       // the last thing isn't done yet
        c.waitUntil = Time.unscaledTime + .3f;
        c.untilMine = 0;
        c.TellMine();
        ushort n = (ushort)c.places[i];
        Coop.Instance.Tell(Coop.Kind.Use, w => { w.Write(n); w.Write(c.Me.Eye); w.Write(c.Me.view.forward); }, true);
        return true;
    }

    public static bool Press(Button b)
    {
        if (!Coop.IsGuest) return false;
        Coop.Instance.Tell(Coop.Kind.Button, w => w.Write((byte)b), true);
        return true;
    }

    void ReadPrompt(BinaryReader r)
    {
        int all = r.ReadUInt16(), n = r.ReadUInt16(), bits = r.ReadByte();
        if (all != Shared.Count) { Debug.LogWarning($"Coop: the host shares {all} things, here there are {shared.Count}"); return; }
        replies[n] = new Reply { prompt = (bits & 1) != 0 ? r.ReadString() : null, usable = (bits & 2) != 0, takes = (bits & 4) != 0 };
    }

    // ================================================================== at the stove
    Station viewed;
    ushort dragged;
    bool dragging, steered, snapping;
    Vector3 snapAt, carried, carrySpeed;
    Quaternion snapTurn = Quaternion.identity;
    Ray pointer;
    int pressed;
    float untilPoint;
    bool wasDown;

    public static bool Dragging => Here is { } c && c && c.dragging;

    public void TellAt(RemoteHands who)
    {
        int n = who.At && Shared != null && places.TryGetValue(who.At, out int i) ? i : ushort.MaxValue;
        who.Bench = null;
        Coop.Instance.Tell(Coop.Kind.At, w => w.Write((ushort)n), true, who.Mate.id);
    }

    void ReadAt(BinaryReader r)
    {
        int n = r.ReadUInt16();
        waitUntil = 0;
        if (viewed && viewed.Viewing) viewed.EndView();
        viewed = null;
        dragged = 0;
        dragging = snapping = false;
        if (n >= Shared.Count || !Me || shared[n] is not Station s) return;
        s.View(Me);
        if (s.Viewing) viewed = s; else Press(Button.Leave);
    }

    /// The mouse of a friend at a station, as he moves it.
    public static void Point(bool focused, Ray ray, float height, bool down, bool press)
    {
        if (Here is not { } c || !c) return;
        c.pointer = ray;
        if (press) c.pressed++;
        if ((c.untilPoint -= Time.unscaledDeltaTime) > 0 && !press && down == c.wasDown) return;
        c.untilPoint = 1 / 30f;
        c.wasDown = down;
        int n = c.pressed;
        Coop.Instance.Tell(Coop.Kind.Point, w =>
        {
            w.Write(focused);
            w.Write(ray.origin);
            w.Write(ray.direction);
            w.Write(height);
            w.Write(down);
            w.Write(n);
        }, false);
    }

    /// The host: what a friend holds with his mouse, and the list beside the burger.
    void TellBenches()
    {
        foreach (var who in hands.Values)
        {
            var s = who.At;
            if (!s) continue;
            ushort id = s.Dragged && props.TryGetValue(s.Dragged, out var p) ? p.id : (ushort)0;
            Coop.Instance.Tell(Coop.Kind.Drag, w =>
            {
                w.Write(id);
                w.Write((byte)((s.Dragging ? 1 : 0) | (s.Steered ? 2 : 0) | (s.Dragging && s.Snaps ? 4 : 0)));
                w.Write(s.SnapSpot);
                w.Turn(s.SnapTurn);
            }, false, who.Mate.id);
            var now = Coop.Instance.Pack(Coop.Kind.Bench, w => WriteBench(w, s));
            if (who.Bench != null && now.AsSpan().SequenceEqual(who.Bench)) continue;
            who.Bench = now;
            Coop.Instance.Tell(now, true, who.Mate.id);
        }
    }

    void WriteBench(BinaryWriter w, Station s)
    {
        w.Write((ushort)places[s]);
        w.Write(s.hint ?? "");
        if (s is not AssemblyStation a) return;
        w.Write((byte)Array.FindIndex(OrderManager.Instance.menu, m => m.product == a.recipe.result));
        w.Write((byte)a.recipe.steps.Length);
        foreach (var i in a.recipe.steps) w.Write(i.name);
        w.Write((byte)a.Pieces);
        for (int i = 0; i < a.Pieces; i++) { var (what, ready) = a.Piece(i); w.Write(what.name); w.Write(ready); }
        w.Write(a.CanFinish);
        w.Write(a.Note);
    }

    readonly Dictionary<string, Recipe> cards = new Dictionary<string, Recipe>();
    Dictionary<string, Ingredient> larder;

    void ReadBench(BinaryReader r)
    {
        int n = r.ReadUInt16();
        if (n >= Shared.Count || shared[n] is not Station s) return;
        s.hint = r.ReadString();
        if (s is not AssemblyStation a) return;
        int item = r.ReadByte();
        var steps = new List<string>();
        for (int k = r.ReadByte(); k > 0; k--) steps.Add(r.ReadString());
        string key = item + ":" + string.Join(",", steps);
        if (!cards.TryGetValue(key, out var card) && item < OrderManager.Instance.menu.Length) cards[key] = card = CustomerController.MadeAgain(OrderManager.Instance.menu[item].product, steps);
        larder ??= a.boxes.Select(b => b.ingredient).Append(a.meat).Where(i => i).GroupBy(i => i.name).ToDictionary(g => g.Key, g => g.First());
        var pieces = new List<(Ingredient, bool)>();
        for (int k = r.ReadByte(); k > 0; k--) { larder.TryGetValue(r.ReadString(), out var what); pieces.Add((what, r.ReadBoolean())); }
        a.Told(card, pieces, r.ReadBoolean(), r.ReadString());
    }

    void ReadDrag(BinaryReader r)
    {
        ushort id = r.ReadUInt16();
        int bits = r.ReadByte();
        (dragging, steered, snapping) = ((bits & 1) != 0, (bits & 2) != 0, (bits & 4) != 0);
        snapAt = r.Vector();
        snapTurn = r.Turn();
        if (id == dragged) return;
        if (shown.TryGetValue(dragged, out var old)) old.settle = true;
        dragged = id;
        if (!shown.TryGetValue(id, out var p)) return;
        carried = p.root.gameObject.activeSelf ? p.root.position : snapAt;
        carrySpeed = Vector3.zero;
    }

    /// What is held with the mouse follows it here at once, not only when the host has seen it.
    void Carry(Prop p)
    {
        if (p.id != dragged || !viewed || !viewed.Viewing || steered) return;
        carried = Vector3.SmoothDamp(carried, viewed.CarryTo(pointer, snapping, snapAt), ref carrySpeed, .055f, 12, Mathf.Max(Time.deltaTime, .0001f));
        p.root.position = carried;
        if (snapping) viewed.Preview(p.root, snapAt, snapTurn);
    }

    /// Is there something at this point, such as the plate that is being washed?
    public static bool Near(Vector3 point, float radius)
    {
        if (Here is not { } c || !c) return false;
        foreach (var p in c.shown.Values) if (p.root.gameObject.activeSelf && (p.root.position - point).sqrMagnitude < radius * radius) return true;
        return false;
    }

    // ================================================================== what moves in the kitchen
    class Gear { public Transform t; public Station of; public Vector3 at, size; public Quaternion turn; public bool on; public float told; public CoopTrack track; public Transform[] self; }

    Gear[] gears;
    FryerStation fryer;
    Transform nowhere;

    Gear[] Gears
    {
        get
        {
            if (gears != null) return gears;
            var all = new List<Gear>();
            void Add(Transform t, Station of = null) { if (t && !all.Exists(g => g.t == t)) all.Add(new Gear { t = t, of = of, told = -9, track = guestSide ? new CoopTrack(1) : null, self = new[] { t } }); }
            foreach (var m in Every<CupMachine>()) { Add(m.stream); if (m is DrinkStation d) Add(d.lever); }
            foreach (var g in Every<CoffeeGrinder>()) { Add(g.body); foreach (var c in g.Crumbs) Add(c); }
            foreach (var f in Every<BottleFridge>()) Add(f.door);
            foreach (var b in Every<TrashBin>()) Add(b.lid);
            foreach (var a in Every<AssemblyStation>()) foreach (var b in a.boxes) if (b.bottle) Add(b.bottle.transform);
            foreach (var d in Every<DishStation>()) { Add(d.sprayer, d); Add(d.stream, d); }
            fryer = FindAnyObjectByType<FryerStation>();
            if (fryer) Add(fryer.bag);
            if (CoveBar.Instance) foreach (var s in CoveBar.Instance.sources) { Add(s.stream); Add(s.door); }
            nowhere = new GameObject("Nowhere").transform;
            nowhere.SetParent(transform, false);
            return gears = all.ToArray();
        }
    }

    void TellGears()
    {
        Begin();
        float now = Time.unscaledTime;
        for (int i = 0; i < Gears.Length; i++)
        {
            var g = gears[i];
            if (!g.t) continue;
            bool on = g.t.gameObject.activeSelf;
            g.t.GetLocalPositionAndRotation(out var at, out var turn);
            Vector3 size = g.t.localScale;
            bool moved = on != g.on || on && ((at - g.at).sqrMagnitude > 2e-7f || (size - g.size).sqrMagnitude > 2e-7f || Quaternion.Angle(turn, g.turn) > .3f);
            if (!moved && now - g.told < 1 + i * .01f) continue;
            (g.on, g.at, g.turn, g.size, g.told) = (on, at, turn, size, now);
            pen.Write((byte)i);
            pen.Write(on);
            if (on) { pen.Write(at); pen.Turn(turn); pen.Write(size); }
            if (packet.Length > Packet - 40) Send(Coop.Kind.Gears);
        }
        Send(Coop.Kind.Gears);
        if (fryer && (tick % 2 == 0)) Coop.Instance.Tell(Coop.Kind.Fryer, w =>
        {
            foreach (var b in fryer.baskets) { w.Write((byte)b.Count); w.Write(b.Heat); w.Write(b.Level); w.Write(b.Wet); w.Write(b.Up); }
        }, false);
    }

    void ReadGears(BinaryReader r)
    {
        float time = r.ReadSingle();
        while (r.BaseStream.Position < r.BaseStream.Length)
        {
            int n = r.ReadByte();
            bool on = r.ReadBoolean();
            var s = n < Gears.Length ? gears[n].track.Next() : null;
            if (on)
            {
                Vector3 at = r.Vector();
                Quaternion turn = r.Turn();
                Vector3 size = r.Vector();
                if (s != null) (s.places[0], s.turns[0], s.sizes[0]) = (at, turn, size);
            }
            if (s == null || !gears[n].t) continue;
            var g = gears[n];
            if (g.of && g.of.Viewing) { g.track.Clear(); continue; }       // he holds it himself
            if (g.t.gameObject.activeSelf != on) { g.t.gameObject.SetActive(on); if (on) { var (p, q, z) = (s.places[0], s.turns[0], s.sizes[0]); g.track.Clear(); s = g.track.Next(); (s.places[0], s.turns[0], s.sizes[0]) = (p, q, z); } }
            if (on) g.track.Add(time, Tick);
        }
    }

    void ShowGears(float now)
    {
        if (gears == null) return;
        foreach (var g in gears) if (g.t && !g.track.Empty && g.t.gameObject.activeSelf && !(g.of && g.of.Viewing)) g.track.Show(now, nowhere, g.self);
    }

    void ReadFryer(BinaryReader r)
    {
        if (Gears == null || !fryer) return;
        for (int i = 0; i < fryer.baskets.Length; i++) fryer.Told(i, r.ReadByte(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadBoolean());
    }

    // ================================================================== what is left
    bool stockChanged;
    float untilStock;
    void StockChanged() => stockChanged = true;

    void TellStock(int only = -1)
    {
        var all = StockManager.Instance.Pieces;
        Coop.Instance.Tell(Coop.Kind.Stock, w => { w.Write((byte)all.Count); foreach (var s in all) { w.Write(s.Key.name); w.Write(s.Value); } }, true, only);
    }

    static void ReadStock(BinaryReader r) { for (int n = r.ReadByte(); n > 0; n--) StockManager.Instance.Told(r.ReadString(), r.ReadInt32()); }
}
