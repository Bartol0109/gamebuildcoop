using System;
using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;

/// Put the portafilter into the fork, click, and it fills with ground coffee.
public class CoffeeGrinder : Interactable
{
    public FilterDock dock;
    [Tooltip("Where the coffee falls out.")]
    public Transform chute;
    [Tooltip("One crumb of coffee; copied.")]
    public Transform crumb;
    [Tooltip("Trembles while it works.")]
    public Transform body;
    public AudioClip grinding;
    public float seconds = 3.2f;
    [Tooltip("What the beans in the hopper are for.")]
    public Product coffee;

    public bool Running { get; private set; }

    Transform[] crumbs;
    Vector2[] spread;
    AudioSource sound;
    Vector3 rest;

    void Awake()
    {
        sound = GameAudio.Loop(chute.gameObject, grinding);
        rest = body.localPosition;
        crumbs = new Transform[22];
        spread = new Vector2[crumbs.Length];
        for (int i = 0; i < crumbs.Length; i++)
        {
            crumbs[i] = i == 0 ? crumb : Instantiate(crumb, crumb.parent);
            crumbs[i].localScale = Vector3.one * Random.Range(.0045f, .0085f);
            crumbs[i].localRotation = Random.rotation;
            crumbs[i].gameObject.SetActive(false);
            spread[i] = Random.insideUnitCircle * .018f;
        }
    }

    (string text, Action act) Now(PlayerInteractor p)
    {
        if (Running) return ("Grinding...", null);
        if (dock.Moving) return (null, null);
        var f = p.Holds<Portafilter>();
        if (f) return dock.Filter ? (null, null) : f.Full ? ("Already full of coffee", null) : ("Place Portafilter", () => { p.Take(f.Item); dock.Insert(f); });
        if (!p.HandFree) return (null, null);
        if (!dock.Filter) return ("Place the portafilter here first", null);
        return dock.Filter.Full ? ("Take Portafilter", () => dock.GiveTo(p)) : StockManager.Has(coffee) ? ("Grind Coffee", Begin) : ("No coffee beans left", null);
    }

    public void Begin() { if (!Running && !dock.Moving && dock.Filter && !dock.Filter.Full && StockManager.Use(coffee)) StartCoroutine(Grind()); }

    public override string Prompt(PlayerInteractor p) => Now(p).text;
    public override bool Usable(PlayerInteractor p) => Now(p).act != null;
    public override void Interact(PlayerInteractor p) => Now(p).act?.Invoke();
    public override bool ClickToo => true;
    public override bool ClearView => true;
    public override bool Takes(Carryable item) => !Running && !dock.Moving && !dock.Filter && item.TryGetComponent(out Portafilter f) && !f.Full;

    IEnumerator Grind()
    {
        Running = true;
        var f = dock.Filter;
        GameAudio.Play(Sfx.Click, transform.position);
        for (float t = -.35f; t < seconds && f; t += Time.deltaTime)      // the motor first, then the coffee
        {
            body.localPosition = rest + Random.insideUnitSphere * .0016f;
            sound.volume = Mathf.MoveTowards(sound.volume, GameSettings.Effects * .7f, Time.deltaTime * 6);
            sound.pitch = t < 0 ? 1 + t : 1 + .03f * Mathf.Sin(t * 13);
            if (t > 0) f.SetGrounds(t / seconds);
            for (int i = 0; i < crumbs.Length; i++)
            {
                float k = t * 3.4f - i / (float)crumbs.Length;
                bool falls = k > 0 && t < seconds - .1f;
                crumbs[i].gameObject.SetActive(falls);
                k -= Mathf.Floor(k);
                Vector3 side = new Vector3(spread[i].x, 0, spread[i].y);
                if (falls) crumbs[i].position = Vector3.Lerp(chute.position + side * .5f, f.Surface + side * 1.2f, k * k);
            }
            yield return null;
        }
        if (f) f.SetGrounds(1);
        Stop();
        GameAudio.Play(Sfx.Accept, transform.position);
    }

    void Stop()
    {
        Running = false;
        body.localPosition = rest;
        foreach (var c in crumbs) c.gameObject.SetActive(false);
    }

    public Transform[] Crumbs => crumbs;

    void Update() { if (Coop.IsGuest) sound.volume = Mathf.MoveTowards(sound.volume, System.Array.Exists(crumbs, c => c.gameObject.activeSelf) ? GameSettings.Effects * .7f : 0, Time.deltaTime * 5); else if (!Running && sound.volume > 0) sound.volume = Mathf.MoveTowards(sound.volume, 0, Time.deltaTime * 5); }

    public void Clear()
    {
        StopAllCoroutines();
        Stop();
        if (dock.Filter) dock.Eject();
    }
}
