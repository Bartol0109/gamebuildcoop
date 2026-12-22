using System.Linq;
using UnityEngine;

/// Fishing from the boat. F stops the engine and asks for the bait; then the float flies out and one waits.
/// When it goes under, a click sets the hook, and holding the button reels in. While the fish pulls the line gets tight: let go before it snaps.
/// MotorBoat drives it. The rods and the box with the catch are in the boat.
public class Fishing : MonoBehaviour
{
    public enum Step { Off, Baits, Ready, Cast, Wait, Bite, Fight, Landed }

    public MotorBoat boat;
    [Tooltip("In their holders, in the order of the tackle shop, and how long each of them is.")]
    public Transform[] rods;
    public float[] lengths = { 1.9f, 2.05f, 2.2f };
    [Tooltip("How much each of them holds; 1 is enough for small fish.")]
    public float[] power = { 1, 1.35f, 1.8f };
    public Transform bobber;
    public LineRenderer line;
    public Transform[] boxPlaces;

    [Header("Rules")]
    [Tooltip("Metres from the beach. Nearer than that it is too shallow.")]
    public float deep = 8;
    [Tooltip("Seconds until something bites, for every bait.")]
    public Vector2 worms = new Vector2(4, 9), shrimp = new Vector2(7, 14), lures = new Vector2(12, 24);
    [Tooltip("In a hot zone it takes only this part of it.")]
    public float hotWait = .5f;
    [Tooltip("Seconds to set the hook.")]
    public float reaction = 1.7f;

    public Step Now { get; private set; }
    public bool Busy => Now != Step.Off;
    /// Somebody fishes from here, in whatever game.
    public bool Out => Busy || toldRod;
    /// Which way he holds the rod.
    public float Yaw { get; private set; }
    public float Progress { get; private set; }
    public float Tension { get; private set; }
    public bool Pulls { get; private set; }
    public FishSpecies OnHook { get; private set; }
    public HotZones.Zone Zone { get; private set; }
    public string BaitId { get; private set; }
    /// The keys, for the line at the bottom of the screen.
    public string Words { get; private set; } = "";

    static FishingGear Gear => FishingGear.Instance;
    FishingPanel panel;
    WaiterInput input;
    WaiterMotor rider;
    Transform rod, rightHand, leftHand, shown;
    Vector3 homeAt, target, start, at;
    Quaternion homeTurn;
    int rodIndex, shownRods = -1, shownFish = -1;
    float clock, pull, jerk, swing, dip;

    void Awake()
    {
        rightHand = new GameObject("Right Hand").transform;
        leftHand = new GameObject("Left Hand").transform;
        rightHand.SetParent(transform, false);
        leftHand.SetParent(transform, false);
        bobber.gameObject.SetActive(false);
        line.enabled = false;
        line.positionCount = 14;
    }

    Vector2 Here => new Vector2(boat.transform.position.x, boat.transform.position.z);
    bool Deep => SeaSurface.Away(Here, out _) >= deep && FishIsland.Instance.NearestJetty(Here).Distance(Here) > 4;
    static bool AnyBait => Gear.goods.Any(g => !g.rod && Gear.Bait(g.id) > 0);

    /// He has a rod and it is deep enough.
    public bool CanHere => Gear && Gear.BestRod && Deep;

    // ------------------------------------------------------------------ F
    public void Key(WaiterMotor who, WaiterInput keys)
    {
        (rider, input) = (who, keys);
        if (Busy) { if (Now != Step.Landed) Stop(); return; }
        string no = !Gear || !Gear.BestRod ? "You need a fishing rod. Bait & Tackle on the little island sells them"
            : !Deep ? "Too shallow here, fish further out"
            : !AnyBait ? "No bait left! Buy some at Bait & Tackle" : null;
        if (no != null) { GameUI.Say(no); GameAudio.Play(Sfx.No); return; }
        Yaw = rider.Yaw;
        rodIndex = System.Array.IndexOf(Gear.goods.Where(g => g.rod).ToArray(), Gear.BestRod);
        rod = rods[rodIndex];
        (homeAt, homeTurn) = (rod.localPosition, rod.localRotation);
        GameAudio.Play(Sfx.Click, transform.position);
        if (!panel) panel = FishingPanel.Create(this);
        AskBait();
    }

    void LookForZone() => Zone = HotZones.Instance ? HotZones.Instance.At(Here) : null;

    void AskBait()
    {
        LookForZone();
        Set(Step.Baits);
        PlayControl.Hold(this);
        panel.Baits(true);
    }

    /// From the cards, or the keys 1 to 3.
    public void Choose(string bait)
    {
        if (Now != Step.Baits) return;
        if (Gear.Bait(bait) <= 0) { GameAudio.Play(Sfx.No); return; }
        BaitId = bait;
        CloseBaits();
        Throw();
    }

    void CloseBaits()
    {
        panel.Baits(false);
        PlayControl.Release(this);
    }

    public void Stop()
    {
        if (!Busy) return;
        if (Now == Step.Baits) CloseBaits();
        Clear();
        rod.SetLocalPositionAndRotation(homeAt, homeTurn);
        rod = null;
        Zone = null;
        Set(Step.Off);
        GameAudio.Play(Sfx.Place, transform.position);
    }

    void Clear()
    {
        if (shown) Destroy(shown.gameObject);
        shown = null;
        OnHook = null;
        Pulls = false;
        Progress = Tension = jerk = dip = 0;
        bobber.gameObject.SetActive(false);
        line.enabled = false;
        panel.Fight(false);
        panel.Catch(null);
    }

    void OnDestroy()
    {
        PlayControl.Release(this);
        if (panel) Destroy(panel.gameObject);
    }

    void Set(Step s)
    {
        Now = s;
        clock = 0;
        string hot = Zone != null ? "<color=#FFD65C>HOT ZONE</color>  •  " : "";
        Words = s switch
        {
            Step.Ready => $"{hot}<color=#FFD65C>Click  Cast</color>  •  Q  Change Bait  •  F  Stop Fishing",
            Step.Cast or Step.Wait => $"{hot}Wait for a bite...  •  F  Stop Fishing",
            Step.Bite => "<color=#FFD65C>CLICK NOW!</color>",
            Step.Fight => "Hold Left Mouse  Reel In  •  Let go when it pulls",
            Step.Landed => "Got it!",
            _ => "",
        };
    }

    // ------------------------------------------------------------------ the float
    void Throw()
    {
        Clear();
        LookForZone();
        target = Feet + Quaternion.Euler(0, rider.Yaw, 0) * Vector3.forward * Random.Range(6.2f, 7.6f);
        Set(Step.Cast);
        GameAudio.Play(Sfx.Rope, transform.position);
    }

    float WaitTime()
    {
        Vector2 r = BaitId == "bait-worms" ? worms : BaitId == "bait-shrimp" ? shrimp : lures;
        return Random.Range(r.x, r.y) * (Zone != null ? hotWait : 1);
    }

    /// One of those that take this bait, each as often as its share says.
    public static FishSpecies Pick(string bait, bool hot)
    {
        var all = Gear.species.Where(s => s.bait == bait).ToArray();
        int roll = Random.Range(0, all.Sum(s => s.Share(hot)));
        foreach (var s in all) if ((roll -= s.Share(hot)) < 0) return s;
        return all[all.Length - 1];
    }

    Vector3 Feet => boat.visual.TransformPoint(0, .145f, -.93f);
    Vector3 Tip => rod.position + rod.up * lengths[rodIndex];
    static float Water(Vector3 p) { var q = new Vector2(p.x, p.z); return SeaSurface.Height(q, SeaSurface.Away(q, out _)); }

    /// Called by the boat every frame while somebody is on board.
    public void Tick(float dt)
    {
        if (!Busy) return;
        Yaw = Mathf.LerpAngle(Yaw, rider.Yaw, 1 - Mathf.Exp(-9 * dt));
        bool click = input.GrabPressed, swap = input.SwapPressed;
        input.GrabPressed = input.SwapPressed = false;
        clock += dt;
        switch (Now)
        {
            case Step.Baits: panel.Keys(); break;
            case Step.Ready:
                if (click) Throw(); else if (swap) AskBait();
                break;
            case Step.Cast: Fly(); break;
            case Step.Wait:
                if (clock < pull) break;
                OnHook = Pick(BaitId, Zone != null);
                Gear.UseBait(BaitId);
                Set(Step.Bite);
                HotZones.Splash(at + Vector3.up * .1f, 22);
                GameAudio.Play(Sfx.Bubble, at);
                GameAudio.Play(Sfx.Bell);
                break;
            case Step.Bite:
                if (click) Hook(); else if (clock > reaction) Lost("It got away with the bait!");
                break;
            case Step.Fight: Fight(dt); break;
            case Step.Landed: Land(); break;
        }
    }

    /// The rod goes back, then the float flies.
    void Fly()
    {
        const float back = .45f, time = .75f;
        swing = clock < back ? Mathf.SmoothStep(0, -1, clock / back) : Mathf.Lerp(-1, .55f, (clock - back) / .18f);
        if (clock < back) return;
        if (!bobber.gameObject.activeSelf)
        {
            start = Tip;
            bobber.gameObject.SetActive(true);
            line.enabled = true;
            GameAudio.Play(Sfx.Snap, transform.position);
        }
        float k = Mathf.Clamp01((clock - back) / time);
        target.y = Water(target);
        at = Vector3.Lerp(start, target, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 1.6f);
        if (k < 1) return;
        HotZones.Splash(at + Vector3.up * .05f, 12);
        GameAudio.Play(Sfx.Bubble, at);
        pull = WaitTime();
        Set(Step.Wait);
    }

    void Hook()
    {
        Set(Step.Fight);
        pull = Random.Range(.8f, 1.5f);
        Progress = .12f;
        Tension = .15f;
        panel.Fight(true);
        GameAudio.Play(Sfx.Squeak, transform.position);
    }

    void Fight(float dt)
    {
        if ((pull -= dt) <= 0)
        {
            Pulls = !Pulls;
            pull = Pulls ? Random.Range(.7f, 1.5f) : Random.Range(1.1f, 2.1f);
            if (Pulls) { HotZones.Splash(at + Vector3.up * .1f, 20); GameAudio.Play(Sfx.Bubble, at); }
        }
        float hard = OnHook.strength / power[rodIndex];
        if (input.GrabHeld)
        {
            Progress += dt / OnHook.fight * (Pulls ? .45f : 1);
            Tension += dt * (Pulls ? .25f + .7f * hard : .1f * hard);
        }
        else
        {
            Progress -= dt * (Pulls ? .07f * hard : .02f);
            Tension = Mathf.Max(0, Tension - dt * .75f);
        }
        if (Tension >= 1) Lost("The line snapped!");
        else if (Progress <= 0) Lost("It got off the hook!");
        else if (Progress >= 1) Catch();
    }

    void Lost(string why)
    {
        GameUI.Say(why);
        GameAudio.Play(Sfx.No);
        Next();
    }

    /// Once more with the same bait, as long as there is any.
    void Next()
    {
        Clear();
        LookForZone();
        if (Gear.Bait(BaitId) > 0) Set(Step.Ready);
        else if (AnyBait) AskBait();
        else
        {
            GameUI.Say("That was the last bait");
            Stop();
        }
    }

    void Catch()
    {
        var fish = OnHook;
        start = at;
        HotZones.Splash(at + Vector3.up * .1f, 30);
        panel.Fight(false);
        bobber.gameObject.SetActive(false);
        line.enabled = false;
        Pulls = false;
        Gear.AddCatch(fish);
        shown = Instantiate(fish.model, start, Quaternion.identity).transform;
        panel.Catch(fish);
        GameAudio.Play(fish.Exotic ? Sfx.Accept : Sfx.Done);
        if (HotZones.Instance && HotZones.Instance.Caught(Zone)) GameUI.Say("The fish have moved on! Look at the map for the next hot zone");
        Set(Step.Landed);
    }

    /// Out of the water and before his eyes.
    void Land()
    {
        float k = Mathf.SmoothStep(0, 1, clock / .7f);
        var eye = Camera.main ? Camera.main.transform : rider.transform;
        Vector3 held = eye.position + eye.forward * (.6f + OnHook.length) + eye.up * (.06f + OnHook.length * .08f) - eye.right * (OnHook.length * .34f);       // beside the rod, not in it
        shown.position = Vector3.Lerp(start, held, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * .9f);
        shown.rotation = Quaternion.Euler(0, rider.Yaw + Mathf.Sin(clock * 2) * 28, Mathf.Sin(clock * 17) * 6 * Mathf.Clamp01(2 - clock));
        if (clock < 2.6f) return;
        GameAudio.Play(Sfx.Place, transform.position);
        Next();
    }

    // ------------------------------------------------------------------ how a friend sees it
    Transform toldRod;
    Vector3 toldAt, toldFloat;
    Quaternion toldTurn;

    public void Tell(System.IO.BinaryWriter w)
    {
        w.Write((byte)(Busy && rod ? rodIndex + 1 : 0));
        if (!Busy || !rod) return;
        var back = Quaternion.Inverse(boat.visual.rotation);
        w.Near(back * (rod.position - boat.visual.position));
        w.Turn(back * rod.rotation);
        w.Write(bobber.gameObject.activeSelf);
        w.Write(at);
    }

    /// Null: nobody fishes any more.
    public void Told(System.IO.BinaryReader r)
    {
        int n = r?.ReadByte() ?? 0;
        var now = n > 0 ? rods[n - 1] : null;
        if (toldRod != now)
        {
            if (toldRod) toldRod.SetLocalPositionAndRotation(homeAt, homeTurn);
            if (now) (homeAt, homeTurn, toldAt, toldTurn) = (now.localPosition, now.localRotation, now.localPosition, now.localRotation);
            if (!Busy) { bobber.gameObject.SetActive(false); line.enabled = false; }
            toldRod = now;
        }
        if (!now) return;
        rodIndex = n - 1;
        (toldAt, toldTurn) = (r.Near(), r.Turn());
        bool floats = r.ReadBoolean();
        toldFloat = r.Vector();
        if (floats && !bobber.gameObject.activeSelf) at = toldFloat;
        bobber.gameObject.SetActive(floats);
        line.enabled = floats;
    }

    void ShowTold()
    {
        float k = 1 - Mathf.Exp(-14 * Time.deltaTime);
        var v = boat.visual;
        Vector3 place = v.InverseTransformPoint(toldRod.position);
        Quaternion turn = Quaternion.Inverse(v.rotation) * toldRod.rotation;
        toldRod.SetPositionAndRotation(v.TransformPoint(Vector3.Lerp(place, toldAt, k)), v.rotation * Quaternion.Slerp(turn, toldTurn, k));
        if (!bobber.gameObject.activeSelf) return;
        at = Vector3.Lerp(at, toldFloat, k);
        bobber.SetPositionAndRotation(at, Quaternion.Euler(Mathf.Sin(Time.time * 2) * 8, 0, Mathf.Cos(Time.time * 1.7f) * 8));
        Line(toldRod.position + toldRod.up * lengths[rodIndex], .3f);
    }

    // ------------------------------------------------------------------ how it looks
    public Transform Hand(float side) => side > 0 ? rightHand : leftHand;

    void LateUpdate()
    {
        Show();
        if (toldRod) ShowTold();
        if (!Busy) return;
        HoldRod();
        if (bobber.gameObject.activeSelf) DrawLine();
    }

    /// 0 = held out over the water, -1 = back over the shoulder, 1 = pulled down.
    void HoldRod()
    {
        float want = Now switch { Step.Fight => Pulls ? .55f : input.GrabHeld ? -.45f : -.1f, Step.Bite => .35f, Step.Landed => -.4f, _ => 0 };
        if (Now != Step.Cast) swing = Mathf.Lerp(swing, want, 1 - Mathf.Exp(-9 * Time.deltaTime));
        Quaternion turn = Quaternion.Euler(0, Yaw, 0);
        float up = (42 - swing * (swing < 0 ? 62 : 26) + (Pulls ? Mathf.Sin(Time.time * 38) * 1.6f : 0)) * Mathf.Deg2Rad;
        Vector3 way = turn * new Vector3(-.06f, Mathf.Sin(up), Mathf.Cos(up)).normalized;
        rod.SetPositionAndRotation(Feet + turn * new Vector3(.17f, .9f, .16f), Quaternion.LookRotation(Vector3.Cross(turn * Vector3.right, way) * -1, way));
        Grip(rightHand, .24f, turn * Vector3.left);
        Grip(leftHand, .56f, turn * Vector3.right);
    }

    /// The right of a hand runs along what it holds, its forward is where the fingers go.
    void Grip(Transform hand, float high, Vector3 fingers)
    {
        fingers = Vector3.ProjectOnPlane(fingers, rod.up).normalized;
        hand.SetPositionAndRotation(rod.position + rod.up * high, Quaternion.LookRotation(fingers, Vector3.Cross(fingers, rod.up)));
    }

    void DrawLine()
    {
        float dt = Time.deltaTime;
        if (Now != Step.Cast)
        {
            Vector3 foot = Feet, way = target - foot;
            way.y = 0;
            jerk = Mathf.Lerp(jerk, Pulls ? Mathf.Sin(Time.time * 5) * 1.1f : 0, 1 - Mathf.Exp(-4 * dt));
            at = foot + way * (Now == Step.Fight ? Mathf.Lerp(1, .28f, Progress) : 1) + Vector3.Cross(Vector3.up, way.normalized) * jerk;
            bool soon = Now == Step.Wait && clock > pull - .9f;       // nibbles first
            float under = Now == Step.Bite || Pulls ? .16f + Mathf.Sin(Time.time * 22) * .05f : soon ? Mathf.Abs(Mathf.Sin(clock * 9)) * .05f : 0;
            dip = Mathf.Lerp(dip, under, 1 - Mathf.Exp(-14 * dt));
            at.y = Water(at) - dip;
        }
        bobber.SetPositionAndRotation(at, Quaternion.Euler(Mathf.Sin(Time.time * 2) * 8, 0, Mathf.Cos(Time.time * 1.7f) * 8));
        Line(Tip, Now is Step.Fight or Step.Bite ? .03f : .45f);
    }

    void Line(Vector3 a, float sag)
    {
        Vector3 b = at + Vector3.up * .08f;
        for (int i = 0; i < line.positionCount; i++)
        {
            float k = i / (line.positionCount - 1f);
            line.SetPosition(i, Vector3.Lerp(a, b, k) - Vector3.up * (sag * 4 * k * (1 - k)));
        }
    }

    /// Every rod he has stands in the boat, and the catch lies in the box.
    void Show()
    {
        if (!Gear) return;
        int n = Gear.Rods.Count(), all = Gear.CatchCount;
        if (n != shownRods)
        {
            shownRods = n;
            int i = 0;
            foreach (var g in Gear.goods.Where(g => g.rod)) rods[i++].gameObject.SetActive(Gear.Has(g.id));
        }
        if (all == shownFish) return;
        shownFish = all;
        var list = Gear.species.SelectMany(s => Enumerable.Repeat(s, Gear.Catch(s))).Reverse().ToArray();
        for (int i = 0; i < boxPlaces.Length; i++)
        {
            foreach (Transform old in boxPlaces[i]) Destroy(old.gameObject);
            if (i < list.Length) FishGrill.Lay(list[i], boxPlaces[i], .5f);
        }
    }
}
