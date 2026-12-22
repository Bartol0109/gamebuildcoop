using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// The ball, the scooters and the boat: only one game at a time moves such a thing, the one of the player who has it, and tells the others.
public interface IKept
{
    /// Where it is, with whatever leans with it.
    Transform Frame { get; }
    /// Told as seen from the player who has it, so that it stays in his hands.
    bool InHand { get; }
    /// What besides its place the others have to know to show it.
    void Tell(BinaryWriter w);
    void Told(BinaryReader r);
    /// Every frame while somebody else has it.
    void Follow(Vector3 at, Quaternion turn);
    /// Somebody has got it, or nobody any more (-1); then it stays where it is told.
    void Kept(int who, Vector3 at, Quaternion turn);
}

/// Who has what. The host decides that; a friend asks him.
public partial class CoopCast
{
    const byte BallThing = 0, BoatThing = 1, FirstScooter = 2;
    public const byte NoRide = 255;

    class Moving
    {
        public byte id;
        public IKept what;
        public int keeper = -1;
        public CoopTrack track = new CoopTrack(0);
        public float late = float.MaxValue, idle;
        public bool inHand;
        public Vector3 at;
    }

    readonly List<Moving> moving = new List<Moving>();
    float untilMoves;

    Moving Find(IKept what) => moving.Find(m => ReferenceEquals(m.what, what));
    Moving Find(byte id) => moving.Find(m => m.id == id);

    void StartKeepers()
    {
        var ball = FindAnyObjectByType<BeachBall>();
        if (ball) moving.Add(new Moving { id = BallThing, what = ball, keeper = 0 });
        if (FishIsland.Instance) moving.Add(new Moving { id = BoatThing, what = FishIsland.Instance.boat });
        foreach (var m in moving) m.what.Kept(m.keeper, m.what.Frame.position, m.what.Frame.rotation);
        if (!guestSide) foreach (var s in FindObjectsByType<RideableScooter>(FindObjectsSortMode.None)) Add(s);
    }

    /// At the host: a scooter has been bought.
    public static void Parked(RideableScooter s) { if (Here is { } c && c && !c.guestSide && c.started) c.Add(s); }

    void Add(RideableScooter s)
    {
        if (Find(s) != null) return;
        moving.Add(new Moving { id = (byte)(FirstScooter + moving.FindAll(m => m.what is RideableScooter).Count), what = s });
        TellScooter(moving[moving.Count - 1]);
    }

    void TellScooter(Moving m, int only = -1)
    {
        var s = (RideableScooter)m.what;
        Coop.Instance.Tell(Coop.Kind.Scooter, w => { w.Write(m.id); w.Write((byte)s.variant); w.Write(s.transform.position); w.Turn(s.transform.rotation); }, true, only);
    }

    void ReadScooter(BinaryReader r)
    {
        byte id = r.ReadByte();
        var variant = (ScooterVariant)r.ReadByte();
        if (Find(id) == null) moving.Add(new Moving { id = id, what = RideableScooter.Create(r.Vector(), r.Turn(), variant) });
    }

    // ------------------------------------------------------------------ who has it
    void Keep(Moving m, int who)
    {
        var f = m.what.Frame;
        Keep(m, who, f.position, f.rotation);
    }

    void Keep(Moving m, int who, Vector3 at, Quaternion turn)
    {
        Settle(m, who, at, turn);
        TellKeeper(m);
    }

    static void Settle(Moving m, int who, Vector3 at, Quaternion turn)
    {
        if (m.keeper != who) { m.track.Clear(); m.late = float.MaxValue; m.idle = 9; }
        m.keeper = who;
        m.what.Kept(who, at, turn);
    }

    void TellKeeper(Moving m, int only = -1)
    {
        var f = m.what.Frame;
        Coop.Instance.Tell(Coop.Kind.Keeper, w => { w.Write(m.id); w.Write((sbyte)m.keeper); w.Write(f.position); w.Turn(f.rotation); }, true, only);
    }

    void ReadKeeper(BinaryReader r)
    {
        if (Find(r.ReadByte()) is { } m) Settle(m, r.ReadSByte(), r.Vector(), r.Turn());
    }

    /// The player here has taken it and goes ahead. False when he can't have it.
    public static bool Take(IKept what)
    {
        if (Here is not { } c || !c || c.Find(what) is not { } m) return true;
        int me = Coop.Instance.Me;
        if (m.keeper == me) return true;
        if (!c.guestSide) { c.Keep(m, me); return true; }
        Settle(m, me, m.what.Frame.position, m.what.Frame.rotation);
        c.Want(m, true, false);
        return true;
    }

    /// A friend asks for it and waits for the answer.
    public static void Ask(IKept what) { if (Here is { } c && c && c.Find(what) is { } m) c.Want(m, true, false); }

    /// Put down, got off. 'home': the boat came back to the main island.
    public static void Drop(IKept what, bool home = false)
    {
        if (Here is not { } c || !c || c.Find(what) is not { } m || m.keeper != Coop.Instance.Me) return;
        if (!c.guestSide) { c.Keep(m, -1); return; }
        c.Want(m, false, home);
        Settle(m, -1, m.what.Frame.position, m.what.Frame.rotation);
    }

    /// The host has put it somewhere else.
    public static void Moved(IKept what) { if (Here is { } c && c && !c.guestSide && c.Find(what) is { } m) c.TellKeeper(m); }

    void Want(Moving m, bool take, bool home)
    {
        var f = m.what.Frame;
        Coop.Instance.Tell(Coop.Kind.Wants, w => { w.Write(m.id); w.Write(take); w.Write(home); w.Write(f.position); w.Turn(f.rotation); }, true);
    }

    void Wanted(RemoteHands who, BinaryReader r)
    {
        var m = Find(r.ReadByte());
        bool take = r.ReadBoolean(), home = r.ReadBoolean();
        Vector3 at = r.Vector();
        Quaternion turn = r.Turn();
        if (m == null) return;
        int id = who.Mate.id;
        if (!take)
        {
            if (m.keeper != id) return;
            Keep(m, m.id == BallThing ? 0 : -1, at, turn);
            if (!home || !FishGrill.Instance) return;
            Coop.Speaker = who.Mate;
            try { FishGrill.Instance.PackCatch(who.Proxy); } finally { Coop.Speaker = null; }
            return;
        }
        bool free = m.what is BeachBall ball ? !ball.InHand : m.keeper < 0;
        if (free || m.keeper == id) Keep(m, id, at, turn); else TellKeeper(m);
    }

    /// For the boat, which a friend boards like everything else he uses.
    public static void Lend(IKept what, RemoteHands to) { if (Here is { } c && c && c.Find(what) is { } m) c.Keep(m, to.Mate.id); }

    /// He is gone, and what he had stays.
    void Leaves(int id)
    {
        foreach (var m in moving)
        {
            if (m.keeper != id) continue;
            Keep(m, m.id == BallThing ? 0 : -1);
            if (m.what is MotorBoat boat) boat.MoorAt(FishIsland.Instance.NearestJetty(new Vector2(boat.transform.position.x, boat.transform.position.z)));
        }
    }

    // ------------------------------------------------------------------ how it moves
    void TellMoves()
    {
        if ((untilMoves -= Time.unscaledDeltaTime) > 0) return;
        untilMoves = Mathf.Max(0, untilMoves + MineTick);
        int me = Coop.Instance.Me;
        foreach (var m in moving)
        {
            if (m.keeper != me) continue;
            var f = m.what.Frame;
            bool hand = m.what.InHand;
            bool still = m.what is BeachBall && hand == m.inHand && (f.position - m.at).sqrMagnitude < 1e-6f;
            m.idle = still ? m.idle + MineTick : 0;
            if (still && m.idle > .3f && m.idle % 1 > MineTick * 1.5f) continue;       // lies there: now and then is enough
            m.at = f.position;
            m.inHand = hand;
            Vector3 at = hand ? f.position - BaseOf(me) : f.position;
            Coop.Instance.Tell(Coop.Kind.Moves, w =>
            {
                w.Write((byte)me);
                w.Write(m.id);
                w.Write(Time.unscaledTime);
                w.Write(hand);
                w.Write(at);
                w.Turn(f.rotation);
                m.what.Tell(w);
            }, false);
        }
    }

    void ReadMoves(BinaryReader r)
    {
        int from = r.ReadByte();
        var m = Find(r.ReadByte());
        if (m == null || m.keeper != from || from == Coop.Instance.Me) return;
        float time = r.ReadSingle(), delay = Time.unscaledTime - time;
        m.late = Mathf.Min(delay, m.late == float.MaxValue || delay > m.late + 3 ? delay : m.late + .0005f);
        bool hand = r.ReadBoolean();
        if (hand != m.inHand) { m.inHand = hand; m.track.Clear(); }
        var s = m.track.Next();
        (s.at, s.turn) = (r.Vector(), r.Turn());
        m.track.Add(time, MineTick * 1.5f);
        m.what.Told(r);
    }

    /// What is ridden comes first, because the riders stand on it.
    void FollowMoves(bool ridden)
    {
        foreach (var m in moving)
        {
            if (m.keeper < 0 || m.keeper == Coop.Instance.Me || m.track.Empty || ridden != m.what is not BeachBall) continue;
            m.track.Where(Time.unscaledTime - m.late - HandsBehind, out var at, out var turn);
            m.what.Follow(m.inHand ? at + BaseOf(m.keeper) : at, turn);
        }
    }

    void Update()
    {
        if (!Coop.Instance) return;
        FollowMoves(true);
        TellMoves();
    }

    // ------------------------------------------------------------------ riding
    /// Which of them somebody rides, for the pose he sends.
    public static byte RideOf(IRide ride) => ride != null && Here is { } c && c && c.moving.Find(m => m.what.Frame == ride.Frame) is { } m ? m.id : NoRide;
    public static Transform FrameOf(byte ride) => ride != NoRide && Here is { } c && c ? c.Find(ride)?.what.Frame : null;

    /// The host lets a friend come along in the boat.
    public static void Invite(RemoteHands who) => Coop.Instance.Tell(Coop.Kind.Along, null, true, who.Mate.id);

    /// Everybody has a place of his own in the boat, whoever steers: the same number in every game.
    public static int PlaceInBoat()
    {
        if (Here is not { } c || !c) return 0;
        int me = Coop.Instance.Me, driver = c.Find(BoatThing)?.keeper ?? -1, n = me > 0 && driver != 0 ? 1 : 0;
        foreach (var m in Coop.Instance.Mates) if (m.id != 0 && m.id < me && m.id != driver) n++;
        return n;
    }

    // ------------------------------------------------------------------ the ball hits somebody
    /// A friend has hit one of the people here: what they say to that is up to the host. False: decide it here.
    public static bool Struck(Guest who, Vector3 from)
    {
        if (!Coop.IsGuest || Here is not { } c || !c) return false;
        int i = c.bodies.FindIndex(b => b.guest == who);
        if (i < 0) return false;
        Coop.Instance.Tell(Coop.Kind.Struck, w => { w.Write((byte)i); w.Write(from); }, true);
        return true;
    }

    void WasStruck(BinaryReader r)
    {
        int i = r.ReadByte();
        if (i < bodies.Count && bodies[i].guest && bodies[i].guest.isActiveAndEnabled) BeachBall.Hit(bodies[i].guest, r.Vector());
    }
}
