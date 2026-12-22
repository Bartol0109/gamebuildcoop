using System.Collections.Generic;
using UnityEngine;

/// Fingers with two joints each and a thumb of its own. The models have them as one piece: the joints are added when the game starts,
/// once for every body, so that nothing about the models has to change.
public partial class Guest
{
    const int Fingers = 3;
    /// Along a finger from the knuckle to the joint in its middle, and half as thick as it is.
    const float Knuckle = .062f, FingerFlesh = .018f, PalmReach = .085f;
    /// The thumb, in the right hand: where it starts and where it ends, measured from the wrist. Its palm faces -x and the fingers point down.
    static readonly Vector3 thumbRoot = new Vector3(-.006f, -.056f, .05f), thumbTip = new Vector3(-.02f, -.096f, .108f);
    /// Where the tips of thumb and first finger meet when they hold something small.
    static readonly Vector3 pinchSpot = new Vector3(-.08f, -.052f, .066f);

    class HandBones
    {
        public readonly Transform[] root = new Transform[Fingers], middle = new Transform[Fingers];
        public readonly Quaternion[] fan = new Quaternion[Fingers];
        public Transform thumb, thumbMiddle;
        public Vector2 bend;
        public float pinch, fist, point;
        public bool known;
    }

    readonly HandBones handR = new HandBones(), handL = new HandBones();

    static readonly Dictionary<Mesh, Mesh> withFingers = new Dictionary<Mesh, Mesh>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ForgetHands() => withFingers.Clear();

    static Vector3 Mirror(Vector3 v, float side) => new Vector3(v.x * side, v.y, v.z);
    /// Middle of the root of a finger, from the wrist; the outer ones spread.
    static Vector3 FingerRoot(int i) => new Vector3(0, -PalmReach, (1 - i) * .043f);
    static Vector3 FingerWay(int i) => new Vector3(0, -1, (1 - i) * .2f).normalized;

    void GrowFingers()
    {
        var skin = GetComponentInChildren<SkinnedMeshRenderer>();
        if (!skin || !skin.sharedMesh || !skin.sharedMesh.isReadable || !armR.tip || !armL.tip) return;
        var bones = new List<Transform>(skin.bones);
        if (bones.Count != skin.sharedMesh.bindposeCount) return;        // some sellers were copied with other bones: they keep their simple hands
        int first = bones.Count, endR = bones.IndexOf(armR.end), endL = bones.IndexOf(armL.end), tipR = bones.IndexOf(armR.tip), tipL = bones.IndexOf(armL.tip);
        if (endR < 0 || endL < 0 || tipR < 0 || tipL < 0) return;
        Add(armR, handR);
        Add(armL, handL);
        if (!withFingers.TryGetValue(skin.sharedMesh, out var mesh)) withFingers[skin.sharedMesh] = mesh = Joined(skin.sharedMesh, first, endR, tipR, endL, tipL);
        var box = skin.localBounds;
        skin.sharedMesh = null;
        skin.bones = bones.ToArray();
        skin.sharedMesh = mesh;
        skin.localBounds = box;

        void Add(Limb limb, HandBones hand)
        {
            for (int i = 0; i < Fingers; i++)
            {
                hand.fan[i] = Quaternion.FromToRotation(Vector3.down, FingerWay(i));
                hand.root[i] = New("Finger" + i, limb.tip, FingerRoot(i) - Vector3.down * PalmReach, hand.fan[i]);
                hand.middle[i] = New("Middle" + i, hand.root[i], Vector3.down * Knuckle, Quaternion.identity);
            }
            hand.thumb = New("Thumb", limb.end, Mirror(thumbRoot, limb.side), Quaternion.identity);
            hand.thumbMiddle = New("ThumbMiddle", hand.thumb, Mirror((thumbTip - thumbRoot) * .52f, limb.side), Quaternion.identity);
        }

        Transform New(string name, Transform parent, Vector3 at, Quaternion turn)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            t.localRotation = turn;
            bones.Add(t);
            return t;
        }
    }

    /// The same body, cut across where fingers bend, and with every finger on its own bones.
    static Mesh Joined(Mesh from, int first, int endR, int tipR, int endL, int tipL)
    {
        var v = new List<Vector3>(); from.GetVertices(v);
        var n = new List<Vector3>(); from.GetNormals(n);
        var uv = new List<Vector2>(); from.GetUVs(0, uv);
        var rest = new List<Vector4>(); from.GetUVs(1, rest);
        var way = new List<Vector3>(); from.GetUVs(2, way);
        var w = new List<BoneWeight>(from.boneWeights);
        var bind = new List<Matrix4x4>(from.bindposes);
        var tris = new List<int>(from.triangles);

        foreach (float side in new[] { 1f, -1f })
        {
            int end = side > 0 ? endR : endL, tip = side > 0 ? tipR : tipL;
            Matrix4x4 local = bind[end];
            // only the hand is gone through again and again, not the whole body
            var inHand = new bool[v.Count];
            for (int i = 0; i < inHand.Length; i++) inHand[i] = Of(w[i], tip) + Of(w[i], end) > .5f;
            var others = new List<int>(tris.Count);
            var hand = new List<int>();
            for (int t = 0; t < tris.Count; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                var to = (inHand[a] ? 1 : 0) + (inHand[b] ? 1 : 0) + (inHand[c] ? 1 : 0) > 1 ? hand : others;
                to.Add(a); to.Add(b); to.Add(c);
            }
            tris = hand;
            foreach (float along in new[] { .034f, .05f, .062f, .074f, .09f }) Cut(p => -(p.y + PalmReach) - along, true);
            foreach (float along in new[] { .012f, .024f, .034f, .044f }) Cut(p => Vector3.Dot(Mirror(p, side) - thumbRoot, (thumbTip - thumbRoot).normalized) - along, false);

            tris.AddRange(others);

            void Cut(System.Func<Vector3, float> over, bool finger)
            {
                var made = new Dictionary<(int, int), int>();
                var result = new List<int>(tris.Count + 300);
                for (int t = 0; t < tris.Count; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    float A = Over(a), B = Over(b), C = Over(c);
                    // decided edge by edge, so that the triangles on both sides of an edge always agree and nothing tears open
                    bool ab = Split(a, b, A, B), bc = Split(b, c, B, C), ca = Split(c, a, C, A);
                    for (int k = 0; k < 2 && !(ab && !bc); k++) { (a, b, c) = (b, c, a); (A, B, C) = (B, C, A); (ab, bc, ca) = (bc, ca, ab); }
                    if (!ab) { Keep(a, b, c); continue; }
                    int m = Between(a, b, A, B);
                    if (!ca) { Keep(a, m, c); Keep(m, b, c); continue; }
                    int o = Between(a, c, A, C);
                    Keep(a, m, o);
                    Keep(m, b, c);
                    Keep(m, c, o);
                }
                tris = result;

                float Over(int i) { float d = over(local.MultiplyPoint3x4(v[i])); return Mathf.Abs(d) < .0005f ? 0 : d; }
                bool Split(int x, int y, float X, float Y) => X * Y < 0 && Mine(x) && Mine(y);
                bool Mine(int i)
                {
                    float share = Of(w[i], tip);
                    if (finger) return share + Of(w[i], end) > .5f;
                    return share < .05f && Of(w[i], end) > .5f && Vector3.Dot(Mirror(local.MultiplyPoint3x4(v[i]), side) - thumbRoot, thumbTip - thumbRoot) > -.001f;
                }
                void Keep(int x, int y, int z) { result.Add(x); result.Add(y); result.Add(z); }
                int Between(int x, int y, float X, float Y)
                {
                    if (x > y) { (x, y) = (y, x); (X, Y) = (Y, X); }
                    float k = X / (X - Y);
                    var key = (x, y);
                    if (made.TryGetValue(key, out int i)) return i;
                    made[key] = i = v.Count;
                    v.Add(Vector3.Lerp(v[x], v[y], k));
                    n.Add(Vector3.Slerp(n[x], n[y], k).normalized);
                    if (uv.Count > 0) uv.Add(uv[x]);
                    if (rest.Count > 0) { var r = Vector4.Lerp(rest[x], rest[y], k); r.w = rest[x].w; rest.Add(r); }
                    if (way.Count > 0) way.Add(Vector3.Slerp(way[x], way[y], k).normalized);
                    w.Add(finger ? new BoneWeight { boneIndex0 = tip, weight0 = 1 } : w[x]);
                    return i;
                }
            }
        }

        const int each = Fingers * 2 + 2;
        for (int i = 0; i < v.Count; i++)
        {
            var q = w[i];
            for (int h = 0; h < 2; h++)
            {
                int end = h == 0 ? endR : endL, tip = h == 0 ? tipR : tipL, mine = first + h * each;
                float side = h == 0 ? 1 : -1, share = Of(q, tip);
                if (share < .001f && Of(q, end) < .001f) continue;
                Vector3 p = Mirror(bind[end].MultiplyPoint3x4(v[i]), side);
                if (share > .001f)
                {
                    int f = p.z > .021f ? 0 : p.z < -.021f ? 2 : 1;
                    float bent = Smooth01(.042f, .082f, Vector3.Dot(p - FingerRoot(f), FingerWay(f)));
                    w[i] = Replace(q, tip, mine + f * 2, share * (1 - bent), mine + f * 2 + 1, share * bent);
                }
                else
                {
                    Vector3 axis = (thumbTip - thumbRoot).normalized, off = p - thumbRoot;
                    float along = Vector3.Dot(off, axis);
                    if ((off - axis * along).magnitude > .034f) continue;
                    float hold = Of(q, end), k = Smooth01(.004f, .026f, along), bent = Smooth01(.022f, .046f, along);
                    if (k <= 0) continue;
                    w[i] = Replace(q, end, mine + Fingers * 2, hold * k * (1 - bent), mine + Fingers * 2 + 1, hold * k * bent, hold * (1 - k));
                }
            }
        }

        // where the new bones are while the arms hang down
        for (int h = 0; h < 2; h++)
        {
            float side = h == 0 ? 1 : -1;
            Matrix4x4 hand = bind[h == 0 ? endR : endL];
            for (int i = 0; i < Fingers; i++)
            {
                Quaternion fan = Quaternion.FromToRotation(Vector3.down, FingerWay(i));
                var root = Matrix4x4.TRS(FingerRoot(i), fan, Vector3.one);
                bind.Add(root.inverse * hand);
                bind.Add((root * Matrix4x4.Translate(Vector3.down * Knuckle)).inverse * hand);
            }
            var thumb = Matrix4x4.Translate(Mirror(thumbRoot, side));
            bind.Add(thumb.inverse * hand);
            bind.Add((thumb * Matrix4x4.Translate(Mirror((thumbTip - thumbRoot) * .52f, side))).inverse * hand);
        }

        var mesh = new Mesh { name = from.name + " with fingers", indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        if (uv.Count > 0) mesh.SetUVs(0, uv);
        if (rest.Count > 0) mesh.SetUVs(1, rest);
        if (way.Count > 0) mesh.SetUVs(2, way);
        mesh.SetTriangles(tris, 0);
        mesh.bindposes = bind.ToArray();
        mesh.boneWeights = w.ToArray();
        mesh.bounds = from.bounds;
        return mesh;

        static float Of(BoneWeight q, int bone) => (q.boneIndex0 == bone ? q.weight0 : 0) + (q.boneIndex1 == bone ? q.weight1 : 0) + (q.boneIndex2 == bone ? q.weight2 : 0) + (q.boneIndex3 == bone ? q.weight3 : 0);
        static float Smooth01(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

        static BoneWeight Replace(BoneWeight q, int old, int a, float wa, int b, float wb, float keep = 0)
        {
            var all = new List<(int bone, float weight)> { (a, wa), (b, wb), (old, keep) };
            if (q.boneIndex0 != old) all.Add((q.boneIndex0, q.weight0));
            if (q.boneIndex1 != old) all.Add((q.boneIndex1, q.weight1));
            if (q.boneIndex2 != old) all.Add((q.boneIndex2, q.weight2));
            if (q.boneIndex3 != old) all.Add((q.boneIndex3, q.weight3));
            all.Sort((x, y) => y.weight.CompareTo(x.weight));
            float sum = all[0].weight + all[1].weight + all[2].weight + (all.Count > 3 ? all[3].weight : 0);
            return new BoneWeight
            {
                boneIndex0 = all[0].bone, weight0 = all[0].weight / sum, boneIndex1 = all[1].bone, weight1 = all[1].weight / sum,
                boneIndex2 = all[2].bone, weight2 = all[2].weight / sum, boneIndex3 = all.Count > 3 ? all[3].bone : 0, weight3 = all.Count > 3 ? all[3].weight / sum : 0,
            };
        }
    }

    // ------------------------------------------------------------------ moving them
    /// Loose fingers: the joint in the middle bends more than the knuckle.
    static Vector2 Loose(float curl) => new Vector2(curl * .5f, curl > 0 ? curl * .85f : 0);

    /// How far both joints close until the finger lies against something round that touches the palm; 'along' is where its middle is, from the wrist.
    static Vector2 Wrap(float radius, float along)
    {
        radius = Mathf.Max(radius, .009f);
        float reach = radius + FingerFlesh;
        Vector2 c = new Vector2(radius + PalmFlesh, along), joint = new Vector2(0, PalmReach);
        float a = Mathf.Clamp(Tangent(joint), -8, 88);
        joint += Knuckle * new Vector2(Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Cos(a * Mathf.Deg2Rad));
        return new Vector2(a, Mathf.Clamp(Tangent(joint) - a, 0, 100));

        float Tangent(Vector2 at)
        {
            Vector2 d = c - at;
            return (Mathf.Atan2(d.x, d.y) - Mathf.Asin(Mathf.Clamp01(reach / Mathf.Max(d.magnitude, .001f)))) * Mathf.Rad2Deg;
        }
    }

    void MoveFingers(Limb limb, HandPose pose, float dt)
    {
        var hand = limb == armR ? handR : handL;
        if (!hand.root[0]) { limb.tip.localRotation = Quaternion.Euler(0, 0, -limb.side * pose.curl); return; }
        float soft = hand.known ? 1 - Mathf.Exp(-22 * dt) : 1, side = limb.side;
        hand.known = true;
        hand.bend = Vector2.Lerp(hand.bend, pose.bend, soft);
        hand.pinch = Mathf.Lerp(hand.pinch, pose.pinch, soft);
        hand.fist = Mathf.Lerp(hand.fist, pose.fist, soft);
        hand.point = Mathf.Lerp(hand.point, pose.point, soft);
        limb.tip.localRotation = Quaternion.identity;
        for (int i = 0; i < Fingers; i++)
        {
            // never all alike: the outer ones close a little later, and each has its own small life
            float own = Mathf.Sin(clock * 1.3f + seed + i * 1.9f + side) * 1.6f * (1 - hand.fist), late = (1 - hand.fist) * i * Mathf.Clamp(hand.bend.y, 0, 40) * .14f;
            Vector2 b = new Vector2(hand.bend.x + own + late, hand.bend.y + own + late);
            // the first finger comes to the thumb, the others stay half open behind it
            b = Vector2.Lerp(b, i == 0 ? new Vector2(66, 84) : i == 1 ? new Vector2(48, 66) : new Vector2(34, 52), hand.pinch);
            if (i == 0) b = Vector2.Lerp(b, new Vector2(30, 46), hand.point);
            Quaternion fan = Quaternion.Slerp(hand.fan[i], Quaternion.identity, Mathf.Clamp01(Mathf.Max(hand.bend.x / 90, hand.pinch * .5f)));
            hand.root[i].localRotation = Quaternion.Euler(0, 0, -side * b.x) * fan;
            hand.middle[i].localRotation = Quaternion.Euler(0, 0, -side * b.y);
        }
        Vector3 rest = Mirror(thumbTip - thumbRoot, side), palm = Vector3.left * side;
        Quaternion loose = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(rest, palm), .12f + Mathf.Clamp01(hand.bend.y / 90) * .16f);
        Quaternion closed = Quaternion.FromToRotation(rest, Mirror(new Vector3(-.8f, -.42f, .3f), side));
        Quaternion meets = Quaternion.FromToRotation(rest, Mirror(pinchSpot + new Vector3(.004f, -.004f, .008f) - thumbRoot, side));
        hand.thumb.localRotation = Quaternion.Slerp(Quaternion.Slerp(loose, closed, hand.fist), meets, hand.pinch);
        hand.thumbMiddle.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(rest, palm), (.1f + hand.fist * .3f) * (1 - hand.pinch));
    }

    /// The way something small sticks out between the fingertips: away from the palm.
    Vector3 pinchWay = Vector3.down;

    /// Thumb and first finger meet at this point; from above at the carton, with the palm towards the face at the mouth.
    HandPose Pinch(Vector3 at, float side, Quaternion turn)
    {
        float k = Mathf.Clamp01(Vector3.Dot(pinchWay, Vector3.up) + 1);        // 0 pointing down, 1 level
        Vector3 fingers = turn * Vector3.Slerp(new Vector3(-.35f * side, 0, 1), new Vector3(-1 * side, .25f, .12f), k), palm = pinchWay;
        Vector3 r = palm * -side, up = Vector3.ProjectOnPlane(-fingers, r).normalized;
        Quaternion q = Quaternion.LookRotation(Vector3.Cross(r, up), up);
        return new HandPose { position = at - q * Mirror(pinchSpot, side), rotation = q, curl = 30, bend = new Vector2(40, 60), pinch = 1 };
    }
}
