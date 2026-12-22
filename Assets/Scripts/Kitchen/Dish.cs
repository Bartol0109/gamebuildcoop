using System;
using System.Collections.Generic;
using UnityEngine;

/// One layer of something that was put together by hand.
[Serializable]
public struct DishLayer
{
    public Ingredient ingredient;
    [Tooltip("Seconds it has been on the heat; only matters for meat.")]
    public float heat;
    public float yaw;
    [Range(0, 1), Tooltip("Only for fries: how much oil was still on them.")]
    public float grease;

    public PattyState Doneness => ingredient.cooking ? ingredient.cooking.StateAt(heat) : PattyState.Cooked;
    public string Description => ingredient.needsCooking || ingredient.IsFish ? $"{ingredient.displayName} ({Doneness}, {heat:0}s)" : ingredient.fried ? $"{ingredient.displayName} ({Doneness}, {heat:0}s{(grease > .3f ? ", greasy" : "")})" : ingredient.displayName;
}

/// A finished dish made of exactly what the cook stacked, in that order. It looks like it, breaks into it and is eaten layer and all.
[RequireComponent(typeof(Carryable), typeof(Servable))]
public class Dish : MonoBehaviour
{
    [Tooltip("What it was supposed to be.")]
    public Recipe recipe;
    public MeshCollider body;
    public PhysicsMaterial crumbs;
    [Tooltip("The plate it stands on, and that plate in pieces.")]
    public GameObject plate, plateBroken;
    public float plateSize = 1;

    /// How high the food stands above the table.
    const float PlateTop = .009f;
    Transform china;

    public IReadOnlyList<DishLayer> Layers => layers;

    readonly List<DishLayer> layers = new List<DishLayer>();
    readonly List<GameObject> parts = new List<GameObject>();
    readonly List<Mesh> cut = new List<Mesh>();
    readonly List<(MeshFilter filter, Vector3[] whole)> edible = new List<(MeshFilter, Vector3[])>();
    Carryable item;

    void Awake()
    {
        item = GetComponent<Carryable>();
        item.Shatter = Shatter;
        if (!plate) return;
        china = Instantiate(plate, transform).transform;
        china.name = "Plate";
        china.localScale *= plateSize;
    }

    /// It stands on the table now. The food may be lifted off, the plate stays.
    public void LeavePlate() { if (china) china.SetParent(null, true); }
    /// And back under it, once the food lies there again.
    public void TakePlate() { if (china) china.SetParent(transform, true); }

    // ------------------------------------------------------------------ knife and fork
    /// They come with every fish, on the rim of its plate.
    public Transform Fork { get; private set; }
    public Transform Knife { get; private set; }
    public bool IsFish => layers.Count > 0 && layers[0].ingredient.IsFish;

    /// Whoever had them in the hands lays them down again.
    public void TakeCutlery() { if (china) Cutlery.PutBack(transform, china, Fork, Knife); }

    /// The colour of its skin, the way it was grilled.
    public Color Skin
    {
        get
        {
            var r = parts[0].GetComponentInChildren<Renderer>();
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block, 0);
            return block.isEmpty ? r.sharedMaterials[0].GetColor("_BaseColor") : block.GetColor("_BaseColor");
        }
    }

    float side = 1;
    float Edge(float amount) => Mathf.Lerp(.125f, -.125f, amount);

    /// Which end is eaten first: the one on the side of the fork.
    public void CutFrom(Vector3 left) { if (edible.Count == 0) side = Vector3.Dot(item.visual.right, left) >= 0 ? 1 : -1; }

    void MakeEdible() { if (edible.Count == 0) foreach (var p in parts) foreach (var f in p.GetComponentsInChildren<MeshFilter>()) edible.Add((f, Refine(f))); }

    /// Where the fork goes in for the next bite, and where the knife cuts it off.
    public void NextBite(float from, float to, out Vector3 stab, out Vector3 cut)
    {
        MakeEdible();
        float x0 = side * (Mathf.Min(Edge(from), .105f) + Edge(to)) / 2, x1 = side * Edge(to);
        stab = item.visual.TransformPoint(Top(x0) - Vector3.up * .009f);
        Vector3 c = Top(x1);
        cut = item.visual.TransformPoint(new Vector3(c.x, .017f, c.z));

        Vector3 Top(float x)
        {
            float z = 0, high = .03f;
            int n = 0;
            foreach (var (f, whole) in edible)
            {
                Matrix4x4 m = item.visual.worldToLocalMatrix * f.transform.localToWorldMatrix;
                foreach (var v in whole)
                {
                    Vector3 p = m.MultiplyPoint3x4(v);
                    if (Mathf.Abs(p.x - x) > .014f || p.y < .016f || p.z > .065f) continue;
                    z += p.z;
                    n++;
                    high = Mathf.Max(high, p.y);
                }
            }
            return new Vector3(x, high, n > 0 ? z / n : 0);
        }
    }

    /// Nobody said what is in it, so it is made by the book.
    void Start() { if (layers.Count == 0) Build(recipe.ByTheBook()); }

    void OnDestroy()
    {
        foreach (var m in cut) Destroy(m);
        if (china) Destroy(china.gameObject);
        if (Fork) Destroy(Fork.gameObject);
        if (Knife) Destroy(Knife.gameObject);
    }

    public void Build(IEnumerable<DishLayer> stack)
    {
        foreach (var p in parts) Destroy(p);
        parts.Clear();
        layers.Clear();
        layers.AddRange(stack);
        float height = plate ? PlateTop : 0;
        foreach (var l in layers)
        {
            parts.Add(Part(l, item.visual, height));
            height += l.ingredient.height;
        }

        if (IsFish && china && !Fork)
        {
            Cutlery.Lay(transform, china, out var fork, out var knife);
            (Fork, Knife) = (fork, knife);
        }

        // the body becomes as tall as the stack
        float solid = Mathf.Max(height, .03f), old = body.transform.localPosition.y * 2;
        Vector3 size = body.transform.localScale;
        body.transform.localScale = new Vector3(size.x, size.y * solid / old, size.z);
        body.transform.localPosition = Vector3.up * solid / 2;
        item.height = solid;
        item.Body.centerOfMass = Vector3.up * solid * .42f;
        GetComponent<Servable>().ReadyAt = Time.time;
    }

    static GameObject Part(DishLayer l, Transform parent, float height)
    {
        var p = Instantiate(l.ingredient.model, parent);
        p.name = l.ingredient.displayName;
        p.transform.localPosition = Vector3.up * height;
        p.transform.localRotation = Quaternion.Euler(0, l.yaw, 0) * p.transform.localRotation;
        if (l.ingredient.needsCooking) Patty.Paint(p.transform, l.ingredient.cooking, l.heat);
        if (l.ingredient.IsFish) GrillFish.Paint(p.GetComponentsInChildren<Renderer>(), l.ingredient.cooking, l.heat, false);
        if (l.ingredient.fried)
        {
            var box = p.AddComponent<FriesBox>();
            box.Fill(1);
            box.Tint(l.ingredient.cooking.At(l.heat));
        }
        return p;
    }

    /// Eaten one by one instead of bite by bite.
    public bool IsFries => layers.Count > 0 && layers[0].ingredient.fried;

    /// A single fry of the right colour, for the hand of whoever eats.
    public Transform OneFry()
    {
        var f = Instantiate(layers[0].ingredient.piece, transform.position + transform.up * item.height * .8f, transform.rotation);
        Tint(f, layers[0]);
        return f.transform;
    }

    static void Tint(GameObject fry, DishLayer l)
    {
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", l.ingredient.cooking.At(l.heat));
        foreach (var r in fry.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(block);
    }

    /// The same layers, loose.
    Debris Shatter()
    {
        var root = new GameObject("Broken " + item.displayName);
        root.transform.SetPositionAndRotation(transform.position, transform.rotation);
        float height = plate ? PlateTop : 0;
        if (plateBroken)
        {
            var pieces = Instantiate(plateBroken, root.transform);
            pieces.transform.localScale *= plateSize;
            foreach (var f in pieces.GetComponentsInChildren<MeshFilter>()) Loose(f);
        }
        if (Fork && Knife)
            foreach (var tool in new[] { Fork, Knife })
            {
                var t = Instantiate(tool.gameObject, tool.position, tool.rotation, root.transform);
                Loose(t.GetComponentInChildren<MeshFilter>());
            }
        foreach (var l in layers)
        {
            var p = Part(l, root.transform, height);
            height += l.ingredient.height;
            if (l.ingredient.fried)
            {
                // an empty carton, and the fries everywhere
                p.GetComponent<FriesBox>().Fill(0);
                for (int i = 0; i < 14; i++)
                {
                    var one = Instantiate(l.ingredient.piece, root.transform);
                    one.transform.localPosition = new Vector3((i % 5 - 2) * .02f, .1f + i / 5 * .02f, (i / 5 - 1) * .02f);
                    one.transform.localRotation = Quaternion.Euler(80 + i * 7 % 20, i * 47, 0);
                    Tint(one, l);
                    Loose(one.GetComponentInChildren<MeshFilter>());
                }
            }
            p.layer = GameLayers.Debris;
            Loose(p.GetComponentInChildren<MeshFilter>());
        }

        void Loose(MeshFilter f)
        {
            f.gameObject.layer = GameLayers.Debris;
            var c = f.gameObject.AddComponent<MeshCollider>();
            c.convex = true;
            c.sharedMesh = f.sharedMesh;
            c.sharedMaterial = crumbs;
            var rb = f.gameObject.AddComponent<Rigidbody>();
            rb.mass = .05f;
            rb.linearDamping = .25f;
            rb.angularDamping = 1.2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }
        var debris = root.AddComponent<Debris>();
        debris.scatter = 1.4f;
        return debris;
    }

    // ------------------------------------------------------------------ bites
    /// 0 = untouched, 1 = nothing left. The side facing the guest is pushed back in the shape of teeth.
    public void SetEaten(float amount)
    {
        if (IsFries) { foreach (var p in parts) p.GetComponent<FriesBox>().Fill(1 - amount); return; }
        if (amount >= .999f) { item.visual.gameObject.SetActive(false); return; }
        if (amount <= 0) return;
        MakeEdible();
        bool fish = IsFish;
        float straight = Edge(amount);
        float back = Mathf.Lerp(.155f, -.155f, amount);
        foreach (var (f, whole) in edible)
        {
            Matrix4x4 to = item.visual.worldToLocalMatrix * f.transform.localToWorldMatrix, from = to.inverse;
            var v = new Vector3[whole.Length];
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = to.MultiplyPoint3x4(whole[i]);
                if (fish)
                {
                    // cut with a knife, piece by piece from one end
                    float end = straight + Mathf.Sin(p.z * 70) * .003f;
                    if (p.x * side > end) p.x = end * side;
                    v[i] = from.MultiplyPoint3x4(p);
                    continue;
                }
                float edge = back - .02f + .022f * Mathf.Abs(Mathf.Cos((p.x + amount * .13f) * Mathf.PI / .075f)) + p.x * p.x * 2.2f + Mathf.Sin(p.y * 55) * .005f;
                if (p.z > edge) p.z = edge;
                v[i] = from.MultiplyPoint3x4(p);
            }
            f.sharedMesh.vertices = v;
            f.sharedMesh.RecalculateNormals();
            f.sharedMesh.RecalculateBounds();
        }
    }

    /// A finer copy of the mesh, so there is something to bite into.
    Vector3[] Refine(MeshFilter f)
    {
        var source = f.sharedMesh;
        var v = source.vertices;
        var points = new List<Vector3>();
        var sets = new List<int[]>();
        int rounds = source.triangles.Length / 3 < 260 ? 2 : 1;
        for (int s = 0; s < source.subMeshCount; s++)
        {
            var t = new List<Vector3>();
            foreach (int i in source.GetTriangles(s)) t.Add(v[i]);
            for (int round = 0; round < rounds; round++)
            {
                var next = new List<Vector3>(t.Count * 4);
                for (int i = 0; i < t.Count; i += 3)
                {
                    Vector3 a = t[i], b = t[i + 1], c = t[i + 2], ab = (a + b) / 2, bc = (b + c) / 2, ca = (c + a) / 2;
                    next.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
                }
                t = next;
            }
            var index = new int[t.Count];
            for (int i = 0; i < index.Length; i++) index[i] = points.Count + i;
            points.AddRange(t);
            sets.Add(index);
        }
        var m = new Mesh { name = source.name + " bitten", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(points);
        m.subMeshCount = sets.Count;
        for (int s = 0; s < sets.Count; s++) m.SetTriangles(sets[s], s);
        cut.Add(m);
        f.sharedMesh = m;
        return points.ToArray();
    }
}
