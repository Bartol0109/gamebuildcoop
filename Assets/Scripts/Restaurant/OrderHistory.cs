using System;
using System.Collections.Generic;
using UnityEngine;

public enum ServiceResult { Perfect, Served, ServedWithProblems, FoodRefused, WalkedOut }

/// Everything worth knowing about one finished order. Plain data, so it can be saved as it is.
[Serializable]
public class OrderRecord
{
    [Serializable]
    public class Ordered { public string product; public int count; public List<string> ingredients = new List<string>(); }

    [Serializable]
    public class Delivered
    {
        public string product;
        public float quality;
        public FoodGrade grade;
        public bool refused;
        public List<string> ingredients = new List<string>(), problems = new List<string>();
    }

    public int orderId, customerId, table;
    public string customer;
    public List<Ordered> ordered = new List<Ordered>();
    public List<Delivered> delivered = new List<Delivered>();
    [Tooltip("The average over everything delivered, 0 - 100.")]
    public float foodQuality;
    [Tooltip("From the door to the chair, from the chair to the order, and from the order to the last burger, the last drink and the last of everything.")]
    public float secondsToSeat, secondsToOrder, secondsToFood, secondsToDrinks, secondsToComplete;
    public float satisfaction;
    public Feeling feeling;
    public bool greeted;
    [Tooltip("What made the guest happier or unhappier.")]
    public List<string> story = new List<string>();
    public ServiceResult result;
    [Tooltip("What everything that wasn't sent back costs, the tip, and what was left on the table in the end.")]
    public float bill, tip, paid;
    [Tooltip("Game time at which the guest got up.")]
    public float finishedAt;
}

/// The results of the day. The reputation and the money start from here, reviews can too: listen to Finished, or read Records.
public class OrderHistory : MonoBehaviour
{
    public static OrderHistory Instance { get; private set; }

    [SerializeField] List<OrderRecord> records = new List<OrderRecord>();

    public IReadOnlyList<OrderRecord> Records => records;
    public event Action<OrderRecord> Finished;

    void Awake() => Instance = this;

    public void Add(OrderRecord r)
    {
        records.Add(r);
        Finished?.Invoke(r);
    }
}
