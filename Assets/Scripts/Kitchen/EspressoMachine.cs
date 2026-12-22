using System;
using UnityEngine;
using Random = UnityEngine.Random;

/// Small cup under the group, portafilter with ground coffee into the group, in any order; then it makes the coffee by itself.
public class EspressoMachine : CupMachine
{
    [Header("Coffee")]
    public FilterDock dock;
    [Tooltip("Hangs in the machine when the day starts.")]
    public Portafilter filter;
    public Renderer lamp;
    public Color lampIdle = new Color(.25f, .5f, .28f), lampWorking = new Color(1, .62f, .12f), lampDone = new Color(.35f, 1, .4f);
    public ParticleSystem steam;
    [Tooltip("Seconds before the first drop.")]
    public float warmUp = .9f;

    MaterialPropertyBlock light_;
    float puff;

    protected override float Delay => warmUp;
    // the beans were used up by the grinder
    public override bool Supplied => true;
    protected override bool Draw() => true;

    void Start()
    {
        light_ = new MaterialPropertyBlock();
        if (Coop.IsGuest) filter.gameObject.SetActive(false); else dock.Insert(filter, true);
    }

    /// What the key does right now; no action means the text only explains what is missing.
    (string text, Action act) Now(PlayerInteractor p)
    {
        if (Running) return ("Making coffee...", null);
        if (Busy || dock.Moving) return (null, null);
        var f = p.Holds<Portafilter>();
        if (f && !dock.Filter) return ("Insert Portafilter", () => { p.Take(f.Item); dock.Insert(f); });
        var mine = CupIn(p);
        if (Fits(mine) && !Cup) return ("Place Coffee Cup", () => PlaceFrom(p));
        if (Cup && Cup.Full && p.HandFree) return ("Take " + drink.product.displayName, () => TakeCup(p));
        if (mine && mine.Empty) return (mine.size != size ? "Use a small coffee cup" : "There is a cup already", null);
        if (!p.HandFree) return (null, null);
        if (!dock.Filter) return ("Insert the portafilter with ground coffee", null);
        return dock.Filter.Full ? ("Place a coffee cup first", null) : ("Take Portafilter", () => dock.GiveTo(p));
    }

    public override string Prompt(PlayerInteractor p) => Now(p).text;
    public override bool Usable(PlayerInteractor p) => Now(p).act != null;
    public override void Interact(PlayerInteractor p) => Now(p).act?.Invoke();
    public override bool ClickToo => true;
    public override bool Takes(Carryable item) => !Running && !Busy && !dock.Moving && (item.GetComponent<Portafilter>() ? !dock.Filter : !Cup && Fits(item.GetComponent<Cup>()));

    protected override void Filled() { if (dock.Filter) dock.Filter.SetGrounds(0); }      // the used coffee drops into the drawer

    protected override void Update()
    {
        base.Update();
        if (Coop.IsGuest)
        {
            light_.SetColor("_BaseColor", stream.gameObject.activeSelf ? Color.Lerp(lampIdle, lampWorking, .5f + .5f * Mathf.Sin(Time.time * 9)) : lampIdle);
            lamp.SetPropertyBlock(light_);
            return;
        }
        if (!Running && !Busy && !dock.Moving && Cup && Cup.Empty && dock.Filter && dock.Filter.Full) Pour();
        if (!dock.Filter && !dock.Moving && filter.Item.IsFree && (filter.transform.position - dock.place.position).magnitude < .12f) dock.Insert(filter);

        light_.SetColor("_BaseColor", Running ? Color.Lerp(lampIdle, lampWorking, .5f + .5f * Mathf.Sin(Time.time * 9)) : Cup && Cup.Full ? lampDone : lampIdle);
        lamp.SetPropertyBlock(light_);

        if (!Cup || Cup.Empty || (puff -= Time.deltaTime) > 0) return;
        puff = Random.Range(.18f, .34f);
        Vector2 side = Random.insideUnitCircle * .03f;
        steam.Emit(new ParticleSystem.EmitParams
        {
            position = Cup.Surface + new Vector3(side.x, .02f, side.y - .03f),
            velocity = new Vector3(side.x, Random.Range(.1f, .18f), side.y - .05f),
            startSize = Random.Range(.02f, .035f),
            startLifetime = Random.Range(.9f, 1.4f),
            startColor = new Color(1, 1, 1, .3f),
        }, 1);
    }

    public override void Clear()
    {
        base.Clear();
        filter.SetGrounds(0);
        if (!dock.Filter && filter.Item.IsFree) dock.Insert(filter, true);
    }
}
