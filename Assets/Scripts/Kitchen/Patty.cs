using System.Collections.Generic;
using UnityEngine;

public enum PattyState { Raw, Cooking, Cooked, Overcooked, Burnt }

/// A piece of meat. It remembers how long it has been on the heat, wherever it is carried afterwards.
[RequireComponent(typeof(Carryable))]
public class Patty : MonoBehaviour
{
    public static readonly List<Patty> All = new List<Patty>();

    public CookingProfile profile;
    public Transform model;

    /// Seconds on the heat so far.
    public float Heat { get; private set; }
    public Carryable Item { get; private set; }
    /// Lying on something hot right now.
    public bool OnHeat => lastHeat >= Time.time - .05f;
    public PattyState State => profile.StateAt(Heat);
    public string Description => State == PattyState.Cooking && !OnHeat ? "Undercooked" : State.ToString();

    static MaterialPropertyBlock block;
    float lastHeat = -9, shown;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    /// In the game of a friend: there is only the number, its looks come from the host.
    public void Told(CookingProfile p, float heat)
    {
        if (!model) { model = new GameObject("Heat").transform; model.SetParent(transform, false); }
        (profile, Heat, Item) = (p, heat, GetComponent<Carryable>());
    }

    void Awake()
    {
        Item = GetComponent<Carryable>();
        if (profile) Paint();
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public void Cook(float seconds)
    {
        lastHeat = Time.time;
        Heat += seconds;
        if (Mathf.Abs(Heat - shown) > .05f) Paint();
    }

    /// For testing: as if it had been on the heat this long.
    public void SetHeat(float seconds) { Heat = seconds; Paint(); }

    void Paint()
    {
        shown = Heat;
        Paint(model, profile, Heat);
    }

    /// Makes any piece of meat look as if it had been on the heat that long.
    public static void Paint(Transform model, CookingProfile profile, float heat)
    {
        block ??= new MaterialPropertyBlock();
        block.SetColor(BaseColor, profile.At(heat));
        foreach (var r in model.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(block);
        // meat draws together and puffs up a little
        float k = Mathf.Clamp01(heat / profile.cookedAt);
        model.localScale = new Vector3(1 - .07f * k, 1 + .1f * k, 1 - .07f * k);
    }
}
