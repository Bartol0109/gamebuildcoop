using System.Collections;
using UnityEngine;

/// Anything that fills a cup standing under a tap. What has to happen before it pours is up to each machine.
public abstract class CupMachine : Interactable
{
    public Drink drink;
    [Tooltip("The only cups that fit.")]
    public CupSize size;
    [Tooltip("Where the cup stands, and where the drink comes out.")]
    public Transform slot, tap;
    [Tooltip("Built-in cylinders; they are stretched into the stream.")]
    public Transform stream;
    public float thickness = .0085f;
    public AudioClip pouring;
    [Tooltip("Pours as soon as the cup stands there, without another click.")]
    public bool startsItself;

    protected Cup Cup { get; private set; }
    protected bool Busy { get; private set; }
    public bool Running { get; private set; }

    // ------------------------------------------------------------------ the same for everybody, player or AI
    public Cup Inside => Cup;
    public bool Vacant => !Cup && !Busy && !Running;
    /// A full cup is waiting to be taken.
    public bool Ready => Cup && Cup.Full && !Running && !Busy;
    /// There is a cup, but nobody has switched it on.
    public bool Unstarted => Cup && !Cup.Full && !Running && !Busy && !startsItself;

    public bool Insert(Cup c)
    {
        if (!Vacant || !Fits(c)) return false;
        StartCoroutine(Place(c));
        return true;
    }

    public void Begin() { if (Unstarted) Pour(); }

    public Carryable Remove()
    {
        if (!Ready) return null;
        var item = Cup.Item;
        Cup = null;
        item.Pin(false);
        GameAudio.Play(Sfx.Cup, slot.position);
        return item;
    }

    AudioSource sound;

    protected virtual void Awake()
    {
        sound = GameAudio.Loop(tap.gameObject, pouring);
        stream.gameObject.SetActive(false);
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", drink.color);
        foreach (var r in stream.GetComponentsInChildren<Renderer>(true)) r.SetPropertyBlock(block);
    }

    /// The cup in either hand, rather one that fits.
    protected Cup CupIn(PlayerInteractor p)
    {
        Cup any = null;
        foreach (var item in p.Hands)
            if (item.TryGetComponent(out Cup c)) { if (Fits(c)) return c; if (!any) any = c; }
        return any;
    }
    protected bool Fits(Cup c) => c && c.size == size && c.Empty;

    protected void PlaceFrom(PlayerInteractor p)
    {
        var mine = CupIn(p);
        p.Take(mine.Item);
        StartCoroutine(Place(mine));
    }

    protected void TakeCup(PlayerInteractor p)
    {
        if (p.HandFree && Remove() is { } item) p.Give(item);
    }

    /// From here on the machine holds it, so nothing carried past can sweep it away.
    IEnumerator Place(Cup c)
    {
        Busy = true;
        c.Item.Pin(true);
        Vector3 from = c.transform.position, front = slot.position - transform.forward * .2f + Vector3.up * .03f;
        Quaternion turn = c.transform.rotation;
        for (float t = 0; t < 1 && c; t += Time.deltaTime / .28f)
        {
            float k = Mathf.SmoothStep(0, 1, t);    // in from the front, so it never goes through the tap
            c.transform.SetPositionAndRotation(Vector3.Lerp(Vector3.Lerp(from, front, k), Vector3.Lerp(front, slot.position, k), k), Quaternion.Slerp(turn, slot.rotation, k));
            yield return null;
        }
        Busy = false;
        if (!c) yield break;
        c.transform.SetPositionAndRotation(slot.position, slot.rotation);
        c.Item.Squash(1);
        GameAudio.Play(Sfx.Cup, slot.position);
        Cup = c;
    }

    public override bool ClearView => true;

    /// Between switching it on and the first drop.
    protected virtual float Delay => .2f;
    protected virtual void Filled() { }

    /// There is something left to pour.
    public virtual bool Supplied => StockManager.Has(drink.product);
    /// One portion out of the stock; false if there is none.
    protected virtual bool Draw() => StockManager.Use(drink.product);

    protected void Pour() { if (!Running && (!Cup || !Cup.Empty || Draw())) StartCoroutine(Fill()); }

    IEnumerator Fill()
    {
        Running = true;

        GameAudio.Play(Sfx.Click, tap.position);
        for (float t = 0; t < Delay; t += Time.deltaTime) { Hum(.45f, .85f); yield return null; }
        stream.gameObject.SetActive(true);
        float fall = 0;
        while (Cup && !Cup.Full)
        {
            float dt = Time.deltaTime;
            fall = Mathf.MoveTowards(fall, 1, dt * 7);
            if (fall == 1) Cup.Pour(drink, dt / drink.fillTime);
            Stretch(tap.position, Vector3.Lerp(tap.position, Cup.Surface, fall), thickness * (1 + .17f * Mathf.Sin(Time.time * 31)));
            Hum(.8f, .9f + Cup.Level * .35f);      // a filling cup sounds higher and higher
            yield return null;
        }
        for (float t = 0; t < 1 && Cup; t += Time.deltaTime / .12f)     // the last of it falls in
        {
            Stretch(Vector3.Lerp(tap.position, Cup.Surface, t), Cup.Surface, thickness * .8f);
            yield return null;
        }
        stream.gameObject.SetActive(false);
        Running = false;
        Filled();
        if (!Cup) yield break;
        Cup.Item.Squash(1.5f);
        GameAudio.Play(Sfx.Bell, slot.position);
    }

    void Hum(float volume, float pitch)
    {
        sound.volume = Mathf.MoveTowards(sound.volume, GameSettings.Effects * volume, Time.deltaTime * 5);
        sound.pitch = pitch;
    }

    void Stretch(Vector3 top, Vector3 low, float radius)
    {
        stream.position = (top + low) / 2;
        stream.localScale = new Vector3(radius * 2, Mathf.Max(.001f, (top.y - low.y) / 2), radius * 2);
    }

    bool UnderTap(Cup c)
    {
        Vector3 d = c.transform.position - slot.position;
        return c.Item.IsFree && Mathf.Abs(d.y) < .1f && new Vector2(d.x, d.z).magnitude < .13f;
    }

    protected virtual void Update()
    {
        if (Coop.IsGuest)       // the host shows what runs into the cup
        {
            if (stream.gameObject.activeSelf) Hum(.8f, 1.05f); else if (sound.volume > 0) sound.volume = Mathf.MoveTowards(sound.volume, 0, Time.deltaTime * 5);
            return;
        }
        if (!Running && sound.volume > 0) sound.volume = Mathf.MoveTowards(sound.volume, 0, Time.deltaTime * 5);
        if (startsItself && Cup && !Cup.Full && !Running && !Busy) { Pour(); return; }
        if (Busy || Running || Cup) return;
        // a cup put there by hand counts as well
        foreach (var item in Carryable.All)
        {
            if (!item.TryGetComponent(out Cup c) || c.size != size || !UnderTap(c) || item.Body.linearVelocity.magnitude > .1f) continue;
            StartCoroutine(Place(c));
            break;
        }
    }

    public virtual void Clear()
    {
        StopAllCoroutines();
        if (Cup) Destroy(Cup.gameObject);
        Cup = null;
        Busy = Running = false;
        stream.gameObject.SetActive(false);
    }
}
