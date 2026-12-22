using System;
using UnityEngine;

/// What people say about the restaurant, 0 - 100. Every guest who finishes a visit pulls it towards how happy they were.
/// Tips, reviews and the number of guests can use Score and Changed later.
public class RestaurantReputation : MonoBehaviour
{
    public static RestaurantReputation Instance { get; private set; }

    [Range(0, 100)] public float start = 50;
    [Tooltip("How much one guest counts: 0.1 moves it a tenth of the way to that guest's satisfaction.")]
    [Range(0, 1)] public float weight = .1f;
    [Tooltip("Bad news travels faster: the same for guests who leave angry.")]
    [Range(0, 1)] public float weightAngry = .14f;
    [Tooltip("The same for guests who walk out.")]
    [Range(0, 1)] public float weightWalkedOut = .18f;

    public float Score { get; private set; }
    public float Stars => Score / 20;
    public int Happy { get; private set; }
    public int Neutral { get; private set; }
    public int Angry { get; private set; }
    public int Guests => Happy + Neutral + Angry;
    /// Some of the angry ones.
    public int WalkedOut { get; private set; }

    /// The new score, and by how much it changed.
    public event Action<float, float> Changed;

    void Awake()
    {
        Instance = this;
        Score = start;
    }

    void Start() => OrderHistory.Instance.Finished += Count;
    void OnDestroy() { if (OrderHistory.Instance) OrderHistory.Instance.Finished -= Count; }

    void Count(OrderRecord r)
    {
        if (r.feeling == Feeling.Happy) Happy++; else if (r.feeling == Feeling.Neutral) Neutral++; else Angry++;
        bool left = r.result == ServiceResult.WalkedOut;
        if (left) WalkedOut++;
        Set(Mathf.Lerp(Score, r.satisfaction, left ? weightWalkedOut : r.feeling == Feeling.Angry ? weightAngry : weight));
    }

    void Set(float score)
    {
        float change = score - Score;
        Score = score;
        Changed?.Invoke(score, change);
    }

    public void Restore(float score, int happy, int neutral, int angry, int walkedOut)
    {
        (Score, Happy, Neutral, Angry, WalkedOut) = (score, happy, neutral, angry, walkedOut);
    }

    public void Restart()
    {
        Happy = Neutral = Angry = WalkedOut = 0;
        Set(start);
    }
}
