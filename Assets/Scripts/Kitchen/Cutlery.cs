using System.Collections.Generic;
using UnityEngine;

/// Fork and knife for whatever is not eaten with the hands. They are made here, in the colours of the plate they come with.
/// A tool points along z, its upper side is y, and its middle is where the hand holds it.
public static class Cutlery
{
    /// From the hand to the tip.
    public const float Reach = .15f;

    static Mesh forkMesh, knifeMesh, pieceMesh;
    static Material steel, handle, flesh;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget() { forkMesh = knifeMesh = pieceMesh = null; steel = handle = flesh = null; }

    /// Both lie on the rim of this plate, on the side of the guest, each with its handle towards the hand that takes it.
    public static void Lay(Transform dish, Transform plate, out Transform fork, out Transform knife)
    {
        Colours(plate);
        fork = Tool("Fork", forkMesh ? forkMesh : forkMesh = Fork());
        knife = Tool("Knife", knifeMesh ? knifeMesh : knifeMesh = Knife());
        PutBack(dish, plate, fork, knife);
    }

    public static void Spot(Transform dish, bool fork, out Vector3 at, out Quaternion turn)
    {
        at = dish.TransformPoint(fork ? new Vector3(.066f, .0265f, .124f) : new Vector3(-.07f, .0265f, .147f));
        turn = dish.rotation * Quaternion.Euler(0, fork ? -93 : 86, 0);
    }

    public static void PutBack(Transform dish, Transform plate, Transform fork, Transform knife)
    {
        foreach (var t in new[] { fork, knife })
        {
            if (!t) continue;
            Spot(dish, t == fork, out var at, out var turn);
            t.SetPositionAndRotation(at, turn);
            t.SetParent(plate, true);
        }
        if (knife) Roll(knife, 0);
    }

    /// The blade lies flat, and stands upright to cut.
    public static void Roll(Transform knife, float upright) => knife.GetChild(0).localRotation = Quaternion.Euler(0, 0, 90 * (1 - upright));

    static void Colours(Transform plate)
    {
        if (steel) return;
        Material china = null, band = null;
        foreach (var r in plate.GetComponentsInChildren<Renderer>())
            foreach (var m in r.sharedMaterials) if (m) { if (m.name.Contains("Band")) band = m; else china = m; }
        if (!china) china = band;
        steel = new Material(china) { name = "Steel" };
        steel.SetColor("_BaseColor", new Color(.74f, .77f, .8f));
        steel.SetFloat("_Smoothness", .62f);
        steel.SetFloat("_Metallic", .35f);
        flesh = new Material(china) { name = "Fish inside" };
        flesh.SetColor("_BaseColor", new Color(1, .93f, .84f));
        handle = band ? band : china;
    }

    static Transform Tool(string name, Mesh mesh)
    {
        var t = new GameObject(name).transform;
        var shape = new GameObject(name + " Shape");
        shape.transform.SetParent(t, false);
        shape.AddComponent<MeshFilter>().sharedMesh = mesh;
        shape.AddComponent<MeshRenderer>().sharedMaterials = new[] { steel, handle };
        return t;
    }

    /// A bite of fish on the end of the fork: light inside, the colour of the skin on top.
    public static Transform Piece(Transform fork, Color skin)
    {
        if (!pieceMesh)
        {
            var b = new Shape();
            b.Loft(0, false, (-.019f, .013f, .009f, 0), (-.012f, .018f, .012f, 0), (.012f, .017f, .012f, 0), (.019f, .011f, .008f, 0));
            b.Loft(1, false, (-.018f, .012f, .0025f, .0105f), (-.011f, .0175f, .003f, .0125f), (.011f, .0165f, .003f, .0125f), (.018f, .01f, .0025f, .0095f));
            pieceMesh = b.Done("Bite of fish");
        }
        var t = new GameObject("Bite of fish").transform;
        t.SetParent(fork, false);
        t.localPosition = new Vector3(0, -.003f, Reach - .014f);
        t.localRotation = Quaternion.Euler(0, 24, 0);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = pieceMesh;
        var r = t.gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterials = new[] { flesh, flesh };
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", skin);
        r.SetPropertyBlock(block, 1);
        return t;
    }

    static Mesh Fork()
    {
        var b = new Shape();
        b.Loft(1, false, (-.078f, .0065f, .0035f, 0), (-.07f, .0095f, .005f, 0), (-.03f, .008f, .0045f, 0), (.02f, .0062f, .004f, 0));
        b.Loft(0, false, (.02f, .0046f, .0032f, 0), (.07f, .0042f, .003f, .001f), (.086f, .008f, .003f, -.001f), (.098f, .0165f, .0028f, -.003f), (.108f, .0175f, .0026f, -.0035f));
        for (int i = -1; i <= 1; i++) b.Loft(0, false, i * .0135f, (.107f, .004f, .0026f, -.0035f), (.135f, .0036f, .0022f, -.002f), (.15f, .0016f, .0012f, .001f));
        return b.Done("Fork");
    }

    static Mesh Knife()
    {
        var b = new Shape();
        b.Loft(1, true, (-.078f, .006f, .0035f, 0), (-.07f, .009f, .005f, 0), (-.02f, .0085f, .0048f, 0), (.03f, .0068f, .0045f, 0));
        b.Loft(0, true, (.03f, .0055f, .0028f, 0), (.045f, .0085f, .002f, -.003f), (.095f, .0105f, .0018f, -.004f), (.13f, .0085f, .0015f, -.002f), (.15f, .0018f, .001f, .004f));
        return b.Done("Knife");
    }

    /// Rounded bars, given by a few cuts across them.
    class Shape
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<int>[] tris = { new List<int>(), new List<int>() };

        public void Loft(int part, bool upright, params (float z, float wide, float thick, float up)[] cuts) => Loft(part, upright, 0, cuts);

        public void Loft(int part, bool upright, float beside, params (float z, float wide, float thick, float up)[] cuts)
        {
            const int n = 8;
            Vector3 At(int c, int i)
            {
                var q = cuts[c];
                float a = (i + .5f) * Mathf.PI * 2 / n, x = Mathf.Clamp(Mathf.Cos(a) * 1.3f, -1, 1) * q.wide, y = Mathf.Clamp(Mathf.Sin(a) * 1.3f, -1, 1) * q.thick;
                return upright ? new Vector3(y, x + q.up, q.z) : new Vector3(x + beside, y + q.up, q.z);
            }
            for (int c = 0; c + 1 < cuts.Length; c++)
                for (int i = 0; i < n; i++) { Face(At(c, i), At(c + 1, i), At(c + 1, i + 1)); Face(At(c, i), At(c + 1, i + 1), At(c, i + 1)); }
            for (int i = 1; i + 1 < n; i++) { Face(At(0, 0), At(0, i), At(0, i + 1)); int e = cuts.Length - 1; Face(At(e, 0), At(e, i + 1), At(e, i)); }

            void Face(Vector3 a, Vector3 b, Vector3 d)
            {
                if (upright) (b, d) = (d, b);
                int k = v.Count;
                v.Add(a); v.Add(d); v.Add(b);
                tris[part].Add(k); tris[part].Add(k + 1); tris[part].Add(k + 2);
            }
        }

        public Mesh Done(string name)
        {
            var m = new Mesh { name = name, subMeshCount = 2 };
            m.SetVertices(v);
            m.SetUVs(0, v.ConvertAll(p => new Vector2(p.x, p.z) * 4));
            m.SetTriangles(tris[0], 0);
            m.SetTriangles(tris[1], 1);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            // whichever way round the cuts were joined, the outside is outside
            Vector3 c = Vector3.zero;
            float volume = 0;
            for (int i = 0; i < v.Count; i += 3) volume += Vector3.Dot(v[i] - c, Vector3.Cross(v[i + 1] - c, v[i + 2] - c));
            if (volume < 0)
            {
                foreach (var t in tris) for (int i = 0; i < t.Count; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
                m.SetTriangles(tris[0], 0);
                m.SetTriangles(tris[1], 1);
                m.RecalculateNormals();
                m.RecalculateTangents();
            }
            return m;
        }
    }
}
