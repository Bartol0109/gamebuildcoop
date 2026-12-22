using UnityEngine;

/// How long meat takes and what it looks like on the way. Times are seconds on the heat.
[CreateAssetMenu(menuName = "Restaurant/Cooking Profile")]
public class CookingProfile : ScriptableObject
{
    [Tooltip("Done from here on: the best moment to take it off.")]
    public float cookedAt = 14;
    public float overcookedAt = 25;
    public float burntAt = 36;

    public Color raw = new Color(.91f, .52f, .5f);
    public Color halfway = new Color(.72f, .45f, .36f);
    public Color cooked = new Color(.478f, .263f, .137f);
    public Color overcooked = new Color(.26f, .14f, .085f);
    public Color burnt = new Color(.07f, .06f, .06f);

    public PattyState StateAt(float time) => time <= 0 ? PattyState.Raw : time < cookedAt ? PattyState.Cooking
        : time < overcookedAt ? PattyState.Cooked : time < burntAt ? PattyState.Overcooked : PattyState.Burnt;

    public Color At(float time)
    {
        float half = cookedAt * .5f;
        Color late = Color.Lerp(cooked, overcooked, .35f);
        if (time < half) return Color.Lerp(raw, halfway, time / half);
        if (time < cookedAt) return Color.Lerp(halfway, cooked, (time - half) / (cookedAt - half));
        if (time < overcookedAt) return Color.Lerp(cooked, late, (time - cookedAt) / (overcookedAt - cookedAt));
        if (time < burntAt) return Color.Lerp(late, overcooked, (time - overcookedAt) / (burntAt - overcookedAt));
        return Color.Lerp(overcooked, burnt, (time - burntAt) / 6);
    }
}
