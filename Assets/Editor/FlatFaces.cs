using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// Two faces of different colours in exactly the same place flicker, because the graphics card can't tell which one is in front.
/// Every imported model is searched for such faces, and the smaller part of the two is raised by a hair (2 mm), so it always wins.
public class FlatFaces : AssetPostprocessor
{
    const float Raise = .0022f, Same = .0017f, Cell = .4f, Smallest = 6e-5f;

    struct Face { public int mesh, part, look; public int a, b, c; public Vector3 pa, pb, pc, normal; public float depth; }

    public override uint GetVersion() => 4;

    void OnPostprocessModel(GameObject model)
    {
        if (!assetPath.StartsWith("Assets/Models/") || assetPath.EndsWith("/Land.fbx") || assetPath.EndsWith("/CafeLand.fbx") || assetPath.EndsWith("/CafeSea.fbx") || assetPath.EndsWith("/CafeFar.fbx")) return;      // the layers of the ground have their own heights
        var filters = model.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh && f.TryGetComponent(out MeshRenderer _)).ToArray();
        if (filters.Select(f => f.sharedMesh).Distinct().Count() != filters.Length) return;
        var points = filters.Select(f => f.sharedMesh.vertices.Select(v => f.transform.localToWorldMatrix.MultiplyPoint3x4(v)).ToArray()).ToArray();
        var parts = new List<int>();
        var partOf = new int[filters.Length][];
        for (int m = 0; m < filters.Length; m++) partOf[m] = Parts(points[m], filters[m].sharedMesh.triangles, parts);
        // measured once: what is smaller has to stay smaller, or two pieces would climb over each other for ever
        var size = new float[parts.Count];
        for (int m = 0; m < filters.Length; m++)
        {
            var t = filters[m].sharedMesh.triangles;
            for (int i = 0; i < t.Length; i += 3) size[partOf[m][t[i]]] += Vector3.Cross(points[m][t[i + 1]] - points[m][t[i]], points[m][t[i + 2]] - points[m][t[i]]).magnitude;
        }
        for (int i = 0; i < size.Length; i++) size[i] = Mathf.Round(size[i] * 1000) + i * .0001f;
        var moved = new HashSet<int>();
        for (int round = 0; round < 10 && Round(filters, points, partOf, size, moved); round++) { }
        foreach (int m in moved)
        {
            var back = filters[m].transform.worldToLocalMatrix;
            filters[m].sharedMesh.SetVertices(points[m].Select(p => back.MultiplyPoint3x4(p)).ToArray());
            filters[m].sharedMesh.RecalculateBounds();
        }
    }

    /// Which separate piece (board, knob, label...) every corner belongs to.
    static int[] Parts(Vector3[] p, int[] tris, List<int> all)
    {
        var spot = new Dictionary<Vector3Int, int>();
        var weld = p.Select((v, i) => { var key = Vector3Int.RoundToInt(v * 5000); if (!spot.TryGetValue(key, out int at)) spot[key] = at = i; return at; }).ToArray();
        var parent = Enumerable.Range(0, p.Length).ToArray();
        int Root(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
        for (int t = 0; t < tris.Length; t += 3) { parent[Root(weld[tris[t + 1]])] = Root(weld[tris[t]]); parent[Root(weld[tris[t + 2]])] = Root(weld[tris[t]]); }
        var number = new Dictionary<int, int>();
        return weld.Select(i => { int r = Root(i); if (!number.TryGetValue(r, out int n)) { number[r] = n = all.Count; all.Add(n); } return n; }).ToArray();
    }

    static bool Round(MeshFilter[] filters, Vector3[][] points, int[][] partOf, float[] size, HashSet<int> moved)
    {
        var faces = new List<Face>();
        var looks = new List<Material>();
        for (int m = 0; m < filters.Length; m++)
        {
            var mesh = filters[m].sharedMesh;
            var materials = filters[m].GetComponent<MeshRenderer>().sharedMaterials;
            for (int s = 0; s < mesh.subMeshCount && s < materials.Length; s++)
            {
                int look = looks.IndexOf(materials[s]);
                if (look < 0) { look = looks.Count; looks.Add(materials[s]); }
                var t = mesh.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                {
                    var f = new Face { mesh = m, look = look, part = partOf[m][t[i]], a = t[i], b = t[i + 1], c = t[i + 2], pa = points[m][t[i]], pb = points[m][t[i + 1]], pc = points[m][t[i + 2]] };
                    Vector3 n = Vector3.Cross(f.pb - f.pa, f.pc - f.pa);
                    if (n.magnitude < Smallest) continue;
                    f.normal = n.normalized;
                    f.depth = Vector3.Dot(f.normal, f.pa);
                    faces.Add(f);
                }
            }
        }
        var cells = new Dictionary<(int, int, int, int), List<int>>();
        for (int i = 0; i < faces.Count; i++)
        {
            var f = faces[i];
            Vector3 low = Vector3.Min(f.pa, Vector3.Min(f.pb, f.pc)) - Vector3.one * .001f, high = Vector3.Max(f.pa, Vector3.Max(f.pb, f.pc)) + Vector3.one * .001f, n = f.normal, u = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
            int way = u.y >= u.x && u.y >= u.z ? n.y > 0 ? 0 : 1 : u.x >= u.z ? n.x > 0 ? 2 : 3 : n.z > 0 ? 4 : 5;
            for (int x = Mathf.FloorToInt(low.x / Cell); x <= Mathf.FloorToInt(high.x / Cell); x++)
            for (int y = Mathf.FloorToInt(low.y / Cell); y <= Mathf.FloorToInt(high.y / Cell); y++)
            for (int z = Mathf.FloorToInt(low.z / Cell); z <= Mathf.FloorToInt(high.z / Cell); z++)
            {
                if (!cells.TryGetValue((x, y, z, way), out var list)) cells[(x, y, z, way)] = list = new List<int>();
                list.Add(i);
            }
        }
        // what goes up: a piece, in the direction of one of its faces
        var alone = new Dictionary<(int mesh, int corner), Vector3>();
        var up = new Dictionary<(int part, Vector3Int way, int depth), (Face face, float by)>();
        foreach (var list in cells.Values)
            for (int i = 0; i < list.Count; i++)
            for (int j = i + 1; j < list.Count; j++)
            {
                Face f = faces[list[i]], g = faces[list[j]];
                if (f.look == g.look || Vector3.Dot(f.normal, g.normal) < .9998f) continue;
                float Gap(Vector3 p) => Mathf.Abs(Vector3.Dot(f.normal, p) - f.depth);
                if (Gap(g.pa) > Same || Gap(g.pb) > Same || Gap(g.pc) > Same || Overlap(f, g) < 5e-5f) continue;
                if (size[g.part] < size[f.part] || f.part == g.part && Area(g) < Area(f)) (f, g) = (g, f);      // f is the smaller one
                float by = Raise + Vector3.Dot(f.normal, g.pa) - f.depth;
                if (f.part == g.part) { foreach (int corner in new[] { f.a, f.b, f.c }) alone[(f.mesh, corner)] = f.normal * by; continue; }
                var key = (f.part, Vector3Int.RoundToInt(f.normal * 50), Mathf.RoundToInt(f.depth * 2000));
                if (!up.TryGetValue(key, out var old) || old.by < by) up[key] = (f, by);
            }
        foreach (var (key, (face, by)) in up)
        {
            var p = points[face.mesh];
            var of = partOf[face.mesh];
            moved.Add(face.mesh);
            for (int i = 0; i < p.Length; i++)
                if (of[i] == key.part && Mathf.Abs(Vector3.Dot(face.normal, p[i]) - face.depth) < .0004f) p[i] += face.normal * by;
        }
        foreach (var (key, by) in alone) { points[key.mesh][key.corner] += by; moved.Add(key.mesh); }
        return up.Count + alone.Count > 0;
    }

    static float Area(Face f) => Vector3.Cross(f.pb - f.pa, f.pc - f.pa).magnitude;

    static float Overlap(Face f, Face g)
    {
        Vector3 u = (f.pb - f.pa).normalized, v = Vector3.Cross(f.normal, u);
        Vector2 On(Vector3 p) => new Vector2(Vector3.Dot(p - f.pa, u), Vector3.Dot(p - f.pa, v));
        var shape = new List<Vector2> { On(f.pa), On(f.pb), On(f.pc) };
        var cut = new[] { On(g.pa), On(g.pb), On(g.pc) };
        for (int e = 0; e < 3 && shape.Count > 0; e++)
        {
            Vector2 a = cut[e], d = cut[(e + 1) % 3] - a;
            float Inside(Vector2 p) => d.x * (p.y - a.y) - d.y * (p.x - a.x);
            var next = new List<Vector2>();
            for (int i = 0; i < shape.Count; i++)
            {
                Vector2 p = shape[i], q = shape[(i + 1) % shape.Count];
                float ip = Inside(p), iq = Inside(q);
                if (ip >= 0) next.Add(p);
                if (ip >= 0 != iq >= 0) next.Add(Vector2.Lerp(p, q, ip / (ip - iq)));
            }
            shape = next;
        }
        float area = 0;
        for (int i = 0; i < shape.Count; i++) { Vector2 p = shape[i], q = shape[(i + 1) % shape.Count]; area += p.x * q.y - p.y * q.x; }
        return Mathf.Abs(area) / 2;
    }
}
