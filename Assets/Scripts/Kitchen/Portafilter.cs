using UnityEngine;

/// The handle with the little basket. Carries ground coffee from the grinder to the machine.
[RequireComponent(typeof(Carryable))]
public class Portafilter : MonoBehaviour
{
    [Tooltip("The little hill of coffee; its origin is at the bottom of the basket.")]
    public Transform grounds;
    public float depth = .024f;

    public Carryable Item { get; private set; }
    /// 0 - 1
    public float Grounds { get; private set; }
    public bool Full => Grounds >= .999f;
    public Vector3 Surface => grounds.position + transform.up * (depth * Grounds);

    Vector3 size;

    void Awake()
    {
        Item = GetComponent<Carryable>();
        size = grounds.localScale;
        SetGrounds(0);
    }

    public void SetGrounds(float amount)
    {
        Grounds = Mathf.Clamp01(amount);
        grounds.gameObject.SetActive(Grounds > .01f);
        float side = Mathf.Lerp(.55f, 1, Mathf.Sqrt(Grounds));
        grounds.localScale = Vector3.Scale(size, new Vector3(side, Mathf.Max(Grounds, .05f), side));
        Item.displayName = Full ? "Portafilter (full)" : "Portafilter";
    }
}
