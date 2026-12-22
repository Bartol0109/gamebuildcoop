using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// A round table of the beach café. Above it hangs what its guests still want; bring it and press the key, or click it onto the table.
public class CafeTable : Interactable
{
    public class Wish
    {
        public Guest guest;
        public readonly List<Product> wants = new List<Product>();
        public readonly List<Servable> got = new List<Servable>();
        public float bill;
    }

    public Seat[] seats;
    public Text label;

    readonly List<Wish> wishes = new List<Wish>();
    public int Guests
    {
        get { int n = 0; foreach (var s in seats) if (s.Taken) n++; return n; }
    }

    public void Add(Wish w) { wishes.Add(w); Show(); }
    public void Remove(Wish w) { wishes.Remove(w); Show(); }

    void Show()
    {
        var all = new List<string>();
        foreach (var w in wishes) foreach (var p in w.wants) all.Add(p.displayName);
        label.text = string.Join("\n", all);
        label.transform.parent.gameObject.SetActive(all.Count > 0);
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam && label.gameObject.activeInHierarchy) label.transform.parent.rotation = Quaternion.LookRotation(label.transform.parent.position - cam.transform.position);
    }

    /// Who here wants it, and the first thing the player carries that someone wants.
    (Wish, Servable) Match(PlayerInteractor p)
    {
        foreach (var item in p.Carried())
            if (item.TryGetComponent(out Servable s) && s.product && Wanted(s.product) is Wish w) return (w, s);
        return (null, null);
    }

    Wish Wanted(Product p)
    {
        foreach (var w in wishes) if (w.wants.Contains(p)) return w;
        return null;
    }

    public override string Prompt(PlayerInteractor p)
    {
        if (wishes.Count == 0) return null;
        var (w, s) = Match(p);
        return w != null ? "Serve " + s.product.displayName : "Bring what they ordered";
    }

    public override bool Usable(PlayerInteractor p) => Match(p).Item1 != null;
    public override bool Takes(Carryable item) => item.TryGetComponent(out Servable s) && s.product && Wanted(s.product) != null;

    public override void Interact(PlayerInteractor p)
    {
        var (w, s) = Match(p);
        if (w == null) return;
        p.Take(s.Item);
        // on the table in front of whoever ordered it, next to what is there already
        Transform seat = w.guest.Seat ? w.guest.Seat.transform : transform;
        Vector3 toward = Vector3.ProjectOnPlane(seat.position - transform.position, Vector3.up).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, toward);
        s.Item.Pin(true);
        s.transform.SetPositionAndRotation(transform.position + toward * .24f + side * ((w.got.Count % 3) - 1) * .15f + Vector3.up * Seat.TableTop,
                                          Quaternion.LookRotation(-toward));
        if (s.Dish) s.Dish.LeavePlate();
        w.wants.Remove(s.product);
        w.got.Add(s);
        w.bill += CafeService.Price(s.product);
        GameAudio.Play(Sfx.Served, transform.position);
        Show();
    }
}
