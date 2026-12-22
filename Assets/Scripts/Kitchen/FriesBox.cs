using UnityEngine;

/// The red carton for fries. While it is being filled it counts how many are in it and what they are like;
/// as part of a finished dish it only shows how many are left.
public class FriesBox : MonoBehaviour
{
    public int Count { get; private set; }
    /// Average seconds in the oil, and how much oil was still on them.
    public float Heat { get; private set; }
    public float Wet { get; private set; }

    /// Every carton there is, also the one that is part of a finished dish.
    public static readonly System.Collections.Generic.List<FriesBox> All = new System.Collections.Generic.List<FriesBox>();
    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    Transform sticks;
    Vector3 size;
    static MaterialPropertyBlock block;

    void Awake()
    {
        // they grow out of the bottom, whichever way the model was exported
        var model = transform.Find("Sticks");
        sticks = new GameObject("Fill").transform;
        sticks.SetParent(transform, false);
        sticks.position = model.position;
        sticks.rotation = transform.rotation;
        model.SetParent(sticks, true);
        size = sticks.localScale;
        Fill(0);
    }

    public void Fill(float amount)
    {
        sticks.gameObject.SetActive(amount > .01f);
        sticks.localScale = Vector3.Scale(size, new Vector3(Mathf.Lerp(.8f, 1, amount), Mathf.Lerp(.35f, 1, amount), Mathf.Lerp(.8f, 1, amount)));
    }

    public void Tint(Color c)
    {
        block ??= new MaterialPropertyBlock();
        block.SetColor("_BaseColor", c);
        foreach (var r in sticks.GetComponentsInChildren<Renderer>(true)) r.SetPropertyBlock(block);
    }

    public void Add(int n, float heat, float wet, int full, CookingProfile profile)
    {
        if (n <= 0) return;
        Heat = (Heat * Count + heat * n) / (Count + n);
        Wet = (Wet * Count + wet * n) / (Count + n);
        Count += n;
        Fill(Count / (float)full);
        Tint(profile.At(Heat));
    }
}
