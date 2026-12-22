using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// Everybody the host looks after, and what they carry and eat, in the games of the others.
/// The host tells where they are, more often the nearer somebody is; the others only show it, a moment later.
[DefaultExecutionOrder(66)]
public partial class CoopCast : MonoBehaviour
{
    const float Tick = 1 / 15f, Behind = .16f;
    /// A message that fits into one packet.
    const int Packet = 1150;

    class Body { public Guest guest; public CustomerController customer; public CoopTrack track; public byte[] told; public float shownAt; }

    class Prop
    {
        public ushort id;
        public Transform root;
        // ---- at the host
        public uint sum;
        public float nextLook, told;
        public Vector3 at;
        public Quaternion turn;
        public bool seen;
        public byte[] look;
        public Servable servable;
        public int carrier = Nobody;
        public bool free;
        /// Where a friend has it, as seen from him.
        public CoopTrack held;
        // ---- everywhere
        public Carryable item;
        // ---- at a guest
        public Transform visual;
        public MeshCollider solid;
        public bool shownOnce, settle;
        /// What the host said before this moment is out of date.
        public float notBefore;
        public float still, loose;
        public Vector3 offset;
        public CoopTrack track;
        public readonly List<CoopLooks.Part> parts = new List<CoopLooks.Part>();
        public bool waiting;
    }

    readonly List<Body> bodies = new List<Body>();
    readonly Dictionary<Transform, Prop> props = new Dictionary<Transform, Prop>();
    readonly Dictionary<ushort, Prop> shown = new Dictionary<ushort, Prop>();
    readonly HashSet<uint> asked = new HashSet<uint>();
    CoopLooks looks;
    Seat[] seats;
    HouseDoor[] doors;
    WaiterAI waiter;
    StaffAI[] coveStaff;
    Renderer[] waiterLooks;
    ushort lastId;
    int tick;
    float untilTick, untilState, untilStaged, late = float.MaxValue;
    bool guestSide;

    void Awake()
    {
        guestSide = Coop.IsGuest;
        looks = new CoopLooks();
        foreach (var g in GetComponent<CoopWorld>().Room.Guests) bodies.Add(new Body { guest = g, customer = g.GetComponent<CustomerController>() });
        var staff = StaffManager.Instance;
        foreach (var ai in staff.Employees) bodies.Add(new Body { guest = ai ? ai.GetComponent<Guest>() : null });
        // the people of the little island, and the two who work there
        if (CoveLife.Instance) foreach (var g in CoveLife.Instance.Everybody()) bodies.Add(new Body { guest = g, customer = g.GetComponent<CustomerController>() });
        coveStaff = CoveBar.Instance ? new StaffAI[] { CoveBar.Instance.bartender, CoveBar.Instance.waiter } : new StaffAI[0];
        foreach (var ai in coveStaff) bodies.Add(new Body { guest = ai.GetComponent<Guest>() });
        waiter = staff.waiter;
        seats = RestaurantManager.Instance.seating.seats;
        StockManager.Instance.Changed += StockChanged;
        if (!guestSide) return;
        Carryable.Claimed += Claimed;
        foreach (var c in Carryable.All.ToArray()) if (Shares(c)) c.gameObject.SetActive(false);       // the host tells which there are
        foreach (var b in bodies)
        {
            if (!b.guest) continue;
            b.guest.enabled = false;
            if (b.customer) { b.customer.enabled = false; StreetTalk.On(b.customer); }
            b.guest.gameObject.SetActive(false);
        }
        foreach (var ai in staff.Employees) if (ai) ai.enabled = false;
        foreach (var ai in coveStaff) ai.enabled = false;
        if (CoveBar.Instance) CoveBar.Instance.waiter.tray.gameObject.SetActive(false);
        if (waiter)
        {
            waiter.tray.gameObject.SetActive(false);       // it comes with the other things
            waiterLooks = waiter.GetComponentsInChildren<Renderer>(true);
        }
    }

    void Start()
    {
        if (guestSide) HouseDoor.Install();
        StartGoods();
        StartKeepers();
        started = true;
    }

    void OnDestroy()
    {
        Carryable.Claimed -= Claimed;
        if (StockManager.Instance) StockManager.Instance.Changed -= StockChanged;
        foreach (var h in hands.Values) h.Forget();
    }

    /// In the same order everywhere.
    HouseDoor[] Doors => doors != null && doors.Length == HouseDoor.All.Count ? doors
        : doors = HouseDoor.All.OrderBy(d => Mathf.Round(d.transform.position.x * 4)).ThenBy(d => Mathf.Round(d.transform.position.z * 4)).ToArray();

    public int IndexOf(CustomerController c) => bodies.FindIndex(b => b.customer == c);
    public CustomerController Customer(int i) => i < bodies.Count ? bodies[i].customer : null;

    // ------------------------------------------------------------------ the host
    void LateUpdate()
    {
        if (!Coop.Instance) return;
        if (guestSide) { Show(); FollowMoves(false); TellMine(); return; }
        if (!Coop.Instance.AnyReady) return;
        FollowMoves(false);
        MoveOwned();
        TellPrompts();
        TellGoods();
        if (stockChanged && (untilStock -= Time.unscaledDeltaTime) <= 0) { stockChanged = false; untilStock = .3f; TellStock(); }
        float dt = Time.unscaledDeltaTime;
        if ((untilState -= dt) <= 0) { untilState = .15f; TellStates(); }
        if ((untilTick -= dt) > 0) return;
        untilTick = Mathf.Max(0, untilTick + Tick);
        tick++;
        TellBodies();
        TellProps();
        TellBenches();
        TellGears();
        TellVan();
        if (tick % 2 == 0) Coop.Instance.Tell(Coop.Kind.Stage, WriteStage, false);
    }

    /// Now or later, depending on how far the nearest friend is.
    bool Due(Vector3 p)
    {
        float near = 1e6f;
        foreach (var r in RemotePlayer.All) near = Mathf.Min(near, (r.transform.position - p).sqrMagnitude);
        return near < 14 * 14 || tick % (near < 40 * 40 ? 2 : 5) == 0;
    }
    static float Pause(Vector3 p)
    {
        float far = Camera.main ? (Camera.main.transform.position - p).sqrMagnitude : 0;
        return Tick * (far < 13 * 13 ? 1 : far < 39 * 39 ? 2 : 5);
    }

    readonly MemoryStream packet = new MemoryStream();
    BinaryWriter pen;

    void Begin() { pen ??= new BinaryWriter(packet); packet.SetLength(0); pen.Write(Time.unscaledTime); }
    void Send(Coop.Kind kind)
    {
        pen.Flush();
        if (packet.Length > 4) Coop.Instance.Tell(kind, w => w.Write(packet.GetBuffer(), 0, (int)packet.Length), false);
        Begin();
    }

    void TellBodies()
    {
        Begin();
        for (int i = 0; i < bodies.Count; i++)
        {
            var g = bodies[i].guest;
            if (!g || !g.gameObject.activeInHierarchy || g.Joints == null || !Due(g.transform.position)) continue;
            pen.Write((byte)i);
            g.Write(pen);
            if (packet.Length > Packet - 300) Send(Coop.Kind.Bodies);
        }
        Send(Coop.Kind.Bodies);
    }

    IEnumerable<Transform> Things()
    {
        foreach (var c in Carryable.All)
            if (!c.IsBroken && Shares(c)) yield return c.transform;
        foreach (var i in IngredientPiece.All)
        {
            if (!i.patty) yield return i.transform;
            if (i.Bottle) yield return i.Bottle;
        }
        foreach (var b in FriesBox.All) if (!b.GetComponentInParent<Carryable>()) yield return b.transform;
        if (DishStation.Instance) foreach (var p in DishStation.Instance.Plates) yield return p;
        foreach (var b in bodies)
        {
            if (!b.guest || !b.guest.isActiveAndEnabled) continue;
            if (b.guest.OpenBrolly is { } u) yield return u;
            if (b.guest.Fork is { } f && f && !f.parent) yield return f;
            if (b.guest.Knife is { } k && k && !k.parent) yield return k;
        }
        foreach (var ai in StaffManager.Instance.Employees)
            if (ai && ai.isActiveAndEnabled && ai.Holding is { } h && !Shares(h)) yield return h.transform;
        foreach (var t in SupplyBox.Flying) if (t && !t.GetComponentInParent<Carryable>()) yield return t;
        if (CoveBar.Instance && CoveBar.Instance.waiter.isActiveAndEnabled) yield return CoveBar.Instance.waiter.tray.transform;
        if (WaiterRobot.Instance) yield return WaiterRobot.Instance.transform;
        else if (waiter && waiter.isActiveAndEnabled) yield return waiter.tray.transform;
    }

    void TellProps()
    {
        foreach (var p in props.Values) p.seen = false;
        Begin();
        float now = Time.unscaledTime;
        foreach (var t in Things())
        {
            var p = PropOf(t);
            p.seen = true;
            t.GetPositionAndRotation(out var at, out var turn);
            if (!Due(at)) continue;
            if (now >= p.nextLook)
            {
                p.nextLook = now + .12f;
                uint sum = Sum(p);
                if (sum != p.sum || p.look == null)
                {
                    p.sum = sum;
                    Look(p);
                    p.nextLook = now + .2f;
                }
            }
            int carrier = CarrierOf(p);
            bool free = p.item && MayTake(p.item);
            if (carrier == Boat) ToBoat(ref at, ref turn);
            else if (carrier != Nobody)
            {
                Vector3 rel = at - BaseOf(carrier);
                if (rel.sqrMagnitude < 60) at = rel; else carrier = Nobody;
            }
            bool moved = carrier != p.carrier || free != p.free || (at - p.at).sqrMagnitude > 1e-6f || Quaternion.Angle(turn, p.turn) > .3f;
            if (!moved && now - p.told < .8f) continue;
            (p.at, p.turn, p.told, p.carrier, p.free) = (at, turn, now, carrier, free);
            pen.Write(p.id);
            pen.Write((byte)(carrier | (free ? 8 : 0)));
            if (carrier == Nobody) pen.Write(at); else pen.Near(at);
            pen.Turn(turn);
            if (packet.Length > Packet - 20) Send(Coop.Kind.Props);
        }
        Send(Coop.Kind.Props);
        List<Transform> gone = null;
        foreach (var p in props) if (!p.Value.seen) (gone ??= new List<Transform>()).Add(p.Key);
        if (gone == null) return;
        foreach (var t in gone)
        {
            ushort id = props[t].id;
            props.Remove(t);
            byId.Remove(id);
            Coop.Instance.Tell(Coop.Kind.PropGone, w => w.Write(id), true);
        }
    }

    readonly MemoryStream state = new MemoryStream();
    BinaryWriter statePen;

    byte[] StateOf(int i)
    {
        statePen ??= new BinaryWriter(state);
        state.SetLength(0);
        bodies[i].customer.Tell(statePen);
        statePen.Flush();
        return state.ToArray();
    }

    void TellStates()
    {
        for (int i = 0; i < bodies.Count; i++)
        {
            var b = bodies[i];
            if (!b.customer) continue;
            var now = StateOf(i);
            if (b.told != null && now.AsSpan().SequenceEqual(b.told)) continue;
            b.told = now;
            byte n = (byte)i;
            Coop.Instance.Tell(Coop.Kind.Customer, w => { w.Write(n); w.Write(now); }, true);
        }
    }

    /// Everything that is only told when it changes, for somebody who has just come.
    public void TellAll(int mate)
    {
        for (int i = 0; i < bodies.Count; i++)
        {
            if (!bodies[i].customer) continue;
            byte n = (byte)i;
            var now = bodies[i].told = StateOf(i);
            Coop.Instance.Tell(Coop.Kind.Customer, w => { w.Write(n); w.Write(now); }, true, mate);
        }
        foreach (var p in props.Values) if (p.look != null) Coop.Instance.Tell(p.look, true, mate);
        TellStock(mate);
        foreach (var m in moving) { if (m.what is RideableScooter) TellScooter(m, mate); TellKeeper(m, mate); }
        Coop.Instance.Tell(Coop.Kind.Goods, WriteGoods, true, mate);
    }

    /// Who is there at all, the chairs, the doors.
    void WriteStage(BinaryWriter w)
    {
        w.Write(Time.unscaledTime);
        w.Write(Time.timeSinceLevelLoad);
        for (int i = 0; i < bodies.Count; i += 8)
        {
            int bits = 0;
            for (int k = 0; k < 8 && i + k < bodies.Count; k++) if (bodies[i + k].guest && bodies[i + k].guest.gameObject.activeInHierarchy) bits |= 1 << k;
            w.Write((byte)bits);
        }
        w.Write(WaiterRobot.Instance != null);
        foreach (var s in seats) w.Write((byte)Mathf.RoundToInt(Mathf.Clamp01(s.Out / .6f) * 255));
        w.Write((byte)Doors.Length);
        foreach (var d in Doors) w.Write((byte)Mathf.RoundToInt(d.Openness * 255));
    }

    /// What somebody without this mesh or material needs.
    public void Explain(int mate, uint key, bool mesh)
    {
        bool known = true;
        var bytes = Coop.Instance.Pack(Coop.Kind.Shape, w => { w.Write(key); w.Write(mesh); known = looks.Explain(key, mesh, w); });
        if (known && bytes.Length < 250 * 1024) Coop.Instance.Tell(bytes, true, mate);
    }

    /// Someone of the cast says something.
    public void Heard(Transform head, float above, string words)
    {
        int i = bodies.FindIndex(b => b.guest && b.guest.head == head);
        if (i >= 0) Coop.Instance.Tell(Coop.Kind.Words, w => { w.Write((byte)i); w.Write(above); w.Write(words); }, true); else KeeperSays(head, words);
    }

    // ------------------------------------------------------------------ a guest
    float[] chairs;
    bool reorder;

    void Clock(float time)
    {
        float delay = Time.unscaledTime - time;
        late = Mathf.Min(delay, late == float.MaxValue || delay > late + 3 ? delay : late + .0005f);
    }

    public void Read(Coop.Kind kind, BinaryReader r)
    {
        switch (kind)
        {
            case Coop.Kind.Bodies: ReadBodies(r); break;
            case Coop.Kind.Props: ReadProps(r); break;
            case Coop.Kind.Stage: ReadStage(r); break;
            case Coop.Kind.Customer: { var c = Customer(r.ReadByte()); if (c) { c.Told(r); reorder = true; } break; }
            case Coop.Kind.Look: ReadLook(r); break;
            case Coop.Kind.Given or Coop.Kind.Taken or Coop.Kind.Freed: ReadHandover(kind, r); break;
            case Coop.Kind.Shards: Shatter(r); break;
            case Coop.Kind.Prompt: ReadPrompt(r); break;
            case Coop.Kind.At: ReadAt(r); break;
            case Coop.Kind.Drag: ReadDrag(r); break;
            case Coop.Kind.Bench: ReadBench(r); break;
            case Coop.Kind.Gears: ReadGears(r); break;
            case Coop.Kind.Fryer: ReadFryer(r); break;
            case Coop.Kind.Stock: ReadStock(r); break;
            case Coop.Kind.Scooter: ReadScooter(r); break;
            case Coop.Kind.Keeper: ReadKeeper(r); break;
            case Coop.Kind.Moves: ReadMoves(r); break;
            case Coop.Kind.Along: if (Me && FishIsland.Instance) BoatGuest.Of(FishIsland.Instance.boat).Join(Me); waitUntil = 0; break;
            case Coop.Kind.Goods: ReadGoods(r); break;
            case Coop.Kind.Van: ReadVan(r); break;
            case Coop.Kind.Keeps: ReadKeeps(r); break;
            case Coop.Kind.Shape: { uint key = r.ReadUInt32(); looks.Learn(key, r.ReadBoolean(), r); Dress(); break; }
            case Coop.Kind.PropGone:
            {
                ushort id = r.ReadUInt16();
                if (!shown.TryGetValue(id, out var p)) break;
                shown.Remove(id);
                mine.Remove(p);
                if (p.item && Me) Me.Grab.Surrender(p.item);
                Destroy(p.root.gameObject);
                break;
            }
            case Coop.Kind.Words:
            {
                var b = bodies[r.ReadByte()];
                if (b.guest && b.guest.gameObject.activeInHierarchy && GameUI.Instance) GameUI.Instance.comments.Say(b.guest.head, r.ReadSingle(), r.ReadString());
                break;
            }
        }
    }

    void ReadBodies(BinaryReader r)
    {
        float time = r.ReadSingle();
        Clock(time);
        while (r.BaseStream.Position < r.BaseStream.Length)
        {
            var b = bodies[r.ReadByte()];
            bool fresh = !b.guest.gameObject.activeSelf;
            if (fresh) b.guest.gameObject.SetActive(true);       // the first time its hands grow, too
            b.track ??= new CoopTrack(b.guest.Joints.Length);
            if (fresh) b.track.Clear();
            var s = b.track.Next();
            if (!b.guest.Read(r, s)) { Debug.LogWarning("Coop: another body than expected: " + b.guest.name); return; }
            b.track.Add(time, Pause(s.at));
            b.shownAt = time;
            if (fresh) b.track.Show(time, b.guest.transform, b.guest.Joints);
        }
    }

    Prop Shown(ushort id)
    {
        if (shown.TryGetValue(id, out var p)) return p;
        var go = new GameObject("Coop Thing " + id);
        go.SetActive(false);        // until it is known where it is
        go.transform.SetParent(transform, false);
        var visual = new GameObject("Visual").transform;
        visual.SetParent(go.transform, false);
        return shown[id] = new Prop { id = id, root = go.transform, visual = visual, track = new CoopTrack(0) };
    }

    void ReadProps(BinaryReader r)
    {
        float time = r.ReadSingle();
        Clock(time);
        while (r.BaseStream.Position < r.BaseStream.Length)
        {
            ushort id = r.ReadUInt16();
            int bits = r.ReadByte(), carrier = bits & 7;
            Vector3 at = carrier == Nobody ? r.Vector() : r.Near();
            Quaternion turn = r.Turn();
            if (!shown.TryGetValue(id, out var p)) continue;        // its looks come first, or it is gone already
            if (time < p.notBefore || mine.Contains(p)) continue;
            if (p.item) p.item.SetFree((bits & 8) != 0);
            if (carrier != p.carrier) { p.carrier = carrier; p.track.Clear(); }
            if (p.track.Empty) p.settle = p.root.gameObject.activeSelf;
            var s = p.track.Next();
            (s.at, s.turn) = (at, turn);
            p.track.Add(time, Pause(carrier == Nobody ? at : carrier == Boat ? BoatFrame.position : at + BaseOf(carrier)));
        }
    }

    void ReadLook(BinaryReader r)
    {
        var p = Shown(r.ReadUInt16());
        ReadFacts(r, p);
        p.look = r.ReadBytes((int)(r.BaseStream.Length - r.BaseStream.Position));
        Wear(p);
        if (p.root.TryGetComponent(out CoopStand stand)) stand.glowing = p.parts.Where(x => x.go.activeSelf).Select(x => x.filter).ToArray();
    }

    readonly List<(uint key, bool mesh)> missing = new List<(uint, bool)>();

    void Wear(Prop p)
    {
        missing.Clear();
        using var r = new BinaryReader(new MemoryStream(p.look));
        looks.Read(r, p.visual, p.parts, missing);
        p.waiting = missing.Count > 0;
        foreach (var m in missing)
            if (asked.Add(m.key)) Coop.Instance.Tell(Coop.Kind.WhatIs, w => { w.Write(m.key); w.Write(m.mesh); }, true);
    }

    /// Something new is known: whoever waited for it can put it on.
    void Dress() { foreach (var p in shown.Values) if (p.waiting) Wear(p); }

    void ReadStage(BinaryReader r)
    {
        float time = r.ReadSingle();
        // the same waves everywhere, or the boat of a friend would sink into them
        float sea = r.ReadSingle() - Time.timeSinceLevelLoad;
        if (Mathf.Abs(sea - SeaSurface.Shift) > .15f) SeaSurface.Shift = sea;
        for (int i = 0; i < bodies.Count; i += 8)
        {
            int bits = r.ReadByte();
            for (int k = 0; k < 8 && i + k < bodies.Count; k++)
            {
                var b = bodies[i + k];
                if ((bits & 1 << k) == 0 && b.guest && b.guest.gameObject.activeSelf && b.shownAt < time) b.guest.gameObject.SetActive(false);
            }
        }
        bool robot = r.ReadBoolean();
        if (waiterLooks != null) foreach (var l in waiterLooks) if (l && l.enabled == robot) l.enabled = !robot;
        chairs ??= new float[seats.Length];
        for (int i = 0; i < seats.Length; i++) chairs[i] = r.ReadByte() / 255f * .6f;
        int n = r.ReadByte();
        if (n != Doors.Length) return;
        foreach (var d in Doors) d.Told = r.ReadByte() / 255f;
    }

    void Show()
    {
        if (reorder) { reorder = false; MirrorOrders(); }
        float now = Time.unscaledTime - late - Behind;
        foreach (var b in bodies) if (b.guest && b.track != null && b.guest.gameObject.activeSelf) b.track.Show(now, b.guest.transform, b.guest.Joints);
        foreach (var p in shown.Values)
        {
            if (p.track.Empty || mine.Contains(p)) continue;
            if (!p.root.gameObject.activeSelf) p.root.gameObject.SetActive(true);
            Vector3 was = p.root.position;
            p.track.Show(p.carrier == Nobody ? now : now + Behind - HandsBehind, p.root, null);
            Vector3 at = p.root.position;
            if (p.carrier == Boat) { p.root.rotation = BoatFrame.rotation * p.root.rotation; at = BoatFrame.position + BoatFrame.rotation * at; }
            else if (p.carrier != Nobody) at += BaseOf(p.carrier);
            // it changes hands without a jump
            if (p.settle) { p.settle = false; p.offset = (was - at).sqrMagnitude < 4 ? was - at : Vector3.zero; }
            p.offset *= Mathf.Exp(-14 * Time.unscaledDeltaTime);
            p.root.position = at + p.offset;
            Carry(p);
        }
        ShowGears(now);
        ShowVan(now);
        if (chairs == null) return;
        for (int i = 0; i < seats.Length; i++)
            if (Mathf.Abs(seats[i].Out - chairs[i]) > .001f) seats[i].Slide(Mathf.Lerp(seats[i].Out, chairs[i], 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime)));
    }

    readonly List<Order> open = new List<Order>();

    /// The tickets and the board of the kitchen are about the same orders as at the host.
    void MirrorOrders()
    {
        open.Clear();
        foreach (var b in bodies) if (b.customer && b.customer.Order is { accepted: true, Complete: false } o) open.Add(o);
        open.Sort((a, b) => a.acceptedAt != b.acceptedAt ? a.acceptedAt.CompareTo(b.acceptedAt) : a.id.CompareTo(b.id));
        OrderManager.Instance.Mirror(open);
    }

    // ------------------------------------------------------------------ for tests
    public IEnumerable<(string name, Vector3 at, Vector3 head, Vector3 hand)> Report => bodies.Where(b => b.guest && b.guest.gameObject.activeInHierarchy).Select(b => (b.guest.name, b.guest.transform.position, b.guest.head.position, b.guest.armR.end.position));
    public int Things_ => guestSide ? shown.Count(p => p.Value.root.gameObject.activeSelf) : props.Count;
    public float Moment => Time.unscaledTime - (guestSide ? late + Behind : 0);
    public int Unknown => shown.Values.Count(p => p.waiting);
    public string Missing => string.Join(", ", shown.Values.Where(p => p.waiting).Select(p => $"{(p.item ? p.item.displayName : "thing")} {p.parts.Count} parts"));
}
