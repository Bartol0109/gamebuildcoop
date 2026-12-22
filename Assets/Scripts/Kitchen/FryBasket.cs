using System.Collections.Generic;
using UnityEngine;

/// A wire basket over one vat. It slides between two places: down in the hot oil, and up on the rail, where it drips.
/// The fries cook because they are in the oil, whoever put them there.
public class FryBasket : MonoBehaviour
{
    [Tooltip("Where it stands in the oil, and where it hangs on the rail.")]
    public Transform down, up;
    [Tooltip("What one pulls at, and the surface of the oil below.")]
    public Transform handle, oil;
    public CookingProfile profile;
    [Tooltip("One fry, lying along its z axis.")]
    public GameObject fry;
    public Vector3 inside = new Vector3(.21f, .13f, .24f);
    public int capacity = 54;
    [Tooltip("Seconds until the oil has run off.")]
    public float drainTime = 4;

    /// 0 = in the oil, 1 = on the rail.
    public float Level { get; private set; } = 1;
    public bool InOil => Level < .4f;
    public bool Hanging => Level > .97f && goal > .5f;
    /// Seconds in the oil so far; a mixture counts as the average.
    public float Heat { get; private set; }
    /// 1 = just out of the oil, 0 = dry.
    public float Wet { get; private set; }
    public int Count => fries.Count;
    public bool Frying => InOil && Count > 0;
    public PattyState State => profile.StateAt(Heat);
    public bool Spoiled => Count > 0 && State is PattyState.Overcooked or PattyState.Burnt;
    /// Ready to be put into a carton.
    public bool Ready => Hanging && Count > 0 && State == PattyState.Cooked && Wet <= 0;
    public string Description => Count == 0 ? "" : InOil ? State switch { PattyState.Raw or PattyState.Cooking => "Frying", PattyState.Cooked => "Golden!", PattyState.Overcooked => "Too dark", _ => "Burnt" }
        : Wet > 0 && !Spoiled ? "Draining" : State switch { PattyState.Raw => "Raw", PattyState.Cooking => "Too pale", PattyState.Cooked => "Golden", PattyState.Overcooked => "Too dark", _ => "Burnt" };

    /// Went into the oil with something in it; the station makes it hiss.
    public event System.Action<FryBasket> Sank;

    readonly List<Transform> fries = new List<Transform>();
    readonly List<MeshRenderer> skins = new List<MeshRenderer>();
    MaterialPropertyBlock block;
    float goal = 1, hand = -1, swing, swingSpeed, shown = -1, was = 1;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    void Awake() => Place();

    // ------------------------------------------------------------------ up and down
    /// Somebody has it by the handle and holds it at this height.
    public void Hold(float level) => hand = Mathf.Clamp01(level);

    /// Lets go of it: it drops into the oil or is hung up, whichever is nearer.
    public void LetGo() { if (hand < 0) return; goal = hand > .45f ? 1 : 0; hand = -1; }

    public void Lower() { hand = -1; goal = 0; }
    public void Raise() { hand = -1; goal = 1; }

    /// First straight up, then back onto the rail, where it tips a little.
    void Place()
    {
        float lift = Mathf.Clamp01(Level / .78f), back = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.7f, 1, Level));
        Vector3 a = down.position, b = up.position;
        transform.SetPositionAndRotation(new Vector3(a.x, Mathf.Lerp(a.y, b.y + .02f, lift) - .02f * back, Mathf.Lerp(a.z, b.z, back)), down.rotation * Quaternion.Euler(-4 * back + swing, 0, swing * .4f));
    }

    float toldLevel = 1;
    public bool Up => goal > .5f;

    public void Told(int count, float heat, float level, float wet, bool up)
    {
        if (count > Count) PutBack(count - Count, heat); else if (count < Count) Take(Count - count);
        (toldLevel, Heat, Wet, goal) = (level, heat, wet, up ? 1 : 0);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt == 0) return;
        if (Coop.IsGuest) Level = Mathf.Abs(toldLevel - Level) < .004f ? toldLevel : Mathf.Lerp(Level, toldLevel, 1 - Mathf.Exp(-12 * dt));
        else Level = hand >= 0 ? Mathf.Lerp(Level, hand, 1 - Mathf.Exp(-16 * dt)) : Mathf.MoveTowards(Level, goal, dt * 2.6f);
        // the weight swings behind the hand
        swingSpeed += ((was - Level) / dt * 14 - swing * 130 - swingSpeed * 9) * dt;
        swing = Mathf.Clamp(swing + swingSpeed * dt, -9, 9);
        if (was >= .4f && InOil && Count > 0) Sank?.Invoke(this);
        if (was < .97f && Level >= .97f || was > .03f && Level <= .03f) { GameAudio.Play(Sfx.Basket, transform.position); swingSpeed += 45; }
        was = Level;
        Place();

        if (InOil) Wet = 1; else Wet = Mathf.MoveTowards(Wet, 0, dt / drainTime);
        if (Frying) Heat += dt;
        if (Mathf.Abs(Heat - shown) > .06f) Paint();
    }

    // ------------------------------------------------------------------ what is in it
    /// Where number n of the pile lies; always the same, so a pile looks like one.
    void Lie(Transform f, int n)
    {
        var r = new System.Random(n * 7919 + 13);
        float R() => (float)r.NextDouble() * 2 - 1;
        float level = n / (float)capacity;
        f.localPosition = new Vector3(R() * (inside.x / 2 - .02f), .014f + inside.y * level * .92f, R() * (inside.z / 2 - .01f));
        f.localRotation = Quaternion.Euler(R() * (6 + 16 * level), R() * 80, R() * 40);
    }

    public Vector3 Spot(int n)
    {
        n = Mathf.Min(n, capacity);
        return transform.TransformPoint(0, .02f + inside.y * n / capacity, 0);
    }
    public Vector3 Top => Spot(Count);

    /// One raw fry lands on the pile. False when the basket is full.
    public bool Add(Transform f)
    {
        if (Count >= capacity) return false;
        Heat = Heat * Count / (Count + 1);
        f.SetParent(transform, true);
        Lie(f, Count);
        f.localScale = fry.transform.localScale;
        fries.Add(f);
        skins.Add(f.GetComponentInChildren<MeshRenderer>());
        skins[skins.Count - 1].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Paint();
        return true;
    }

    /// Takes some off the top; returns how many there really were.
    public int Take(int n)
    {
        n = Mathf.Min(n, Count);
        for (int i = 0; i < n; i++)
        {
            Destroy(fries[fries.Count - 1].gameObject);
            fries.RemoveAt(fries.Count - 1);
            skins.RemoveAt(skins.Count - 1);
        }
        if (Count == 0) Heat = 0;
        return n;
    }

    /// What was taken out too much goes back, with the same colour.
    public void PutBack(int n, float heat)
    {
        n = Mathf.Min(n, capacity - Count);
        if (n <= 0) return;
        float all = (Heat * Count + heat * n) / (Count + n);
        for (int i = 0; i < n; i++) Add(Instantiate(fry).transform);
        Heat = all;
        Paint();
    }

    /// For testing: as if it had been in the oil this long.
    public void SetHeat(float seconds) { Heat = seconds; Paint(); }

    public void Empty() => Take(Count);

    void Paint()
    {
        shown = Heat;
        block ??= new MaterialPropertyBlock();
        Color c = profile.At(Heat);
        for (int i = 0; i < skins.Count; i++)
        {
            // no two are exactly the same
            float shade = 1 + (i * 37 % 11 - 5) * .014f;
            block.SetColor(BaseColor, new Color(c.r * shade, c.g * shade, c.b * shade));
            skins[i].SetPropertyBlock(block);
        }
    }
}
