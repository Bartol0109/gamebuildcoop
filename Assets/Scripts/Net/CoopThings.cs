using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// Carrying things together. A friend takes something at once in his own game and only then tells the host, so nothing lags in his hand;
/// from then on it is his, and moves here the way he moves it, until he has put it down and it lies still.
public partial class CoopCast
{
    /// Which way a friend looks.
    public float YawOf(Coop.Mate m) => hands.TryGetValue(m.id, out var h) ? h.Proxy.view.eulerAngles.y : 0;

    const int Nobody = 7, Boat = 6;
    const float MineTick = 1 / 20f, HandsBehind = .12f;

    static CoopCast Here => Coop.Active ? Coop.Instance.Cast : null;
    public static bool Shares(Carryable c) => c.GetComponent<Servable>() || c.GetComponent<Cup>() || c.GetComponent<Patty>() || c.GetComponent<GrillFish>() || c.GetComponent<Portafilter>() || KindOf(c) > 0;

    // ================================================================== the host
    readonly Dictionary<int, RemoteHands> hands = new Dictionary<int, RemoteHands>();
    readonly Dictionary<ushort, Prop> byId = new Dictionary<ushort, Prop>();

    public RemoteHands HandsOf(Coop.Mate m)
    {
        if (!hands.TryGetValue(m.id, out var h)) hands[m.id] = h = new RemoteHands(this, m);
        return h;
    }

    public void Left(Coop.Mate m)
    {
        if (!hands.TryGetValue(m.id, out var h)) return;
        hands.Remove(m.id);
        h.Leave();
        Leaves(m.id);
    }

    Prop PropOf(Transform t)
    {
        if (props.TryGetValue(t, out var p)) return p;
        props[t] = p = new Prop { id = ++lastId, root = t, told = -9, item = t.GetComponent<Carryable>(), servable = t.GetComponent<Servable>() };
        return byId[p.id] = p;
    }

    void Look(Prop p)
    {
        p.look = Coop.Instance.Pack(Coop.Kind.Look, w => { w.Write(p.id); WriteFacts(w, p); looks.Write(w, p.root); });
        Coop.Instance.Tell(p.look, true);
    }

    public void Own(RemoteHands who, Carryable item)
    {
        var p = PropOf(item.transform);
        if (p.look == null) { p.sum = Sum(p); Look(p); }
        item.Pin(true);
        item.Owner = who.Mate.id;
        who.Owned.Add(item);
        p.held = new CoopTrack(0);
    }

    /// Back to the host. 'taken' when something here took it out of his hands.
    public void Disown(RemoteHands who, Carryable item, bool taken = false)
    {
        who.Owned.Remove(item);
        item.Owner = -1;
        item.Pin(false);
        var p = PropOf(item.transform);
        p.held = null;
        int turn = who.Turn;
        float now = Time.unscaledTime;
        Coop.Instance.Tell(taken ? Coop.Kind.Taken : Coop.Kind.Freed, w => { w.Write(p.id); w.Write(now); w.Write(turn); }, true, who.Mate.id);
    }

    public void TellGiven(RemoteHands who, Carryable item)
    {
        var p = PropOf(item.transform);
        item.transform.GetPositionAndRotation(out var at, out var turn);
        Coop.Instance.Tell(Coop.Kind.Given, w => { w.Write(p.id); w.Write(who.Turn); w.Write(at); w.Turn(turn); }, true, who.Mate.id);
    }

    readonly List<(Carryable, byte)> listed = new List<(Carryable, byte)>();

    /// From a friend.
    public void FromMate(Coop.Mate mate, Coop.Kind kind, BinaryReader r)
    {
        var who = HandsOf(mate);
        switch (kind)
        {
            case Coop.Kind.Mine:
            {
                float time = r.ReadSingle();
                who.Clock(time);
                int turn = r.ReadInt32();
                bool free = r.ReadBoolean(), both = r.ReadBoolean(), holds = r.ReadBoolean();
                who.See(r.Vector(), r.Vector());
                listed.Clear();
                for (int n = r.ReadByte(); n > 0; n--)
                {
                    ushort id = r.ReadUInt16();
                    byte where = r.ReadByte();
                    Vector3 rel = r.Vector();
                    Quaternion q = r.Turn();
                    if (!byId.TryGetValue(id, out var p) || !p.item || !who.Owned.Contains(p.item) || p.held == null) continue;
                    var s = p.held.Next();
                    (s.at, s.turn) = (rel, q);
                    p.held.Add(time, MineTick);
                    listed.Add((p.item, where));
                }
                who.Listed(turn, free, both, holds, listed);
                break;
            }
            case Coop.Kind.Claim:
            {
                ushort id = r.ReadUInt16();
                if (byId.TryGetValue(id, out var p) && p.item && MayTake(p.item)) { Own(who, p.item); break; }
                float now = Time.unscaledTime;
                Coop.Instance.Tell(Coop.Kind.Taken, w => { w.Write(id); w.Write(now); w.Write(who.Turn); }, true, mate.id);
                break;
            }
            case Coop.Kind.Release:
            {
                if (!byId.TryGetValue(r.ReadUInt16(), out var p) || !p.item || !who.Owned.Contains(p.item)) break;
                p.item.transform.SetPositionAndRotation(r.Vector(), r.Turn());
                who.Hands.Remove(p.item);
                who.Load.Remove(p.item);
                Disown(who, p.item);
                break;
            }
            case Coop.Kind.Broke:
            {
                if (!byId.TryGetValue(r.ReadUInt16(), out var p) || !p.item || !who.Owned.Contains(p.item)) break;
                p.item.transform.SetPositionAndRotation(r.Vector(), r.Turn());
                Disown(who, p.item);
                p.item.Smash(r.Vector(), r.Vector(), r.ReadSingle());
                break;
            }
            case Coop.Kind.Wants: Wanted(who, r); break;
            case Coop.Kind.Struck: WasStruck(r); break;
            case Coop.Kind.Fished: HasFished(r); break;
            case Coop.Kind.Order: Ordered(who, r); break;
            case Coop.Kind.Moves:
            {
                byte[] rest = r.ReadBytes((int)(r.BaseStream.Length - r.BaseStream.Position));
                if (rest.Length == 0 || rest[0] != mate.id) break;
                Coop.Instance.Tell(Coop.Instance.Pack(Coop.Kind.Moves, w => w.Write(rest)), false, -1, mate.id);
                ReadMoves(new BinaryReader(new MemoryStream(rest)));
                break;
            }
            case Coop.Kind.Use: Used(who, r); break;
            case Coop.Kind.Point: who.Point(r); break;
            case Coop.Kind.Button: Pressed(who, (Button)r.ReadByte()); break;
        }
    }

    static bool MayTake(Carryable c) => c.IsFree && c.Owner < 0 && !(c.IsOnTray && MyTray && MyTray.IsCarried);
    static ServingTray MyTray => RemotePlayer.Local(out var me) ? me.tray : null;

    /// Where that player stands, as he is seen here.
    Vector3 BaseOf(int player)
    {
        if (player == Coop.Instance.Me) return RemotePlayer.Local(out var me) ? me.body.motor.transform.position : Vector3.zero;
        var m = Coop.Instance.Mates.Find(x => x.id == player);
        return m != null && m.body ? m.body.transform.position : Vector3.zero;
    }

    /// Everything a friend carries goes along with him.
    void MoveOwned()
    {
        foreach (var who in hands.Values)
        {
            who.Owned.RemoveWhere(i => !i);
            foreach (var item in who.Owned)
            {
                var p = PropOf(item.transform);
                if (p.held == null || p.held.Empty) continue;
                p.held.Show(Time.unscaledTime - who.Late - HandsBehind, item.transform, null);
                item.transform.position += BaseOf(who.Mate.id);
            }
        }
    }

    /// Who carries it: it is told as seen from him, so that it never trails behind his hands.
    int CarrierOf(Prop p)
    {
        if (p.root.parent && BoatFrame && p.root.IsChildOf(BoatFrame)) return Boat;
        if (!p.item) return Nobody;
        if (p.item.Owner >= 0) return p.item.Owner;
        return (HeldHere(p.item) || p.item.IsOnTray && MyTray && MyTray.IsCarried) ? 0 : Nobody;
    }

    static Transform BoatFrame => FishIsland.Instance ? FishIsland.Instance.boat.visual : null;

    static void ToBoat(ref Vector3 at, ref Quaternion turn)
    {
        var back = Quaternion.Inverse(BoatFrame.rotation);
        (at, turn) = (back * (at - BoatFrame.position), back * turn);
    }

    static bool HeldHere(Carryable c)
    {
        if (!c.IsHeld || !RemotePlayer.Local(out var me)) return false;
        var grab = me.body.motor.GetComponent<WaiterGrab>();
        if (!grab) return false;
        foreach (var h in grab.All) if (h == c) return true;
        return false;
    }

    // ------------------------------------------------------------------ what a thing is, besides its looks
    uint Sum(Prop p)
    {
        uint h = looks.Sum(p.root);
        if (!p.item) return h;
        unchecked
        {
            h = h * 31 + (uint)p.item.displayName.GetHashCode();
            if (KindOf(p.item) > 0) h = h * 31 + (uint)WordsOf(p.item).GetHashCode();
            h = h * 31 + (uint)Mathf.RoundToInt(p.item.height * 200);
            h = h * 31 + (uint)(p.servable && p.servable.For != null ? p.servable.For.order.table : 0);
            if (p.item.TryGetComponent(out Patty m)) h = h * 31 + (uint)m.Heat;
            if (p.item.TryGetComponent(out GrillFish f)) h = h * 31 + (uint)f.Heat * 7 + (uint)f.Above + (f.Turning ? 99u : 0);
        }
        return h;
    }

    static void WriteFacts(BinaryWriter w, Prop p)
    {
        var c = p.item;
        w.Write((byte)(c && Shares(c) ? 1 : WaiterRobot.Instance && p.root == WaiterRobot.Instance.transform ? 2 : 0));
        if (!c || !Shares(c)) return;
        w.Write(c.displayName);
        w.Write(c.radius);
        w.Write(c.height);
        w.Write(c.girth);
        w.Write(c.handleTurn);
        w.Write(c.Body.mass);
        w.Write((byte)((c.plate ? 1 : 0) | (c.onPalm ? 2 : 0) | (c.disposable ? 4 : 0) | (c.broken || c.Shatter != null ? 8 : 0) | (c.handle ? 16 : 0)
            | (p.servable && p.servable.product && p.servable.product.fried ? 32 : 0) | (c.bulky ? 64 : 0)));
        WriteGood(w, c);
        var solid = c.GetComponentInChildren<Collider>(true);
        var rough = solid ? solid.sharedMaterial : null;
        w.Write(rough ? rough.dynamicFriction : .6f);
        w.Write(rough ? rough.staticFriction : .6f);
        if (c.handle)
        {
            w.Write(c.transform.InverseTransformPoint(c.handle.position));
            w.Turn(Quaternion.Inverse(c.transform.rotation) * c.handle.rotation);
        }
        w.Write((sbyte)c.CupKind);
        w.Write(c.CupGrip);
        w.Write((byte)(p.servable && p.servable.For != null ? p.servable.For.order.table : 0));
        var meat = c.GetComponent<Patty>();
        w.Write(meat ? meat.Heat : -1f);
        var fish = c.GetComponent<GrillFish>();
        w.Write(fish && fish.Species && FishGrill.Instance ? (sbyte)Array.IndexOf(FishGrill.Instance.species, fish.Species) : (sbyte)-1);
        if (!fish || !fish.Species || !FishGrill.Instance) return;
        w.Write(fish.Heat);
        w.Write(fish.Above);
        w.Write(fish.Turning);
    }

    // ================================================================== a friend's game
    readonly HashSet<Prop> mine = new HashSet<Prop>();
    int myTurn;
    float untilMine;
    PlayerInteractor me_;
    PlayerInteractor Me => me_ ? me_ : me_ = RemotePlayer.Local(out var l) ? l.body.motor.GetComponent<PlayerInteractor>() : null;

    static Mesh drum;

    /// A flat round body that stands well on a tray.
    static Mesh Drum()
    {
        if (drum) return drum;
        const int n = 14;
        var v = new Vector3[n * 2];
        var t = new List<int>();
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2 / n;
            v[i] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            v[i + n] = v[i] + Vector3.up;
            int j = (i + 1) % n;
            t.AddRange(new[] { i, i + n, j, j, i + n, j + n });
            if (i > 0 && i < n - 1) t.AddRange(new[] { 0, i, i + 1, n, n + i + 1, n + i });
        }
        drum = new Mesh { name = "Coop solid", vertices = v, triangles = t.ToArray() };
        drum.RecalculateBounds();
        return drum;
    }

    void ReadFacts(BinaryReader r, Prop p)
    {
        int sort = r.ReadByte();
        if (sort == 2) ReadRobot(p);
        if (sort != 1) return;
        bool fresh = !p.item;
        var go = p.root.gameObject;
        if (fresh)
        {
            p.shownOnce = go.activeSelf;
            go.SetActive(false);
            go.AddComponent<Rigidbody>();
            p.item = go.AddComponent<Carryable>();
            p.item.visual = p.visual;
            p.item.returnDelay = 0;
            p.item.Shared = true;
            p.solid = new GameObject("Solid").AddComponent<MeshCollider>();
            p.solid.convex = true;
            p.solid.sharedMesh = Drum();
            p.solid.transform.SetParent(p.root, false);
            p.item.BeDistant(false);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = GameLayers.Carryable;
        }
        var c = p.item;
        c.displayName = r.ReadString();
        c.radius = r.ReadSingle();
        c.height = r.ReadSingle();
        c.girth = r.ReadSingle();
        c.handleTurn = r.ReadSingle();
        go.GetComponent<Rigidbody>().mass = r.ReadSingle();
        int bits = r.ReadByte();
        (c.plate, c.onPalm, c.disposable, c.ToldFried) = ((bits & 1) != 0, (bits & 2) != 0, (bits & 4) != 0, (bits & 32) != 0);
        c.bulky = (bits & 64) != 0;
        ReadGood(r, p);
        if ((bits & 8) != 0) c.Breaks = (point, speed) => Smashed(p, point, speed); else c.Breaks = null;
        float slide = r.ReadSingle(), stick = r.ReadSingle();
        if (fresh) p.solid.sharedMaterial = new PhysicsMaterial { dynamicFriction = slide, staticFriction = stick };
        float wide = c.plate ? c.radius * .9f : c.Girth * .95f;
        p.solid.transform.localScale = new Vector3(wide, Mathf.Max(.02f, c.height), wide);
        if ((bits & 16) != 0)
        {
            if (!c.handle) { c.handle = new GameObject("Handle").transform; c.handle.SetParent(p.root, false); }
            c.handle.SetLocalPositionAndRotation(r.Vector(), r.Turn());
        }
        c.ToldCup = r.ReadSByte();
        c.ToldGrip = r.ReadSingle();
        c.ToldTable = r.ReadByte();
        float heat = r.ReadSingle();
        if (heat >= 0 && Grill)
        {
            var m = go.TryGetComponent(out Patty has) ? has : go.AddComponent<Patty>();
            m.Told(Grill.rawPatty.GetComponent<Patty>().profile, heat);
        }
        int kind = r.ReadSByte();
        if (kind >= 0 && FishGrill.Instance)
        {
            var f = go.TryGetComponent(out GrillFish has) ? has : go.AddComponent<GrillFish>();
            f.Told(FishGrill.Instance.rawFish.GetComponent<GrillFish>().profile, FishGrill.Instance.species[kind], r.ReadSingle(), r.ReadSingle(), r.ReadBoolean());
        }
        if (fresh && p.shownOnce) go.SetActive(true);
    }

    CookingStation grill;
    CookingStation Grill => grill ? grill : grill = FindAnyObjectByType<CookingStation>();

    Prop PropFor(Carryable c) { foreach (var p in shown.Values) if (p.item == c) return p; return null; }

    void Claimed(Carryable c)
    {
        var p = PropFor(c);
        if (p == null || !mine.Add(p)) return;
        Forget(p);
        Coop.Instance.Tell(Coop.Kind.Claim, w => w.Write(p.id), true);
    }

    /// From now on what the host said before doesn't matter.
    static void Forget(Prop p)
    {
        p.track.Clear();
        p.notBefore = float.MaxValue;
        p.offset = Vector3.zero;
        p.settle = false;
        p.carrier = Nobody;
        p.still = p.loose = 0;
    }

    void Smashed(Prop p, Vector3 point, float speed)
    {
        if (!mine.Remove(p)) return;
        Vector3 at = p.root.position, velocity = p.item.Body.linearVelocity;
        p.item.SetOnTray(false);
        p.item.BeDistant(false);
        Coop.Instance.Tell(Coop.Kind.Broke, w => { w.Write(p.id); w.Write(at); w.Turn(p.root.rotation); w.Write(point); w.Write(velocity); w.Write(speed); }, true);
    }

    /// The host has given something, or taken it back.
    void ReadHandover(Coop.Kind kind, BinaryReader r)
    {
        ushort id = r.ReadUInt16();
        if (kind == Coop.Kind.Given)
        {
            myTurn = r.ReadInt32();
            waitUntil = 0;
            Vector3 at = r.Vector();
            Quaternion turn = r.Turn();
            if (!shown.TryGetValue(id, out var got) || !got.item || !Me) return;
            Forget(got);
            got.root.SetPositionAndRotation(at, turn);
            got.root.gameObject.SetActive(true);
            got.item.BeMine();
            mine.Add(got);
            Me.Give(got.item);
            return;
        }
        float time = r.ReadSingle();
        myTurn = r.ReadInt32();
        waitUntil = 0;
        if (!shown.TryGetValue(id, out var p) || !p.item) return;
        if (kind == Coop.Kind.Taken || mine.Contains(p))
        {
            if (Me) Me.Take(p.item);
            p.item.BeDistant(false);
            mine.Remove(p);
            p.track.Clear();
        }
        p.notBefore = time;
    }

    readonly List<Prop> done = new List<Prop>();

    void TellMine()
    {
        if (!Me) return;
        float dt = Time.deltaTime;
        done.Clear();
        foreach (var p in mine)
        {
            if (!p.root || !p.item) { done.Add(p); continue; }
            if (p.item.IsHeld || p.item.IsOnTray) { p.still = p.loose = 0; continue; }
            p.loose += dt;
            p.still = p.item.Body.linearVelocity.sqrMagnitude < .0036f ? p.still + dt : 0;
            if (p.still > .12f || p.loose > 3) done.Add(p);
        }
        foreach (var p in done)
        {
            mine.Remove(p);
            if (!p.root || !p.item) continue;
            p.item.BeDistant(false);
            Coop.Instance.Tell(Coop.Kind.Release, w => { w.Write(p.id); w.Write(p.root.position); w.Turn(p.root.rotation); }, true);
        }
        if ((untilMine -= Time.unscaledDeltaTime) > 0) return;
        untilMine = Mathf.Max(0, untilMine + MineTick);
        Vector3 from = BaseOf(Coop.Instance.Me);
        var held = Me.Grab.All.ToList();
        Coop.Instance.Tell(Coop.Kind.Mine, w =>
        {
            w.Write(Time.unscaledTime);
            w.Write(myTurn);
            w.Write(Me.HandFree);
            w.Write(Me.Grab.BothFree);
            w.Write(Me.InHand != null);
            w.Write(Me.Eye);
            w.Write(Me.view.forward);
            var order = mine.OrderBy(p => { int i = held.IndexOf(p.item); return i < 0 ? 99 : i; }).ToList();
            w.Write((byte)order.Count);
            foreach (var p in order)
            {
                int i = held.IndexOf(p.item);
                w.Write(p.id);
                w.Write((byte)(i == 0 ? 0 : i > 0 ? 1 : p.item.IsOnTray && Me.tray.IsCarried ? 2 : 3));
                w.Write(p.root.position - from);
                w.Turn(p.root.rotation);
            }
        }, false);
    }

    // ------------------------------------------------------------------ broken
    /// Something fell to pieces at the host.
    public void TellBroken(Carryable c, Vector3 velocity, float speed)
    {
        if (!guestSide && props.TryGetValue(c.transform, out var p)) Coop.Instance.Tell(Coop.Kind.Shards, w => { w.Write(p.id); w.Write(velocity); w.Write(speed); }, true);
    }

    /// The pieces needn't lie in the same places everywhere.
    void Shatter(BinaryReader r)
    {
        ushort id = r.ReadUInt16();
        Vector3 velocity = r.Vector();
        float speed = r.ReadSingle();
        if (!shown.TryGetValue(id, out var p) || !p.root.gameObject.activeSelf) return;
        var root = new GameObject("Coop Pieces");
        root.transform.SetPositionAndRotation(p.root.position, p.root.rotation);
        foreach (var part in p.parts)
        {
            if (!part.go.activeSelf || !part.filter.sharedMesh) continue;
            var bit = Instantiate(part.go, part.go.transform.position, part.go.transform.rotation, root.transform);
            bit.transform.localScale = part.go.transform.lossyScale;
            bit.layer = GameLayers.Debris;
            var box = bit.AddComponent<BoxCollider>();
            (box.center, box.size) = (part.filter.sharedMesh.bounds.center, part.filter.sharedMesh.bounds.size);
            bit.AddComponent<Rigidbody>().mass = .05f;
        }
        root.AddComponent<Debris>().Launch(velocity, speed);
        p.root.gameObject.SetActive(false);
        mine.Remove(p);
        Forget(p);       // it doesn't come back
    }
}
