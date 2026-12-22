using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// A row of places where finished food or drinks wait for a waiter. A place is taken while something stands on it,
/// however it got there, so places can't be forgotten or given away twice.
public class PassShelf : MonoBehaviour
{
    [Range(1, 12), Tooltip("How many dishes can wait. The places are laid out when the game starts.")]
    public int capacity = 6;
    public int perRow = 6;
    [Tooltip("The middle of the front row, at the height of the table top; the first place is the one farthest to its left.")]
    public Transform middle;
    public Vector2 spacing = new Vector2(.32f, .26f);
    [Tooltip("Copied for every place.")]
    public Transform plate, sign;
    public Sfx arrival = Sfx.Bell;

    protected class Slot { public Vector3 spot; public Carryable food, spared; public Text label; public GameObject sign; }

    protected readonly List<Slot> slots = new List<Slot>();
    ServingTray tray;

    void Awake()
    {
        tray = FindAnyObjectByType<ServingTray>();
        for (int i = 0; i < capacity; i++)
        {
            int row = i / perRow, inRow = Mathf.Min(perRow, capacity - row * perRow);
            var place = Instantiate(plate, middle);
            place.localPosition = new Vector3((i % perRow - (inRow - 1) / 2f) * spacing.x, 0, row * spacing.y);
            place.gameObject.SetActive(true);
            var card = Instantiate(sign, middle);
            card.localPosition = new Vector3(place.localPosition.x, sign.localPosition.y, sign.localPosition.z);
            card.gameObject.SetActive(false);
            slots.Add(new Slot { spot = place.position + Vector3.up * .008f, sign = card.gameObject, label = card.GetComponentInChildren<Text>(true) });
        }
        plate.gameObject.SetActive(false);
        sign.gameObject.SetActive(false);
    }

    public int Taken { get { Look(); int n = 0; foreach (var s in slots) if (s.food) n++; return n; } }
    public bool HasRoom => Free(out _);

    /// The first free place.
    public bool Free(out Vector3 spot)
    {
        Look();
        foreach (var s in slots) if (Free(s)) { spot = s.spot; return true; }
        spot = default;
        return false;
    }

    /// Everything that could be taken away right now, from the first place on.
    public IEnumerable<Carryable> Standing
    {
        get
        {
            Look();
            foreach (var s in slots) if (s.food && s.food.IsFree) yield return s.food;
        }
    }

    /// Nothing stands there, and nobody left a tray on it.
    bool Free(Slot s)
    {
        if (s.food) return false;
        if (!tray || tray.IsCarried) return true;
        Vector3 d = tray.transform.position - s.spot;
        return Mathf.Abs(d.y) > .25f || new Vector2(d.x, d.z).magnitude > tray.radius + .14f;
    }

    protected void Look()
    {
        foreach (var s in slots)
        {
            s.food = null;
            foreach (var c in Carryable.All)
            {
                if (c.IsHeld || c.IsBroken || c.IsOnTray) continue;
                Vector3 d = c.transform.position - s.spot;
                if (Mathf.Abs(d.y) < .2f && new Vector2(d.x, d.z).magnitude < spacing.x * .5f) { s.food = c; break; }
            }
        }
    }

    /// Stands it on the first free place. False when there is none.
    public bool Put(Carryable food)
    {
        Look();
        Slot place = null;
        foreach (var s in slots) if (s.food == food) place = s;       // held over it already
        if (place == null) foreach (var s in slots) if (Free(s)) { place = s; break; }
        if (place == null) return false;
        food.Pin(true);
        food.transform.SetPositionAndRotation(place.spot, middle.rotation * Quaternion.Euler(0, 180, 0));
        food.Pin(false);
        food.Squash(food.GetComponent<Cup>() ? 1.5f : 4);
        place.food = food;
        Spare(place);
        GameAudio.Play(arrival, place.spot);
        return true;
    }

    /// A tray carried past must not sweep the food off the pass.
    void Spare(Slot s)
    {
        if (!tray || s.spared == s.food) return;
        Touch(s.spared, true);
        Touch(s.food, false);
        s.spared = s.food;
    }

    void Touch(Carryable food, bool collide)
    {
        if (!food) return;
        food.OnPass = !collide;
        foreach (var a in food.GetComponentsInChildren<Collider>()) foreach (var b in tray.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(a, b, !collide);
    }

    void Update()
    {
        Look();
        foreach (var s in slots)
        {
            Spare(s);
            var line = s.food && s.food.TryGetComponent(out Servable f) ? f.For : null;
            int table = line != null ? line.order.table : s.food ? s.food.ToldTable : 0;
            if (s.sign.activeSelf != table > 0) s.sign.SetActive(table > 0);
            if (table <= 0) continue;
            string text = $"TABLE {table}";
            if (s.label.text != text) s.label.text = text;
        }
    }
}
