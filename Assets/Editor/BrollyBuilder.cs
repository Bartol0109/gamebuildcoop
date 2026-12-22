using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// The umbrella people carry in the rain: eight panels in two colours, ribs, a stick and a hooked handle.
public static partial class PlayerSceneBuilder
{
    const string BrollyPath = Prefabs + "Guests/Hand Umbrella.prefab", BrollyMeshes = Prefabs + "Guests/Hand Umbrella.asset";

    static Brolly HandUmbrella()
    {
        AssetDatabase.DeleteAsset(BrollyMeshes);
        var canopy = Canopy();
        AssetDatabase.CreateAsset(canopy, BrollyMeshes);
        var stick = Tube("Stick", new[] { new Vector3(0, -.5f, 0), new Vector3(0, .5f, 0) }, .0085f, 6);
        var hook = new List<Vector3> { new Vector3(0, .13f, 0), Vector3.zero };
        for (int i = 1; i <= 6; i++) { float a = i / 6f * Mathf.PI * 1.05f; hook.Add(new Vector3(0, -Mathf.Sin(a) * .04f, .04f - Mathf.Cos(a) * .04f)); }
        var grip = Tube("Grip", hook.ToArray(), .0155f, 7);
        AssetDatabase.AddObjectToAsset(stick, canopy);
        AssetDatabase.AddObjectToAsset(grip, canopy);

        Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
        var metal = Paint("BrollyMetal", Hex("59616B"), smooth: .45f);
        var wood = Paint("BrollyHandle", Hex("7A4A2A"), smooth: .3f);
        var root = new GameObject("Hand Umbrella");
        var b = root.AddComponent<Brolly>();
        var colours = new List<Material>();
        foreach (var (name, one, two) in new[] { ("Red", "D9433B", "F6EEDD"), ("Navy", "2C4A7C", "2C4A7C"), ("Yellow", "F5BC2F", "F5BC2F"), ("Teal", "2E9C94", "F6EEDD"), ("Plum", "7C4B8E", "9A66AB"), ("Green", "4F8F4B", "74B05F"), ("Pink", "EE86A0", "FBE3E4") })
        {
            colours.Add(Paint($"Brolly{name}A", Hex(one), smooth: .12f));
            colours.Add(Paint($"Brolly{name}B", Hex(two), smooth: .12f));
        }
        b.colours = colours.ToArray();
        MeshRenderer Part(string name, Mesh m, params Material[] mats)
        {
            var t = Child(name, root.transform);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            return r;
        }
        b.cloth = Part("Canopy", canopy, colours[0], colours[1], metal);
        b.canopy = b.cloth.transform;
        b.stick = Part("Stick", stick, metal).transform;
        b.grip = Part("Grip", grip, wood).transform;
        b.Snap(true);
        b.Hold(Vector3.zero, Quaternion.identity, .7f, true, 1);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, BrollyPath);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab.GetComponent<Brolly>();
    }

    /// The top is at 0, the rim hangs below it. Flat faces, inside and outside.
    static Mesh Canopy()
    {
        const int panels = 8;
        (float r, float y)[] ribs = { (.012f, 0), (.23f, -.03f), (.44f, -.1f), (.61f, -.215f) };
        var v = new List<Vector3>();
        var parts = new[] { new List<int>(), new List<int>(), new List<int>() };
        Vector3 P(float angle, float r, float y) => new Vector3(Mathf.Sin(angle) * r, y, Mathf.Cos(angle) * r);
        void Tri(List<int> part, Vector3 a, Vector3 b, Vector3 c) { foreach (var p in new[] { a, b, c }) { part.Add(v.Count); v.Add(p); } }
        // towards 'outside'
        void Face(List<int> part, Vector3 a, Vector3 b, Vector3 c, Vector3 outside) { if (Vector3.Dot(Vector3.Cross(b - a, c - a), outside) > 0) Tri(part, a, b, c); else Tri(part, a, c, b); }
        for (int i = 0; i < panels; i++)
        {
            float a = i * 2 * Mathf.PI / panels, c = (i + 1) * 2 * Mathf.PI / panels, m = (a + c) / 2;
            for (int k = 0; k + 1 < ribs.Length; k++)
            {
                bool rim = k + 2 == ribs.Length;
                var (r0, y0) = ribs[k];
                var (r1, y1) = ribs[k + 1];
                float flat = Mathf.Cos(Mathf.PI / panels);
                Vector3 a0 = P(a, r0, y0), c0 = P(c, r0, y0), a1 = P(a, r1, y1), c1 = P(c, r1, y1);
                // between the ribs the rim is drawn in and up
                Vector3 m1 = rim ? P(m, r1 * flat * .95f, y1 + .035f) : (a1 + c1) / 2;
                Vector3 up = P(m, 1, 0) * .3f + Vector3.up;
                foreach (float side in new[] { 1f, -1f })
                {
                    Vector3 off = side > 0 ? Vector3.zero : Vector3.down * .003f;
                    Face(parts[i % 2], a0 + off, a1 + off, m1 + off, up * side);
                    Face(parts[i % 2], a0 + off, m1 + off, c0 + off, up * side);
                    Face(parts[i % 2], c0 + off, m1 + off, c1 + off, up * side);
                }
                // the rib under the seam
                Vector3 across = P(a + Mathf.PI / 2, .004f, 0), low = Vector3.down * .011f, at0 = a0 + Vector3.down * .004f, at1 = a1 + Vector3.down * .004f;
                Face(parts[2], at0 + across, at1 + across, at1 + low, across + Vector3.down * .004f);
                Face(parts[2], at0 + across, at1 + low, at0 + low, across + Vector3.down * .004f);
                Face(parts[2], at0 - across, at1 - across, at1 + low, -across + Vector3.down * .004f);
                Face(parts[2], at0 - across, at1 + low, at0 + low, -across + Vector3.down * .004f);
            }
        }
        var mesh = new Mesh { name = "Canopy", vertices = v.ToArray(), subMeshCount = 3 };
        for (int i = 0; i < 3; i++) mesh.SetTriangles(parts[i], i);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static Mesh Tube(string name, Vector3[] path, float radius, int sides)
    {
        var v = new List<Vector3>();
        Vector3 Ring(int i, int k)
        {
            Vector3 along = (path[Mathf.Min(i + 1, path.Length - 1)] - path[Mathf.Max(i - 1, 0)]).normalized, x = Vector3.right, y = Vector3.Cross(along, x);
            float a = k * 2 * Mathf.PI / sides;
            return path[i] + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * radius;
        }
        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outside) { v.Add(a); if (Vector3.Dot(Vector3.Cross(b - a, c - a), outside) > 0) { v.Add(b); v.Add(c); } else { v.Add(c); v.Add(b); } }
        for (int k = 0; k < sides; k++)
        {
            for (int i = 0; i + 1 < path.Length; i++)
            {
                Vector3 a = Ring(i, k), b = Ring(i, k + 1), c = Ring(i + 1, k), d = Ring(i + 1, k + 1), outside = (a + b + c + d) / 4 - (path[i] + path[i + 1]) / 2;
                Tri(a, b, d, outside);
                Tri(a, d, c, outside);
            }
            Tri(path[0], Ring(0, k), Ring(0, k + 1), path[0] - path[1]);
            Tri(path[^1], Ring(path.Length - 1, k), Ring(path.Length - 1, k + 1), path[^1] - path[^2]);
        }
        var t = new int[v.Count];
        for (int i = 0; i < t.Length; i++) t[i] = i;
        var m = new Mesh { name = name, vertices = v.ToArray(), triangles = t };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }
}
