using UnityEngine;

/// An umbrella to carry. Guest puts it into the hand; this only knows how to open and close.
public class Brolly : MonoBehaviour
{
    public Transform canopy, stick, grip;
    public MeshRenderer cloth;
    [Tooltip("Two for each umbrella: the first one, and the one of every other panel.")]
    public Material[] colours;
    [Tooltip("Seconds.")]
    public float opening = .42f, closing = .5f;

    /// How far below the hand the stick goes on.
    const float Below = .12f;

    /// 0 - 1.
    public float Open { get; private set; }
    float shown;

    public void Dye(int which)
    {
        var m = cloth.sharedMaterials;
        int pair = which % (colours.Length / 2) * 2;
        m[0] = colours[pair];
        m[1] = colours[pair + 1];
        cloth.sharedMaterials = m;
    }

    public void Snap(bool open) { Open = open ? 1 : 0; shown = 1; }
    public void Hide() { Open = shown = 0; gameObject.SetActive(false); }

    /// 'top' is how high above the hand the cloth is.
    public void Hold(Vector3 hand, Quaternion lean, float top, bool open, float dt)
    {
        shown = Mathf.MoveTowards(shown, 1, dt / .2f);
        Open = Mathf.MoveTowards(Open, open ? 1 : 0, dt / (open ? opening : closing));
        // it springs a little too far and back
        float k = open ? 1 + 1.9f * Mathf.Pow(Open - 1, 3) + .9f * Mathf.Pow(Open - 1, 2) : Mathf.SmoothStep(0, 1, Open);
        transform.SetPositionAndRotation(hand, lean);
        transform.localScale = Vector3.one * Mathf.Lerp(.3f, 1, shown);
        canopy.localPosition = Vector3.up * top;
        canopy.localScale = new Vector3(Mathf.LerpUnclamped(.12f, 1, k), Mathf.LerpUnclamped(2.5f, 1, k), Mathf.LerpUnclamped(.12f, 1, k));
        stick.localPosition = Vector3.up * ((top - Below) / 2 + .035f);
        stick.localScale = new Vector3(1, top + Below + .07f, 1);
        grip.localPosition = Vector3.down * Below;
    }
}
