using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// It starts to rain: whoever sits in the open takes what is on the table and looks for a chair under the roof.
public partial class CustomerController
{
    static readonly string[] Wet =
    {
        "It's raining! Inside, quick!", "My food is getting wet!", "Rain? Really?", "I'm moving under the roof.", "There goes my hair.", "Soup wasn't on the menu!",
    };

    CustomerState before;
    /// Not everybody jumps up at the first drop.
    float nerve = -1;
    /// What they decided to eat; whoever moved goes on with that.
    List<Servable> meal;
    readonly HashSet<Servable> inHands = new HashSet<Servable>();

    /// True when they have just got up.
    bool Shelter()
    {
        bool walking = State == CustomerState.WalkingToSeat && Body.Current == Guest.State.Walking;
        var seat = Body.Seat;
        var seating = room.Restaurant.seating;
        if (!seat || !(Seated || walking) || !kept && (!Weather.Raining || !seating.CanBeDrier(seat.table))) { nerve = -1; return false; }
        if (nerve < 0) nerve = walking ? .1f : Random.Range(.4f, 4.5f);
        if ((nerve -= Time.deltaTime) > 0) return false;
        nerve = 0;
        // not while somebody talks to them or brings something, and not for a last minute at the table
        var window = GameUI.Instance.order;
        if (landing > 0 || State == CustomerState.OrderAccepted || State == CustomerState.Eating && !Body.Busy || window.IsOpen && window.Shown == Order) return false;
        if (!kept)
        {
            // two who came together stay together
            bool two = Friend && !Friend.kept && Friend.Body.Seat && Friend.Body.Seat.table == seat.table && Friend.State <= CustomerState.Eating;
            if (!seating.ReserveDrier(Body, two ? Friend.Body : null, seat.table, out kept, out var other)) { nerve = 3; return false; }
            if (other) Friend.kept = other;
        }
        if (walking)
        {
            var next = kept;
            kept = null;
            Body.ChangeChair(next);
            nerve = -1;
            return false;
        }
        before = State;
        Set(CustomerState.ChangingTable);
        StartCoroutine(ChangeTable());
        return true;
    }

    IEnumerator ChangeTable()
    {
        float since = Time.time;
        Order.table = kept.number;
        OrderManager.Instance.Moved();
        yield return Body.StopEating();
        Body.LowerArms();
        if (Random.value < .4f) Talk.Speak(this, Wet[Random.Range(0, Wet.Length)]);
        foreach (var d in dishes) if (d && d.Dish) d.Dish.TakePlate();
        Body.StandUp();
        while (Body.Busy) yield return null;

        // ---- both hands full
        inHands.Clear();
        foreach (var d in dishes) if (d) inHands.Add(d);
        var load = new List<Servable>(inHands);
        if (load.Count > 0)
        {
            Grip(load);
            var from = new List<Pose>();
            foreach (var d in load) from.Add(new Pose(d.transform.position, d.transform.rotation));
            for (float k = 0; k < 1; k += Time.deltaTime / .55f) { Carry(load, from, Mathf.SmoothStep(0, 1, k)); yield return null; }
        }
        Vector3 beside = kept.Point(.78f, -.58f);
        for (int tries = 0; tries < 4 && Far(beside) > .5f; tries++)
        {
            Body.Pace = 1.35f;
            Body.Go(beside);
            while (Body.Busy) { Carry(load, null, 1); yield return null; }
        }
        Body.Pace = 1;

        // ---- everything on the new table
        foreach (var d in load)
        {
            if (!d) continue;
            if (!Place(d, kept, out Vector3 spot)) { spot = kept.Point(0, Seat.Edge + .25f); spot.y = kept.table.position.y + Seat.TableTop + .002f; }
            inHands.Remove(d);
            Vector3 at = d.transform.position;
            Quaternion turn = d.transform.rotation, face = Quaternion.LookRotation(-kept.Forward);
            Body.LookAt(spot, .8f);
            for (float k = 0; k < 1; k += Time.deltaTime / .4f)
            {
                if (!d) break;
                float s = Mathf.SmoothStep(0, 1, k);
                d.transform.SetPositionAndRotation(Vector3.Lerp(at, spot, s) + Vector3.up * (.1f * Mathf.Sin(k * Mathf.PI)), Quaternion.Slerp(turn, face, s));
                Carry(load, null, 1);
                yield return null;
            }
            if (!d) continue;
            d.transform.SetPositionAndRotation(spot, face);
            GameAudio.Play(d.Cup ? Sfx.Cup : Sfx.Place, spot);
        }
        Body.KeepInLeft(null);
        Body.LetGo();
        var seat = kept;
        kept = null;
        Body.TakeChair(seat);
        while (!Body.Idle) yield return null;

        // the way doesn't count as waiting
        float lost = Time.time - since;
        void Later(ref float t) { if (t >= 0) t += lost; }
        Later(ref cameAt); Later(ref satAt); Later(ref orderedAt); Later(ref servedAt); Later(ref foodAt); Later(ref drinksAt); Later(ref firstAt);
        nerve = -1;
        if (before == CustomerState.Eating) Body.Eat(meal, Ways.eatingTime);
        Set(before);
    }

    float Far(Vector3 p) { Vector3 d = p - transform.position; return new Vector2(d.x, d.z).magnitude; }

    void Grip(List<Servable> load)
    {
        var r = load[0];
        Body.Grasp(r.transform, Wide(r), High(r), load.Count == 1);
        if (load.Count > 1) Body.KeepInLeft(load[1].transform, Wide(load[1]), High(load[1]));
    }

    static float Wide(Servable s) => s.Cup ? s.Item.Girth - .0065f : s.Item.radius - .015f;
    static float High(Servable s) => s.Cup ? s.Item.height * .45f : .012f;

    /// One in each hand, the rest on top of those.
    void Carry(List<Servable> load, List<Pose> from, float k)
    {
        for (int i = 0; i < load.Count; i++)
        {
            var d = load[i];
            if (!d || !inHands.Contains(d)) continue;
            float side = load.Count == 1 ? 0 : i % 2 == 0 ? .17f : -.17f;
            Vector3 p = Body.HoldPoint + transform.right * side - transform.forward * .07f;
            if (i > 1 && load[i - 2] && inHands.Contains(load[i - 2])) p += Vector3.up * load[i - 2].Item.height;
            Quaternion q = Body.Facing;
            if (from != null) { p = Vector3.Lerp(from[i].position, p, k) + Vector3.up * (.06f * Mathf.Sin(k * Mathf.PI)); q = Quaternion.Slerp(from[i].rotation, q, k); }
            d.transform.SetPositionAndRotation(p, q);
        }
    }
}
