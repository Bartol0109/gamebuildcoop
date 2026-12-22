using UnityEngine;
using UnityEngine.UI;

/// Shows how far one patty is. Full yellow = done, full green = time is up.
public class CookingGauge : MonoBehaviour
{
    public Image ring;
    public Text label;
    public Color cooking = new Color(1, .78f, .14f), cooked = new Color(.38f, .8f, .28f), overcooked = new Color(.98f, .5f, .16f), burnt = new Color(.85f, .2f, .14f);

    public Color draining = new Color(.45f, .75f, .95f);

    public void Set(Patty p, Vector3 screen) => Set(p.profile, p.Heat, p.Description, screen);

    /// A fish shows the side that lies on the bars.
    public void Set(GrillFish f, Vector3 screen) => Set(f.profile, f.Heat, f.Advice, screen);

    /// Fries that hang on the rail show how much oil is still on them.
    public void Set(FryBasket b, Vector3 screen)
    {
        Set(b.profile, b.Heat, b.Description, screen);
        if (!b.InOil && b.Wet > 0 && !b.Spoiled) (ring.color, ring.fillAmount) = (draining, 1 - b.Wet);
    }

    void Set(CookingProfile f, float heat, string text, Vector3 screen)
    {
        transform.position = new Vector3(screen.x, screen.y, 0);
        (ring.color, ring.fillAmount) = f.StateAt(heat) switch
        {
            PattyState.Cooked => (cooked, Mathf.InverseLerp(f.overcookedAt, f.cookedAt, heat)),
            PattyState.Overcooked => (overcooked, Mathf.InverseLerp(f.burntAt, f.overcookedAt, heat)),
            PattyState.Burnt => (burnt, 1),
            _ => (cooking, heat / f.cookedAt),
        };
        if (label.text != text) label.text = text;
    }
}
