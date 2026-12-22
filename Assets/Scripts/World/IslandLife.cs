using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// The people of the island between two visits to the restaurant: they stroll along the beach, stop to look at the sea, chat when they
/// meet, lie in the sun and go home. This only decides who goes where; Guest walks there over the navmesh, like everybody else.
/// Whoever is out here may become the next guest of the restaurant (TryPromoteResident).
[DefaultExecutionOrder(35)]
public class IslandLife : MonoBehaviour
{
    public static IslandLife Instance { get; private set; }

    [Header("Population")]
    public int maxIslandResidents = 10;
    public int targetLoungers = 5;
    [Tooltip("Seconds in the sun.")]
    public Vector2 sunbathing = new Vector2(50, 120);
    [Range(0, 1), Tooltip("How often two people who meet stop for a chat.")]
    public float chatty = .6f;
    [Range(0, 1), Tooltip("How many of them go home when it rains.")]
    public float homeInRain = .5f;

    const float PlanScale = 0.0225f;

    static readonly Vector2[] RoadBeachPlan =
    {
        new(382,   0), new(350, 130), new(300, 260), new(235, 400), new(185, 500),
        new(140, 600), new( 80, 690), new( 40, 735), new(  0, 755), new(-60, 764), new(-140, 800),
    };

    static readonly Vector2[] LoopCenterPlan =
    {
        new(-190,  975), new(-270, 1110), new(-285, 1260), new(-220, 1400), new( -80, 1520),
        new( 200, 1620), new( 650, 1700), new(1150, 1730), new(1650, 1700), new(2130, 1580),
        new(2480, 1350), new(2700, 1020), new(2800,  620), new(2790,  200), new(2680, -180),
        new(2450, -490), new(2110, -710), new(1700, -820), new(1280, -850), new( 930, -800),
        new( 690, -670), new( 560, -450), new( 510, -200),
    };

    static readonly Vector2[] ShorePlan =
    {
        new(  20, -500), new( -60, -150), new(-230,  130), new(-480,  330), new(-640,  480),
        new(-690,  680), new(-640,  900), new(-660, 1200), new(-590, 1490), new(-330, 1760),
        new(  80, 1930), new( 600, 2030), new(1150, 2070), new(1750, 2030), new(2320, 1870),
        new(2760, 1580), new(3030, 1130), new(3130,  620), new(3110,  100), new(2960, -400),
        new(2650, -780), new(2230, -1040), new(1750, -1170), new(1300, -1200), new( 930, -1180),
        new( 520, -1080), new( 200, -830),
    };

    enum ResidentGoal { Stroll, Look, Chat, WalkToLounger, LyingDown, Lounging, GettingUp, WalkHome, ToStand, AtStand }

    class ResidentSlot
    {
        public CustomerController customer;
        public Guest guest;
        public ResidentGoal goal;
        public Transform lounger;
        public int loungerSide, way = 1, missed;
        public float timer, pace, nextChat;
        public ResidentSlot partner;
        public bool speaks, wet;
        /// The lounger is one of the rental beach.
        public bool rents, paid;
        public float react;
    }

    GuestRoom room;
    readonly List<Transform> loungers = new List<Transform>();
    readonly HashSet<Transform> takenLoungers = new HashSet<Transform>();
    /// Places on the beach, once round the island.
    readonly List<Vector3> beach = new List<Vector3>();
    readonly List<ResidentSlot> active = new List<ResidentSlot>();
    Vector3 centre;
    float manageTimer, nextOut;

    /// For tests: how many are out here and what they are doing.
    public string Report { get { var s = ""; foreach (var a in active) s += $"{a.guest.name}:{a.goal} "; return s; } }

    static Vector3 Plan(float x, float y, float h = 0f) => new((x - 960f) * PlanScale, h, (540f - y) * PlanScale);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void HookSceneLoad()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureInstance();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureInstance();

    static void EnsureInstance()
    {
        var guestRoom = FindAnyObjectByType<GuestRoom>();
        if (!guestRoom) return;
        if (guestRoom.GetComponent<IslandLife>()) return;
        guestRoom.gameObject.AddComponent<IslandLife>();
    }

    void Awake()
    {
        Instance = this;
        room = GetComponent<GuestRoom>();
        centre = Plan(1150, 520);
        FindBeach();
        var sand = GameObject.Find("Beach");
        if (sand)
            foreach (var t in sand.GetComponentsInChildren<Transform>())
                if (t.name == "Lounger" && Guest.FreeLoungerSide(t) != 0) loungers.Insert(Random.Range(0, loungers.Count + 1), t);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start() { HouseDoor.Install(); if (beach.Count > 8) Populate(true); }

    void Update()
    {
        if (beach.Count <= 8) return;
        manageTimer -= Time.deltaTime;
        if (manageTimer > 0) return;
        manageTimer = .25f;
        for (int i = active.Count - 1; i >= 0; i--) Continue(active[i], .25f);
        Meet();
        Populate(false);
    }

    // ------------------------------------------------------------------ places
    static bool OnFloor(Vector3 p, float within, out Vector3 spot)
    {
        bool ok = NavMesh.SamplePosition(p, out var hit, within, NavMesh.AllAreas);
        spot = hit.position;
        return ok;
    }

    /// Every few metres a place between the road and the water where one can walk.
    void FindBeach()
    {
        var edge = new List<Vector3>();
        foreach (var p in RoadBeachPlan) edge.Add(Plan(p.x, p.y) + Away(Plan(p.x, p.y)) * 1.2f);
        foreach (var p in LoopCenterPlan) edge.Add(Plan(p.x, p.y) + Away(Plan(p.x, p.y)) * 3.2f);
        for (int i = 0; i < edge.Count; i++)
            for (int half = 0; half < 2; half++)
            {
                Vector3 inner = Vector3.Lerp(edge[i], edge[(i + 1) % edge.Count], half * .5f), shore = NearestShore(inner);
                foreach (float t in new[] { .55f, .4f, .7f, .25f, .8f })
                    if (OnFloor(Vector3.Lerp(inner, shore, t), .5f, out var spot)) { beach.Add(spot); break; }
            }
    }

    Vector3 Away(Vector3 p) { Vector3 d = p - centre; d.y = 0; return d.normalized; }

    static Vector3 NearestShore(Vector3 from)
    {
        Vector3 best = from;
        float least = float.MaxValue;
        for (int i = 0; i < ShorePlan.Length; i++)
        {
            Vector3 a = Plan(ShorePlan[i].x, ShorePlan[i].y), b = Plan(ShorePlan[(i + 1) % ShorePlan.Length].x, ShorePlan[(i + 1) % ShorePlan.Length].y);
            Vector3 p = a + (b - a) * Mathf.Clamp01(Vector3.Dot(from - a, b - a) / (b - a).sqrMagnitude);
            if ((p - from).sqrMagnitude < least) { least = (p - from).sqrMagnitude; best = p; }
        }
        return best;
    }

    /// Nobody walks exactly the same line twice.
    Vector3 Somewhere(int i)
    {
        Vector2 off = Random.insideUnitCircle * 1.4f;
        return OnFloor(beach[i] + new Vector3(off.x, 0, off.y), .4f, out var p) ? p : beach[i];
    }

    int Nearest(Vector3 p)
    {
        int best = 0;
        for (int i = 1; i < beach.Count; i++) if ((beach[i] - p).sqrMagnitude < (beach[best] - p).sqrMagnitude) best = i;
        return best;
    }

    /// Along the beach, so many places in that direction.
    List<Vector3> Along(Vector3 from, int way, int steps)
    {
        var list = new List<Vector3>();
        int i = Nearest(from);
        // the nearest place may lie behind
        if (Vector3.Dot(beach[i] - from, beach[(i + way + beach.Count) % beach.Count] - beach[i]) < 0 || (beach[i] - from).magnitude < 1.5f) i += way;
        for (int k = 0; k < steps; k++, i += way) list.Add(Somewhere((i % beach.Count + beach.Count) % beach.Count));
        return list;
    }

    List<Vector3> AlongTo(Vector3 from, Vector3 to, out int way)
    {
        int a = Nearest(from), b = Nearest(to), n = beach.Count, ahead = (b - a + n) % n;
        way = ahead <= n / 2 ? 1 : -1;
        return Along(from, way, Mathf.Max(0, Mathf.Min(ahead, n - ahead) - 1));
    }

    // ------------------------------------------------------------------ who is out
    void Populate(bool first)
    {
        if (Time.time < nextOut) return;       // somebody just went home
        int want = Mathf.Min(maxIslandResidents + (BeachClub.Instance ? BeachClub.Instance.morePeople : 0), room.OutsidePoolCount);
        for (int tries = 0; active.Count < want && tries < want; tries++)
        {
            var c = room.BorrowIdleResident(IsBorrowed);
            if (!c) return;
            StreetTalk.On(c);
            var s = new ResidentSlot { customer = c, guest = c.Body, way = Random.value < .5f ? 1 : -1, pace = Random.Range(.74f, .96f), nextChat = Time.time + Random.Range(10, 40) };
            if (first && !Weather.Raining && CountLoungers() < targetLoungers && FreeLounger(null) is Transform bed)
            {
                Take(s, bed);
                c.enabled = false;
                active.Add(s);
                s.guest.StartLoungingImmediate(bed, Random.Range(0, 3), s.loungerSide);
                s.goal = ResidentGoal.Lounging;
                s.timer = Random.Range(10, sunbathing.y);
                continue;
            }
            HouseDoor door = null;
            Vector3 at = default;
            if (!first && HasHouses ? !PickHouse(null, out door) : !Entrance(first, out at)) return;
            c.enabled = false;
            active.Add(s);
            if (door) s.guest.AppearIn(door);
            else s.guest.Appear(at, beach[(Nearest(at) + s.way + beach.Count) % beach.Count]);
            Next(s);
        }
    }

    /// On the beach: anywhere when the game begins, later where nobody is looking.
    bool Entrance(bool first, out Vector3 at)
    {
        for (int tries = 0; tries < 20; tries++)
        {
            at = Somewhere(Random.Range(0, beach.Count));
            if (!first && room.Sees(at)) continue;
            bool free = true;
            foreach (var g in room.Guests) if (g.isActiveAndEnabled && (g.WorldPosition - at).magnitude < (first ? 7 : 1.8f)) free = false;
            if (free) return true;
        }
        at = default;
        return false;
    }

    int CountLoungers()
    {
        int n = 0;
        foreach (var s in active) if (s.lounger && !s.rents) n++;
        return n;
    }

    /// On the way to a rented lounger, or lying on it.
    public bool Rents(CustomerController c)
    {
        foreach (var s in active) if (s.customer == c) return s.rents;
        return false;
    }

    public bool IsBorrowed(CustomerController c)
    {
        foreach (var s in active) if (s.customer == c) return true;
        return false;
    }

    /// Not too many right in front of the restaurant; for somebody on foot one that is not too far.
    Transform FreeLounger(Vector3? from)
    {
        Vector3 front = Plan(250, 350);
        int near = 0;
        foreach (var t in takenLoungers) if (t && (t.position - front).magnitude < 20) near++;
        foreach (var t in loungers)
            if (!takenLoungers.Contains(t) && !(near >= 2 && (t.position - front).magnitude < 20) && (from == null || (t.position - from.Value).magnitude < 26)) return t;
        return null;
    }

    void Take(ResidentSlot s, Transform bed)
    {
        takenLoungers.Add(bed);
        loungers.Remove(bed);
        loungers.Add(bed);       // another one next time
        s.lounger = bed;
        s.loungerSide = Guest.FreeLoungerSide(bed);
        if (s.loungerSide == 0) s.loungerSide = 1;
    }

    void Leave(ResidentSlot s)
    {
        if (s.rents) { if (BeachClub.Instance) BeachClub.Instance.Leave(s.lounger, s.paid); }
        else if (s.lounger) takenLoungers.Remove(s.lounger);
        s.lounger = null;
        s.rents = s.paid = false;
    }

    // ------------------------------------------------------------------ what they do
    void Next(ResidentSlot s)
    {
        Vector3 at = s.guest.Outdoors;
        var club = BeachClub.Instance;
        if (club && club.Wanted && Random.value < ((club.Desk - at).magnitude < 45 ? 1 : .4f) && club.Reserve(out var rented))
        {
            s.lounger = rented;
            s.rents = true;
            s.loungerSide = Guest.FreeLoungerSide(rented);
            if (s.loungerSide == 0) s.loungerSide = 1;
            s.goal = ResidentGoal.ToStand;
            Vector3 desk = club.Desk + club.transform.right * Random.Range(-.9f, .9f);
            var there = AlongTo(at, desk, out int round);
            there.Add(desk);
            s.way = round;
            s.guest.Stroll(there, s.pace);
            return;
        }
        if (!Weather.Raining && CountLoungers() < targetLoungers && Random.value < .45f && FreeLounger(at) is Transform bed)
        {
            Take(s, bed);
            s.goal = ResidentGoal.WalkToLounger;
            var way = AlongTo(at, bed.position, out int dir);
            s.way = dir;
            s.guest.StepTo(bed, s.loungerSide, way, s.pace);
            return;
        }
        if (Random.value < (Weather.Raining ? homeInRain : .12f) && !s.guest.House && HomeOf(s.guest, null) is { } home)
        {
            s.goal = ResidentGoal.WalkHome;
            s.guest.GoHome(home, Hurry(s));
            return;
        }
        if (Random.value < .1f) s.way = -s.way;
        s.goal = ResidentGoal.Stroll;
        s.guest.Stroll(Along(at, s.way, Random.Range(3, 9)), Hurry(s));
    }

    void Continue(ResidentSlot s, float dt)
    {
        if (!s.customer || !s.guest || !s.guest.gameObject.activeSelf) { Leave(s); active.Remove(s); return; }
        if (Rained(s, dt)) return;
        switch (s.goal)
        {
            case ResidentGoal.Lounging:
                if ((s.timer -= dt) > 0) return;
                s.goal = ResidentGoal.GettingUp;
                s.guest.BeginGetUp(() => { Leave(s); if (active.Contains(s)) Next(s); });
                return;

            case ResidentGoal.LyingDown or ResidentGoal.GettingUp:
                return;

            case ResidentGoal.ToStand:
                if (s.guest.Busy) return;
                if (!s.guest.Arrived || !BeachClub.Instance) { Leave(s); Next(s); return; }
                s.goal = ResidentGoal.AtStand;
                s.timer = Random.Range(2.5f, 4);
                s.guest.StandAndLook(BeachClub.Instance.seller.Focus, s.timer + 1, false);
                s.guest.Talk(BeachClub.Instance.seller.Focus, 1.6f);
                return;

            case ResidentGoal.AtStand:
                if ((s.timer -= dt) > 0) return;
                s.paid = true;
                BeachClub.Instance.Pay();
                s.goal = ResidentGoal.WalkToLounger;
                s.guest.StepTo(s.lounger, s.loungerSide, System.Array.Empty<Vector3>(), s.pace);
                return;

            case ResidentGoal.WalkToLounger:
                if (s.guest.Busy) return;
                if (!s.guest.Arrived) { Leave(s); Next(s); return; }
                s.goal = ResidentGoal.LyingDown;
                s.guest.BeginLieDown(s.lounger, Random.Range(0, 3), s.loungerSide, () => { s.goal = ResidentGoal.Lounging; var how = s.rents && BeachClub.Instance ? BeachClub.Instance.stay : sunbathing; s.timer = Random.Range(how.x, how.y); });
                return;

            case ResidentGoal.Chat:
                Chatting(s, dt);
                return;

            case ResidentGoal.WalkHome:
                if (s.guest.Busy) return;
                if (s.guest.Home) { s.guest.Vanish(); active.Remove(s); nextOut = Time.time + (Weather.Raining ? Random.Range(14f, 40) : Random.Range(6f, 20)); }
                else Look(s);
                return;

            default:
                if (s.guest.Busy) return;
                if (s.goal == ResidentGoal.Stroll && Random.value < .6f) Look(s); else Next(s);
                return;
        }
    }

    static float Hurry(ResidentSlot s) => s.pace * (Weather.Raining ? 1.3f : 1);

    /// The first drops: off the lounger, and whatever else they had in mind can wait. True when that changed their mind.
    bool Rained(ResidentSlot s, float dt)
    {
        if (!Weather.Raining) { s.wet = false; return false; }
        if (!s.wet) { s.wet = true; s.react = Random.Range(.5f, s.goal == ResidentGoal.Lounging ? 5 : 9); }
        if (s.react <= 0 || (s.react -= dt) > 0) return false;
        switch (s.goal)
        {
            case ResidentGoal.Lounging: case ResidentGoal.Chat: s.timer = 0; return false;
            case ResidentGoal.LyingDown: case ResidentGoal.GettingUp: s.react = 1; return false;
            case ResidentGoal.WalkHome: return false;
        }
        Leave(s);
        Next(s);
        return true;
    }

    /// Somebody talks to them: whoever has time stops and turns round. Who is lying, chatting or paying only looks.
    public void Stop(CustomerController c, Vector3 to, float seconds, bool hips)
    {
        foreach (var s in active)
        {
            if (s.customer != c) continue;
            if (s.goal is not (ResidentGoal.Stroll or ResidentGoal.Look) || s.guest.House) return;
            s.goal = ResidentGoal.Look;
            s.guest.StandAndLook(to, seconds, hips);
            return;
        }
    }

    void Look(ResidentSlot s)
    {
        s.goal = ResidentGoal.Look;
        Vector3 at = s.guest.WorldPosition;
        SeaSurface.Away(new Vector2(at.x, at.z), out var sea);
        Vector3 ahead = Quaternion.Euler(0, Random.Range(-25f, 25), 0) * new Vector3(sea.x, 0, sea.y);
        s.guest.StandAndLook(at + ahead * 15 + Vector3.up, Random.Range(3f, 8), Random.value < .4f);
    }

    // ------------------------------------------------------------------ meeting somebody
    void Meet()
    {
        for (int i = 0; i < active.Count; i++)
            for (int j = i + 1; j < active.Count; j++)
            {
                ResidentSlot a = active[i], b = active[j];
                if (a.goal != ResidentGoal.Stroll || b.goal != ResidentGoal.Stroll || a.guest.House || b.guest.House || a.nextChat > Time.time || b.nextChat > Time.time) continue;
                Vector3 d = b.guest.WorldPosition - a.guest.WorldPosition;
                if (d.magnitude > 3.2f || d.magnitude < 1.1f || Vector3.Dot(a.guest.Velocity, d) < 0 && Vector3.Dot(b.guest.Velocity, -d) < 0) continue;
                a.nextChat = b.nextChat = Time.time + Random.Range(40, 90);
                if (Random.value > chatty) { a.guest.Hello(b.guest.EyePosition); b.guest.Hello(a.guest.EyePosition); continue; }
                float seconds = Random.Range(7f, 15);
                foreach (var (me, you) in new[] { (a, b), (b, a) })
                {
                    me.goal = ResidentGoal.Chat;
                    me.partner = you;
                    me.timer = seconds;
                    me.speaks = me == a;
                    me.missed = 0;
                    me.guest.StandAndLook(you.guest.EyePosition, seconds, false);
                }
            }
    }

    /// They take turns, and the other one nods or laughs.
    void Chatting(ResidentSlot s, float dt)
    {
        s.timer -= dt;
        var you = s.partner;
        if (s.timer <= 0 || you == null || you.partner != s || !active.Contains(you))
        {
            s.partner = null;
            if (you != null && you.partner == s && you.goal == ResidentGoal.Chat) you.timer = Mathf.Min(you.timer, .3f);
            Next(s);
            return;
        }
        if (!s.speaks || s.guest.Talking || s.missed-- > 0) return;
        if (Random.value < .55f) { s.speaks = false; you.speaks = true; you.missed = 2; s.guest.LookAt(you.guest.EyePosition, 4); if (Random.value < .4f) s.guest.Laugh(1.2f); else s.guest.Nod(); return; }
        float words = Random.Range(1.2f, 2.6f);
        s.guest.Talk(you.guest.EyePosition, words);
        you.guest.Listen(s.guest.EyePosition, words + .5f);
    }

    // ------------------------------------------------------------------ Promotion & House Door Spawns
    public bool TryPromoteResident(out CustomerController promoted)
    {
        promoted = null;
        if (active.Count == 0 || !room) return false;

        Vector3 restPos = room.Restaurant ? room.Restaurant.inside.position : Vector3.zero;
        ResidentSlot bestSlot = null;
        float bestScore = float.MaxValue;

        for (int i = 0; i < active.Count; i++)
        {
            var s = active[i];
            if (!s.customer || !s.guest || !s.guest.gameObject.activeSelf) continue;
            if (s.rents || s.guest.House || s.goal is ResidentGoal.LyingDown or ResidentGoal.GettingUp or ResidentGoal.Chat) continue;
            float dist = Vector3.Distance(s.guest.WorldPosition, restPos);
            if (dist > 36f) continue;
            float score = dist + (s.goal == ResidentGoal.Lounging ? 12f : 0f);
            if (score < bestScore) { bestScore = score; bestSlot = s; }
        }

        if (bestSlot == null) return false;

        Leave(bestSlot);
        active.Remove(bestSlot);

        bestSlot.guest.ResumeForRestaurant();
        bestSlot.customer.enabled = true;
        promoted = bestSlot.customer;
        return true;
    }

    public bool HasHouses
    {
        get { foreach (var d in HouseDoor.All) if (d.Reachable && !d.OnCove) return true; return false; }
    }

    /// A house somebody can come out of now: nobody is in its door, and the player doesn't stand in front of it.
    /// For a friend it is the one the other came out of, or the nearest.
    public bool PickHouse(Guest friend, out HouseDoor door)
    {
        door = null;
        if (friend && friend.CameFrom && (friend.CameFrom.Spot - friend.WorldPosition).magnitude < 14) { door = friend.CameFrom; return door.Free; }
        Vector3 to = friend ? friend.WorldPosition : room.Restaurant ? room.Restaurant.inside.position : Vector3.zero;
        float best = float.MaxValue;
        foreach (var d in HouseDoor.All)
        {
            if (d.OnCove || !d.Free || room.PlayerDistance(d.Spot) < 1.6f) continue;
            float far = (d.Spot - to).magnitude, score = friend ? far : Random.Range(0, 10f) + (far < 48 ? 0 : far);
            if (score < best) { best = score; door = d; }
        }
        return door;
    }

    /// Where somebody goes home to: with their friend, or back to the house they came from, or one that is not too far.
    public HouseDoor HomeOf(Guest g, Guest friend)
    {
        if (friend && friend.HomeTo && friend.HomeTo.isActiveAndEnabled) return friend.HomeTo;
        Vector3 at = g.WorldPosition;
        if (g.CameFrom && g.CameFrom.isActiveAndEnabled && (g.CameFrom.Spot - at).magnitude < 40) return g.CameFrom;
        HouseDoor best = null;
        float least = float.MaxValue;
        foreach (var d in HouseDoor.All)
        {
            if (!d.Reachable || d.OnCove) continue;
            float far = (d.Spot - at).magnitude * Random.Range(.7f, 1.4f);
            if (far < least) { least = far; best = d; }
        }
        return best;
    }

    // ------------------------------------------------------------------ the save file
    /// One of those out on the island, as the save file keeps them.
    [System.Serializable]
    public class Out
    {
        public string who;
        public Vector3 at, lounger;
        public float yaw, timer;
        public int side;
        public bool lying, rents;
    }

    public List<Out> Save()
    {
        var list = new List<Out>();
        foreach (var s in active)
        {
            if (!s.guest || !s.guest.gameObject.activeSelf || s.goal == ResidentGoal.WalkHome) continue;
            bool lying = s.lounger && (s.goal is ResidentGoal.Lounging or ResidentGoal.LyingDown or ResidentGoal.GettingUp) && (!s.rents || s.paid);
            list.Add(new Out
            {
                who = s.guest.name, at = s.guest.Outdoors, yaw = s.guest.transform.eulerAngles.y, lying = lying, side = s.loungerSide,
                lounger = lying ? s.lounger.position : Vector3.zero, rents = lying && s.rents, timer = s.goal == ResidentGoal.Lounging ? Mathf.Max(0, s.timer) : 40,
            });
        }
        return list;
    }

    /// The same people where they were: on the same loungers, or walking on from the same spot.
    public void Restore(List<Out> list)
    {
        foreach (var s in active) { Leave(s); if (s.guest) { s.guest.Halt(); s.guest.Vanish(); } }
        active.Clear();
        var club = BeachClub.Instance;
        var beds = new List<Transform>(loungers);
        beds.AddRange(takenLoungers);
        if (club) beds.AddRange(club.loungers);
        foreach (var o in list)
        {
            Guest g = null;
            foreach (var x in room.Guests) if (x.name == o.who && !x.gameObject.activeSelf) { g = x; break; }
            var c = g ? g.GetComponent<CustomerController>() : null;
            if (!c || IsBorrowed(c) || !room.Waiting(c)) continue;
            StreetTalk.On(c);
            var s = new ResidentSlot { customer = c, guest = g, way = Random.value < .5f ? 1 : -1, pace = Random.Range(.74f, .96f), nextChat = Time.time + Random.Range(10, 40) };
            c.enabled = false;
            active.Add(s);
            Transform bed = null;
            if (o.lying) foreach (var t in beds) if (t && (t.position - o.lounger).sqrMagnitude < .04f) { bed = t; break; }
            if (bed && !takenLoungers.Contains(bed) && !(club && club.Taken(bed)))
            {
                if (o.rents && club) { club.Occupy(bed); s.lounger = bed; s.rents = s.paid = true; }
                else Take(s, bed);
                s.loungerSide = o.side != 0 ? o.side : 1;
                s.guest.StartLoungingImmediate(bed, Random.Range(0, 3), s.loungerSide);
                s.goal = ResidentGoal.Lounging;
                s.timer = o.timer;
                continue;
            }
            s.guest.Appear(o.at, o.at + Quaternion.Euler(0, o.yaw, 0) * Vector3.forward);
            Next(s);
        }
        nextOut = Time.time + 5;
    }

    public void ReleaseResident(CustomerController c)
    {
        for (int i = active.Count - 1; i >= 0; i--)
        {
            if (active[i].customer != c) continue;
            Leave(active[i]);
            active[i].guest.ResumeForRestaurant();
            active.RemoveAt(i);
            break;
        }
        if (c) c.enabled = true;
    }
}
