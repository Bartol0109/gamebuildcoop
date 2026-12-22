using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// A rack in the store room, or the corner with the kegs. It shows what is left, and a box is emptied onto it.
public class SupplyRack : Interactable
{
    [System.Serializable]
    public class Place
    {
        public Supply supply;
        [Tooltip("One for each pack that fits; as many are shown as there are.")]
        public Transform[] packs;
    }

    public Place[] places = new Place[0];

    static readonly List<SupplyRack> racks = new List<SupplyRack>();
    bool busy;
    SupplyBox unpacked;
    public static bool Unpacking => racks.Any(r => r.busy);
    /// Somebody is emptying a box with this in it, at whatever rack.
    public static bool Unpacks(Supply s) => racks.Any(r => r.busy && r.unpacked && r.unpacked.cargo.Any(c => c.supply == s));

    protected override void OnEnable() { base.OnEnable(); racks.Add(this); }
    protected override void OnDisable() { base.OnDisable(); racks.Remove(this); }

    void Start()
    {
        StockManager.Instance.Changed += Refresh;
        Refresh();
    }

    void OnDestroy() { if (StockManager.Instance) StockManager.Instance.Changed -= Refresh; }

    void Refresh()
    {
        foreach (var p in places)
        {
            int full = Mathf.CeilToInt(StockManager.Instance.Portions(p.supply) / (float)p.supply.perPack);
            for (int i = 0; i < p.packs.Length; i++) if (p.packs[i].gameObject.activeSelf != i < full) p.packs[i].gameObject.SetActive(i < full);
        }
    }

    /// Drinks go into the fridges by the bar, everything else into the store room.
    bool ForDrinks => places.Length > 0 && places[0].supply.bottled;
    bool Belongs(SupplyBox box) => box && box.cargo.Any(c => c.supply.bottled == ForDrinks);

    Supply KegSupply => places.FirstOrDefault(x => x.supply && x.supply.keg)?.supply;

    public override bool ClickToo => KegSupply != null;

    public override string Prompt(PlayerInteractor p)
    {
        if (busy) return null;
        if (p.Holds<SupplyBox>() is { } box && box) return Belongs(box) ? "Put Away Supplies" : ForDrinks ? "That belongs in the store room" : "Drinks go into the big fridges by the bar";

        var kegSup = KegSupply;
        if (kegSup)
        {
            var heldKeg = p.Holds<BeerKeg>();
            if (heldKeg) return heldKeg.IsEmpty ? "Keg is empty — throw in trash" : $"Store Beer Keg ({heldKeg.pours}/{heldKeg.capacity})";
            int portions = StockManager.Instance.Portions(kegSup);
            int kegsLeft = Mathf.CeilToInt(portions / (float)Mathf.Max(1, kegSup.perPack));
            if (kegsLeft > 0)
                return p.HandFree ? $"Take Beer Keg ({kegsLeft} in stock)" : "Free both hands to take a beer keg";
            return "No spare beer kegs in store room";
        }
        return string.Join("     ", places.Select(x => $"{x.supply.displayName} {StockManager.Instance.Portions(x.supply)}"));
    }

    public override bool Usable(PlayerInteractor p)
    {
        if (busy) return false;
        if (p.Holds<SupplyBox>() is { } box && box) return Belongs(box);
        var kegSup = KegSupply;
        if (!kegSup) return false;
        var heldKeg = p.Holds<BeerKeg>();
        if (heldKeg) return !heldKeg.IsEmpty;
        return p.HandFree && StockManager.Instance.Portions(kegSup) > 0;
    }

    public override bool Takes(Carryable item) => !busy && (Belongs(item.GetComponent<SupplyBox>()) || (KegSupply != null && item.TryGetComponent(out BeerKeg k) && !k.IsEmpty));

    public override void Interact(PlayerInteractor p)
    {
        if (busy) return;
        var box = p.Holds<SupplyBox>();
        if (box && !Belongs(box)) return;
        if (box)
        {
            p.Take(box.Item);
            StartCoroutine(Unpack(box, p));
            return;
        }

        var kegSup = KegSupply;
        if (!kegSup) return;

        var heldKeg = p.Holds<BeerKeg>();
        if (heldKeg && !heldKeg.IsEmpty)
        {
            p.Take(heldKeg.Item);
            StartCoroutine(StoreKeg(heldKeg, kegSup));
            return;
        }

        int portions = StockManager.Instance.Portions(kegSup);
        if (p.HandFree && portions > 0)
        {
            int cap = kegSup.perPack > 0 ? kegSup.perPack : BeerKeg.DefaultCapacity;
            int take = Mathf.Min(cap, portions);
            StockManager.Use(kegSup, take * kegSup.pieces);
            var spot = PlaceOf(kegSup);
            Vector3 at = spot ? spot.position : transform.position + Vector3.up * 0.2f;
            var fresh = BeerKeg.Create(at, Quaternion.identity, take, cap);
            if (p.Give(fresh.Item)) GameAudio.Play(Sfx.Keg, at);
            else { Destroy(fresh.gameObject); StockManager.Instance.AddPortions(kegSup, take); }
        }
    }

    /// He may have left meanwhile.
    static void Tell(PlayerInteractor p, string words) { if (p) p.Hear(words); }

    IEnumerator StoreKeg(BeerKeg keg, Supply kegSup)
    {
        busy = true;
        keg.Item.Pin(true);
        var spot = PlaceOf(kegSup);
        yield return StartCoroutine(SupplyBox.Hop(keg.transform, spot ? spot.position : transform.position, spot ? spot.rotation : transform.rotation, 1f, 0.12f, 0.45f));
        StockManager.Instance.AddPortions(kegSup, keg.pours);
        GameAudio.Play(Sfx.Keg, keg.transform.position);
        Destroy(keg.gameObject);
        busy = false;
    }

    /// Where the next pack of this goes; the places further back are taken first.
    static Transform PlaceOf(Supply s)
    {
        foreach (var r in racks)
            foreach (var p in r.places)
                if (p.supply == s) return p.packs.FirstOrDefault(t => !t.gameObject.activeSelf) ?? p.packs[p.packs.Length - 1];
        return null;
    }

    IEnumerator Unpack(SupplyBox box, PlayerInteractor p)
    {
        Vector3 eye = p.Eye;
        SaveGame.Now();
        busy = true;
        unpacked = box;
        box.Item.Pin(true);
        var t = box.transform;
        var all = box.cargo.Where(c => c.supply.bottled == ForDrinks).SelectMany(c => Enumerable.Repeat(c.supply, c.packs)).ToList();
        if (!box.flaps)
        {
            // a keg goes straight to the others
            var spot = PlaceOf(all[0]);
            yield return StartCoroutine(SupplyBox.Hop(t, spot ? spot.position : t.position, spot ? spot.rotation : t.rotation, 1, .12f, .55f));
            GameAudio.Play(Sfx.Keg, t.position);
        }
        else
        {
            // the box goes down on the floor between the player and the rack
            Vector3 to = Vector3.Lerp(transform.position, eye, .52f);
            to.y = transform.position.y + .01f;
            yield return StartCoroutine(SupplyBox.Hop(t, to, Quaternion.Euler(0, transform.eulerAngles.y, 0), 1, .05f, .32f));
            GameAudio.Play(Sfx.Box, to);
            box.Open(true);
            yield return new WaitForSeconds(.15f);
        }
        int landing = 0;
        foreach (var s in all)
        {
            var spot = PlaceOf(s);
            if (!box.flaps || !spot) { StockManager.Instance.Add(s, 1); continue; }
            landing++;
            var pack = Instantiate(s.pack, t.position + Vector3.up * .12f, Quaternion.Euler(0, transform.eulerAngles.y, 0)).transform;
            StartCoroutine(Land(pack, spot, s));
            GameAudio.Play(Sfx.Pick, t.position);
            yield return new WaitForSeconds(.2f);
        }
        while (landing > 0) yield return null;
        box.cargo.RemoveAll(c => c.supply.bottled == ForDrinks);
        if (box.cargo.Count > 0)        // the rest is for somewhere else
        {
            box.Open(false);
            box.Item.Pin(false);
            GameAudio.Play(Sfx.Box, t.position);
            Tell(p, ForDrinks ? "The rest belongs in the store room" : "The drinks go into the big fridges by the bar");
            busy = false;
            yield break;
        }
        if (box.flaps)      // folded flat, and away
        {
            GameAudio.Play(Sfx.Box, t.position);
            for (float k = 1; k > 0; k -= Time.deltaTime / .25f) { t.localScale = new Vector3(1 + (1 - k) * .15f, Mathf.Max(.03f, k * k), 1); yield return null; }
            Puffs.Play(t.position, 5, .5f);
        }
        Destroy(box.gameObject);
        GameAudio.Play(Sfx.Done, transform.position);
        Tell(p, "Supplies put away");
        busy = false;

        IEnumerator Land(Transform pack, Transform spot, Supply s)
        {
            yield return StartCoroutine(SupplyBox.Hop(pack, spot.position, spot.rotation, spot.localScale.x, .22f, .42f));
            Destroy(pack.gameObject);
            StockManager.Instance.Add(s, 1);
            GameAudio.Play(Sfx.Place, spot.position);
            landing--;
        }
    }
}