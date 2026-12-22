using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Carried through the shop in one hand. What is in it belongs to the shop until it is paid for.
[RequireComponent(typeof(Carryable))]
public class ShoppingBasket : MonoBehaviour
{
    public static readonly List<ShoppingBasket> All = new List<ShoppingBasket>();

    public int holds = SupplyBox.Holds, kegs = 2;
    [Tooltip("Where the packs lie, and how big they are in here.")]
    public Transform[] places;
    public float size = .5f;

    public readonly List<Cargo> cargo = new List<Cargo>();
    public Carryable Item { get; private set; }
    /// The shop it belongs to.
    public BasketStack Home { get; set; }
    public float Total => Cargo.Price(cargo);
    public int Packs => cargo.Where(c => !c.supply.keg).Sum(c => c.packs);
    public int Kegs => cargo.Where(c => c.supply.keg).Sum(c => c.packs);
    public bool RoomFor(Supply s) => s.keg ? Kegs < kegs : Packs < holds;

    readonly List<Transform> inside = new List<Transform>();
    /// In the order they were put in.
    public IReadOnlyList<Transform> Inside => inside;

    void Awake() => Item = GetComponent<Carryable>();
    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    /// From the shelf into the basket. A keg is only written down; it waits at the till.
    public void Add(Supply s, Vector3 from)
    {
        Cargo.Add(cargo, s, 1);
        if (s.keg) return;
        var place = places[(Packs - 1) % places.Length];
        var pack = Instantiate(s.pack, from, Quaternion.identity, Item.visual).transform;
        inside.Add(pack);
        StartCoroutine(Drop(pack, place));
    }

    /// The basket moves while the pack is on its way, so this goes by where it is inside.
    System.Collections.IEnumerator Drop(Transform pack, Transform place)
    {
        Vector3 from = pack.localPosition;
        for (float t = 0; t < 1 && pack; t += Time.deltaTime / .3f)
        {
            float k = Mathf.SmoothStep(0, 1, t);
            pack.localPosition = Vector3.Lerp(from, place.localPosition, k) + Vector3.up * (.14f * Mathf.Sin(t * Mathf.PI));
            pack.localScale = Vector3.one * Mathf.Lerp(1, size, k);
            yield return null;
        }
        if (!pack) yield break;
        pack.localPosition = place.localPosition;
        pack.localRotation = place.localRotation;
        pack.localScale = Vector3.one * size;
        Item.Squash(.8f);
    }
}