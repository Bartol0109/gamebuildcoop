using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// The people who live on the cafe island. They come out of their houses, stroll along the shore, look at the sea, chat, and sit together
/// on the terrace of the bar. They never leave the island, so they are nobody's guests; how they walk and sit is Guest, like everybody.
/// Nobody is there while the player is far away: they are about when the boat comes near.
[DefaultExecutionOrder(36)]
public class CoveLife : MonoBehaviour
{
    public static CoveLife Instance { get; private set; }

    [Tooltip("So many live here, and so many of them are out by day, and at night or in the rain.")]
    public int people = 12, byDay = 9, otherwise = 5;
    [Tooltip("At most so many on the terrace.")]
    public int sitting = 6;
    [Tooltip("Seconds at a table.")]
    public Vector2 sits = new Vector2(50, 130);
    [Tooltip("Seconds after getting up before they feel like sitting again.")]
    public Vector2 rests = new Vector2(90, 200);
    [Tooltip("Metres from the island: nearer than the first they are there, farther than the second they are not.")]
    public Vector2 awake = new Vector2(95, 120);

    enum Goal { Stroll, Look, Chat, ToChair, Sit, Rise, Home }

    class Person
    {
        public Guest guest;
        public CustomerController customer;
        public Goal goal;
        public float timer, pace, nextChat, nextSit;
        public int way = 1, missed;
        public Person partner;
        public bool speaks;
    }

    CafeIsland isle;
    GuestRoom room;
    Transform bar;
    readonly List<Person> living = new List<Person>(), active = new List<Person>();
    readonly List<Vector3> round = new List<Vector3>();
    readonly List<Seat> seats = new List<Seat>();
    readonly Dictionary<Transform, float> nextTalk = new Dictionary<Transform, float>();
    float tick, nextOut;
    bool here;

    public bool Here => here;
    public IReadOnlyList<Seat> Seats => seats;

    /// For tests.
    public string Report { get { var s = $"{round.Count} places, {seats.Count} chairs: "; foreach (var p in active) s += $"{p.guest.name}:{p.goal} "; return s; } }
    public IEnumerable<Guest> Out { get { foreach (var p in active) yield return p.guest; } }

    void Awake() { Instance = this; isle = GetComponent<CafeIsland>(); }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        room = FindAnyObjectByType<GuestRoom>();
        if (!room || !isle.floor || isle.residents.Length == 0) { enabled = false; return; }
        FindPlaces();
        if (round.Count < 6) enabled = false;
    }

    static bool OnFloor(Vector3 p, float within, out Vector3 spot)
    {
        bool ok = NavMesh.SamplePosition(p, out var hit, within, NavMesh.AllAreas);
        spot = hit.position;
        return ok;
    }

    void FindPlaces()
    {
        // once round the island, a few steps from the water
        var shore = SeaSurface.CoveShore;
        Vector3 middle = new Vector3(SeaSurface.Cove.x, 0, SeaSurface.Cove.y), last = Vector3.one * 999;
        foreach (var s in shore)
        {
            Vector3 p = new Vector3(s.x, 0, s.y);
            if ((p - last).magnitude < 4) continue;
            Vector3 inland = (middle - p).normalized;
            foreach (float far in new[] { 4f, 5.5f, 3, 7 })
                if (OnFloor(p + inland * far, .5f, out var spot) && Connected(spot)) { round.Add(spot); last = p; break; }
        }
        // chairs one can get to, from whichever side is open
        foreach (var s in GetComponentsInChildren<Seat>())
        {
            bool Free(int end) { s.end = end; Vector3 p = s.Point(.78f, -.58f); return NavMesh.SamplePosition(p, out var hit, .4f, NavMesh.AllAreas) && new Vector2(hit.position.x - p.x, hit.position.z - p.z).magnitude < .12f && Connected(hit.position); }
            if (Free(s.end) || Free(-s.end)) seats.Add(s);
        }
    }

    /// Reached on foot from the first place on the shore.
    bool Connected(Vector3 p)
    {
        if (round.Count == 0) return true;
        var path = new NavMeshPath();
        return NavMesh.CalculatePath(round[0], p, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
    }

    void Update()
    {
        if ((tick -= Time.deltaTime) > 0) return;
        tick = .25f;
        float far = room.PlayerDistance(new Vector3(SeaSurface.Cove.x, 0, SeaSurface.Cove.y));
        if (!here && far < awake.x) { here = true; Settle(); }
        else if (here && far > awake.y) { here = false; Clear(); }
        if (!here) return;
        for (int i = active.Count - 1; i >= 0; i--) Continue(active[i], .25f);
        Meet();
        Converse();
        int want = Weather.Raining || DayCycle.Instance && DayCycle.Instance.Night ? otherwise : byDay;
        if (active.Count < want && Time.time > nextOut && PickHouse(out var door) && Someone() is { } p)
        {
            nextOut = Time.time + Random.Range(3f, 9);
            active.Add(p);
            p.guest.AppearIn(door);
            Next(p);
        }
    }

    // ------------------------------------------------------------------ who is out
    /// Playing together: the same people in the same order in every game, also before anybody comes near.
    public IEnumerable<Guest> Everybody()
    {
        if (living.Count == 0) MoveIn();
        foreach (var p in living) yield return p.guest;
    }

    void MoveIn()
    {
        if (!room) room = FindAnyObjectByType<GuestRoom>();
        var dice = new System.Random(5);
        var hidden = new GameObject("Residents");
        hidden.transform.SetParent(transform, false);
        hidden.SetActive(false);
        var pool = new List<GameObject>(isle.residents);
        while (living.Count < people && pool.Count > 0)
        {
            int i = Coop.Active ? dice.Next(pool.Count) : Random.Range(0, pool.Count);
            var prefab = pool[i];
            pool.RemoveAt(i);
            if (!prefab) continue;
            var go = Instantiate(prefab, hidden.transform);
            go.SetActive(false);
            go.name = prefab.name.Replace("Guest_", "");
            var p = new Person { guest = go.GetComponent<Guest>(), customer = go.GetComponent<CustomerController>(), pace = Random.Range(.74f, .96f) };
            p.customer.enabled = false;
            p.guest.Join(room);
            p.customer.Join(room);
            p.guest.highest = .42f;     // the terrace is higher than any floor of the restaurant
            StreetTalk.On(p.customer);
            room.Hire(p.guest);         // they walk round each other and the player
            living.Add(p);
        }
        hidden.SetActive(true);
    }

    /// Everybody already where they might be: some on the terrace, the others on the shore.
    void Settle()
    {
        if (living.Count == 0) MoveIn();
        bool quiet = Weather.Raining || DayCycle.Instance && DayCycle.Instance.Night;
        for (int n = quiet ? otherwise : byDay, i = 0; i < n && Someone() is { } p; i++)
        {
            p.way = Random.value < .5f ? 1 : -1;
            p.nextChat = Time.time + Random.Range(5, 25);
            if (i < sitting - 2 && FreeSeat() is { } seat)
            {
                active.Add(p);
                p.guest.SitNow(seat);
                p.goal = Goal.Sit;
                p.timer = Random.Range(15, sits.y);
                continue;
            }
            for (int tries = 0; tries < 20; tries++)
            {
                int k = Random.Range(0, round.Count);
                bool free = true;
                foreach (var o in active) if ((o.guest.WorldPosition - round[k]).magnitude < 4) free = false;
                if (!free) continue;
                active.Add(p);
                p.guest.Appear(round[k], round[(k + p.way + round.Count) % round.Count]);
                Next(p);
                break;
            }
        }
    }

    void Clear()
    {
        foreach (var p in active) { p.guest.Halt(); p.guest.Vanish(); p.partner = null; }
        active.Clear();
    }

    Person Someone()
    {
        var free = living.FindAll(p => p.guest && !active.Contains(p));
        return free.Count == 0 ? null : free[Random.Range(0, free.Count)];
    }

    bool PickHouse(out HouseDoor door)
    {
        door = null;
        int n = 0;
        foreach (var d in HouseDoor.All) if (d.OnCove && d.Free && room.PlayerDistance(d.Spot) > 1.6f && Random.Range(0, ++n) == 0) door = d;
        return door;
    }

    /// Rather where somebody is sitting already.
    Seat FreeSeat()
    {
        Seat best = null;
        float most = -1;
        foreach (var s in seats)
        {
            if (s.Taken) continue;
            float score = Random.value;
            foreach (var o in seats) if (o != s && o.number == s.number && o.Taken) score += .7f;
            if (score > most) { most = score; best = s; }
        }
        return best;
    }

    int Seated()
    {
        int n = 0;
        foreach (var s in seats) if (s.Taken) n++;
        return n;
    }

    // ------------------------------------------------------------------ what they do
    void Next(Person p)
    {
        Vector3 at = p.guest.Outdoors;
        bool rain = Weather.Raining;
        bool satEnough = Time.time < p.nextSit;
        if (!satEnough && Random.value < (rain || Seated() < 3 ? .75f : .4f) && Seated() < sitting && FreeSeat() is { } seat)
        {
            p.goal = Goal.ToChair;
            p.guest.Pace = p.pace;
            p.guest.TakeChair(seat);
            return;
        }
        if (Random.value < (rain ? satEnough ? 1 : .6f : .14f) && !p.guest.House)
        {
            HouseDoor home = null;
            float least = float.MaxValue;
            foreach (var d in HouseDoor.All)
            {
                float far = (d.Spot - at).magnitude * Random.Range(.6f, 1.6f);
                if (d.OnCove && d.Reachable && far < least) { least = far; home = d; }
            }
            if (home) { p.goal = Goal.Home; p.guest.GoHome(home, Hurry(p)); return; }
        }
        if (Random.value < .15f) p.way = -p.way;
        p.goal = Goal.Stroll;
        int i = 0;
        for (int k = 1; k < round.Count; k++) if ((round[k] - at).sqrMagnitude < (round[i] - at).sqrMagnitude) i = k;
        if ((round[i] - at).magnitude < 2) i += p.way;
        var places = new List<Vector3>();
        for (int k = Random.Range(3, 8); k > 0; k--, i += p.way)
        {
            Vector2 off = Random.insideUnitCircle * 1.1f;
            Vector3 place = round[(i % round.Count + round.Count) % round.Count];
            places.Add(OnFloor(place + new Vector3(off.x, 0, off.y), .4f, out var near) ? near : place);
        }
        p.guest.Stroll(places, Hurry(p));
    }

    static float Hurry(Person p) => p.pace * (Weather.Raining ? 1.3f : 1);

    void Continue(Person p, float dt)
    {
        switch (p.goal)
        {
            case Goal.ToChair:
                if (p.guest.Current == Guest.State.Seated) { p.goal = Goal.Sit; p.timer = Random.Range(sits.x, sits.y); }
                else if (!p.guest.Busy) Next(p);
                return;

            case Goal.Sit:
                if (CoveBar.Instance && CoveBar.Instance.Keeps(p.guest)) return;
                if ((p.timer -= dt) > 0 || Weather.Raining && Random.value < .98f) return;      // it is dry under the reeds
                p.goal = Goal.Rise;
                p.nextSit = Time.time + Random.Range(rests.x, rests.y);
                p.guest.StandUp();
                return;

            case Goal.Rise:
                if (!p.guest.Busy) Next(p);
                return;

            case Goal.Chat:
                Chatting(p, dt);
                return;

            case Goal.Home:
                if (p.guest.Busy) return;
                if (p.guest.Home) { p.guest.Vanish(); active.Remove(p); nextOut = Time.time + Random.Range(5f, 18); }
                else Look(p);
                return;

            default:
                if (p.guest.Busy) return;
                if (p.goal == Goal.Stroll && Random.value < .6f) Look(p); else Next(p);
                return;
        }
    }

    void Look(Person p)
    {
        p.goal = Goal.Look;
        Vector3 at = p.guest.WorldPosition, sea = at - new Vector3(SeaSurface.Cove.x, 0, SeaSurface.Cove.y);
        sea.y = 0;
        p.guest.StandAndLook(at + Quaternion.Euler(0, Random.Range(-25f, 25), 0) * sea.normalized * 15 + Vector3.up, Random.Range(3f, 8), Random.value < .4f);
    }

    // ------------------------------------------------------------------ talking
    public static bool Has(CustomerController c)
    {
        if (Instance) foreach (var p in Instance.active) if (p.customer == c) return true;
        return false;
    }

    /// Somebody talks to them: whoever has time stops and turns round. The others only look.
    public void Stop(CustomerController c, Vector3 to, float seconds, bool hips)
    {
        foreach (var p in active)
        {
            if (p.customer != c || p.goal is not (Goal.Stroll or Goal.Look) || p.guest.House) continue;
            p.goal = Goal.Look;
            p.guest.StandAndLook(to, seconds, hips);
        }
    }

    void Meet()
    {
        for (int i = 0; i < active.Count; i++)
            for (int j = i + 1; j < active.Count; j++)
            {
                Person a = active[i], b = active[j];
                if (a.goal != Goal.Stroll || b.goal != Goal.Stroll || a.guest.House || b.guest.House || a.nextChat > Time.time || b.nextChat > Time.time) continue;
                float d = (b.guest.WorldPosition - a.guest.WorldPosition).magnitude;
                if (d > 3.2f || d < 1.1f) continue;
                a.nextChat = b.nextChat = Time.time + Random.Range(35, 80);
                if (Random.value < .3f) { a.guest.Hello(b.guest.EyePosition); b.guest.Hello(a.guest.EyePosition); continue; }
                float seconds = Random.Range(8f, 18);
                foreach (var (me, you) in new[] { (a, b), (b, a) })
                {
                    me.goal = Goal.Chat;
                    me.partner = you;
                    me.timer = seconds;
                    me.speaks = me == a;
                    me.missed = 0;
                    me.guest.StandAndLook(you.guest.EyePosition, seconds, false);
                }
            }
    }

    /// They take turns, and the other one nods or laughs.
    void Chatting(Person p, float dt)
    {
        p.timer -= dt;
        var you = p.partner;
        if (p.timer <= 0 || you == null || you.partner != p || !active.Contains(you))
        {
            p.partner = null;
            if (you != null && you.partner == p && you.goal == Goal.Chat) you.timer = Mathf.Min(you.timer, .3f);
            Next(p);
            return;
        }
        if (!p.speaks || p.guest.Talking || p.missed-- > 0) return;
        if (Random.value < .55f)
        {
            p.speaks = false;
            you.speaks = true;
            you.missed = 2;
            p.guest.LookAt(you.guest.EyePosition, 4);
            if (Random.value < .4f) p.guest.Laugh(1.2f); else p.guest.Nod();
            return;
        }
        float words = Random.Range(1.2f, 2.6f);
        p.guest.Talk(you.guest.EyePosition, words);
        you.guest.Listen(p.guest.EyePosition, words + .5f);
    }

    /// At the tables: one talks, the others listen, sometimes they all laugh.
    void Converse()
    {
        foreach (var s in seats)
        {
            if (!s.Taken || nextTalk.TryGetValue(s.transform, out float at) && Time.time < at) continue;
            var table = new List<Guest>();
            foreach (var o in seats) if (o.number == s.number && o.Taken && o.Taken.Current == Guest.State.Seated && !o.Taken.Busy) table.Add(o.Taken);
            if (table.Count < 2) continue;
            float seconds = Random.Range(2f, 5);
            foreach (var o in seats) if (o.number == s.number) nextTalk[o.transform] = Time.time + seconds + Random.Range(.4f, 2.5f);
            var speaker = table[Random.Range(0, table.Count)];
            table.Remove(speaker);
            if (Random.value < .18f)
            {
                speaker.Laugh(1.5f);
                foreach (var g in table) { g.Laugh(Random.Range(1.1f, 1.8f)); g.LookAt(speaker.EyePosition, 2); }
                continue;
            }
            speaker.Talk(table[Random.Range(0, table.Count)].EyePosition, seconds);
            foreach (var g in table) g.Listen(speaker.EyePosition, seconds + .4f);
        }
    }
}
