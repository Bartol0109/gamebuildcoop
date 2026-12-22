using UnityEngine;
using UnityEngine.UI;

/// The time, the day and the weather, at the top of the screen.
public class ClockHud : MonoBehaviour
{
    public Text time, day;
    public Image icon;
    public Sprite sunny, cloudy, rainy, moon;
    public Color normal = new Color(1, .95f, .82f), closing = new Color(1, .66f, .4f);

    int shown = -1, shownDay;
    Sprite last;
    float turned = 9;

    void Update()
    {
        var d = DayCycle.Instance;
        if (!d) return;
        int minute = Mathf.FloorToInt(d.Hour * 60 + .001f);
        if (minute != shown) { shown = minute; time.text = d.Clock; }
        if (d.Day != shownDay) { shownDay = d.Day; day.text = "Day " + shownDay; }
        time.color = d.Hour > d.closes - .5f || d.Hour < d.opens ? closing : normal;

        var w = d.weather;
        var want = w.Rain > .05f ? rainy : w.Cover > .5f ? cloudy : d.Night ? moon : sunny;
        if (want != last) { last = want; turned = 0; }
        turned += Time.deltaTime / .35f;
        if (turned >= .5f) icon.sprite = want;
        icon.rectTransform.localScale = new Vector3(Mathf.Abs(Mathf.Cos(Mathf.Min(turned, 1) * Mathf.PI)), 1, 1);
    }
}
