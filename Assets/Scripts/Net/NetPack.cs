using System.IO;
using UnityEngine;

/// Small forms of the things that are sent often.
public static class NetPack
{
    public static void Write(this BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
    public static Vector3 Vector(this BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

    const float Fine = 4096;     // a quarter of a millimetre, up to 8 m away

    public static void Near(this BinaryWriter w, Vector3 v) { w.Write(Short(v.x)); w.Write(Short(v.y)); w.Write(Short(v.z)); }
    static short Short(float f) => (short)Mathf.Clamp(Mathf.RoundToInt(f * Fine), short.MinValue, short.MaxValue);
    public static Vector3 Near(this BinaryReader r) => new Vector3(r.ReadInt16() / Fine, r.ReadInt16() / Fine, r.ReadInt16() / Fine);

    const float Root = .70710678f;

    /// Four bytes: the three smaller parts, and which one was left out.
    public static void Turn(this BinaryWriter w, Quaternion q)
    {
        int big = 0;
        for (int i = 1; i < 4; i++) if (Mathf.Abs(q[i]) > Mathf.Abs(q[big])) big = i;
        float sign = q[big] < 0 ? -1 : 1;
        uint all = (uint)big;
        for (int i = 0; i < 4; i++) if (i != big) all = all << 10 | (uint)Mathf.Clamp(Mathf.RoundToInt((q[i] * sign / Root * .5f + .5f) * 1023), 0, 1023);
        w.Write(all);
    }

    public static Quaternion Turn(this BinaryReader r)
    {
        uint all = r.ReadUInt32();
        int big = (int)(all >> 30);
        var q = new Quaternion();
        float sum = 0;
        for (int i = 3; i >= 0; i--)
        {
            if (i == big) continue;
            float v = ((all & 1023) / 1023f * 2 - 1) * Root;
            all >>= 10;
            q[i] = v;
            sum += v * v;
        }
        q[big] = Mathf.Sqrt(Mathf.Max(0, 1 - sum));
        return q;
    }
}
