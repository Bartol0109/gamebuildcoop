using UnityEngine;

public enum CupSize { Large, Small, Mug, Bottle }

/// A cup that can be filled and drunk. The drink is a small mesh reshaped to the level.
[RequireComponent(typeof(Carryable), typeof(Servable))]
public class Cup : MonoBehaviour
{
    const int Sides = 14;

    [Tooltip("Which machines it fits under.")]
    public CupSize size;
    public MeshFilter liquid;
    public MeshRenderer liquidRenderer;
    [Tooltip("Inside of the cup: radius at the bottom and at the top, and the heights between which the drink moves.")]
    public Vector2 radius = new Vector2(.0492f, .066f), height = new Vector2(.016f, .168f);
    [Tooltip("Beer only: the head on top, one unit wide and high, and how high it gets.")]
    public Transform foam;
    public float foamHeight = .04f;
    [Tooltip("What is left when a cup with something in it hits the floor.")]
    public Debris spilled;

    [Header("Bottles")]
    [Tooltip("Full from the start, and no machine takes it.")]
    public bool bottled;
    [Tooltip("How wide it is where one drinks; 0 = as wide as the whole cup.")]
    public float lip;
    [Tooltip("Only for wine: the glasses one drinks from instead, what is in them, and how big they are.")]
    public Transform[] glasses = new Transform[0];
    public Transform[] fills = new Transform[0];
    public float glassHeight = .12f, glassRadius = .03f;

    /// What goes to the mouth: the cup itself, or the glass with something left in it.
    public Transform Sip => glasses.Length == 0 ? transform : glasses[Mathf.Clamp(Mathf.FloorToInt((1 - Level) * glasses.Length), 0, glasses.Length - 1)];

    public float Level { get; private set; }
    public bool Full => Level >= .999f;
    public bool Empty => Level <= .001f;
    public Carryable Item { get; private set; }
    /// Where a stream from above would land.
    public Vector3 Surface => transform.TransformPoint(0, Mathf.Lerp(height.x, height.y, Level), 0);

    Servable servable;
    Mesh mesh;
    readonly Vector3[] points = new Vector3[Sides * 4 + 2];

    void Awake()
    {
        Item = GetComponent<Carryable>();
        servable = GetComponent<Servable>();
        if (bottled) Item.Shatter = Shatter;
        if (!liquid) { SetLevel(1); return; }
        mesh = new Mesh { name = "Drink" };
        mesh.MarkDynamic();
        Level = 1;
        Shape();
        var tris = new int[Sides * 12];
        for (int i = 0; i < Sides; i++)
        {
            int j = (i + 1) % Sides, up = Sides, top = Sides * 2, low = Sides * 3;
            new[] { i, up + j, up + i, i, j, up + j, top + i, top + j, Sides * 4, low + i, Sides * 4 + 1, low + j }.CopyTo(tris, i * 12);
        }
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        liquid.sharedMesh = mesh;
        SetLevel(bottled ? 1 : 0);
    }

    void OnDestroy() { if (mesh) Destroy(mesh); }

    // ------------------------------------------------------------------ on the floor
    /// The big cups are not made of glass.
    public bool Glass => bottled || size != CupSize.Large;
    static Mesh shard;

    /// The very thing that fell, lying there empty, with what was in it around it; glass also loses a few splinters.
    Debris Shatter()
    {
        var root = new GameObject("Spilled " + Item.displayName);
        root.transform.SetPositionAndRotation(transform.position, transform.rotation);

        // what was in it stays behind
        var gone = new System.Collections.Generic.List<GameObject>();
        if (liquid) gone.Add(liquid.gameObject);
        if (foam) gone.Add(foam.gameObject);
        foreach (var f in fills) if (f) gone.Add(f.gameObject);
        foreach (var g in gone) g.SetActive(false);

        // the glasses beside a bottle fall on their own
        foreach (var g in glasses) if (g && g != transform) Loose(root.transform, g, glassRadius, glassHeight);
        foreach (var g in glasses) if (g && g != transform) g.gameObject.SetActive(false);
        Loose(root.transform, Item.visual, glasses.Length > 0 ? Mathf.Min(Item.Girth, .05f) : Item.Girth, Item.height);

        if (Glass)
        {
            Material material = null;
            foreach (var r in Item.visual.GetComponentsInChildren<MeshRenderer>()) { material = r.sharedMaterial; break; }
            for (int i = 0; i < 6; i++)
            {
                var s = new GameObject("Splinter", typeof(MeshFilter), typeof(MeshRenderer));
                s.transform.SetParent(root.transform, false);
                s.transform.localPosition = Quaternion.Euler(0, i * 60, 0) * Vector3.forward * .05f + Vector3.up * (.03f + i * .012f);
                s.transform.localRotation = Random.rotation;
                s.transform.localScale = Vector3.one * Random.Range(.6f, 1.25f);
                s.GetComponent<MeshFilter>().sharedMesh = shard ? shard : shard = Splinter();
                s.GetComponent<MeshRenderer>().sharedMaterial = material;
                s.AddComponent<BoxCollider>().size = new Vector3(.035f, .008f, .035f);
                Body(s, .01f);
            }
        }

        var debris = root.AddComponent<Debris>();
        debris.scatter = .55f;
        if (spilled)
        {
            debris.lifetime = spilled.lifetime;
            debris.puddleSize = spilled.puddleSize;
            if (spilled.puddle)
            {
                debris.puddle = Instantiate(spilled.puddle, root.transform);
                var froth = foam ? foam.GetComponentInChildren<MeshRenderer>(true) : null;
                if (froth)
                {
                    var top = Instantiate(debris.puddle, debris.puddle);
                    top.localPosition = new Vector3(.08f, .003f, .05f);
                    top.localRotation = Quaternion.Euler(0, 70, 0);
                    top.localScale = new Vector3(.5f, 1, .42f);
                    top.GetComponentInChildren<Renderer>().sharedMaterial = froth.sharedMaterial;
                }
            }
        }
        return debris;
    }

    /// A copy of how it looks, already tipping over.
    static void Loose(Transform root, Transform what, float wide, float high)
    {
        var body = new GameObject(what.name);
        body.transform.SetPositionAndRotation(what.position, what.rotation);
        var looks = Instantiate(what.gameObject, what.position, what.rotation, body.transform);
        looks.transform.localScale = what.lossyScale;
        looks.SetActive(true);
        foreach (var c in looks.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (var t in looks.GetComponentsInChildren<Transform>(true)) if (t && !t.gameObject.activeSelf) Destroy(t.gameObject);
        // eight sides, so that it lies still
        for (int i = 0; i < 2; i++)
        {
            var side = new GameObject("Side").AddComponent<BoxCollider>();
            side.transform.SetParent(body.transform, false);
            side.transform.localRotation = Quaternion.Euler(0, 45 * i, 0);
            side.center = Vector3.up * high / 2;
            side.size = new Vector3(wide * 1.95f, high, wide * .81f);
        }
        for (int i = 0; i < 2; i++)
        {
            var side = new GameObject("Side").AddComponent<BoxCollider>();
            side.transform.SetParent(body.transform, false);
            side.transform.localRotation = Quaternion.Euler(0, 90 + 45 * i, 0);
            side.center = Vector3.up * high / 2;
            side.size = new Vector3(wide * 1.95f, high, wide * .81f);
        }
        body.transform.SetParent(root, true);
        float way = Random.value * 360;
        body.transform.RotateAround(what.position, Quaternion.Euler(0, way, 0) * Vector3.right, 62);
        body.transform.position += Vector3.up * wide;
        Body(body, .3f);
    }

    static void Body(GameObject go, float mass)
    {
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = GameLayers.Debris;
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.linearDamping = .3f;
        rb.angularDamping = 2.5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    }

    static Mesh Splinter()
    {
        Vector3 a = new Vector3(-.02f, 0, -.012f), b = new Vector3(.022f, 0, -.004f), c = new Vector3(-.004f, 0, .024f), up = Vector3.up * .005f;
        var m = new Mesh { name = "Splinter" };
        m.vertices = new[] { a + up, c + up, b + up, a - up, b - up, c - up, a + up, b + up, b - up, a - up, b + up, c + up, c - up, b - up, c + up, a + up, a - up, c - up };
        m.triangles = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 6, 8, 9, 10, 11, 12, 10, 12, 13, 14, 15, 16, 14, 16, 17 };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    void Shape()
    {
        float y0 = height.x, y1 = Mathf.Lerp(height.x, height.y, Level), r1 = Mathf.Lerp(radius.x, radius.y, Level);
        for (int i = 0; i < Sides; i++)
        {
            float a = i * Mathf.PI * 2 / Sides;
            Vector3 d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
            points[i] = points[Sides * 3 + i] = d * radius.x + Vector3.up * y0;
            points[Sides + i] = points[Sides * 2 + i] = d * r1 + Vector3.up * y1;
        }
        points[Sides * 4] = Vector3.up * y1;
        points[Sides * 4 + 1] = Vector3.up * y0;
        mesh.vertices = points;
        mesh.RecalculateBounds();
    }

    public void SetLevel(float level)
    {
        Level = Mathf.Clamp01(level);
        for (int i = 0; i < fills.Length; i++)
        {
            float left = Mathf.Clamp01(Level * fills.Length - (fills.Length - 1 - i));      // the first one is emptied first
            fills[i].gameObject.SetActive(left > .01f);
            fills[i].localScale = new Vector3(Mathf.Lerp(.65f, 1, left), Mathf.Max(.01f, left), Mathf.Lerp(.65f, 1, left));
        }
        if (!liquid) return;
        Shape();
        liquidRenderer.enabled = !Empty;
        if (!foam) return;
        foam.gameObject.SetActive(!Empty);
        float wide = Mathf.Lerp(radius.x, radius.y, Level) * .985f;
        foam.localPosition = Vector3.up * (Mathf.Lerp(height.x, height.y, Level) - .002f);
        foam.localScale = new Vector3(wide, Mathf.Max(.002f, foamHeight * Mathf.Sqrt(Mathf.Min(1, Level * 1.15f))), wide);
    }

    /// Pours some more in; the cup becomes the finished drink once it is full.
    public void Pour(Drink drink, float amount)
    {
        Fill(drink, amount);
        if (Full && OrderManager.Instance) OrderManager.Instance.Prepared(servable, null);      // for the oldest order that wants one
    }

    /// The same for a drink that is none of the restaurant's business.
    public void Fill(Drink drink, float amount)
    {
        if (Empty)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", drink.color);
            liquidRenderer.SetPropertyBlock(block);
            Item.Shatter = Shatter;      // from now on there is something to spill
        }
        SetLevel(Level + amount);
        if (!Full) return;
        servable.product = drink.product;
        servable.ReadyAt = Time.time;
        Item.displayName = drink.product.displayName;
    }
}
