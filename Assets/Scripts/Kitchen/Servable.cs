using UnityEngine;

/// Says which product an item is meant to be, and how old it is. What it is really made of is in Dish or Cup.
[RequireComponent(typeof(Carryable))]
public class Servable : MonoBehaviour
{
    [Tooltip("Empty until it is ready to be served.")]
    public Product product;

    public Carryable Item { get; private set; }
    public Cup Cup { get; private set; }
    public Dish Dish { get; private set; }
    /// When it was finished.
    public float ReadyAt { get; set; }
    /// The order it was made for; looked after by OrderManager.
    public Order.Line For { get; set; }

    void Awake()
    {
        Item = GetComponent<Carryable>();
        Cup = GetComponent<Cup>();
        Dish = GetComponent<Dish>();
        ReadyAt = Time.time;
    }

    /// Broken, thrown away or eaten: an order that was counting on it has to know.
    void OnDestroy() { if (OrderManager.Instance && gameObject.scene.isLoaded) OrderManager.Instance.Gone(this); }

    /// 0 = untouched, 1 = nothing left.
    public void SetEaten(float amount)
    {
        if (Cup) Cup.SetLevel(1 - amount);
        else if (Dish) Dish.SetEaten(amount);
    }
}
