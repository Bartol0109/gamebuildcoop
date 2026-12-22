using UnityEngine;
using UnityEngine.UI;

/// One card on the order board: what to make, for whom, how to stack it, and how long they have been waiting.
public class OrderCard : MonoBehaviour
{
    public Text number, table, title, amount, wait, status;
    public Image icon, strip;
    [Tooltip("One ingredient; copied upward from the bottom.")]
    public RectTransform row;
    public float rowHeight = 62;
    [Tooltip("Seconds after which the time turns red.")]
    public float late = 120;
    public Color pending = new Color(.55f, .42f, .3f), inProgress = new Color(.93f, .56f, .12f), ready = new Color(.3f, .62f, .25f), delivered = new Color(.25f, .48f, .75f), lateColor = new Color(.8f, .16f, .12f);

    public Order.Line Line { get; private set; }
    public bool Leaving { get; private set; }
    public bool Gone => Leaving && age > 2.6f;
    public float Place { get; set; }

    float age, x, swing, speed;
    PrepStatus shown = (PrepStatus)(-1);
    Color ink;

    public void Set(Order.Line line, Recipe recipe, float place)
    {
        Line = line;
        Place = x = place;
        ink = wait.color;
        number.text = $"#{line.order.id}";
        table.text = $"TABLE {line.order.table}";
        title.text = line.product.displayName;
        amount.text = $"x{line.count}";
        icon.sprite = line.product.icon;
        row.gameObject.SetActive(false);
        int n = recipe ? recipe.steps.Length : 0;
        float h = Mathf.Min(rowHeight, 380f / Mathf.Max(n, 1));
        for (int i = 0; i < n; i++)
        {
            var r = Instantiate(row, row.parent);
            r.gameObject.SetActive(true);
            r.anchoredPosition += Vector2.up * (i * h);      // the first layer is at the bottom, as on the plate
            r.localScale = Vector3.one * (h / rowHeight);
            r.GetComponentInChildren<Image>().sprite = recipe.steps[i].icon;
            var t = r.GetComponentsInChildren<Text>();
            t[0].text = (i + 1).ToString();
            t[1].text = recipe.steps[i].displayName;
        }
        speed = 5;
        Update();
    }

    public void Leave() { if (Leaving) return; Leaving = true; age = 0; }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, .033f);
        age += dt;
        x = Mathf.Lerp(x, Place, 1 - Mathf.Exp(-7 * dt));
        speed += (-swing * 90 - speed * 3.2f) * dt;
        swing += speed * dt;
        // off the pin and down
        float fall = Leaving ? Mathf.Max(0, age - 1.7f) : 0, arrive = Leaving ? 0 : Mathf.Pow(1 - Mathf.Clamp01(age / .35f), 2);
        transform.localPosition = new Vector3(x, arrive * .35f - fall * fall * 3.2f, -fall * .5f);
        transform.localRotation = Quaternion.Euler(0, 0, swing * 4 + fall * 60);
        transform.localScale = Vector3.one * Mathf.Clamp01(1 - Mathf.InverseLerp(.55f, .9f, fall));

        if (Line.Status != shown)
        {
            shown = Line.Status;
            (status.text, strip.color) = shown switch
            {
                PrepStatus.InProgress => ("IN PROGRESS", inProgress),
                PrepStatus.Ready => ("READY", ready),
                PrepStatus.Delivered => ("DELIVERED", delivered),
                _ => ("PENDING", pending),
            };
            speed += 3;
        }
        if (Leaving || shown == PrepStatus.Delivered) return;
        int s = (int)(Time.time - Line.order.acceptedAt);
        string text = $"{s / 60}:{s % 60:00}";
        if (wait.text != text) { wait.text = text; wait.color = s > late ? lateColor : ink; }
    }
}
