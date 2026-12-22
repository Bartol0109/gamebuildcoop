using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

/// Looks after the terrace of the bar on the cafe island: asks, brings the drinks on a tray and takes the empty glasses back.
[DefaultExecutionOrder(38)]
public class CoveWaiter : StaffAI
{
    public CoveBar bar;
    public HandTray tray;
    [Tooltip("Degrees turned away from the guest: the free hand is next to them.")]
    public float turned = 45;
    public Vector3 trayUp = new Vector3(-.365f, .11f, .31f), trayDown = new Vector3(-.16f, .36f, .58f);
    public string[] questions = { "What can I bring you?", "Something cold?", "Thirsty?", "Hi! What will it be?" };
    public string[] serves = { "Here you go!", "Cheers!", "Enjoy the view!", "Nice and cold!" };

    public override PlayerRole Role => PlayerRole.DefaultPlayer;
    public override bool OnDuty => true;
    public override string Doing => doing;
    string doing = "Idle";

    bool low;
    Vector3 hold, holdSpeed;
    Quaternion turn = Quaternion.identity;

    protected override void Awake()
    {
        base.Awake();
        Body.highest = .42f;
        Room.Hire(Body);        // the others walk round this one
        Body.HoldTray(tray.transform);
    }

    protected override void Fresh() { low = false; Carry(true); }

    protected override void PutEverythingBack()
    {
        carried = null;
        foreach (var i in tray.Items) { tray.Take(i); Destroy(i.gameObject); }
        foreach (var o in bar.orders) if (o.step == CoveBar.Step.Carried) { if (o.item) Destroy(o.item.gameObject); o.item = null; o.step = CoveBar.Step.Told; }
    }

    // ------------------------------------------------------------------ what next?
    protected override IEnumerator Live()
    {
        yield return null;
        while (true)
        {
            var job = Next();
            yield return job != null ? job() : Rest();
            yield return null;
        }
    }

    CoveBar.Order First(CoveBar.Step step) => bar.orders.Where(o => o.step == step && Time.time >= o.notBefore && !OnTray(o)).OrderBy(o => o.since).FirstOrDefault();
    bool OnTray(CoveBar.Order o) => o.item && Array.IndexOf(tray.Items, o.item) >= 0;

    Func<IEnumerator> Next()
    {
        var ready = First(CoveBar.Step.Ready);
        if (ready != null && tray.Free(ready.item, out _)) return () => Collect(ready);
        var bring = bar.orders.Where(o => o.step == CoveBar.Step.Carried && Time.time >= o.notBefore).OrderBy(o => o.since).FirstOrDefault();
        if (bring != null) return () => Bring(bring);
        var ask = First(CoveBar.Step.Wants);
        if (ask != null) return () => Ask(ask);
        var glass = First(CoveBar.Step.Empty);
        if (glass != null && tray.Free(glass.item, out _)) return () => ClearAway(glass);
        if (tray.Count > 0) return () => Wash();
        return null;
    }

    bool Beside(Seat seat, out Vector3 at, out float face)
    {
        at = default;
        face = 0;
        foreach (var (outward, ahead) in new[] { (.84f, .1f), (.84f, -.1f), (.82f, -.3f), (.78f, -.58f), (-.82f, -.1f), (-.78f, -.58f) })
        {
            Vector3 p = seat.Point(outward, ahead);
            if (!NavMesh.SamplePosition(p, out var hit, .4f, NavMesh.AllAreas) || new Vector2(hit.position.x - p.x, hit.position.z - p.z).magnitude > .22f) continue;
            at = new Vector3(hit.position.x, idleSpot.position.y, hit.position.z);
            Vector3 to = seat.Point(0, Seat.Edge * .5f) - at;
            face = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - turned;
            return true;
        }
        return false;
    }

    IEnumerator To(CoveBar.Order o, Func<bool> vain)
    {
        if (Beside(o.seat, out Vector3 at, out float face)) yield return Go(at, face, vain); else there = gaveUp = false;
        if (!there && !gaveUp) o.notBefore = Time.time + 4;
    }

    bool Near => Vector3.Distance(Room.EyeNear(transform.position), transform.position) < 12;

    // ------------------------------------------------------------------ at the table
    IEnumerator Ask(CoveBar.Order o)
    {
        doing = "Asking";
        yield return To(o, () => !o.Alive);
        if (!there || !o.Alive) yield break;
        Vector3 eyes = o.guest.EyePosition;
        if (Near) Say(questions, eyes); else Body.Talk(eyes, 1.4f);
        o.guest.LookAt(Body.EyePosition, 4);
        yield return new WaitForSeconds(1.3f / Tempo);
        if (!o.Alive) yield break;
        o.guest.Talk(Body.EyePosition, 1.4f);
        yield return new WaitForSeconds(1.4f / Tempo);
        Body.Nod();
        o.step = CoveBar.Step.Told;
        // the others at the table order at once; nobody walks round it for that
        foreach (var other in bar.orders.Where(x => x != o && x.step == CoveBar.Step.Wants && o.seat.table && x.seat.table == o.seat.table).ToArray())
        {
            if (!other.Alive) continue;
            other.guest.LookAt(Body.EyePosition, 2);
            other.guest.Talk(Body.EyePosition, .7f);
            Body.LookAt(other.guest.EyePosition, .8f);
            yield return new WaitForSeconds(.7f / Tempo);
            if (!other.Alive || other.step != CoveBar.Step.Wants) continue;
            other.step = CoveBar.Step.Told;
            Body.Nod();
        }
        yield return For(pause);
    }

    IEnumerator Bring(CoveBar.Order o)
    {
        doing = "Serving";
        yield return To(o, () => !o.Alive);
        if (!o.Alive) { o.step = CoveBar.Step.Empty; yield break; }       // stays on the tray and goes back with the glasses
        if (!there) yield break;
        low = true;
        o.guest.LookAt(Body.EyePosition, 2);
        yield return Reach(o.item.transform.position);
        tray.Take(o.item);
        yield return Lift(o.item);
        if (Near && Random.value < .6f) Say(serves, o.guest.EyePosition);
        yield return Move(o.item.transform, bar.OnTable(o), .06f);
        o.item.transform.rotation = Quaternion.Euler(0, o.seat.Yaw, 0);
        GameAudio.Play(Sfx.Cup, o.item.transform.position);
        carried = null;
        if (o.Alive) bar.Drink(o); else o.step = CoveBar.Step.Empty;
        low = false;
        Straighten();
        yield return For(pause);
    }

    IEnumerator ClearAway(CoveBar.Order o)
    {
        doing = "Clearing";
        if (o.place >= 0) { yield return Collect(o); yield break; }       // made for somebody who has left
        yield return To(o, () => !o.item);
        if (!there || !o.item) yield break;
        low = true;
        yield return Reach(o.item.transform.position);
        if (o.item) { yield return Lift(o.item); yield return OntoTray(); }
        low = false;
        Straighten();
    }

    // ------------------------------------------------------------------ at the bar
    /// In front of the bar, on the side of the guests.
    IEnumerator ToBar(Vector3 p)
    {
        Vector3 q = bar.transform.InverseTransformPoint(p);
        q.z = bar.pass[0].localPosition.z + .72f;
        Vector3 at = bar.transform.TransformPoint(q);
        at.y = idleSpot.position.y;
        yield return Go(at, bar.transform.eulerAngles.y + 180);
    }

    IEnumerator Collect(CoveBar.Order o)
    {
        doing = "Collecting";
        yield return ToBar(o.item.transform.position);
        if (!there || !o.item) { o.notBefore = Time.time + 3; yield break; }
        low = true;
        yield return Reach(o.item.transform.position);
        if (o.item)
        {
            yield return Lift(o.item);
            o.place = -1;
            if (o.step == CoveBar.Step.Ready) o.step = CoveBar.Step.Carried;
            yield return OntoTray();
        }
        low = false;
        Straighten();
    }

    IEnumerator OntoTray()
    {
        if (!carried) yield break;
        if (!tray.Free(carried, out Vector3 at)) { Destroy(carried.gameObject); carried = null; yield break; }
        Vector3 from = carried.transform.position;
        float seconds = Random.Range(handTime.x, handTime.y) / Tempo;
        for (float k = 0; k < 1 && carried; k += Time.deltaTime / seconds)
        {
            Vector3 to = tray.transform.TransformPoint(at);
            Body.LookAt(to, .3f);
            carried.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, k)) + Vector3.up * (.1f * Mathf.Sin(k * Mathf.PI));
            yield return null;
        }
        if (carried) tray.Add(carried, at);
        carried = null;
    }

    /// The empty glasses go behind the bar.
    IEnumerator Wash()
    {
        doing = "Bringing glasses back";
        yield return ToBar(bar.wash.position);
        if (!there) { yield return new WaitForSeconds(2); yield break; }
        low = true;
        foreach (var item in tray.Items)
        {
            if (bar.orders.Exists(o => o.item == item && o.step == CoveBar.Step.Carried)) continue;
            yield return Reach(item.transform.position);
            tray.Take(item);
            yield return Lift(item);
            yield return Move(item.transform, bar.wash.position, .3f);
            GameAudio.Play(Sfx.Cup, bar.wash.position);
            carried = null;
            bar.orders.RemoveAll(o => o.item == item);
            if (item) Destroy(item.gameObject);
        }
        low = false;
        Straighten();
    }

    IEnumerator Rest()
    {
        doing = "Idle";
        if ((transform.position - idleSpot.position).sqrMagnitude > .1f) yield return Go(idleSpot.position, idleSpot.eulerAngles.y, () => Next() != null);
        for (float t = 0, look = 0; t < 2 && Next() == null; t += Time.deltaTime)
        {
            if ((look -= Time.deltaTime) < 0) { look = Random.Range(2f, 4f); Body.LookAround(2); }
            yield return null;
        }
    }

    // ------------------------------------------------------------------ the tray, as WaiterAI carries it
    void Update() => Carry(false);

    void Carry(bool now)
    {
        Vector3 shoulder = Quaternion.Inverse(Body.Facing) * (Body.LeftShoulder - transform.position);
        Vector3 want = low ? new Vector3(shoulder.x * .5f + trayDown.x, Body.hipHeight + trayDown.y, trayDown.z) : shoulder + trayUp;
        if (!low)
        {
            float lift = Body.OverHeads(Room, transform.position + Body.Facing * want, tray.radius) - transform.position.y - want.y, high = Mathf.InverseLerp(0, .6f, lift);
            want += new Vector3(.08f * high, lift, -.2f * high);       // straight above the shoulder, the arm is not longer than that
        }
        float speed = Body.Velocity.magnitude, swing = Time.time * 7;
        Quaternion lean = Quaternion.Euler(Mathf.Sin(swing) * 1.6f * speed, 0, Mathf.Sin(swing * .5f) * 2 * speed);
        if (now) { hold = want; holdSpeed = Vector3.zero; turn = lean; }
        hold = Vector3.SmoothDamp(hold, want, ref holdSpeed, .13f, 6);
        turn = Quaternion.Slerp(turn, lean, 1 - Mathf.Exp(-9 * Time.deltaTime));
        Vector3 at = transform.position + Body.Facing * hold;
        tray.Hold(Body.Beside(Room, at, tray.radius), Body.Facing * turn);
    }
}
