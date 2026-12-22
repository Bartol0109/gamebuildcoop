using System.Collections.Generic;
using UnityEngine;

/// The rope across the entrance. While it hangs there the restaurant is closed. It is a real little rope:
/// a chain of points that fall, swing and lie down on the floor.
public class EntranceRope : Interactable
{
    const int Points = 26, Sides = 6;

    public RestaurantManager restaurant;
    [Tooltip("The rope stays on the first hook; the other end is taken off the second one.")]
    public Transform hookA, hookB;
    [Tooltip("Where the loose end is hung up while the restaurant is open.")]
    public Transform parked;
    public MeshFilter rope;
    public BoxCollider barrier;
    public Transform sign, signOpenPlace;
    public GameObject signClosed, signOpen;
    public float thickness = .021f;
    public float slack = 1.025f;
    public float openLength = 1.75f;

    readonly Vector3[] now = new Vector3[Points], before = new Vector3[Points];
    Vector3[] vertices;
    Mesh mesh;
    float open, wanted, aside, clock, floor;
    WaiterMotor player;

    public override Vector3 Focus => now[Points / 2];

    public override float Miss(Vector3 eye, Vector3 forward)
    {
        // right up against it nobody should have to stare at the floor
        Vector3 from = eye - restaurant.gate.position, ahead = new Vector3(forward.x, 0, forward.z).normalized;
        float depth = Vector3.Dot(from, restaurant.gate.forward);
        if (Mathf.Abs(depth) < 1 && Mathf.Abs(Vector3.Dot(from, restaurant.gate.right)) < 2 && Vector3.Dot(ahead, restaurant.gate.forward) * -Mathf.Sign(depth) > .7f) return 0;
        float best = 180;
        for (int i = 2; i < Points - 2; i += 3) best = Mathf.Min(best, MissPoint(eye, forward, now[i], focusRadius));
        return Mathf.Min(best, MissPoint(eye, forward, sign.position + Vector3.down * .2f, .3f));
    }

    public override string Prompt(PlayerInteractor p)
    {
        var day = DayCycle.Instance;
        if (restaurant.IsOpen) return "Close Restaurant";
        if (!day || !day.Over) return "Open Restaurant";
        if (Coop.IsGuest) return "The host ends the day";
        return day.Turning ? "" : day.CanEnd ? "End the Day" : "The last guests are still here";
    }

    public override bool Usable(PlayerInteractor p) => restaurant.IsOpen || !DayCycle.Instance || !DayCycle.Instance.Over || !Coop.IsGuest && DayCycle.Instance.CanEnd;

    public override void Interact(PlayerInteractor p)
    {
        if (!Usable(p)) return;
        if (Coop.IsGuest) { Coop.Ask(Coop.Wish.Rope); return; }
        if (restaurant.IsOpen) restaurant.Close();
        else if (DayCycle.Instance && DayCycle.Instance.Over) DayCycle.Instance.EndDay();
        else restaurant.Open();
    }

    void Start()
    {
        player = FindAnyObjectByType<WaiterMotor>();
        floor = Mathf.Min(hookA.position.y, hookB.position.y) - 1;
        if (Physics.Raycast((hookA.position + hookB.position) / 2, Vector3.down, out var hit, 2, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) floor = hit.point.y;
        for (int i = 0; i < Points; i++) now[i] = before[i] = Vector3.Lerp(hookA.position, hookB.position, i / (Points - 1f));
        MakeMesh();
        restaurant.Changed += Moved;
        for (int i = 0; i < 240; i++) Step(1 / 60f);
        Draw();
    }

    void OnDestroy() { restaurant.Changed -= Moved; Destroy(mesh); }

    void Moved(bool isOpen)
    {
        wanted = isOpen ? 1 : 0;
        GameAudio.Play(Sfx.Rope, Focus);
    }

    /// Somebody who is already inside, or was invited, unhooks it for a moment.
    bool GuestPassing()
    {
        foreach (var g in restaurant.guests.Guests)
        {
            if (!g.isActiveAndEnabled || g.Current == Guest.State.Seated || g.Velocity.magnitude < .1f) continue;
            Vector3 d = g.transform.position + g.Velocity * .9f - restaurant.gate.position;
            if (Mathf.Abs(Vector3.Dot(d, restaurant.gate.forward)) < 1.1f && Mathf.Abs(Vector3.Dot(d, restaurant.gate.right)) < 2.3f) return true;
        }
        return false;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt == 0) return;
        open = Mathf.MoveTowards(open, wanted, dt / .9f);
        aside = Mathf.MoveTowards(aside, wanted == 0 && GuestPassing() ? 1 : 0, dt / .7f);

        for (clock += Mathf.Min(dt, .05f); clock > 1 / 60f; clock -= 1 / 60f) Step(1 / 60f);
        Draw();
        Sign();

        // the barrier never closes on top of somebody
        bool solid = open < .5f && aside == 0;
        if (solid && !barrier.enabled && player)
        {
            Vector3 d = player.transform.position - restaurant.gate.position;
            solid = Mathf.Abs(Vector3.Dot(d, restaurant.gate.forward)) > .75f || Mathf.Abs(Vector3.Dot(d, restaurant.gate.right)) > 2.6f;
        }
        barrier.enabled = solid;
    }

    float Away => Mathf.Max(Mathf.SmoothStep(0, 1, open), Mathf.SmoothStep(0, 1, aside));

    void Step(float dt)
    {
        float k = Away;
        Vector3 end = Vector3.Lerp(hookB.position, parked.position, k) + restaurant.gate.forward * (Mathf.Sin(k * Mathf.PI) * .35f);
        float length = Mathf.Lerp(Vector3.Distance(hookA.position, hookB.position) * slack, openLength, k), piece = length / (Points - 1);
        for (int i = 1; i < Points - 1; i++)
        {
            Vector3 v = (now[i] - before[i]) * .985f;
            before[i] = now[i];
            now[i] += v + Physics.gravity * (dt * dt);
        }
        now[0] = hookA.position;
        now[Points - 1] = end;
        for (int round = 0; round < 40; round++)
        {
            for (int i = 0; i + 1 < Points; i++)
            {
                Vector3 d = now[i + 1] - now[i];
                float m = d.magnitude;
                if (m < .0001f) continue;
                d *= (m - piece) / m;
                bool a = i == 0, b = i + 2 == Points;
                if (!a) now[i] += d * (b ? 1 : .5f);
                if (!b) now[i + 1] -= d * (a ? 1 : .5f);
            }
        }
        for (int i = 1; i < Points - 1; i++)
            if (now[i].y < floor + thickness) { now[i].y = floor + thickness; before[i] = Vector3.Lerp(before[i], now[i], .5f); }
    }

    void Sign()
    {
        float k = Mathf.SmoothStep(0, 1, open);
        int mid = Points / 2;
        Vector3 hung = (now[mid] + now[mid - 1]) / 2;
        Vector3 along = restaurant.gate.right * (Vector3.Dot(now[mid + 2] - now[mid - 2], restaurant.gate.right) < 0 ? -1 : 1);
        Vector3 place = Vector3.Lerp(hung, signOpenPlace.position, k) + restaurant.gate.forward * (Mathf.Sin(k * Mathf.PI) * .3f);
        // the rope's own swing tips the sign a little
        float swing = Vector3.Dot(now[mid] - before[mid], restaurant.gate.forward) * 260 * (1 - k);
        sign.SetPositionAndRotation(place, Quaternion.LookRotation(restaurant.gate.forward) * Quaternion.Euler(Mathf.Clamp(swing, -18, 18), k * 360, 0));
        sign.localScale = Vector3.one * (aside > 0 && open == 0 ? Mathf.Max(.001f, 1 - aside) : 1);
        bool back = k > .5f;
        if (signOpen.activeSelf != back) { signOpen.SetActive(back); signClosed.SetActive(!back); }
    }

    // ------------------------------------------------------------------ the tube
    void MakeMesh()
    {
        mesh = new Mesh { name = "Rope" };
        mesh.MarkDynamic();
        vertices = new Vector3[Points * Sides];
        var tris = new int[(Points - 1) * Sides * 6];
        for (int i = 0, n = 0; i + 1 < Points; i++)
            for (int j = 0; j < Sides; j++, n += 6)
            {
                int a = i * Sides + j, b = i * Sides + (j + 1) % Sides;
                new[] { a, a + Sides, b, b, a + Sides, b + Sides }.CopyTo(tris, n);
            }
        mesh.vertices = vertices;
        mesh.triangles = tris;
        rope.sharedMesh = mesh;
    }

    void Draw()
    {
        Vector3 side = restaurant.gate.forward;
        for (int i = 0; i < Points; i++)
        {
            Vector3 along = (now[Mathf.Min(i + 1, Points - 1)] - now[Mathf.Max(i - 1, 0)]).normalized;
            side = Vector3.ProjectOnPlane(side, along).normalized;
            Vector3 up = Vector3.Cross(along, side);
            for (int j = 0; j < Sides; j++)
            {
                float a = j * Mathf.PI * 2 / Sides + i * .5f;       // twisted like a real one
                float r = thickness * (j % 2 == 0 ? 1 : .8f);
                vertices[i * Sides + j] = rope.transform.InverseTransformPoint(now[i] + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * r);
            }
        }
        mesh.vertices = vertices;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }
}
