using UnityEngine;
using UnityEngine.UI;

/// Five stars in the corner, lit one half at a time, and the change is shown for a moment.
public class ReputationHud : MonoBehaviour
{
    public Image stars;
    [Tooltip("The five lit stars, if there are any; otherwise the picture above is filled.")]
    public Image[] row = new Image[0];
    public Text score, change;
    public Color up = new Color(.6f, .9f, .4f), down = new Color(1, .5f, .38f);
    public float showChange = 3.5f;

    RestaurantReputation reputation;
    float shown, left;
    int halves = -1;
    readonly float[] pop = new float[5];

    void Start()
    {
        reputation = RestaurantReputation.Instance;
        shown = reputation.Score;
        reputation.Changed += Moved;
        Draw();
    }

    void OnDestroy() { if (reputation) reputation.Changed -= Moved; }

    void Moved(float _, float by)
    {
        if (Mathf.Abs(by) < .05f) return;
        change.text = by.ToString("+0.0;-0.0");
        change.color = by > 0 ? up : down;
        left = showChange;
    }

    void Update()
    {
        for (int i = 0; i < row.Length; i++)
        {
            if (pop[i] <= 0) continue;
            pop[i] = Mathf.Max(0, pop[i] - Time.unscaledDeltaTime / .5f);
            row[i].transform.parent.localScale = Vector3.one * (1 + .45f * Mathf.Sin(pop[i] * Mathf.PI));
        }
        left -= Time.deltaTime;
        var c = change.color;
        c.a = Mathf.Clamp01(left * 2);
        change.color = c;
        if (shown == reputation.Score) return;
        shown = Mathf.MoveTowards(shown, reputation.Score, Time.deltaTime * 4);
        Draw();
    }

    void Draw()
    {
        if (stars) stars.fillAmount = shown / 100;
        int now = Mathf.RoundToInt(shown / 10);
        if (now != halves)
            for (int i = 0; i < row.Length; i++)
            {
                float fill = Mathf.Clamp(now - i * 2, 0, 2) / 2f;
                if (halves >= 0 && fill != row[i].fillAmount) pop[i] = 1;
                row[i].fillAmount = fill;
            }
        halves = now;
        score.text = shown.ToString("0");
    }
}
