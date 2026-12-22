using System.Collections.Generic;
using UnityEngine;

/// The whole table is a place to serve: look anywhere at it and use it, or simply put the food down on it.
/// It goes to whoever at this table is waiting for it. SeatingManager puts one of these on every table.
public class TableService : Interactable
{
    /// Half of the table top: across, and along the side with two chairs.
    static readonly Vector2 Half = new Vector2(.45f, .62f);

    readonly List<CustomerController> guests = new List<CustomerController>();
    Seat[] seats;
    Vector3 aim;
    float check;
    CustomerController lit;

    static readonly List<TableService> all = new List<TableService>();
    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);
    public Seat[] Seats => seats;

    /// The table whose top is at this point.
    public static TableService At(Vector3 point)
    {
        foreach (var t in all)
        {
            Vector3 p = t.transform.InverseTransformPoint(point);
            if (t.seats != null && Mathf.Abs(p.y - Seat.TableTop) < .06f && Mathf.Abs(p.x) < TableTop.Half.x + .02f && Mathf.Abs(p.z) < TableTop.Half.y + .02f) return t;
        }
        return null;
    }

    public void Set(Seat[] chairs)
    {
        seats = chairs;
        focusRadius = .5f;
        foreach (var s in seats) s.service = this;
    }

    public override Vector3 Focus => transform.position + Vector3.up * Seat.TableTop;

    /// Everybody here who still waits for something.
    List<CustomerController> Waiting()
    {
        guests.Clear();
        foreach (var s in seats)
            if (s.Taken && s.Taken.TryGetComponent(out CustomerController c) && c.CanBeServed) guests.Add(c);
        return guests;
    }

    static float Near(CustomerController c, Vector3 p)
    {
        Vector3 d = c.Body.Seat.Point(0, Seat.Edge + .2f) - p;
        return new Vector2(d.x, d.z).magnitude;
    }

    /// The guest it was made for comes first, then whoever is nearest to where the player looks.
    CustomerController For(PlayerInteractor p)
    {
        CustomerController best = null;
        float least = 99;
        foreach (var c in Waiting())
        {
            var dish = c.Wanted(p);
            if (!dish) continue;
            float far = Near(c, aim) + (dish.For != null && dish.For.order == c.Order ? 0 : 10);
            if (far >= least) continue;
            least = far;
            best = c;
        }
        return best;
    }

    // ------------------------------------------------------------------ looking at it
    public override float Miss(Vector3 eye, Vector3 forward)
    {
        Vector3 top = Focus;
        Vector3 at = forward.y < -.01f && eye.y > top.y ? eye + forward * Mathf.Min((top.y - eye.y) / forward.y, 6) : eye + forward * (top - eye).magnitude;
        Vector3 p = transform.InverseTransformPoint(at);
        Vector3 inside = new Vector3(Mathf.Clamp(p.x, -Half.x, Half.x), 0, Mathf.Clamp(p.z, -Half.y, Half.y));
        aim = transform.TransformPoint(inside);
        aim.y = top.y;
        float off = Vector3.Angle(forward, aim - eye);
        return off < .1f ? -3 : off;      // the guests themselves win when one looks straight at them
    }

    public override string Prompt(PlayerInteractor p) => For(p) ? $"Serve Table {seats[0].number}" : null;

    public override void Interact(PlayerInteractor p)
    {
        var c = For(p);
        if (!c) return;
        c.Body.LookAt(p.Eye, 3);
        c.Serve(p);
    }

    /// A click serves as well, so that it doesn't matter whether there is room exactly under the crosshair.
    public override bool Takes(Carryable item)
    {
        if (!item.TryGetComponent(out Servable s) || !s.product) return false;
        foreach (var c in Waiting()) if (c.Order.Wants(s.product)) return true;
        return false;
    }

    /// Whoever would get it lights up.
    public override void Glow(Material material, float strength)
    {
        var c = strength > 0 ? For(me ??= FindAnyObjectByType<PlayerInteractor>()) : null;
        if (lit && lit != c) lit.Glow(material, 0);
        lit = c;
        if (lit) lit.Glow(material, strength);
    }

    PlayerInteractor me;

    // ------------------------------------------------------------------ what was put down on it
    void Update()
    {
        if ((check -= Time.deltaTime) > 0) return;
        check = .15f;
        if (Waiting().Count == 0) return;
        foreach (var item in Carryable.All)
        {
            if (!item.IsFree || item.IsOnTray || item.OnPass || !OnTop(item) || !item.TryGetComponent(out Servable dish) || !dish.product) continue;
            CustomerController best = null;
            float least = 99;
            foreach (var c in guests)
            {
                if (!c.Order.Wants(dish.product)) continue;
                float far = Near(c, item.transform.position) + (dish.For != null && dish.For.order == c.Order ? 0 : 10);
                if (far >= least) continue;
                least = far;
                best = c;
            }
            if (best && best.Bring(dish)) return;      // one at a time; the list may have changed
        }
    }

    /// Standing still on this table top, not on the way over it.
    bool OnTop(Carryable item)
    {
        Vector3 p = transform.InverseTransformPoint(item.transform.position);
        return Mathf.Abs(p.y - Seat.TableTop) < .05f && Mathf.Abs(p.x) < Half.x + .05f && Mathf.Abs(p.z) < Half.y + .05f && item.Body.linearVelocity.sqrMagnitude < .04f;
    }
}
