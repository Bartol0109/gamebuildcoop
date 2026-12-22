using UnityEngine;

/// Somebody who comes along in the boat while another player steers. Stands in front, can look all round and carry things,
/// and gets off when the boat lies at a jetty again.
[DefaultExecutionOrder(67)]
public class BoatGuest : MonoBehaviour, IRide
{
    const float Floor = .145f;
    static readonly Vector3[] spots = { new Vector3(-.42f, Floor, 1.2f), new Vector3(.42f, Floor, 1.2f), new Vector3(0, Floor + .27f, 1.75f) };

    MotorBoat boat;
    PlayerInteractor hands;
    WaiterMotor rider;
    WaiterInput input;
    Rigidbody body;
    RigidbodyInterpolation was;
    Collider[] solid;
    float shownHeading, yaw;
    RideHud hud;
    string says;

    public static BoatGuest Of(MotorBoat boat)
    {
        if (boat.TryGetComponent(out BoatGuest g)) return g;
        g = boat.gameObject.AddComponent<BoatGuest>();
        g.boat = boat;
        return g;
    }

    public bool Aboard => rider;
    Vector3 Spot => spots[CoopCast.PlaceInBoat() % spots.Length];
    Vector3 Stand => boat.visual.TransformPoint(Spot);

    public void Join(PlayerInteractor p)
    {
        if (rider || !p || !boat.Distant) return;
        hands = p;
        rider = p.GetComponent<WaiterMotor>();
        input = p.GetComponent<WaiterInput>();
        body = p.GetComponent<Rigidbody>();
        rider.enabled = hands.enabled = false;
        body.linearVelocity = body.angularVelocity = Vector3.zero;
        body.isKinematic = true;
        was = body.interpolation;
        body.interpolation = RigidbodyInterpolation.None;
        solid = System.Array.FindAll(p.GetComponents<Collider>(), c => c.enabled);
        foreach (var c in solid) c.enabled = false;
        rider.Ride = this;
        TrayMat.SendBack(hands.tray);
        shownHeading = boat.visual.eulerAngles.y;
        yaw = rider.Yaw;
        rider.Sit(Stand);
        GameAudio.Play(Sfx.Snap, boat.transform.position);
        hud ??= new RideHud("BoatGuestHud");
        says = null;
    }

    void GetOff()
    {
        Vector2 at = new Vector2(boat.transform.position.x, boat.transform.position.z);
        var jetty = FishIsland.Instance.NearestJetty(at);
        Vector3 spot = jetty.Step(at) + jetty.transform.forward * (.75f * (CoopCast.PlaceInBoat() % 2 == 0 ? 1 : -1));
        foreach (var c in solid) if (c) c.enabled = true;
        if (rider)
        {
            body.isKinematic = false;
            body.interpolation = was;
            rider.Ride = null;
            rider.Teleport(spot);
            rider.enabled = true;
        }
        if (hands) hands.enabled = true;
        rider = null;
        hud?.Show(false);
        GameAudio.Play(Sfx.Click, spot);
    }

    void Update()
    {
        if (!rider) return;
        if (!boat.Distant) { GetOff(); return; }        // it lies at the jetty, or nobody steers any more
        bool free = PlayControl.Walking, there = Mathf.Abs(boat.Speed) < .6f && boat.AtJetty;
        if (free && there && input.TrayPressed) { input.TrayPressed = false; GetOff(); return; }
        if (free) input.TrayPressed = input.JumpPressed = false;

        float now = boat.visual.eulerAngles.y, turned = Mathf.DeltaAngle(shownHeading, now);
        shownHeading = now;
        bool looking = free && !input.Balance;
        rider.SetView(rider.Yaw + turned + (looking ? input.Look.x : 0), Mathf.Clamp(rider.Pitch - (looking ? input.Look.y : 0), -75, 75));
        yaw += turned;
        float off = Mathf.DeltaAngle(yaw, rider.Yaw);       // the feet follow when he looks far round
        yaw = Mathf.LerpAngle(yaw, yaw + Mathf.Sign(off) * Mathf.Max(0, Mathf.Abs(off) - 40), 1 - Mathf.Exp(-9 * Time.deltaTime));
        rider.Sit(Stand);
        hud.Show(free);
        string words = there ? "<color=#FFD65C>E  Get Off</color>" : "Enjoy the ride  •  You get off when the boat docks";
        if (words != says) hud.Write(says = words);
    }

    void OnDestroy() => hud?.Destroy();

    public Transform Frame => boat.visual;
    public float Heading => yaw;
    /// Nothing to hold on to: the arms hang, or carry.
    public Transform Handle(float side) => null;
    public float Crouch => .03f;
    public Pose Foot(float side)
    {
        var turn = Quaternion.Euler(0, yaw - boat.visual.eulerAngles.y, 0);
        return new Pose(boat.visual.TransformPoint(Spot + turn * new Vector3(side * .14f, 0, side > 0 ? -.05f : .04f)), boat.visual.rotation * turn * Quaternion.Euler(0, side * 12, 0));
    }
}
