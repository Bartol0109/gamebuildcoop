using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// The hands of a friend, at the host. Whatever he uses is used here in his place, with the same code as for the player at this screen;
/// what he carries belongs to him until he puts it down, and moves the way it moves in his own game.
public class RemoteHands
{
    public Coop.Mate Mate { get; }
    public PlayerInteractor Proxy { get; }

    /// The working hand first; and what stands on his tray.
    public readonly List<Carryable> Hands = new List<Carryable>(), Load = new List<Carryable>();
    public bool HandFree { get; private set; } = true;
    public bool BothFree { get; private set; } = true;
    public bool CanTake(Carryable item) => item && (item.bulky ? BothFree && Hands.Count == 0 : HandFree);
    public Carryable Both => InHand is { } item && item && item.bulky ? item : null;
    public Carryable InHand => holding && Hands.Count > 0 ? Hands[0] : null;
    /// The station he works at.
    public Station At { get; private set; }

    // ---- his mouse
    public bool Focused { get; private set; }
    public Ray Ray { get; private set; }
    public float Height { get; private set; }
    public bool Down { get; private set; }
    int presses, seen;
    public bool TakePress() { if (presses == seen) return false; seen = presses; return true; }

    /// Everything that is his, also what is just rolling across the floor.
    public readonly HashSet<Carryable> Owned = new HashSet<Carryable>();
    /// What he has been given and what was taken from him so far; until he knows about the last of it, his own list is out of date.
    public int Turn { get; private set; }
    public float Late { get; private set; } = float.MaxValue;
    /// What he was last told about the things around him.
    public readonly Dictionary<int, (string prompt, bool usable, bool takes)> Told = new Dictionary<int, (string, bool, bool)>();

    /// The last he was told about the station he works at.
    public byte[] Bench { get; set; }

    readonly CoopCast cast;
    readonly GameObject body;
    readonly PlayerRoles roles;
    bool holding;

    public RemoteHands(CoopCast cast, Coop.Mate mate)
    {
        (this.cast, Mate) = (cast, mate);
        // never switched on: nothing in it wakes up, it only answers
        body = new GameObject(mate.name);
        body.SetActive(false);
        var eyes = new GameObject("Eyes").transform;
        eyes.SetParent(body.transform, false);
        roles = body.AddComponent<PlayerRoles>();
        Proxy = body.AddComponent<PlayerInteractor>();
        Proxy.Become(this, eyes, roles);
        roles.Set(mate.role);
        PlayerRoles.All.Add(roles);
    }

    /// He has the job he says he has: whoever did it until now goes.
    public void Work() { if (roles.Current != Mate.role) roles.Set(Mate.role); }

    public void See(Vector3 eye, Vector3 forward)
    {
        body.transform.position = eye;
        Proxy.view.rotation = Quaternion.LookRotation(forward);
        if (Mate.body) Work();
    }

    public void Leave()
    {
        if (At) At.Leave();
        foreach (var item in new List<Carryable>(Owned)) if (item) cast.Disown(this, item);
        PlayerRoles.All.Remove(roles);
        if (OrderManager.Instance) OrderManager.Instance.Release(Proxy);
        Object.Destroy(body);
    }

    /// The restaurant is gone, and everything in it.
    public void Forget()
    {
        PlayerRoles.All.Remove(roles);
        Object.Destroy(body);
    }

    // ------------------------------------------------------------------ what he carries
    public bool Give(Carryable item)
    {
        if (!CanTake(item)) return false;
        Turn++;
        cast.Own(this, item);
        Hands.Insert(0, item);
        HandFree = BothFree = false;
        holding = true;
        cast.TellGiven(this, item);
        return true;
    }

    public void Take(Carryable item)
    {
        if (!Owned.Contains(item)) return;
        Turn++;
        Hands.Remove(item);
        Load.Remove(item);
        HandFree = true;
        BothFree = Hands.Count == 0;
        cast.Disown(this, item, true);
    }

    /// His own list. 'where': 0 in the working hand, 1 in the other one or on an arm, 2 on the tray, 3 somewhere else.
    public void Listed(int turn, bool free, bool both, bool holds, List<(Carryable item, byte where)> list)
    {
        if (turn != Turn) return;
        (HandFree, BothFree, holding) = (free, both, holds);
        Hands.Clear();
        Load.Clear();
        foreach (var (item, where) in list) if (where < 2) Hands.Add(item); else if (where == 2) Load.Add(item);
    }

    public void Clock(float time)
    {
        float delay = Time.unscaledTime - time;
        Late = Mathf.Min(delay, Late == float.MaxValue || delay > Late + 3 ? delay : Late + .0005f);
    }

    // ------------------------------------------------------------------ working at a station
    public void Enter(Station s)
    {
        At = s;
        Focused = Down = false;
        seen = presses;
        cast.TellAt(this);
    }

    public void Exit()
    {
        At = null;
        cast.TellAt(this);
    }

    public void Point(BinaryReader r)
    {
        Focused = r.ReadBoolean();
        Ray = new Ray(r.Vector(), r.Vector());
        Height = r.ReadSingle();
        Down = r.ReadBoolean();
        presses = r.ReadInt32();
    }
}
