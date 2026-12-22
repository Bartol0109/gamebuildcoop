using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

/// What was ordered on the computer is brought by van: it stops at the entrance for a few seconds with its doors open, meanwhile
/// everything turns up on the pallets by the store room, and it drives on. From there somebody has to put it on the racks.
public class DeliveryManager : MonoBehaviour
{
    public static DeliveryManager Instance { get; private set; }

    public float fee = 5;
    [Tooltip("Seconds until the van sets off, from - to.")]
    public Vector2 packing = new Vector2(10, 18);
    public DeliveryVan van;
    [Tooltip("Seconds the van stands with open doors before the first parcel is there, and after the last.")]
    public Vector2 unloading = new Vector2(1, 1.2f);
    public SupplyBox box, keg;
    [Tooltip("Where the parcels are put down, nearest to the wall first.")]
    public Transform[] places = new Transform[0];

    public bool Busy { get; private set; }
    /// Paid for, and not put down yet.
    public List<List<Cargo>> Coming { get; private set; } = new List<List<Cargo>>();
    public string Status { get; private set; } = "";
    public event Action Changed;

    WaiterMotor player;

    void Awake()
    {
        Instance = this;
        player = FindAnyObjectByType<WaiterMotor>();
    }

    static bool Taken(Transform t) => Carryable.All.Any(c => c.isActiveAndEnabled && !c.IsHeld && new Vector2(c.transform.position.x - t.position.x, c.transform.position.z - t.position.z).sqrMagnitude < .07f
                                                              && Mathf.Abs(c.transform.position.y - t.position.y) < .2f);
    public int FreePlaces => Coop.IsGuest ? toldPlaces : places.Count(t => !Taken(t));
    /// Nothing turns up where somebody is standing.
    bool Clear(Transform t) => !Taken(t) && (!player || new Vector2(player.transform.position.x - t.position.x, player.transform.position.z - t.position.z).magnitude > .62f)
                                         && !RemotePlayer.All.Exists(r => new Vector2(r.transform.position.x - t.position.x, r.transform.position.z - t.position.z).magnitude < .62f);
    public int Parcels(List<Cargo> list) => Cargo.Parcels(list, SupplyBox.Holds).Count;

    int toldPlaces;

    /// In the game of a friend: how far the host's delivery is.
    public void Told(bool busy, string status, int free)
    {
        bool same = busy == Busy && status == Status && free == toldPlaces;
        (Busy, Status, toldPlaces) = (busy, status, free);
        if (!same) Changed?.Invoke();
    }

    void Say(string status, string notice = null)
    {
        Status = status;
        Changed?.Invoke();
        if (notice != null) Coop.SayToAll(notice);
    }

    public void Order(List<Cargo> list)
    {
        if (Busy) return;
        Busy = true;
        Coming = Cargo.Parcels(list, SupplyBox.Holds);
        StartCoroutine(Deliver(Coming.ToList()));
    }

    IEnumerator Deliver(List<List<Cargo>> parcels)
    {
        Say("Your order is being packed", "Thank you! The van will be here soon");
        yield return new WaitForSeconds(Random.Range(packing.x, packing.y));
        Say("The van is on its way");
        yield return van.Arrive();
        Say("The van is here", "The delivery is here!");
        GameAudio.Play(Sfx.Horn, van.transform.position);
        yield return van.Doors(true);
        yield return new WaitForSeconds(unloading.x);
        foreach (var p in parcels)
        {
            for (float t = 0; t < 8 && !places.Any(Clear); t += Time.deltaTime) yield return null;
            var place = places.FirstOrDefault(Clear) ?? places.FirstOrDefault(t => !Taken(t)) ?? places[places.Length - 1];
            bool isKeg = p[0].supply.keg;
            bool drinks = SupplyBox.Drinks(p) && DrinksBar.Instance;
            var parcel = Instantiate(isKeg ? keg : drinks ? DrinksBar.Instance.crate : box, place.position + Vector3.up * .01f, place.rotation);
            parcel.name = isKeg ? "Keg" : drinks ? "Drink Crate" : "Delivery Box";
            parcel.cargo = p;
            Coming.Remove(p);
            parcel.Item.Pin(true);
            GameAudio.Play(isKeg ? Sfx.Keg : Sfx.Box, place.position);
            for (float t = 0; t < 1; t += Time.deltaTime / .16f)
            {
                parcel.transform.localScale = Vector3.one * Mathf.SmoothStep(.3f, 1, t);
                yield return null;
            }
            parcel.transform.localScale = Vector3.one;
            parcel.Item.Pin(false);
            parcel.Item.Squash(1.5f);
            yield return new WaitForSeconds(.2f);
        }
        yield return new WaitForSeconds(unloading.y);
        yield return van.Doors(false);
        Say("Delivered, it stands by the store room", "Your order is by the store room");
        yield return van.Leave();
        Busy = false;
        Say("");
    }
}