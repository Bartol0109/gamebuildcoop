using System;
using System.Collections;
using UnityEngine;

/// The clock. The restaurant opens and closes by itself; when the last guest has left, somebody ends the day at the entrance rope.
public class DayCycle : MonoBehaviour
{
    public static DayCycle Instance { get; private set; }

    [Header("Hours")]
    [Tooltip("The day begins a little before opening, to get ready.")]
    public float starts = 9.5f;
    public float opens = 10, closes = 22;
    [Tooltip("It is dark from here on.")]
    public float night = 20;
    [Tooltip("Real seconds for one minute on the clock. With 1.6667 the twelve working hours take 20 minutes.")]
    public float secondsPerMinute = 1.6667f;
    public bool running = true;

    public DayScreen screen;
    public Weather weather;

    public int Day { get; private set; } = 1;
    /// 13.5 is half past one.
    public float Hour { get; private set; }
    public bool Night => Hour >= night;
    /// Past closing time.
    public bool Over => Hour >= closes;
    public bool Turning { get; private set; }
    public bool CanEnd => Over && !Turning && !restaurant.IsOpen && restaurant.guests.ActiveCount == 0;

    public string Clock { get { int m = Mathf.FloorToInt(Hour * 60 + .001f); return $"{m / 60:00}:{m % 60:00}"; } }
    public static string Text(float hour) => $"{Mathf.FloorToInt(hour):00}:{Mathf.RoundToInt(hour % 1 * 60):00}";

    RestaurantManager restaurant;
    bool told;
    int firstRecord;
    /// What was done today before the game was loaded.
    DayScreen.Result before;

    void Awake()
    {
        Instance = this;
        restaurant = GetComponent<RestaurantManager>();
        Hour = starts;
    }

    void Update()
    {
        if (!running || Turning) return;
        Advance(Time.deltaTime / secondsPerMinute / 60);
        if (told || !CanEnd) return;
        told = true;
        GameUI.Say("Everyone left! End the day at the rope");
    }

    /// The clock stops shortly before midnight and waits.
    public void Advance(float hours)
    {
        float before = Hour;
        Hour = Mathf.Min(23.98f, Hour + hours);
        if (before < opens && Hour >= opens && Hour < closes) restaurant.Open();
        if (before >= closes || Hour < closes) return;
        restaurant.Close();
        GameUI.Say($"It's {Text(closes)}, we are closed");
    }

    public void SetHour(float hour)
    {
        Hour = hour;
        told = false;
    }

    /// Goes on with a saved day.
    public void Restore(int day, float hour, DayScreen.Result today)
    {
        Day = day;
        SetHour(hour);
        before = today;
    }

    public void OpenIfTime() { if (Hour >= opens && !Over) restaurant.Open(); }

    public void EndDay()
    {
        if (Turning || Coop.IsGuest) return;
        SaveGame.Now();
        StartCoroutine(Turn());
    }

    IEnumerator Turn()
    {
        Turning = true;
        restaurant.Close();
        float rating = RestaurantReputation.Instance.Score;
        string outlook = restaurant.Outlook(rating);
        yield return screen.Show(Day, Today(), rating, outlook, CoveBar.Instance ? CoveBar.Instance.Settle() : null);
        restaurant.Begin(rating);
        firstRecord = OrderHistory.Instance.Records.Count;
        before = default;
        Day++;
        SetHour(starts);
        weather.NewDay();
        yield return screen.Morning(Day, weather.Kind, Text(opens), outlook);
        Turning = false;
        SaveGame.Now(true);
    }

    /// What today's guests did. Everything before belongs to the days before.
    public DayScreen.Result Today()
    {
        var r = before;
        var records = OrderHistory.Instance.Records;
        for (int i = firstRecord; i < records.Count; i++)
        {
            var o = records[i];
            if (o.result == ServiceResult.WalkedOut) r.lost++; else r.served++;
            r.earned += o.paid;
            r.tips += o.tip;
        }
        return r;
    }
}
