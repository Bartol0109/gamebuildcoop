using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;

/// Makes the drinks in the bar on the cafe island, one after the other, and stands them on the bar for the waiter.
[DefaultExecutionOrder(38)]
public class CoveBartender : StaffAI
{
    public CoveBar bar;
    public string[] hellos = { "Welcome to Cove Bar!", "Drinks only, but good ones!", "Best view on the sea!", "Hello! Take a seat, it's shady." };

    public override PlayerRole Role => PlayerRole.Bartender;
    public override bool OnDuty => true;
    public override string Doing => making != null ? "Making " + making.source.product.displayName : "Idle";

    CoveBar.Order making;
    bool met;

    protected override void Awake()
    {
        base.Awake();
        Body.highest = .42f;       // the deck is higher than any floor of the restaurant
    }

    protected override void Fresh() { }

    protected override void PutEverythingBack()
    {
        if (making != null)
        {
            if (making.item) Destroy(making.item.gameObject);
            bar.Stream(making.source, null, false);
            making.item = null;
            making.place = -1;
            if (making.step == CoveBar.Step.Making) making.step = CoveBar.Step.Told;
        }
        making = null;
        carried = null;
    }

    public void Tell(string line) => Say(new[] { line });

    protected override IEnumerator Live()
    {
        yield return null;
        while (true)
        {
            var next = bar.orders.Find(o => o.step == CoveBar.Step.Told && Time.time >= o.notBefore);
            if (next != null && bar.FreePlace() is var place && place >= 0) { next.place = place; yield return Serve(next); }
            else yield return Rest();
            yield return null;
        }
    }

    IEnumerator Serve(CoveBar.Order o)
    {
        making = o;
        o.step = CoveBar.Step.Making;
        var s = o.source;
        var first = s.cups ? s.cups : s.stand;
        yield return Go(Before(first, 0, s.cups ? -.63f : s.back), first.eulerAngles.y);
        if (!there) { Later(o); yield break; }
        Vector3 from = s.cups ? first.position + Vector3.up * .06f : s.slot.position;
        bar.OpenDoor(s, 1.5f);
        yield return Reach(from);
        o.item = bar.Make(s, from);
        yield return Lift(o.item);

        if (s.drink)
        {
            yield return Go(Before(s.stand, 0, s.back), s.stand.eulerAngles.y);
            if (!there) { Later(o); yield break; }
            yield return Move(o.item.transform, s.slot.position, .04f);
            carried = null;
            GameAudio.Play(Sfx.Cup, s.slot.position);
            Straighten();
            var cup = o.item.GetComponent<Cup>();
            var sound = s.sound ? GameAudio.Loop(s.tap.gameObject, s.sound) : null;
            for (float left = 1; left > 0 && cup;)
            {
                float more = Mathf.Min(left, Time.deltaTime / s.drink.fillTime);
                left -= more;
                if (left < .0005f) { more += left + .001f; left = 0; }
                cup.Fill(s.drink, more);
                bar.Stream(s, cup, true);
                if (sound) sound.volume = .5f * GameSettings.Effects;
                Body.LookAt(s.slot.position, .3f);
                yield return null;
            }
            bar.Stream(s, null, false);
            if (sound) Destroy(sound);
            yield return Reach(s.slot.position + Vector3.up * .06f);
            yield return Lift(o.item);
        }

        var place = bar.pass[o.place];
        yield return Go(Before(place), place.eulerAngles.y);
        if (!there) { Later(o); yield break; }
        yield return Move(o.item.transform, place.position, .05f);
        carried = null;
        o.step = CoveBar.Step.Ready;
        making = null;
        GameAudio.Play(Sfx.Bell, place.position);
        Straighten();
        yield return For(pause);
    }

    void Later(CoveBar.Order o)
    {
        PutEverythingBack();
        Straighten();
        o.notBefore = Time.time + 3;
    }

    IEnumerator Rest()
    {
        if ((transform.position - idleSpot.position).sqrMagnitude > .1f) yield return Go(idleSpot.position, idleSpot.eulerAngles.y, () => bar.orders.Exists(o => o.step == CoveBar.Step.Told && Time.time >= o.notBefore));
        for (float t = 0, look = 0; t < 2 && !bar.orders.Exists(o => o.step == CoveBar.Step.Told && Time.time >= o.notBefore); t += Time.deltaTime)
        {
            Vector3 eye = Room.EyeNear(transform.position);
            float away = Vector3.Distance(eye, transform.position);
            if (!met && away < 5) { met = true; Say(hellos); Body.Nod(); }
            if (met && away > 14) met = false;
            if ((look -= Time.deltaTime) < 0) { look = Random.Range(1.5f, 3.5f); if (away < 5) Body.LookAt(eye, 2); else Body.LookAround(2); }
            yield return null;
        }
    }
}
