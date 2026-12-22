using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// A whole fish on its way from the ice to the plate. Only the side that lies on the bars gets hot, so it has to be turned once.
[RequireComponent(typeof(Carryable))]
public class GrillFish : MonoBehaviour
{
    public static readonly List<GrillFish> All = new List<GrillFish>();

    [Tooltip("Seconds for one side.")]
    public CookingProfile profile;

    public FishSpecies Species { get; private set; }
    public Carryable Item { get; private set; }
    public bool Turning { get; private set; }
    /// Lying on the bars right now.
    public bool OnHeat => lastHeat >= Time.time - .05f;

    readonly float[] heat = new float[2];
    int down;
    float lastHeat = -9;
    Transform model;
    Renderer[] skin;
    static MaterialPropertyBlock block;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    /// Seconds the lower side has had, and the one that can be seen.
    public float Heat => heat[down];
    public float Above => heat[1 - down];
    public bool Raw => heat[0] <= 0 && heat[1] <= 0;
    public bool BothDone => heat[0] >= profile.cookedAt && heat[1] >= profile.cookedAt;
    public bool Burnt => Mathf.Max(heat[0], heat[1]) >= profile.burntAt;
    /// How the whole fish is judged: by its worse side.
    public float Verdict => Mathf.Max(heat[0], heat[1]) >= profile.overcookedAt ? Mathf.Max(heat[0], heat[1]) : Mathf.Min(heat[0], heat[1]);

    public string Advice => profile.StateAt(Heat) switch
    {
        PattyState.Burnt => "Burnt",
        PattyState.Overcooked => Above >= profile.cookedAt ? "Take it off!" : "Turn it!",
        PattyState.Cooked => Above >= profile.cookedAt ? "Done" : "Turn it",
        _ => Above > 0 ? "Second side" : "First side",
    };

    /// In the game of a friend: only the numbers, its looks come from the host.
    public void Told(CookingProfile p, FishSpecies s, float below, float above, bool turning)
    {
        (profile, Species, Turning, Item) = (p, s, turning, GetComponent<Carryable>());
        (heat[down], heat[1 - down]) = (below, above);
        skin ??= new Renderer[0];
    }

    void Awake() => Item = GetComponent<Carryable>();
    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public void Become(FishSpecies s)
    {
        Species = s;
        Item.displayName = s.displayName;
        model = FishGrill.Lay(s, Item.visual, .42f);
        model.localPosition = Vector3.up * .03f;
        skin = model.GetComponentsInChildren<Renderer>();
    }

    public void Cook(float seconds)
    {
        if (Turning) return;
        lastHeat = Time.time;
        heat[down] += seconds;
        Paint(skin, profile, Above, true);
    }

    /// For testing: as if each side had been on the heat this long.
    public void SetHeat(float below, float above) { (heat[down], heat[1 - down]) = (below, above); Paint(skin, profile, Above, true); }

    public void Turn() { if (!Turning) StartCoroutine(Over()); }

    IEnumerator Over()
    {
        Turning = true;
        float from = down * 180;
        for (float t = 0; t < 1; t += Time.deltaTime / .45f)
        {
            float k = Mathf.SmoothStep(0, 1, t);
            model.localPosition = Vector3.up * (.03f + Mathf.Sin(k * Mathf.PI) * .16f);
            model.localRotation = Quaternion.Euler(90, 0, 0) * Quaternion.Euler(from + k * 180, 0, 0);
            if (k > .5f) Paint(skin, profile, heat[down], true);      // the side that was below comes into view
            yield return null;
        }
        down = 1 - down;
        model.localPosition = Vector3.up * .03f;
        model.localRotation = Quaternion.Euler(90, 0, 0) * Quaternion.Euler(from + 180, 0, 0);
        Turning = false;
        GameAudio.Play(Sfx.Place, transform.position);
    }

    /// Browns the colours the model has, and blackens them when it was too long. A grilled fish on its plate is brown already.
    public static void Paint(Renderer[] skin, CookingProfile profile, float heat, bool brown)
    {
        block ??= new MaterialPropertyBlock();
        float done = brown ? Mathf.Clamp01(heat / profile.cookedAt) : 0, burn = Mathf.InverseLerp(Mathf.Lerp(profile.cookedAt, profile.overcookedAt, .6f), profile.burntAt, heat);
        foreach (var r in skin)
        {
            var all = r.sharedMaterials;
            for (int i = 0; i < all.Length; i++)
            {
                if (!all[i] || !all[i].HasProperty(BaseColor)) continue;
                Color c = all[i].GetColor(BaseColor);
                c = Color.Lerp(c, new Color(c.r * .42f + .27f, c.g * .38f + .16f, c.b * .25f + .06f), done);
                block.Clear();
                block.SetColor(BaseColor, Color.Lerp(c, new Color(.07f, .06f, .055f), burn * .92f));
                r.SetPropertyBlock(block, i);
            }
        }
    }
}
