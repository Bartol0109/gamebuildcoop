using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Washing up. Plates of guests who have finished pile up on the left, ten at most. Each one lifts up by itself;
/// the mouse aims the sprayer at the stains, and a clean plate goes to the others on the right. Anybody may do it.
public class DishStation : Station
{
    public static DishStation Instance { get; private set; }

    [Header("Dishes")]
    public GameObject plate;
    public GameObject[] stains;
    [Tooltip("More than this never pile up.")]
    public int most = 10;
    public Vector2Int stainsPerPlate = new Vector2Int(3, 5);
    [Tooltip("Seconds of water that a stain of middle size can stand.")]
    public float scrub = .55f;
    [Tooltip("Dirty ones, the one that is being washed (its up looks at the player), clean ones.")]
    public Transform dirtyPlace, washPlace, cleanPlace;

    [Header("Water")]
    [Tooltip("Sprays along its forward.")]
    public Transform sprayer;
    public Transform rest;
    public Transform hoseFrom;
    [Tooltip("Where the hose goes into the sprayer.")]
    public Transform hoseInto;
    [Tooltip("Pieces of the hose, one unit long along their y.")]
    public Transform[] hose;
    public Transform stream;
    public ParticleSystem drops;
    public AudioClip spraying;
    [Tooltip("The foam in the sink; it bobs a little.")]
    public Transform suds;
    public float waterLevel = -.12f;
    [Tooltip("How far behind the middle of the work top the tiles are.")]
    public float wall = .228f;
    public Color water = new Color(.72f, .92f, 1, .8f);

    class Stain { public Transform t; public float size, left; public Vector3 full; public Color color; }
    class Plate { public Transform t; public readonly List<Stain> stains = new List<Stain>(); }

    const float Pitch = .0165f, PlateRadius = .162f;
    static readonly Color[] Colours = { new Color(.85f, .2f, .12f, .9f), new Color(.93f, .72f, .2f, .9f), new Color(.5f, .3f, .16f, .9f) };

    readonly List<Plate> dirty = new List<Plate>();
    readonly List<Transform> clean = new List<Transform>();
    Plate now;
    bool ready, on;
    AudioSource sound;
    Vector3 aim, push, sudsHome;
    float flow, wet;

    public int Dirty => dirty.Count + (now != null ? 1 : 0);
    public int Clean => clean.Count;
    /// How many have been washed since the restaurant opened.
    public int Washed { get; private set; }
    /// Stains on the plate that is being washed, for whoever wants to know where to aim.
    public IEnumerable<Vector3> Spots { get { if (now != null && ready) foreach (var s in now.stains) yield return s.t.position; } }
    public bool Spraying => on;
    /// Every plate there is, for a friend's game.
    public IEnumerable<Transform> Plates { get { foreach (var p in dirty) yield return p.t; if (now != null) yield return now.t; foreach (var t in clean) if (t) yield return t; } }

    void Awake()
    {
        Instance = this;
        sound = GameAudio.Loop(sprayer.gameObject, spraying);
        stream.gameObject.SetActive(false);
        sprayer.SetPositionAndRotation(rest.position, rest.rotation);
        aim = washPlace.position;
        sudsHome = suds.localPosition;
        Tell();
    }

    // ------------------------------------------------------------------ dishes coming in
    /// One more from the tables. Nothing happens when the place is full.
    public void Bring()
    {
        if (Dirty >= most) return;
        var p = new Plate { t = Instantiate(plate, transform).transform };
        p.t.name = "Dirty Plate";
        Vector3 at = Place(dirtyPlace, dirty.Count, .02f);
        p.t.SetPositionAndRotation(at + Vector3.up * .3f, Quaternion.Euler(Random.Range(-2.5f, 2.5f), Random.Range(0, 360), Random.Range(-2.5f, 2.5f)));
        Dirt(p);
        dirty.Add(p);
        StartCoroutine(Fall(p.t, at));
        Tell();
    }

    static Vector3 Place(Transform pile, int n, float mess) => pile.position + Vector3.up * (n * Pitch) + pile.right * (mess * Mathf.Sin(n * 2.4f + 1)) + pile.forward * (mess * Mathf.Cos(n * 3.7f));

    IEnumerator Fall(Transform t, Vector3 at)
    {
        Vector3 from = t.position;
        for (float k = 0; k < 1 && t; k += Time.deltaTime / .24f) { t.position = Vector3.Lerp(from, at, k * k); yield return null; }
        if (!t) yield break;
        t.position = at;
        GameAudio.Play(Sfx.Place, at);
    }

    /// A few stains that don't touch each other.
    void Dirt(Plate p)
    {
        int n = Random.Range(stainsPerPlate.x, stainsPerPlate.y + 1);
        float turn = Random.Range(0, Mathf.PI * 2);
        for (int tries = 0; tries < 60 && p.stains.Count < n; tries++)
        {
            float size = Random.Range(.021f, .034f), a = turn + tries * 2.4f, r = Random.Range(p.stains.Count == 0 ? 0 : .03f, .094f - size * .55f);
            Vector3 at = new Vector3(Mathf.Cos(a) * r, .0093f, Mathf.Sin(a) * r);
            bool free = true;
            foreach (var o in p.stains) free &= (o.t.localPosition - at).magnitude > (o.size + size) * 1.12f;
            if (!free) continue;
            int kind = Random.Range(0, stains.Length);
            var t = Instantiate(stains[kind], p.t).transform;
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(0, Random.Range(0, 360), 0) * t.localRotation;
            // the model is one unit wide; flat, but thick enough to be seen
            t.localScale = Vector3.Scale(t.localScale, Vector3.one * size);
            p.stains.Add(new Stain { t = t, size = size, left = 1, full = t.localScale, color = Colours[kind % Colours.Length] });
        }
    }

    // ------------------------------------------------------------------ coming and going
    public override string Prompt(PlayerInteractor p) => Dirty == 0 ? "No dirty dishes" : base.Prompt(p);
    public override bool Usable(PlayerInteractor p) => Dirty > 0 && base.Usable(p);

    void Tell() => hint = $"Hold the mouse button and aim the water at the stains.     Dirty {Dirty}     Clean {Clean}";

    protected override void Entered() => StartCoroutine(Washing());

    IEnumerator Washing()
    {
        while (Engaged)
        {
            if (dirty.Count == 0)
            {
                GameAudio.Play(Sfx.Done);
                { Coop.Speaker = Player.IsRemote ? Player.Remote.Mate : null; GameUI.Say("All clean!"); Coop.Speaker = null; }
                yield return new WaitForSeconds(.9f);
                if (Engaged && dirty.Count == 0) { Leave(); yield break; }
                continue;
            }
            yield return Raise();
            while (now != null && now.stains.Count > 0) yield return null;
            if (now != null) yield return Finish();
        }
    }

    /// The top one comes up and turns its face to the player.
    IEnumerator Raise()
    {
        now = dirty[dirty.Count - 1];
        dirty.RemoveAt(dirty.Count - 1);
        push = Vector3.zero;
        GameAudio.Play(Sfx.Pick, now.t.position);
        yield return Fly(now.t, washPlace.position, washPlace.rotation * Quaternion.Euler(0, Random.Range(0, 360), 0), .5f, .16f);
        ready = now != null;
    }

    IEnumerator Fly(Transform t, Vector3 to, Quaternion turn, float seconds, float arc)
    {
        Vector3 from = t.position;
        Quaternion was = t.rotation;
        for (float k = 0; k < 1 && t; k += Time.deltaTime / seconds)
        {
            float s = Mathf.SmoothStep(0, 1, k);
            t.SetPositionAndRotation(Vector3.Lerp(from, to, s) + Vector3.up * (arc * Mathf.Sin(s * Mathf.PI)), Quaternion.Slerp(was, turn, Mathf.SmoothStep(0, 1, k * 1.15f)));
            yield return null;
        }
        if (t) t.SetPositionAndRotation(to, turn);
    }

    /// One happy turn, and off to the clean ones.
    IEnumerator Finish()
    {
        ready = false;
        var p = now;
        GameAudio.Play(Sfx.Squeak, p.t.position);
        Sparkle(p.t);
        Quaternion from = p.t.rotation;
        for (float k = 0; k < 1; k += Time.deltaTime / .42f)
        {
            p.t.SetPositionAndRotation(washPlace.position + washPlace.up * (.035f * Mathf.Sin(k * Mathf.PI)), from * Quaternion.Euler(0, 360 * Mathf.SmoothStep(0, 1, k), 0));
            yield return null;
        }
        if (clean.Count >= most) yield return TakeAway();
        Washed++;
        clean.Add(p.t);
        now = null;
        p.t.name = "Clean Plate";
        Tell();
        Vector3 at = Place(cleanPlace, clean.Count - 1, .003f);
        StartCoroutine(Land(p.t, at));
        yield return new WaitForSeconds(.22f);      // the next one is already on its way
    }

    IEnumerator Land(Transform t, Vector3 at)
    {
        yield return Fly(t, at, Quaternion.Euler(0, t.eulerAngles.y, 0), .5f, .12f);
        if (t) GameAudio.Play(Sfx.Place, at);
    }

    /// A full pile goes back to the kitchen.
    IEnumerator TakeAway()
    {
        var pile = new List<Transform>(clean);
        clean.Clear();
        GameUI.Say("Clean plates go back to the kitchen");
        GameAudio.Play(Sfx.Accept);
        for (float k = 0; k < 1; k += Time.deltaTime / .4f)
        {
            foreach (var t in pile) if (t) { t.position += Vector3.up * (Time.deltaTime * (.3f + k)); t.localScale = plate.transform.localScale * Mathf.Max(.01f, 1 - k * k); }
            yield return null;
        }
        foreach (var t in pile) if (t) Destroy(t.gameObject);
    }

    /// Whatever was in the air goes back to its pile, with the stains that are left.
    protected override void Left()
    {
        StopAllCoroutines();
        if (now != null)
        {
            bool done = now.stains.Count == 0;
            if (done) { if (clean.Count < most) { clean.Add(now.t); Washed++; } else Destroy(now.t.gameObject); }
            else dirty.Add(now);
            now = null;
        }
        Settle();
        Tell();
    }

    /// Everything straight onto its place.
    void Settle()
    {
        ready = on = false;
        for (int i = 0; i < dirty.Count; i++) dirty[i].t.SetPositionAndRotation(Place(dirtyPlace, i, .02f), Quaternion.Euler(0, dirty[i].t.eulerAngles.y, 0));
        for (int i = 0; i < clean.Count; i++) clean[i].SetPositionAndRotation(Place(cleanPlace, i, .003f), Quaternion.Euler(0, clean[i].eulerAngles.y, 0));
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (now == null) return;
        dirty.Add(now);
        now = null;
        Settle();
    }

    public override void Clear()
    {
        Leave();
        StopAllCoroutines();
        foreach (var p in dirty) Destroy(p.t.gameObject);
        foreach (var t in clean) Destroy(t.gameObject);
        dirty.Clear();
        clean.Clear();
        Tell();
    }

    // ------------------------------------------------------------------ the water
    protected override void Update()
    {
        base.Update();
        float dt = Time.deltaTime;
        if (dt == 0) { sound.volume = 0; return; }
        bool working = (Engaged || Viewing) && Focused;
        if (Coop.IsGuest && !Viewing) { sound.volume = stream.gameObject.activeSelf ? GameSettings.Effects * .75f : 0; return; }       // the host shows it
        Vector3 up = washPlace.up, middle = washPlace.position;
        if (working)
        {
            Ray ray = PointerRay;
            if (new Plane(up, middle).Raycast(ray, out float far))
            {
                Vector3 p = Vector3.ClampMagnitude(ray.GetPoint(far) - middle, .34f) + middle;
                aim = Vector3.Lerp(aim, p, 1 - Mathf.Exp(-22 * dt));
            }
            // from the right and a little below, so it never hides what it is aimed at
            Vector3 hand = aim + up * .25f + washPlace.right * .1f - washPlace.forward * .1f;
            hand += (on ? Random.insideUnitSphere * .0012f : Vector3.zero);
            Vector3 recoil = on ? up * .012f : Vector3.zero;
            sprayer.position = Vector3.Lerp(sprayer.position, hand + recoil, 1 - Mathf.Exp(-20 * dt));
            sprayer.rotation = Quaternion.Slerp(sprayer.rotation, Quaternion.LookRotation(aim - sprayer.position, washPlace.forward), 1 - Mathf.Exp(-20 * dt));
        }
        else
        {
            sprayer.SetPositionAndRotation(Vector3.Lerp(sprayer.position, rest.position, 1 - Mathf.Exp(-7 * dt)), Quaternion.Slerp(sprayer.rotation, rest.rotation, 1 - Mathf.Exp(-7 * dt)));
            aim = middle;
        }
        on = working && PointerDown && !(Engaged && !Player.IsRemote && GameUI.PointerOverUI);
        flow = Mathf.MoveTowards(flow, on ? 1 : 0, dt * 9);
        sound.volume = GameSettings.Effects * .75f * flow;
        Spray(dt);
        Sway(dt);
        suds.localPosition = sudsHome + Vector3.up * (.004f * Mathf.Sin(Time.time * 1.7f));
        suds.localRotation = Quaternion.Euler(0, 3 * Mathf.Sin(Time.time * .6f), 0);
    }

    void LateUpdate() => Hose();

    void Spray(float dt)
    {
        stream.gameObject.SetActive(flow > .02f);
        push = Vector3.Lerp(push, Vector3.zero, 1 - Mathf.Exp(-6 * dt));
        if (flow <= .02f) return;

        Vector3 mouth = sprayer.position, way = sprayer.forward, up = washPlace.up, middle = washPlace.position;
        bool hits = false;
        Vector3 end = mouth + way * .6f;
        if ((now != null && ready || Viewing && CoopCast.Near(middle, .06f)) && new Plane(up, middle).Raycast(new Ray(mouth, way), out float far)) { end = mouth + way * far; hits = (end - middle).magnitude < PlateRadius; }
        if (!hits)
        {
            // past the plate: into the sink or onto the tiles
            float long_ = 1.2f;
            if (new Plane(Vector3.up, worktop.position + Vector3.up * waterLevel).Raycast(new Ray(mouth, way), out float down)) long_ = Mathf.Min(long_, down);
            if (new Plane(-worktop.forward, worktop.position + worktop.forward * wall).Raycast(new Ray(mouth, way), out float back)) long_ = Mathf.Min(long_, back);
            end = mouth + way * long_;
        }
        stream.position = (mouth + end) / 2;
        stream.rotation = Quaternion.FromToRotation(Vector3.up, end - mouth);
        float thick = .009f * flow * (1 + .14f * Mathf.Sin(Time.time * 47));
        stream.localScale = new Vector3(thick, (end - mouth).magnitude / 2, thick);

        for (wet += dt * 110; wet > 1; wet--)
        {
            Vector3 side = Vector3.ProjectOnPlane(Random.onUnitSphere, hits ? up : Vector3.up).normalized;
            Drop(end, side * Random.Range(.15f, .75f) + (hits ? up : Vector3.up) * Random.Range(.1f, .5f), water, Random.Range(.006f, .015f));
        }
        if (!hits) return;

        Vector3 local = end - middle;
        push = Vector3.Lerp(push, local, 1 - Mathf.Exp(-12 * dt));
        if (now == null) return;       // the stains go away at the host
        for (int i = now.stains.Count - 1; i >= 0; i--)
        {
            var s = now.stains[i];
            float miss = Vector3.ProjectOnPlane(s.t.position - end, up).magnitude;
            if (miss > s.size * 1.1f + .012f) continue;
            s.left -= dt * flow / (scrub * s.size / .0275f);
            if (Random.value < dt * 40) Drop(s.t.position, (s.t.position - end).normalized * .25f - washPlace.forward * Random.Range(.1f, .4f) + up * .12f, s.color, Random.Range(.007f, .013f));
            if (s.left > 0)
            {
                float k = Mathf.Lerp(.28f, 1, s.left);
                s.t.localScale = new Vector3(s.full.x * k, s.full.y * Mathf.Lerp(.5f, 1, s.left), s.full.z * k);
                continue;
            }
            for (int d = 0; d < 10; d++) Drop(s.t.position, up * .35f + Vector3.ProjectOnPlane(Random.onUnitSphere, up) * .5f, d < 5 ? s.color : water, Random.Range(.008f, .016f));
            GameAudio.Play(Sfx.Bubble, s.t.position);
            Destroy(s.t.gameObject);
            now.stains.RemoveAt(i);
        }
    }

    /// The water pushes the plate away a little where it hits.
    void Sway(float dt)
    {
        if (now == null || !ready) return;
        Vector3 up = washPlace.up;
        Vector3 axis = Vector3.Cross(push, -up);
        Quaternion flat = Quaternion.FromToRotation(now.t.up, up) * now.t.rotation;
        Quaternion tip = Quaternion.AngleAxis(Mathf.Min(push.magnitude * 95, 13) + .6f * Mathf.Sin(Time.time * 2.1f), axis.sqrMagnitude > .000001f ? axis : washPlace.right);
        now.t.rotation = Quaternion.Slerp(now.t.rotation, tip * flat, 1 - Mathf.Exp(-10 * dt));
        now.t.position = washPlace.position - up * (push.magnitude * .05f) + Vector3.up * (.003f * Mathf.Sin(Time.time * 1.6f));
    }

    void Drop(Vector3 at, Vector3 velocity, Color color, float size) => drops.Emit(new ParticleSystem.EmitParams
    {
        position = at, velocity = velocity, startColor = color, startSize = size, startLifetime = Random.Range(.25f, .5f),
    }, 1);

    void Sparkle(Transform t)
    {
        for (int i = 0; i < 18; i++)
        {
            float a = i * Mathf.PI / 9;
            Vector3 out_ = washPlace.right * Mathf.Cos(a) + washPlace.forward * Mathf.Sin(a);
            Drop(t.position + out_ * PlateRadius, out_ * Random.Range(.25f, .5f) + washPlace.up * .3f + Vector3.up * .5f, Color.white, Random.Range(.012f, .024f));
        }
    }

    /// From the post in a bow to the handle, wherever that is.
    void Hose()
    {
        Vector3 a = hoseFrom.position, d = hoseInto.position;
        float slack = Mathf.Clamp((d - a).magnitude * .55f, .12f, .4f);
        Vector3 b = a + Vector3.up * slack * .8f, c = d + hoseInto.forward * slack, last = a;
        for (int i = 0; i < hose.Length; i++)
        {
            float t = (i + 1f) / hose.Length, u = 1 - t;
            Vector3 p = a * (u * u * u) + b * (3 * u * u * t) + c * (3 * u * t * t) + d * (t * t * t), way = p - last;
            hose[i].SetPositionAndRotation((p + last) / 2, Quaternion.FromToRotation(Vector3.up, way));
            hose[i].localScale = new Vector3(hose[i].localScale.x, way.magnitude / 2 * 1.12f, hose[i].localScale.z);
            last = p;
        }
    }

    // ------------------------------------------------------------------ nothing here is dragged about
    protected override bool Accepts(Carryable item) => false;
    protected override bool HasRoom(Carryable item) => false;
    protected override void PutAway(Carryable item) { }
    protected override void Offers(List<Offer> list) { }
    protected override void PickUp(Offer offer) { }
    protected override bool Snap(Vector3 point, out Vector3 spot) { spot = point; return false; }
    protected override void Released(Transform thing, Carryable item, bool snapped, Vector3 spot) { }
}
