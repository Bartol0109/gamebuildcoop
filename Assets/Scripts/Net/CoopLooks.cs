using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// Describes what something looks like to a game that doesn't have it: which meshes with which materials, and where.
/// Both games were built from the same files, so a short number for each is enough. What was made while playing (a burger with a bite
/// out of it, the juice in a glass) is unknown on the other side, which then asks for it once.
public class CoopLooks
{
    const uint Seed = 2166136261;
    static uint Mix(uint h, uint v) { unchecked { return (h ^ v) * 16777619; } }
    static uint Mix(uint h, float v, float step) => Mix(h, (uint)Mathf.RoundToInt(v / step));

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Smooth = Shader.PropertyToID("_Smoothness"), Metal = Shader.PropertyToID("_Metallic"), BaseMap = Shader.PropertyToID("_BaseMap");

    // ------------------------------------------------------------------ a number for everything
    readonly Dictionary<Object, uint> names = new Dictionary<Object, uint>();
    readonly Dictionary<uint, Mesh> meshes = new Dictionary<uint, Mesh>();
    readonly Dictionary<uint, Material> materials = new Dictionary<uint, Material>();

    /// Everything that is loaded by now.
    public CoopLooks()
    {
        foreach (var m in Resources.FindObjectsOfTypeAll<Mesh>()) meshes[Key(m)] = m;
        foreach (var m in Resources.FindObjectsOfTypeAll<Material>()) materials[Key(m)] = m;
    }

    uint Name(Object o)
    {
        if (names.TryGetValue(o, out uint h)) return h;
        if (names.Count > 4000) names.Clear();
        h = Seed;
        foreach (char c in o.name.Replace(" (Instance)", "")) h = Mix(h, c);
        return names[o] = h;
    }

    uint Key(Mesh m)
    {
        var b = m.bounds;
        const float step = .02f;
        uint h = Mix(Name(m), (uint)m.vertexCount);
        for (int i = 0; i < 3; i++) h = Mix(Mix(h, b.size[i], step), b.center[i], step);
        return h;
    }

    uint Key(Material m)
    {
        uint h = Name(m);
        if (!m.HasProperty(BaseColor)) return h;
        Color c = m.GetColor(BaseColor);
        for (int i = 0; i < 4; i++) h = Mix(h, c[i], .02f);
        return h;
    }

    // ------------------------------------------------------------------ telling
    static readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
    static readonly List<Material> worn = new List<Material>();
    static MaterialPropertyBlock block;
    const int MostParts = 200;

    static readonly List<(MeshRenderer renderer, Mesh mesh)> parts = new List<(MeshRenderer, Mesh)>();

    static void Collect(Transform root)
    {
        parts.Clear();
        root.GetComponentsInChildren(false, renderers);
        foreach (var r in renderers)
            if (r.enabled && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh && parts.Count < MostParts) parts.Add((r, f.sharedMesh));
    }

    /// Changes when it looks different.
    public uint Sum(Transform root)
    {
        Collect(root);
        root.GetPositionAndRotation(out var at, out var turn);
        var back = Quaternion.Inverse(turn);
        uint h = Seed;
        foreach (var (r, mesh) in parts)
        {
            var t = r.transform;
            Vector3 p = back * (t.position - at), s = t.lossyScale;
            Quaternion q = back * t.rotation;
            h = Mix(h, Key(mesh));
            for (int i = 0; i < 3; i++) h = Mix(Mix(h, p[i], .004f), s[i], .04f);
            if (q.w < 0) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            for (int i = 0; i < 3; i++) h = Mix(h, q[i], .02f);
            h = Tint(r, out var c) ? Mix(h, (uint)(c.r << 16 | c.g << 8 | c.b) >> 2) : h;
        }
        return h;
    }

    static bool Tint(MeshRenderer r, out Color32 c)
    {
        c = default;
        if (!r.HasPropertyBlock()) return false;
        block ??= new MaterialPropertyBlock();
        r.GetPropertyBlock(block);
        if (!block.HasColor(BaseColor)) { r.GetPropertyBlock(block, 0); if (!block.HasColor(BaseColor)) return false; }
        c = block.GetColor(BaseColor);
        return true;
    }

    public void Write(BinaryWriter w, Transform root)
    {
        Collect(root);
        root.GetPositionAndRotation(out var at, out var turn);
        var back = Quaternion.Inverse(turn);
        w.Write((byte)parts.Count);
        foreach (var (r, mesh) in parts)
        {
            uint k = Key(mesh);
            meshes[k] = mesh;
            w.Write(k);
            var t = r.transform;
            w.Near(back * (t.position - at));
            w.Turn(back * t.rotation);
            w.Write(t.lossyScale);
            r.GetSharedMaterials(worn);
            int n = Mathf.Min(worn.Count, 255);
            w.Write((byte)n);
            for (int i = 0; i < n; i++)
            {
                if (!worn[i]) { w.Write(0u); continue; }
                k = Key(worn[i]);
                materials[k] = worn[i];
                w.Write(k);
            }
            bool tinted = Tint(r, out var c);
            w.Write(tinted);
            if (tinted) { w.Write(c.r); w.Write(c.g); w.Write(c.b); }
        }
    }

    // ------------------------------------------------------------------ something the other side doesn't have
    /// False if it is gone, or too large to send.
    public bool Explain(uint key, bool mesh, BinaryWriter w)
    {
        if (!mesh)
        {
            if (!materials.TryGetValue(key, out var m) || !m) return false;
            w.Write(m.shader.name);
            Color c = m.HasProperty(BaseColor) ? m.GetColor(BaseColor) : Color.white;
            for (int i = 0; i < 4; i++) w.Write(c[i]);
            w.Write(m.HasProperty(Smooth) ? m.GetFloat(Smooth) : .3f);
            w.Write(m.HasProperty(Metal) ? m.GetFloat(Metal) : 0);
            return true;
        }
        if (!meshes.TryGetValue(key, out var shape) || !shape || !shape.isReadable || shape.vertexCount > 20000) { Debug.LogWarning("Coop: can't describe the mesh " + (shape ? shape.name : "that is gone")); return false; }
        var v = shape.vertices;
        w.Write(v.Length);
        foreach (var p in v) w.Near(p);
        w.Write((byte)shape.subMeshCount);
        for (int s = 0; s < shape.subMeshCount; s++)
        {
            var t = shape.GetTriangles(s);
            bool row = true;
            for (int i = 1; i < t.Length && row; i++) row = t[i] == t[i - 1] + 1;
            w.Write(t.Length);
            w.Write(row);
            if (row) w.Write(t.Length > 0 ? t[0] : 0); else foreach (int i in t) w.Write((ushort)i);
        }
        return true;
    }

    public void Learn(uint key, bool mesh, BinaryReader r)
    {
        if (!mesh)
        {
            string shader = r.ReadString();
            var c = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            Material like = null;
            foreach (var m in materials.Values) if (m && m.shader.name == shader) { like = m; if (c.a < 1 == m.renderQueue > 2600) break; }
            if (!like) return;
            var made = new Material(like) { name = "Coop material" };
            if (made.HasProperty(BaseMap)) made.SetTexture(BaseMap, null);
            made.SetColor(BaseColor, c);
            made.SetFloat(Smooth, r.ReadSingle());
            made.SetFloat(Metal, r.ReadSingle());
            materials[key] = made;
            return;
        }
        var v = new Vector3[r.ReadInt32()];
        for (int i = 0; i < v.Length; i++) v[i] = r.Near();
        var shape = new Mesh { name = "Coop mesh", vertices = v };
        shape.subMeshCount = r.ReadByte();
        for (int s = 0; s < shape.subMeshCount; s++)
        {
            var t = new int[r.ReadInt32()];
            bool row = r.ReadBoolean();
            int from = row ? r.ReadInt32() : 0;
            for (int i = 0; i < t.Length; i++) t[i] = row ? from + i : r.ReadUInt16();
            shape.SetTriangles(t, s);
        }
        shape.RecalculateNormals();
        shape.RecalculateBounds();
        meshes[key] = shape;
    }

    // ------------------------------------------------------------------ showing
    public class Part { public GameObject go; public MeshFilter filter; public MeshRenderer renderer; }

    /// Dresses 'root'. What is still unknown is added to 'missing', and until it comes the part looks as before.
    public void Read(BinaryReader r, Transform root, List<Part> has, List<(uint key, bool mesh)> missing)
    {
        int n = r.ReadByte();
        block ??= new MaterialPropertyBlock();
        for (int i = 0; i < n; i++)
        {
            if (has.Count == i)
            {
                var go = new GameObject("Part", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root, false);
                has.Add(new Part { go = go, filter = go.GetComponent<MeshFilter>(), renderer = go.GetComponent<MeshRenderer>() });
            }
            var p = has[i];
            p.go.SetActive(true);
            uint k = r.ReadUInt32();
            if (meshes.TryGetValue(k, out var mesh) && mesh) p.filter.sharedMesh = mesh; else missing.Add((k, true));
            p.go.transform.SetLocalPositionAndRotation(r.Near(), r.Turn());
            p.go.transform.localScale = r.Vector();
            var wear = new Material[r.ReadByte()];
            for (int m = 0; m < wear.Length; m++)
            {
                k = r.ReadUInt32();
                if (k == 0) continue;
                if (materials.TryGetValue(k, out var known) && known) wear[m] = known; else missing.Add((k, false));
            }
            p.renderer.sharedMaterials = wear;
            if (!r.ReadBoolean()) { p.renderer.SetPropertyBlock(null); continue; }
            block.Clear();
            block.SetColor(BaseColor, new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), 255));
            p.renderer.SetPropertyBlock(block);
        }
        for (int i = n; i < has.Count; i++) has[i].go.SetActive(false);
    }
}
