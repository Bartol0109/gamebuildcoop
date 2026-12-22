using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// The fridge in the store room with all the fish, a board for every kind. What lies in it and how a box is emptied is up to the SupplyRack next to this;
/// here are only the doors, which open only for somebody who brings fish, and the numbers on the boards.
[RequireComponent(typeof(SupplyRack))]
public class FishFridge : MonoBehaviour
{
    [Tooltip("Hanging on the right and on the left.")]
    public Transform[] doors;
    public float opens = 2.1f, angle = 100;
    [Tooltip("In the order of the rack's places.")]
    public Text[] labels;

    SupplyRack rack;
    PlayerInteractor player;
    float open;
    bool wide;

    void Start()
    {
        rack = GetComponent<SupplyRack>();
        player = FindAnyObjectByType<PlayerInteractor>();
        StockManager.Instance.Changed += Count;
        Count();
    }

    void OnDestroy() { if (StockManager.Instance) StockManager.Instance.Changed -= Count; }

    void Count()
    {
        for (int i = 0; i < labels.Length; i++) labels[i].text = $"{rack.places[i].supply.displayName}   {StockManager.Instance.Portions(rack.places[i].supply)}";
    }

    void Update()
    {
        Vector3 to = transform.InverseTransformPoint(player.transform.position);
        bool near = to.z > 0 && to.magnitude < opens + (wide ? .4f : 0);
        bool want = rack.places.Any(p => SupplyRack.Unpacks(p.supply)) || near && player.Holds<SupplyBox>() is { } box && box && box.cargo.Any(c => rack.places.Any(p => p.supply == c.supply));
        if (want != wide) { wide = want; GameAudio.Play(want ? Sfx.Snap : Sfx.Place, transform.position + Vector3.up); }
        open = Mathf.MoveTowards(open, want ? 1 : 0, Time.deltaTime / .45f);
        for (int i = 0; i < doors.Length; i++) doors[i].localRotation = Quaternion.Euler(0, (i == 0 ? 1 : -1) * angle * Mathf.SmoothStep(0, 1, open), 0);
    }
}
