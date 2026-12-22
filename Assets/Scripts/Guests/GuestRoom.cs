using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

/// Keeps track of all guests: who is waiting to come, who is here, how they get past each other and who
/// talks to whom. When they come is decided by RestaurantManager, what each of them does by CustomerController.
[DefaultExecutionOrder(30)]
public class GuestRoom : MonoBehaviour
{
    [Tooltip("The walkable floor, made together with the map.")]
    public NavMeshData floor;
    public Vector3[] roadEnds;
    [Tooltip("What people open when it rains.")]
    public Brolly brolly;
    public CustomerController.Habits habits = new CustomerController.Habits();

    public IReadOnlyList<Guest> Guests => all;
    public IReadOnlyList<CustomerController> Customers => here;
    /// Without those who are on the street again, on their way home.
    public int ActiveCount => here.Count(c => !c.Homeward);
    public int StandingWithoutSeat => here.Count(c => !c.HasSeat && c.State != CustomerState.LeavingRestaurant);
    public RestaurantManager Restaurant { get; private set; }
    public Vector3 PlayerEye => player ? player.transform.position + Vector3.up * 1.5f : transform.position;

    /// The eyes of whoever is nearest, the player here or a friend.
    public Vector3 EyeNear(Vector3 at)
    {
        Vector3 best = PlayerEye;
        foreach (var other in RemotePlayer.All) if ((other.Eye - at).sqrMagnitude < (best - at).sqrMagnitude) best = other.Eye;
        return best;
    }

    /// Where the waiter who looks after the guests is: the AI one, or else the player.
    public Vector3 WaiterEye
    {
        get
        {
            var ai = StaffManager.Instance ? StaffManager.Instance.waiter : null;
            return ai && ai.isActiveAndEnabled && ai.OnDuty ? ai.Body.EyePosition : PlayerEye;
        }
    }

    /// Somebody who works among the guests; they walk round them like round each other.
    public void Hire(Guest g) { if (!moving.Contains(g)) moving.Add(g); }

    readonly List<Guest> all = new List<Guest>();
    /// The guests, and whoever works among them.
    readonly List<Guest> moving = new List<Guest>();
    public IReadOnlyList<Guest> Everyone => moving;
    readonly List<CustomerController> here = new List<CustomerController>(), outside = new List<CustomerController>();
    readonly Dictionary<Transform, float> nextTalk = new Dictionary<Transform, float>();
    readonly Dictionary<Transform, Guest> lastSpeaker = new Dictionary<Transform, Guest>();
    NavMeshDataInstance loaded;
    WaiterMotor player;
    ServingTray tray;
    Camera view;
    float greet = 4;

    void OnEnable() { if (floor) loaded = NavMesh.AddNavMeshData(floor); }
    void OnDisable() => loaded.Remove();

    void Awake()
    {
        Restaurant = FindAnyObjectByType<RestaurantManager>();
        player = FindAnyObjectByType<WaiterMotor>();
        tray = FindAnyObjectByType<ServingTray>();
        foreach (var g in GetComponentsInChildren<Guest>(true))
        {
            var c = g.GetComponent<CustomerController>();
            all.Add(g);
            moving.Add(g);
            g.Join(this);
            c.Join(this);
            g.gameObject.SetActive(false);
            outside.Insert(Random.Range(0, outside.Count + 1), c);
        }
    }

    // ------------------------------------------------------------------ coming and going
    /// Sends the next guest down the road. Returns false when nobody can appear without being noticed.
    public int OutsidePoolCount => outside.Count;

    /// Lets IslandLife borrow an idle resident from 'outside' without affecting restaurant counts.
    public CustomerController BorrowIdleResident(System.Func<CustomerController, bool> isBorrowed)
    {
        for (int i = 0; i < outside.Count; i++)
            if (!isBorrowed(outside[i])) return outside[i];
        return null;
    }

    /// Rather somebody who is not out on the island, and nobody who has just paid for a lounger.
    CustomerController NextOutside(IslandLife island)
    {
        if (!island) return outside[0];
        foreach (var c in outside) if (!island.IsBorrowed(c)) return c;
        foreach (var c in outside) if (!island.Rents(c)) return c;
        return outside[0];
    }

    public bool Spawn(bool invited, CustomerController friend = null)
    {
        if (outside.Count == 0) return false;

        // Living island: promote a nearby strolling/lounging resident (~55%) or spawn at an off-camera house door (~45%)
        var island = IslandLife.Instance;
        if (!friend && island)
        {
            if (Random.value < 0.55f && island.TryPromoteResident(out var promoted) && outside.Remove(promoted))
            {
                here.Add(promoted);
                promoted.Spawn(promoted.Body.WorldPosition, invited, keepPose: true);
                Newest = promoted;
                return true;
            }
        }
        if (island && island.HasHouses)
        {
            var next = NextOutside(island);
            if (island.IsBorrowed(next))
            {
                // everybody is out already, so this one comes from wherever they are
                if (friend) return false;
                outside.Remove(next);
                island.ReleaseResident(next);
                here.Add(next);
                next.Spawn(next.Body.WorldPosition, invited, keepPose: true);
                Newest = next;
                return true;
            }
            // a friend comes out of the same house, or else out of the nearest one
            if (!island.PickHouse(friend ? friend.Body : null, out var door)) return false;
            outside.Remove(next);
            here.Add(next);
            next.enabled = true;
            next.Spawn(door.Inside, invited, house: door);
            if (friend) next.ComeWith(friend);
            Newest = next;
            return true;
        }
        var ends = roadEnds.Where(p => !Sees(p) && all.All(g => !g.isActiveAndEnabled || (g.transform.position - p).magnitude > 1.5f)).ToList();
        if (friend)
        {
            // a few steps behind, on the same road
            var same = roadEnds.OrderBy(p => (p - friend.transform.position).sqrMagnitude).First();
            if (!ends.Contains(same)) return false;
            ends.RemoveAll(p => p != same);
        }
        if (ends.Count == 0)
        {
            if (!invited) return false;
            ends.Add(roadEnds.OrderByDescending(PlayerDistance).First());
        }
        var c = NextOutside(island);
        outside.Remove(c);
        if (island) island.ReleaseResident(c);
        here.Add(c);
        c.Spawn(ends[Random.Range(0, ends.Count)], invited);
        if (friend) c.ComeWith(friend);
        Newest = c;
        return true;
    }

    /// Who came last.
    public CustomerController Newest { get; private set; }

    /// One of those outside, for a game that is being loaded: they are in the restaurant again.
    public bool Bring(CustomerController c)
    {
        if (!outside.Remove(c)) return false;
        if (IslandLife.Instance) IslandLife.Instance.ReleaseResident(c);
        here.Add(c);
        return true;
    }

    public bool Waiting(CustomerController c) => outside.Contains(c);

    public void Returned(CustomerController c)
    {
        here.Remove(c);
        outside.Add(c);
    }

    public void Clear() { foreach (var c in here.ToArray()) c.Remove(); }

    /// The end of the road to walk to, now and then the farther one.
    public Vector3 Exit(Vector3 from) => roadEnds.OrderBy(p => (p - from).magnitude * Random.Range(.5f, 1.5f)).First();

    // ------------------------------------------------------------------ a player in a narrow place
    readonly HashSet<Object> goingRound = new HashSet<Object>();
    NavMeshObstacle hole;

    /// While somebody asks for it, the spot where the player stands is no floor, so that paths lead round it.
    public void GoRound(Object who, bool on)
    {
        if (on) goingRound.Add(who); else if (!goingRound.Remove(who)) return;
        if (!hole)
        {
            if (!on) return;
            hole = new GameObject("Player Is Here").AddComponent<NavMeshObstacle>();
            hole.shape = NavMeshObstacleShape.Capsule;
            hole.radius = .25f;
            hole.height = 2;
            hole.carving = true;
            hole.carveOnlyStationary = false;
        }
        if (on && player) hole.transform.position = PlayerSpace;
        hole.gameObject.SetActive(goingRound.Count > 0);
    }

    // ------------------------------------------------------------------ questions guests ask
    public float PlayerDistance(Vector3 p)
    {
        if (!player) return 99;
        Vector3 d = player.transform.position - p;
        float near = new Vector2(d.x, d.z).magnitude;
        foreach (var other in RemotePlayer.All)
        {
            d = other.transform.position - p;
            near = Mathf.Min(near, new Vector2(d.x, d.z).magnitude);
        }
        return near;
    }

    /// Is the waiter's tray standing in the way here?
    public bool TrayOn(Vector3 spot, float radius)
    {
        if (!tray || tray.IsCarried) return false;
        Vector3 d = tray.transform.position - spot;
        return Mathf.Abs(d.y) < .2f && new Vector2(d.x, d.z).magnitude < tray.radius + radius;
    }

    /// The middle of the waiter together with the tray in front.
    Vector3 PlayerSpace => player.transform.position + player.YawRotation * Vector3.forward * .28f;

    /// Could the player notice somebody appearing or vanishing here?
    public bool Sees(Vector3 p)
    {
        if (!view) view = Camera.main;
        if (!view) return false;
        Vector3 v = view.WorldToViewportPoint(p + Vector3.up);
        bool inFrame = v.z > 0 && v.x > -.1f && v.x < 1.1f;
        return PlayerDistance(p) < 5 || inFrame && !Physics.Linecast(view.transform.position, p + Vector3.up * 1.3f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
    }

    /// From the middle of a tray to the middle of whoever passes it.
    const float TrayRoom = .66f;

    /// How far one can walk that way before running into somebody. 'squeeze', 0 - 1, makes the other guests thinner.
    public float Clearance(Guest me, Vector3 from, Vector3 direction, float most, float squeeze)
    {
        float free = most;
        void Circle(Vector3 centre, float radius)
        {
            Vector3 d = centre - from;
            d.y = 0;
            float along = Vector3.Dot(d, direction), off2 = d.sqrMagnitude - along * along;
            if (along <= 0 || off2 >= radius * radius) return;
            if (d.magnitude < radius && along < d.magnitude * .5f) return;      // already close: anywhere but towards them is fine
            free = Mathf.Min(free, Mathf.Max(0, along - Mathf.Sqrt(radius * radius - off2)));
        }
        if (player) Circle(PlayerSpace, me.Nimble ? .62f : .88f);
        foreach (var other in RemotePlayer.All) Circle(other.transform.position, me.Nimble ? .62f : .88f);
        foreach (var g in moving)
        {
            if (g == me || !g.isActiveAndEnabled || g.Current == Guest.State.Seated) continue;
            // meet a walker where they will be in a moment
            Circle(g.transform.position + g.Velocity * .35f, (g.Current == Guest.State.Settling ? .72f : .68f) * (1 - squeeze * .92f));
            if (g.TrayOut is Vector3 t) Circle(t + g.Velocity * .35f, TrayRoom * (1 - squeeze * .92f));
            if (me.TrayOut is Vector3 mine) Circle(g.transform.position + g.Velocity * .35f - (mine - from), TrayRoom * (1 - squeeze * .92f));
        }
        return free;
    }

    /// Takes away whatever part of a movement would press a guest against the waiter or another guest.
    public Vector3 KeepApart(Guest me, Vector3 from, Vector3 velocity, float squeeze)
    {
        void Wall(Vector3 centre, float radius)
        {
            Vector3 d = centre - from;
            d.y = 0;
            float into = Vector3.Dot(velocity, d.normalized);
            if (into > 0 && d.magnitude < radius + .12f) velocity -= d.normalized * (into * Mathf.InverseLerp(radius + .12f, radius, d.magnitude));
        }
        if (player) Wall(PlayerSpace, me.Nimble ? .56f : .8f);
        foreach (var other in RemotePlayer.All) Wall(other.transform.position, me.Nimble ? .56f : .8f);
        if (squeeze < .95f)
            foreach (var g in moving)
                if (g != me && g.isActiveAndEnabled && g.Current != Guest.State.Seated) 
                {
                    Wall(g.transform.position, .58f * (1 - squeeze));
                    if (g.TrayOut is Vector3 t) Wall(t, .6f * (1 - squeeze));
                    if (me.TrayOut is Vector3 mine) Wall(g.transform.position - (mine - from), .6f * (1 - squeeze));
                }
        return velocity;
    }

    // ------------------------------------------------------------------ small talk
    void Update()
    {
        foreach (var t in Restaurant.seating.Tables)
        {
            int n = 0;
            foreach (var s in t) if (s.Taken && s.Taken.Current == Guest.State.Seated) n++;
            if (n > 1) Converse(t.Key, t);
        }
        greet -= Time.deltaTime;
        if (greet <= 0 && player) greet = Greet() ? Random.Range(5f, 10f) : .5f;
    }

    /// One talks, the others look and nod, sometimes they all laugh.
    void Converse(Transform table, IEnumerable<Seat> seats)
    {
        if (nextTalk.TryGetValue(table, out float at) && Time.time < at) return;
        nextTalk[table] = Time.time + Random.Range(2f, 4f);
        var free = here.Where(c => c.Chatty && seats.Contains(c.Body.Seat)).Select(c => c.Body).ToList();
        if (free.Count < 2 || Random.value < .22f) return;    // a moment of silence
        if (Random.value < .16f)
        {
            foreach (var g in free) { g.Laugh(Random.Range(1.1f, 1.9f)); g.LookAt(free[(free.IndexOf(g) + 1) % free.Count].EyePosition, 2); }
            return;
        }
        lastSpeaker.TryGetValue(table, out var last);
        var speaker = free.Where(g => g != last).OrderBy(_ => Random.value).First();
        lastSpeaker[table] = speaker;
        float seconds = Random.Range(2.5f, 6f);
        nextTalk[table] = Time.time + seconds + Random.Range(.2f, 1.2f);
        speaker.Talk(free.First(g => g != speaker).EyePosition, seconds);
        foreach (var g in free) if (g != speaker) g.Listen(speaker.EyePosition, seconds + .4f);
    }

    /// Whoever the waiter walks past looks up.
    bool Greet()
    {
        foreach (var c in here)
        {
            Vector3 to = player.transform.position - c.transform.position;
            if (!c.Chatty || c.Body.Talking || PlayerDistance(c.transform.position) > 2.6f || Vector3.Dot(to.normalized, c.transform.forward) < -.2f) continue;
            c.Body.LookAt(PlayerEye, 2.5f);
            return true;
        }
        return false;
    }
}
