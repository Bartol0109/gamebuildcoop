using System;
using UnityEngine;
using Random = UnityEngine.Random;

/// Open or closed, how many guests at a time, and how often a new one comes. The whole day depends on the reputation at the end of the day before:
/// the better it was, the more of both, and from a good one on they also come in waves.
public class RestaurantManager : MonoBehaviour
{
    public static RestaurantManager Instance { get; private set; }

    [Header("Guests")]
    [Tooltip("Never more than this many at the same time: with no stars - with five stars.")]
    public Vector2Int customers = new Vector2Int(2, 10);
    [Tooltip("Seconds from opening to the first guest, from - to.")]
    public Vector2 firstArrival = new Vector2(2, 5);
    [Tooltip("Seconds between guests with no stars, from - to.")]
    public Vector2 quietArrivals = new Vector2(24, 36);
    [Tooltip("The same with five stars.")]
    public Vector2 busyArrivals = new Vector2(5, 10);

    [Header("A day with waves, first value with just good enough - second with five stars")]
    [Tooltip("Everybody sees how busy it is: how much longer the guests wait before they mind.")]
    public Vector2 patience = new Vector2(1.35f, 1.8f);
    [Tooltip("How much faster the AI employees work.")]
    public Vector2 hurry = new Vector2(1.2f, 1.45f);
    [Tooltip("What happy guests leave on top of the usual tip, as a part of the bill.")]
    public Vector2 extraTip = new Vector2(.1f, .25f);

    [Header("After a bad day")]
    [Tooltip("Only few guests come when yesterday ended with less than this.")]
    public float fewBelow = 50;
    [Tooltip("Never more than this many then: with no stars - just below that.")]
    public Vector2Int few = new Vector2Int(1, 4);
    [Tooltip("Seconds between guests then: with no stars - just below that.")]
    public Vector2 fewPause = new Vector2(95, 45);

    [Header("Couples")]
    [Tooltip("After opening, this many times two people come together, for one table.")]
    public int couplesAtStart = 4;
    [Tooltip("The pause after a couple, compared to the pause after one guest.")]
    public float coupleInterval = 1.5f;

    [Header("Waves")]
    [Tooltip("The reputation at the end of a day that brings waves of guests on the next one.")]
    public float wavesFrom = 70;
    [Tooltip("How many come in one wave: just good enough - with five stars.")]
    public Vector2Int waveSize = new Vector2Int(4, 7);
    [Tooltip("Seconds from one wave to the next: just good enough - with five stars.")]
    public Vector2 wavePause = new Vector2(210, 160);
    [Tooltip("Seconds between the guests of a wave, from - to.")]
    public Vector2 inWave = new Vector2(1.5f, 3.5f);
    [Tooltip("Never more than this many, not even in a wave.")]
    public int crowd = 15;
    [Tooltip("No more waves this many hours before closing.")]
    public float lastWave = 1;

    [Header("Places")]
    public GuestRoom guests;
    public SeatingManager seating;
    [Tooltip("In the middle of the entrance, looking out to the street.")]
    public Transform gate;
    [Tooltip("Just inside, where a guest stops to look for a table.")]
    public Transform inside;

    float rating = -1;
    /// The reputation at the end of yesterday, which today depends on. The first day is an ordinary one.
    public float Rating => rating >= 0 ? rating : RestaurantReputation.Instance ? RestaurantReputation.Instance.start : 50;
    /// A new day, or a saved one.
    public void Begin(float yesterday) { rating = yesterday; waveLeft = 0; }

    /// 0 - 1
    float Fame => Rating / 100;
    public bool Quiet => Rating < fewBelow;
    public bool Waves => Rating >= wavesFrom;
    float Strength => Mathf.InverseLerp(wavesFrom, 100, Rating);
    static float Busy(System.Func<RestaurantManager, Vector2> what, float otherwise) => Instance && Instance.Waves ? Mathf.Lerp(what(Instance).x, what(Instance).y, Instance.Strength) : otherwise;
    public static float Patience => Busy(m => m.patience, 1);
    public static float Hurry => Busy(m => m.hurry, 1);
    public static float ExtraTip => Busy(m => m.extraTip, 0);
    /// So many of the wave are still to come.
    public int WaveLeft => waveLeft;

    /// What a day after this reputation will be like.
    public string Outlook(float score) => score >= wavesFrom + 20 ? "The whole island wants to come!" : score >= wavesFrom + 10 ? "Big waves of guests are coming!" : score >= wavesFrom ? "Waves of guests are coming!"
        : score >= fewBelow ? $"An ordinary day. Waves start at {wavesFrom:0}" : $"Few guests. Get back to {fewBelow:0}!";
    /// How many guests the place attracts at the moment.
    public int MaxCustomers => Quiet ? Mathf.RoundToInt(Mathf.Lerp(few.x, few.y, Rating / fewBelow)) : Mathf.Min(crowd, Mathf.RoundToInt(Mathf.Lerp(customers.x, customers.y, Fame)) + (waveLeft > 0 ? waveTotal : 0));
    public Vector2 ArrivalInterval => (Quiet ? new Vector2(.8f, 1.2f) * Mathf.Lerp(fewPause.x, fewPause.y, Rating / fewBelow) : Vector2.Lerp(quietArrivals, busyArrivals, Fame)) * Weather.Pause;

    public bool IsOpen { get; private set; }
    public event Action<bool> Changed;

    float next, alone, untilWave, waveEnds;
    int waveLeft, waveTotal;
    bool soldOut;
    int couples;
    /// Has come in, and the other half is still missing.
    CustomerController first;

    void Awake() => Instance = this;

    public void Open() => Set(true);
    public void Close() => Set(false);

    void Set(bool open)
    {
        if (IsOpen == open) return;
        IsOpen = open;
        couples = !open ? 0 : Quiet ? 1 : couplesAtStart;
        first = null;
        waveLeft = 0;
        untilWave = Random.Range(45f, 70f);
        next = Random.Range(firstArrival.x, firstArrival.y);
        Changed?.Invoke(open);
        GameUI.Say(open ? "The restaurant is open!" : "The restaurant is closed");
        GameAudio.Play(open ? Sfx.Bell : Sfx.Click);
    }

    public bool IsOutside(Vector3 p) => Vector3.Dot(p - gate.position, gate.forward) > .1f;

    /// There is room for one more, and a chair that nobody is already on the way to.
    public bool HasRoom => HasRoomFor(1);
    bool HasRoomFor(int people) => guests.ActiveCount + people <= MaxCustomers && seating.FreeSeats >= guests.StandingWithoutSeat + people;

    void Update()
    {
        if (!IsOpen) return;
        Wave();
        if (first)
        {
            // the other one follows as soon as there is room on the road; if somebody is looking, the first one comes alone
            if (guests.Spawn(false, first)) { couples--; first = null; Came(); }
            else if ((alone -= Time.deltaTime) < 0 || first.State != CustomerState.EnteringRestaurant && first.State != CustomerState.Spawning) first = null;
            return;
        }
        if ((next -= Time.deltaTime) > 0) return;
        if (!OrderManager.Instance.AnythingLeft)
        {
            // nobody comes for an empty plate
            if (!soldOut) { GameUI.Say("Sold out! No new guests until you buy supplies"); GameAudio.Play(Sfx.No); }
            soldOut = true;
            next = 1;
            return;
        }
        soldOut = false;
        var wait = waveLeft > 0 ? inWave : ArrivalInterval;
        if (couples > 0 && MaxCustomers > 1)
        {
            bool coming = HasRoomFor(2) && seating.HasTableForTwo && guests.Spawn(false);
            if (coming) { first = guests.Newest; alone = 8; Came(); }
            next = coming ? Random.Range(wait.x, wait.y) * coupleInterval : 1;
            return;
        }
        bool came = HasRoom && guests.Spawn(false);
        if (came) Came();
        next = came ? Random.Range(wait.x, wait.y) : 1;
    }

    void Came() { if (waveLeft > 0) waveLeft--; }

    /// Every now and then many come at once, some of them in pairs.
    void Wave()
    {
        if (!Waves) return;
        if (waveLeft > 0)
        {
            if ((waveEnds -= Time.deltaTime) < 0) waveLeft = 0;       // no room for the rest
            return;
        }
        if ((untilWave -= Time.deltaTime) > 0 || !OrderManager.Instance.AnythingLeft || DayCycle.Instance && DayCycle.Instance.Hour > DayCycle.Instance.closes - lastWave) return;
        untilWave = Mathf.Lerp(wavePause.x, wavePause.y, Strength) * Random.Range(.85f, 1.15f);
        waveLeft = waveTotal = Mathf.RoundToInt(Mathf.Lerp(waveSize.x, waveSize.y, Strength));
        waveEnds = 60;
        couples += waveTotal / 4;
        next = 0;
        GameUI.Say("Here comes a wave of guests!");
        GameAudio.Play(Sfx.Bell);
    }
}
