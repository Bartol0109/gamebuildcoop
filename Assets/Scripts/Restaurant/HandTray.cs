using System.Collections.Generic;
using UnityEngine;

/// The tray an AI waiter carries. What stands on it simply comes along; only players have to balance theirs.
public class HandTray : MonoBehaviour
{
    public float radius = .34f, surface = .0144f;
    [Tooltip("Lies on the tray while an order is written down.")]
    public Transform pad, pencil;

    protected class Load { public Carryable item; public Vector3 at; public float yaw; }

    protected readonly List<Load> loads = new List<Load>();

    protected void Tidy() => loads.RemoveAll(l => !l.item);
    public int Count { get { Tidy(); return loads.Count; } }

    /// Safe to change the load while going through these.
    public Carryable[] Items
    {
        get
        {
            Tidy();
            var all = new Carryable[loads.Count];
            for (int i = 0; i < all.Length; i++) all[i] = loads[i].item;
            return all;
        }
    }

    /// Where one more thing fits, so that the load stays as even as possible. The place is measured on the tray.
    public virtual bool Free(Carryable item, out Vector3 at)
    {
        Tidy();
        at = default;
        Vector2 moment = Vector2.zero;
        foreach (var l in loads) moment += new Vector2(l.at.x, l.at.z) * l.item.Body.mass;
        float limit = radius - item.radius * .85f, best = 99;
        for (int ring = 0; ring <= 8; ring++)
            for (int k = 0; k < (ring == 0 ? 1 : 24); k++)
            {
                float a = k * Mathf.PI / 12;
                Vector2 p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (limit * ring / 8);
                if (loads.Exists(l => (p - new Vector2(l.at.x, l.at.z)).magnitude < l.item.radius + item.radius + .012f)) continue;
                float uneven = (moment + p * item.Body.mass).magnitude;
                if (uneven > best - .0001f) continue;
                best = uneven;
                at = new Vector3(p.x, surface, p.y);
            }
        return best < 99;
    }

    public void Add(Carryable item, Vector3 at)
    {
        loads.Add(new Load { item = item, at = at, yaw = item.transform.eulerAngles.y - transform.eulerAngles.y });
        item.Squash(1.5f);
        GameAudio.Play(item.GetComponent<Cup>() ? Sfx.Cup : Sfx.Place, item.transform.position);
        Follow();
    }

    public void Take(Carryable item) => loads.RemoveAll(l => l.item == item);

    /// The hand moved, and everything on the tray with it.
    public virtual void Hold(Vector3 position, Quaternion rotation)
    {
        transform.SetPositionAndRotation(position, rotation);
        Follow();
    }

    public void Follow()
    {
        Tidy();
        foreach (var l in loads) l.item.transform.SetPositionAndRotation(transform.TransformPoint(l.at), transform.rotation * Quaternion.Euler(0, l.yaw, 0));
    }
}
