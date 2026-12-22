using System.Collections.Generic;
using UnityEngine;

/// The four trays of the waiter robot, used like the one tray of a waiter. Places are measured from the robot's feet.
public class RobotShelves : HandTray
{
    [Tooltip("The middle of each tray, top one first.")]
    public List<Transform> shelves = new List<Transform>();
    [Tooltip("Half the width and depth one can use.")]
    public Vector2 half = new Vector2(.25f, .18f);
    [Tooltip("Only the top tray has room for anything taller.")]
    public float tallest = .25f;

    public override bool Free(Carryable item, out Vector3 at)
    {
        Tidy();
        at = default;
        float r = item.radius;
        for (int s = 0; s < shelves.Count; s++)
        {
            if (s > 0 && item.height > tallest) break;
            Vector3 middle = transform.InverseTransformPoint(shelves[s].position);
            float x = Mathf.Max(0, half.x - r * .8f), z = Mathf.Max(0, half.y - r * .8f), best = -1;
            for (int i = -4; i <= 4; i++)
                for (int k = -2; k <= 2; k++)
                {
                    Vector3 p = middle + new Vector3(x * i / 4, 0, z * k / 2);
                    float room = 1;
                    foreach (var l in loads) if (Mathf.Abs(l.at.y - p.y) < .05f) room = Mathf.Min(room, new Vector2(l.at.x - p.x, l.at.z - p.z).magnitude - l.item.radius - r);
                    // as close to the side as possible, so that the next thing fits, too
                    float score = room + Mathf.Abs(p.x - middle.x) * .1f;
                    if (room < .005f || score <= best) continue;
                    best = score;
                    at = p;
                }
            if (best >= 0) return true;
        }
        return false;
    }

    /// The trays are part of the robot, which moves itself.
    public override void Hold(Vector3 position, Quaternion rotation) => Follow();

    /// In front of the robot, at the height of that place: things are pushed in and pulled out there.
    public Vector3 InFront(Vector3 at) => transform.TransformPoint(new Vector3(at.x * .6f, at.y + .03f, .52f));
}
