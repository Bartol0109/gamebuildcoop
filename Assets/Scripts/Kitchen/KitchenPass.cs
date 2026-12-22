using UnityEngine;

/// The table by the kitchen door where finished food waits for a waiter.
public class KitchenPass : PassShelf
{
    [Tooltip("Seconds a dish that nobody wants any more may stay.")]
    public float keepFor = 20;

    /// A dish whose guest has left.
    public Carryable Leftover
    {
        get
        {
            Look();
            foreach (var s in slots)
                if (s.food && s.food.IsFree && s.food.TryGetComponent(out Servable f) && f.Dish && f.For == null && Time.time - f.ReadyAt > keepFor) return s.food;
            return null;
        }
    }
}
