using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// A cardboard box with shopping in it, or a keg. Needs both hands.
[RequireComponent(typeof(Carryable))]
public class SupplyBox : Interactable
{
    public const int Holds = 8;

    public List<Cargo> cargo = new List<Cargo>();
    [Tooltip("The lid; a keg has none.")]
    public GameObject flaps;

    public Carryable Item { get; private set; }

    void Awake() => Item = GetComponent<Carryable>();

    /// Nothing but drinks: that comes in a crate.
    public static bool Drinks(List<Cargo> cargo) => cargo.Count > 0 && cargo.TrueForAll(c => c.supply.bottled);

    public string Contents
    {
        get
        {
            var words = cargo.Take(3).Select(c => c.packs > 1 ? $"{c.supply.displayName} x{c.packs}" : c.supply.displayName);
            return string.Join(", ", words) + (cargo.Count > 3 ? ", ..." : "");
        }
    }

    public override Vector3 Focus => transform.position + transform.up * (Item.height / 2);
    public override string Prompt(PlayerInteractor p) => !Item.IsFree ? null : p.CanTake(Item) ? "Carry " + Contents : "Needs both hands, put everything else down first";
    public override bool Usable(PlayerInteractor p) => Item.IsFree && p.CanTake(Item);
    public override void Interact(PlayerInteractor p) { if (p.Give(Item)) GameAudio.Play(Sfx.Box, transform.position); }

    public void Open(bool on) { if (flaps) flaps.SetActive(!on); }

    /// Everything that is just on its way through the air.
    public static readonly HashSet<Transform> Flying = new HashSet<Transform>();

    static readonly AnimationCurve Arc = new AnimationCurve(new Keyframe(0, 0, 4, 4), new Keyframe(.5f, 1, 0, 0), new Keyframe(1, 0, -4, -4));

    /// A pack on its way from one place to another: lifted out, over, and down.
    public static IEnumerator<object> Hop(Transform thing, Vector3 to, Quaternion turn, float size, float arc, float seconds)
    {
        Flying.RemoveWhere(t => !t);
        Flying.Add(thing);
        Vector3 from = thing.position, small = thing.localScale;
        Quaternion start = thing.rotation;
        for (float t = 0; t < 1 && thing; t += Time.deltaTime / seconds)
        {
            float k = Mathf.SmoothStep(0, 1, t);
            thing.SetPositionAndRotation(Vector3.Lerp(from, to, k) + Vector3.up * (arc * Arc.Evaluate(t)), Quaternion.Slerp(start, turn, k));
            thing.localScale = Vector3.Lerp(small, Vector3.one * size, k);
            yield return null;
        }
        Flying.Remove(thing);
        if (!thing) yield break;
        thing.SetPositionAndRotation(to, turn);
        thing.localScale = Vector3.one * size;
    }
}