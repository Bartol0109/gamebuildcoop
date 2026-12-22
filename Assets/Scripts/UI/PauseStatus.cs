using UnityEngine;
using UnityEngine.UI;

/// How the restaurant is doing, on the card of the pause menu. The numbers run up when it opens.
public class PauseStatus : MonoBehaviour
{
    public Text clock, stars, money, day;
    float age;

    void OnEnable() { age = 0; if (day) Write(); }
    void Update() { if (age < 1) { age += Time.unscaledDeltaTime / .6f; Write(); } }

    void Write()
    {
        float k = 1 - Mathf.Pow(1 - Mathf.Clamp01(age), 3);
        if (DayCycle.Instance) { clock.text = DayCycle.Instance.Clock; day.text = $"Day {DayCycle.Instance.Day}"; }
        if (RestaurantReputation.Instance) stars.text = (RestaurantReputation.Instance.Score * k).ToString("0");
        if (RestaurantEconomy.Instance) money.text = RestaurantEconomy.Text(RestaurantEconomy.Instance.Balance * k);
    }
}
