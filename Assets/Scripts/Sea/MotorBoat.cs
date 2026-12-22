using UnityEngine;

/// The wooden motor boat. Bought where it lies, at the jetty near the Beach Market, and driven standing at its wheel.
/// - W/S for more and less speed, A/D to steer, Shift for full speed, mouse to look around.
/// - There is no way out of it on the water. Near a jetty E docks: it comes alongside by itself and puts the driver on the planks.
/// - F stops the engine and starts fishing where the water is deep enough; see Fishing.
/// It glides on the waves of SeaSurface, keeps off the sand and the jetties, and moves in physics steps like the waiter does.
/// Runs before PlayerInteractor and the tray: while riding, E is ours.
[DefaultExecutionOrder(-46)]
public class MotorBoat : Interactable, IRide, IKept
{
    public float price = 2500;

    [Header("Driving")]
    public float topSpeed = 6.5f;
    public float fullSpeed = 9.5f;
    public float reverseSpeed = 2.2f;
    public float acceleration = 2.6f;
    public float drag = .45f;
    [Tooltip("How fast it stops sliding sideways.")]
    public float grip = 1.9f;
    public float turnRate = 62;
    [Tooltip("How much the waves push it about when it rains.")]
    public float shove = .55f;
    public float lookAround = 130;
    [Tooltip("Metres from the nearest beach; further out there is nothing to see.")]
    public float farthest = 43;

    [Header("Parts")]
    public Transform visual;
    public Transform wheel, engine, leftGrip, rightGrip;
    public GameObject sign;
    public BoatCargo cargo;
    public Fishing fishing;
    public ParticleSystem wake;
    public AudioClip sound;

    const float Floor = .145f, Stand = -.93f, Shallow = 2.6f, DockFrom = 10;
    // the hull as three circles: how far ahead, how wide
    static readonly Vector2[] hull = { new Vector2(1.75f, .5f), new Vector2(.5f, .85f), new Vector2(-1.2f, .9f) };

    public bool Owned { get; private set; }
    public bool Riding { get; private set; }
    /// Somebody steers it, here or in another game.
    public bool Taken => Riding || keeper >= 0;
    /// A friend steers it.
    public bool Distant => keeper >= 0 && !Riding;
    public bool AtJetty => FishIsland.Instance.NearestJetty(position).Distance(position) < 2.6f;
    int keeper = -1;
    /// Along its own direction, m/s.
    public float Speed { get; private set; }

    Vector2 position, velocity;
    /// Of the water under it, uphill.
    Vector2 slope;
    float heading, turning, height, pitch, roll;
    float throttle, steer, steerShown, shownHeading, warned = -99, bumped = -99;
    bool full, settled, near;
    Jetty berth;
    float berthYaw, dockTime;
    Vector3 from, to;
    Quaternion fromTurn, toTurn;
    int shownSpeed = -1;
    Jetty shownBerth;
    bool shownFish;
    string fishWords;
    AudioSource motor;
    RideHud hud;
    readonly ParticleSystem.Particle[] flakes = new ParticleSystem.Particle[400];

    WaiterMotor rider;
    WaiterInput input;
    PlayerInteractor hands;
    Rigidbody body;
    Collider[] solid;

    void Start()
    {
        motor = GameAudio.Loop(gameObject, sound);
        motor.maxDistance = 30;
        LieAt(FishIsland.Instance.home.Mooring, FishIsland.Instance.home.MooringYaw);
    }

    public void MoorAt(Jetty jetty)
    {
        if (Taken || Coop.IsGuest) return;       // the host says where it lies
        LieAt(jetty.Mooring, jetty.MooringYaw);
        visual.SetPositionAndRotation(to, toTurn);
        CoopCast.Moved(this);
    }

    void LieAt(Vector2 at, float yaw)
    {
        position = at;
        heading = yaw;
        velocity = Vector2.zero;
        turning = 0;
        settled = false;
        Float(1);
        from = to;
        fromTurn = toTurn;
    }

    // ------------------------------------------------------------------ playing together: whoever steers it moves it for everybody
    public Transform Frame => visual;
    public bool InHand => false;
    public void Tell(System.IO.BinaryWriter w) { w.Write(steer); w.Write(Speed); fishing.Tell(w); }
    public void Told(System.IO.BinaryReader r) { steer = r.ReadSingle(); Speed = r.ReadSingle(); fishing.Told(r); }

    public void Follow(Vector3 at, Quaternion turn)
    {
        position = new Vector2(at.x, at.z);
        heading = turn.eulerAngles.y;
        (from, fromTurn) = (to, toTurn) = (at, turn);
        transform.SetPositionAndRotation(at, turn);
        visual.SetPositionAndRotation(at, turn);
    }

    public void Kept(int who, Vector3 at, Quaternion turn)
    {
        keeper = who;
        if (who == Coop.Instance.Me)
        {
            if (!Riding && RemotePlayer.Local(out var me)) Board(me.body.motor.GetComponent<PlayerInteractor>());
            return;
        }
        if (Riding) { GetOff(rider ? rider.transform.position : default); keeper = who; }
        fishing.Told(null);
        if (who >= 0) return;
        Speed = steer = throttle = 0;
        LieAt(new Vector2(at.x, at.z), turn.eulerAngles.y);
    }

    bool MayComeAlong(PlayerInteractor p) => Coop.Active && Owned && Mathf.Abs(Speed) < 1 && AtJetty && !p.Both;

    // ------------------------------------------------------------------ getting in
    public override bool ClickToo => true;

    string Problem(PlayerInteractor p)
    {
        if (p.Holds<ShoppingBasket>()) return "Pay for your shopping first";
        if (!Owned && RestaurantEconomy.Instance.Balance + .001f < price) return $"Boat {RestaurantEconomy.Text(price)}, you only have {RestaurantEconomy.Text(RestaurantEconomy.Instance.Balance)}";
        var both = p.Both;
        if (!Owned || !both) return null;
        return cargo.CanLoad(both) ? null : both.GetComponent<SupplyBox>() ? "The boat is full, take a box out first" : "Put that down first";
    }

    public override string Prompt(PlayerInteractor p) => Taken ? (MayComeAlong(p) ? "Come Along" : null) : Problem(p) ?? (Owned ? p.Both ? "Load and Board Boat" : "Board Boat" : $"Buy Boat {RestaurantEconomy.Text(price)}");
    public override bool Usable(PlayerInteractor p) => Taken ? MayComeAlong(p) : Problem(p) == null;

    public override void Interact(PlayerInteractor p)
    {
        if (!Usable(p)) return;
        if (Taken) { if (p.IsRemote) CoopCast.Invite(p.Remote); else BoatGuest.Of(this).Join(p); return; }
        if (!Owned)
        {
            RestaurantEconomy.Instance.Add(-price);
            Own();
            GameAudio.Play(Sfx.Cash, Focus);
            GameUI.Say("The boat is yours! Fish is sold on the little island");
            return;
        }
        if (p.Both is { } box && box) cargo.Load(p, box);
        if (p.IsRemote) CoopCast.Lend(this, p.Remote); else Board(p);
    }

    public void Own()
    {
        Owned = true;
        sign.SetActive(false);
    }

    void Board(PlayerInteractor p)
    {
        hands = p;
        rider = p.GetComponent<WaiterMotor>();
        input = p.GetComponent<WaiterInput>();
        body = p.GetComponent<Rigidbody>();
        rider.enabled = hands.enabled = false;
        body.linearVelocity = body.angularVelocity = Vector3.zero;
        body.isKinematic = true;
        solid = System.Array.FindAll(p.GetComponents<Collider>(), c => c.enabled);
        foreach (var c in solid) c.enabled = false;

        Riding = true;
        CoopCast.Take(this);
        throttle = steer = 0;
        berth = null;
        shownHeading = heading;
        rider.Ride = this;
        TrayMat.SendBack(hands.tray);      // both hands on the wheel
        rider.Carry(Deck, Vector3.zero, Time.fixedDeltaTime);
        body.position = rider.transform.position = Deck;
        rider.SetView(heading, Mathf.Clamp(rider.Pitch, -20, 20));
        GameAudio.Play(Sfx.Snap, transform.position);
        hud ??= new RideHud("BoatHud");
        shownSpeed = -1;
    }

    Vector3 Deck => to + toTurn * new Vector3(0, Floor, Stand);

    /// Comes alongside by itself, slower and slower, and lies down at the jetty whichever way round is nearer.
    void Dock(float dt)
    {
        Vector2 way = berth.WayIn(position, out bool last) - position;
        float left = way.magnitude, want = last ? Mathf.Min(5, .35f + left * .95f) : 5;
        velocity = Vector2.MoveTowards(velocity, way / Mathf.Max(left, .001f) * want, 5.5f * dt);
        if (last && left < velocity.magnitude * dt) { position = berth.Mooring; velocity = Vector2.zero; left = 0; }
        position += velocity * dt;
        if (last && left < 4) { if (Mathf.Abs(Mathf.DeltaAngle(heading, berthYaw)) > 100) berthYaw += 180; }
        else berthYaw = berth.MooringYaw;
        float off = Mathf.DeltaAngle(heading, last && left < 4 ? berthYaw : Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg);
        turning = Mathf.Lerp(turning, Mathf.Clamp(off * 2.2f, -75, 75), 1 - Mathf.Exp(-6 * dt));
        heading += turning * dt;
        if (left > .05f) KeepOff();
        dockTime += dt;
        if ((left > .12f || Mathf.Abs(off) > 2.5f) && dockTime < 14) return;
        var jetty = berth;
        position = jetty.Mooring;
        heading = berthYaw;
        Float(1);
        visual.SetPositionAndRotation(to, toTurn);
        bool home = jetty == FishIsland.Instance.home;
        GetOff(jetty.Step(position), home);
        if (home && !Coop.IsGuest && FishGrill.Instance) FishGrill.Instance.PackCatch(hands);
        GameAudio.Play(Sfx.Place, transform.position);
    }

    void GetOff(Vector3 spot, bool home = false)
    {
        CoopCast.Drop(this, home);
        keeper = -1;
        Riding = false;
        fishing.Stop();
        berth = null;
        Speed = throttle = steer = 0;
        velocity = Vector2.zero;
        turning = 0;
        foreach (var c in solid) if (c) c.enabled = true;
        if (body) body.isKinematic = false;
        if (rider)
        {
            rider.Ride = null;
            rider.Teleport(spot);
            rider.enabled = true;
        }
        if (hands) hands.enabled = true;
        GameAudio.Play(Sfx.Click, transform.position);
        hud?.Show(false);
    }

    void OnDestroy()
    {
        if (Riding) GetOff(rider ? rider.transform.position : default);
        hud?.Destroy();
    }

    // ------------------------------------------------------------------ on the water
    void FixedUpdate()
    {
        if (Distant) return;
        float dt = Time.fixedDeltaTime;
        from = to;
        fromTurn = toTurn;
        Vector2 ahead = Ahead(heading), before = position;
        if (Riding && berth) Dock(dt);
        else if (Riding)
        {
            float most = throttle > 0 ? throttle * (full ? fullSpeed : topSpeed) : throttle * reverseSpeed;
            float along = Vector2.Dot(velocity, ahead);
            Vector2 side = velocity - ahead * along;
            if (Mathf.Abs(throttle) > .05f) along = Mathf.MoveTowards(along, most, acceleration * (along * throttle < 0 ? 1.7f : 1) * dt);
            else along *= Mathf.Exp(-(fishing.Busy ? 1.5f : drag) * dt);
            velocity = ahead * along + side * Mathf.Exp(-grip * dt);
            // a rudder needs water that flows past it, or the screw behind it
            float bite = Mathf.Clamp01(Mathf.Abs(along) / 2.5f + Mathf.Abs(throttle) * .35f) * (along < -.2f ? -.7f : 1);
            turning = Mathf.Lerp(turning, steer * turnRate * bite, 1 - Mathf.Exp(-2.6f * dt));
            heading += turning * dt;
            // a rough sea pushes it about: down the slope of every wave
            if (!fishing.Busy) velocity -= slope * (9.8f * shove * Mathf.Min(1, Weather.Swell) * dt);
            position += velocity * dt;
            KeepOff();
        }
        Speed = Vector2.Dot(velocity, Ahead(heading));
        Float(1 - Mathf.Exp(-9 * dt));

        if (!Riding || !rider) return;
        Vector2 moved = (position - before) / dt;
        rider.Carry(Deck, new Vector3(moved.x, 0, moved.y), dt);
    }

    static Vector2 Ahead(float yaw) => new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));

    /// Sand, jetties and the open sea push back; it slides along them.
    void KeepOff()
    {
        if (HotZones.Instance) foreach (var z in HotZones.Instance.All)
            foreach (var c in hull)
            {
                Vector2 off = position + Ahead(heading) * c.x - z.at;
                if (off.magnitude < c.y + .35f) Push(off.normalized, c.y + .35f - off.magnitude);
            }
        for (int round = 0; round < 2; round++)
            foreach (var c in hull)
            {
                Vector2 at = position + Ahead(heading) * c.x;
                float away = SeaSurface.Away(at, out var outward), need = Shallow + c.y - .5f;
                if (away < need) Push(outward, need - away);
                KeepOff(FishIsland.Instance.home, at, c.y);
                KeepOff(FishIsland.Instance.islet, at, c.y);
                if (FishIsland.Instance.cove) KeepOff(FishIsland.Instance.cove, at, c.y);
            }
        float far = SeaSurface.Away(position, out var further);
        if (far <= farthest) return;
        position -= further * (far - farthest);
        velocity -= further * Mathf.Max(0, Vector2.Dot(velocity, further));
        if (Time.time - warned < 8) return;
        warned = Time.time;
        GameUI.Say("Too far out, better turn round");
    }

    void KeepOff(Jetty jetty, Vector2 at, float wide)
    {
        Vector2 off = at - jetty.Nearest(at);
        float gap = off.magnitude - wide - Jetty.Half - .1f;
        if (gap < 0) Push(off.normalized, -gap);
    }

    void Push(Vector2 normal, float by)
    {
        position += normal * by;
        float into = -Vector2.Dot(velocity, normal);
        if (into <= 0) return;
        velocity += normal * into;
        if (into < 1.4f || Time.time - bumped < .6f) return;
        bumped = Time.time;
        GameAudio.Play(Sfx.Place, transform.position);
        rider.Bump(new Vector3(-normal.x, 0, -normal.y) * Mathf.Min(into, 4));
    }

    /// Lies on the water between bow and stern and from side to side, lifts its nose when it speeds up and leans into a turn.
    void Float(float follow)
    {
        Vector2 ahead = Ahead(heading), right = new Vector2(ahead.y, -ahead.x);
        float away = SeaSurface.Away(position, out _);
        float bow = SeaSurface.Height(position + ahead * 1.6f, away), stern = SeaSurface.Height(position - ahead * 1.6f, away);
        float east = SeaSurface.Height(position + right * .7f, away), west = SeaSurface.Height(position - right * .7f, away);
        slope = ahead * ((bow - stern) / 3.2f) + right * ((east - west) / 1.4f);
        if (!settled) { settled = true; follow = 1; }
        float fast = Mathf.Clamp01(Speed / fullSpeed);
        height = Mathf.Lerp(height, (bow + stern + east + west) / 4 + fast * .05f, follow);
        pitch = Mathf.Lerp(pitch, -Mathf.Atan2(bow - stern, 3.2f) * Mathf.Rad2Deg - fast * 3.2f - throttle * 1.2f, follow);
        roll = Mathf.Lerp(roll, Mathf.Atan2(east - west, 1.4f) * Mathf.Rad2Deg * .7f - turning / turnRate * fast * 11, follow);
        to = new Vector3(position.x, height, position.y);
        toTurn = Quaternion.Euler(pitch, heading, roll);
        transform.SetPositionAndRotation(to, toTurn);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, .05f), between = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
        if (!Distant) visual.SetPositionAndRotation(Vector3.Lerp(from, to, between), Quaternion.Slerp(fromTurn, toTurn, between));
        if (Riding) Drive(dt);

        steerShown = Mathf.Lerp(steerShown, steer, 1 - Mathf.Exp(-9 * dt));
        wheel.localRotation = Quaternion.Euler(18, 0, 0) * Quaternion.Euler(0, 0, -steerShown * 55);
        engine.localRotation = Quaternion.Euler(0, -steerShown * 24, 0);
        Hold(leftGrip, -1);
        Hold(rightGrip, 1);

        float work = Mathf.Abs(Speed) / fullSpeed;
        motor.volume = Mathf.MoveTowards(motor.volume, Taken && !fishing.Out ? GameSettings.Effects * Mathf.Lerp(.16f, .42f, work) : 0, dt);
        motor.pitch = Mathf.Lerp(motor.pitch, .85f + work * .8f + Mathf.Abs(throttle) * .15f, 1 - Mathf.Exp(-4 * dt));
        var foam = wake.emission;
        foam.rateOverTime = Taken && !fishing.Out ? Mathf.Clamp(Mathf.Abs(Speed) - .6f, 0, 9) * 18 : 0;
    }

    /// The foam lies on the water, also when a wave goes by under it.
    void LateUpdate()
    {
        int n = wake.GetParticles(flakes);
        if (n == 0) return;
        float away = SeaSurface.Away(position, out _);
        for (int i = 0; i < n; i++)
        {
            Vector3 p = flakes[i].position;
            p.y = SeaSurface.Height(new Vector2(p.x, p.z), away) + .035f;
            flakes[i].position = p;
        }
        wake.SetParticles(flakes, n);
    }

    /// The hands hold the rim where it is, but don't turn over with it.
    void Hold(Transform hand, int side) =>
        hand.SetPositionAndRotation(wheel.TransformPoint(side * .165f, .03f, 0), visual.rotation * Quaternion.Euler(-18, 0, 0));

    void Drive(float dt)
    {
        bool free = PlayControl.Walking;
        var jetty = FishIsland.Instance.NearestJetty(position);
        bool wasNear = near;
        near = jetty.Distance(position) < DockFrom;
        if (input.FishPressed && !berth && (free || fishing.Now == Fishing.Step.Baits)) fishing.Key(rider, input);
        if (free && input.TrayPressed && !berth && !fishing.Busy)
        {
            if (near) { berth = jetty; berthYaw = jetty.MooringYaw; dockTime = 0; GameAudio.Play(Sfx.Click, transform.position); }
            else { GameUI.Say("Drive to a jetty to dock and get off"); GameAudio.Play(Sfx.No); }
        }
        if (free) input.TrayPressed = input.JumpPressed = false;      // nobody jumps overboard
        bool drives = free && !berth && !fishing.Busy;
        throttle = drives ? input.Move.y : 0;
        steer = drives ? input.Move.x : 0;
        full = drives && input.Sprint;

        // the view turns with the boat, and the mouse looks around from there
        float yaw = visual.eulerAngles.y, turned = Mathf.DeltaAngle(shownHeading, yaw);
        shownHeading = yaw;
        bool looking = free && !input.Balance;
        float side = Mathf.DeltaAngle(yaw, rider.Yaw + turned + (looking ? input.Look.x : 0));
        rider.SetView(yaw + Mathf.Clamp(side, -lookAround, lookAround), Mathf.Clamp(rider.Pitch - (looking ? input.Look.y : 0), -75, 75));

        if (free || fishing.Now == Fishing.Step.Baits) fishing.Tick(dt);
        hud.Show(free);
        if (fishing.Busy)
        {
            shownSpeed = -1;
            if (fishWords != fishing.Words) hud.Write(fishWords = fishing.Words);
            return;
        }
        fishWords = null;
        bool can = fishing.CanHere;
        int kmh = Mathf.RoundToInt(Mathf.Abs(Speed) * 3.6f);
        if (kmh == shownSpeed && near == wasNear && berth == shownBerth && can == shownFish) return;
        shownSpeed = kmh;
        shownBerth = berth;
        shownFish = can;
        hud.Write(berth ? "Docking..." : $"WASD Drive  •  Shift Full Speed  •  {(near ? "<color=#FFD65C>E  Dock</color>" : can ? "<color=#FFD65C>F  Fish</color>" : "Dock at a Jetty to Get Off")}    |    {kmh} km/h");
    }

    // ------------------------------------------------------------------ how the rider stands
    public float Heading => fishing.Busy ? fishing.Yaw : shownHeading;
    public Transform Handle(float side) => fishing.Busy ? fishing.Hand(side) : side > 0 ? rightGrip : leftGrip;
    public float Crouch => .03f;
    public Pose Foot(float side)
    {
        var turn = Quaternion.Euler(0, fishing.Busy ? fishing.Yaw - visual.eulerAngles.y : 0, 0);
        return new Pose(visual.TransformPoint(new Vector3(0, Floor, Stand) + turn * new Vector3(side * .14f, 0, side > 0 ? -.05f : .04f)), visual.rotation * turn * Quaternion.Euler(0, side * 12, 0));
    }
}
