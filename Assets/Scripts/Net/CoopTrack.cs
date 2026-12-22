using UnityEngine;

/// The last few places something was at in the host's game, to be played back smoothly a moment later. Nothing is allocated while it runs.
public class CoopTrack
{
    public class Shot { public float time; public Vector3 at; public Quaternion turn; public Vector3[] places, sizes; public Quaternion[] turns; }

    const int Kept = 10;

    readonly Shot[] ring = new Shot[Kept];
    readonly int joints;
    int first, count;

    public CoopTrack(int joints)
    {
        this.joints = joints;
        for (int i = 0; i < Kept; i++) ring[i] = new Shot { places = new Vector3[joints], sizes = new Vector3[joints], turns = new Quaternion[joints] };
    }

    public bool Empty => count == 0;
    public float Newest => count == 0 ? -1 : At(count - 1).time;
    Shot At(int i) => ring[(first + i) % Kept];
    public void Clear() => count = 0;

    /// A free one to fill in; it only counts after Add.
    public Shot Next()
    {
        if (count == Kept) { first = (first + 1) % Kept; count--; }
        return At(count);
    }

    /// 'pause': longer than this between two of them means that it stood still, and only now has begun to move.
    public void Add(float time, float pause)
    {
        var s = At(count);
        if (count > 0 && time <= Newest) return;
        s.time = time;
        count++;
        if (count < 2 || time - At(count - 2).time <= pause * 1.6f) return;
        At(count - 2).time = time - pause;
    }

    /// The two shots around this moment, and how far it is between them.
    public float Around(float now, out Shot a, out Shot b)
    {
        while (count > 2 && At(1).time <= now) { first = (first + 1) % Kept; count--; }
        a = At(0);
        b = count > 1 ? At(1) : a;
        if ((b.at - a.at).sqrMagnitude > 9) return now >= b.time ? 1 : 0;        // somewhere else at once
        return Mathf.InverseLerp(a.time, b.time, now);
    }

    public void Where(float now, out Vector3 at, out Quaternion turn)
    {
        float t = Around(now, out var a, out var b);
        (at, turn) = (Vector3.Lerp(a.at, b.at, t), Quaternion.Slerp(a.turn, b.turn, t));
    }

    public void Show(float now, Transform root, Transform[] parts)
    {
        if (count == 0) return;
        float t = Around(now, out var a, out var b);
        root.SetPositionAndRotation(Vector3.Lerp(a.at, b.at, t), Quaternion.Slerp(a.turn, b.turn, t));
        for (int i = 0; i < joints; i++)
        {
            parts[i].SetLocalPositionAndRotation(Vector3.Lerp(a.places[i], b.places[i], t), Quaternion.Slerp(a.turns[i], b.turns[i], t));
            if (a.sizes[i] != b.sizes[i] || parts[i].localScale != b.sizes[i]) parts[i].localScale = Vector3.Lerp(a.sizes[i], b.sizes[i], t);
        }
    }
}
