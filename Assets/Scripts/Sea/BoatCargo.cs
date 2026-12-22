using System.Collections;
using System.Linq;
using UnityEngine;

/// The place in front of the wheel, where boxes travel. They stay in the boat until somebody takes them out.
public class BoatCargo : Interactable
{
    public MotorBoat boat;
    public Transform[] places;

    Carryable[] load;

    void Awake() => load = new Carryable[places.Length];

    int Room => System.Array.FindIndex(load, c => !c);
    Carryable Last => load.LastOrDefault(c => c);
    public int Count => load.Count(c => c);

    public bool CanLoad(Carryable item) => Room >= 0 && item && item.GetComponent<SupplyBox>();

    public override bool ClickToo => true;
    public override bool Takes(Carryable item) => boat.Owned && !boat.Taken && CanLoad(item);

    public override string Prompt(PlayerInteractor p)
    {
        if (boat.Taken || !boat.Owned) return null;
        if (p.Holds<SupplyBox>() is { } mine && mine) return CanLoad(mine.Item) ? "Load into Boat" : "The boat is full";
        if (!Last) return null;
        return p.CanTake(Last) ? "Take " + Last.GetComponent<SupplyBox>().Contents : "Needs both hands, put everything else down first";
    }

    public override bool Usable(PlayerInteractor p) => p.Holds<SupplyBox>() is { } mine && mine ? CanLoad(mine.Item) : Last && p.CanTake(Last);

    public override void Interact(PlayerInteractor p)
    {
        if (!Usable(p)) return;
        if (p.Holds<SupplyBox>() is { } mine && mine) { Load(p, mine.Item); return; }
        var item = Last;
        load[System.Array.IndexOf(load, item)] = null;
        StopAllCoroutines();
        Settle();
        item.transform.SetParent(null, true);
        item.Pin(false);
        p.Give(item);
        GameAudio.Play(Sfx.Box, item.transform.position);
    }

    public void Load(PlayerInteractor p, Carryable item)
    {
        int at = Room;
        p.Take(item);
        item.Pin(true);
        load[at] = item;
        item.transform.SetParent(places[at], true);
        StartCoroutine(PutDown(item.transform));
    }

    /// The boat moves meanwhile, so this goes by where the place is in it.
    IEnumerator PutDown(Transform t)
    {
        Vector3 from = t.localPosition;
        Quaternion turn = t.localRotation;
        for (float k = 0; k < 1; k += Time.deltaTime / .45f)
        {
            float s = Mathf.SmoothStep(0, 1, k);
            t.localPosition = Vector3.Lerp(from, Vector3.zero, s) + Vector3.up * (.3f * Mathf.Sin(k * Mathf.PI));
            t.localRotation = Quaternion.Slerp(turn, Quaternion.identity, s);
            yield return null;
        }
        Settle();
        GameAudio.Play(Sfx.Box, t.position);
    }

    void Settle() { foreach (var c in load) if (c) c.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity); }
}
