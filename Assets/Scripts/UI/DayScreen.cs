using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// Between two days: it goes dark, says how the day was, and then it is morning.
public class DayScreen : MonoBehaviour
{
    [System.Serializable] public struct Result { public int served, lost; public float earned, tips; }

    public CanvasGroup all, words;
    public Text title, lines;
    public float fade = 1.1f, read = 4.5f, morning = 2.2f;

    void Awake() => all.alpha = words.alpha = 0;

    static IEnumerator Fade(CanvasGroup g, float to, float seconds)
    {
        while (g.alpha != to)
        {
            g.alpha = Mathf.MoveTowards(g.alpha, to, Time.deltaTime / seconds);
            yield return null;
        }
    }

    public IEnumerator Show(int day, Result r, float rating, string tomorrow, string business = null)
    {
        title.text = $"Day {day} is over";
        lines.text = $"Guests served: {r.served}\nLeft without food: {r.lost}\nEarned: {RestaurantEconomy.Text(r.earned)}, tips {RestaurantEconomy.Text(r.tips)}{(business == null ? "" : "\n" + business)}\nRating: {rating:0}\nTomorrow: {tomorrow}";
        int size = lines.fontSize;
        if (business != null) lines.fontSize = size * 5 / 6;        // one line more
        yield return Fade(all, 1, fade);
        yield return Fade(words, 1, .4f);
        yield return new WaitForSeconds(read);
        yield return Fade(words, 0, .4f);
        lines.fontSize = size;
    }

    public IEnumerator Morning(int day, WeatherKind weather, string opens, string outlook)
    {
        title.text = $"Day {day}";
        lines.text = (weather == WeatherKind.Sunny ? "A sunny morning" : weather == WeatherKind.Cloudy ? "A cloudy morning" : "It is raining") + $"\nWe open at {opens}\n{outlook}";
        yield return Fade(words, 1, .4f);
        yield return new WaitForSeconds(morning);
        yield return Fade(words, 0, .4f);
        yield return Fade(all, 0, fade);
    }
}
