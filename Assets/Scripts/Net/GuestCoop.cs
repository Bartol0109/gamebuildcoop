using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// The body of a guest or an employee as a list of joints, the same in every game, so that one computer can move it and the others only show it.
public partial class Guest
{
    Transform[] joints;
    Vector3[] restAt, restSize;
    Quaternion[] restTurn;

    public Transform[] Joints => joints;
    /// Opened, and in the hand.
    public Transform OpenBrolly => brollyOut && brolly ? brolly.transform : null;
    /// Fork and knife while they are off the plate.
    public Transform Fork => fork;
    public Transform Knife => knife;

    /// Called before anything has ever moved, so that both sides mean the same by "at rest".
    void RememberJoints()
    {
        var all = new List<Transform>();
        void Add(Transform t) { if (t && t != transform && !all.Contains(t)) all.Add(t); }
        foreach (var t in new[] { hips, chest, head, jaw, pupilR, pupilL, lidR, lidL, browR, browL, dorsalFin }) Add(t);
        foreach (var l in new[] { armR, armL, legR, legL }) { Add(l.upper); Add(l.lower); Add(l.end); Add(l.tip); }
        foreach (var s in GetComponentsInChildren<SkinnedMeshRenderer>(true)) foreach (var b in s.bones) Add(b);
        joints = all.ToArray();
        restAt = all.Select(t => t.localPosition).ToArray();
        restSize = all.Select(t => t.localScale).ToArray();
        restTurn = all.Select(t => t.localRotation).ToArray();
    }

    /// Only what differs from a body at rest.
    public void Write(BinaryWriter w)
    {
        w.Write(transform.position);
        w.Turn(transform.rotation);
        w.Write((byte)joints.Length);
        for (int i = 0; i < joints.Length; i++)
        {
            var t = joints[i];
            t.GetLocalPositionAndRotation(out var at, out var turn);
            Vector3 size = t.localScale;
            bool moved = (at - restAt[i]).sqrMagnitude > 1e-7f, turned = Quaternion.Angle(turn, restTurn[i]) > .2f, sized = (size - restSize[i]).sqrMagnitude > 4e-6f;
            w.Write((byte)((moved ? 1 : 0) | (turned ? 2 : 0) | (sized ? 4 : 0)));
            if (moved) w.Near(at);
            if (turned) w.Turn(turn);
            if (sized) w.Near(size);
        }
    }

    /// False when the bodies don't match; then the rest of the message is of no use.
    public bool Read(BinaryReader r, CoopTrack.Shot s)
    {
        s.at = r.Vector();
        s.turn = r.Turn();
        if (r.ReadByte() != joints.Length) return false;
        for (int i = 0; i < joints.Length; i++)
        {
            int what = r.ReadByte();
            s.places[i] = (what & 1) != 0 ? r.Near() : restAt[i];
            s.turns[i] = (what & 2) != 0 ? r.Turn() : restTurn[i];
            s.sizes[i] = (what & 4) != 0 ? r.Near() : restSize[i];
        }
        return true;
    }
}
