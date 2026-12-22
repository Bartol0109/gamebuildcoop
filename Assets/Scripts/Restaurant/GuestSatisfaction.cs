using System;
using System.Collections.Generic;
using UnityEngine;

/// The mood of a guest, read from the score.
public enum Feeling { Angry, Neutral, Happy }

/// Everything that can change how happy a guest is. To add one: a name here (at the end), its points in the
/// Customer Taste asset, and a call to CustomerController.Experience where it happens.
public enum SatisfactionEvent
{
    Greeted, NotGreeted, OrderTakenFast, FoodFast, DrinkFast, OrderComplete,
    ExcellentFood, GoodFood, PoorFood, TerribleFood, FoodRefused, OrderIncomplete, FoodDroppedNearby,
}

/// What somebody is unhappy about, so that they complain about the right thing.
public enum Grievance { Anything, Welcome, Waiting, Food, Mess }

/// How one guest feels during one visit: a score from 0 to 100 that only real events change.
public class GuestSatisfaction
{
    readonly CustomerTaste taste;
    readonly HashSet<(SatisfactionEvent, object)> counted = new HashSet<(SatisfactionEvent, object)>();
    readonly Dictionary<Grievance, float> lost = new Dictionary<Grievance, float>();
    readonly Dictionary<string, float> waits = new Dictionary<string, float>();
    readonly List<string> log = new List<string>();

    float points;
    /// It never gets better than this, whatever happens.
    public float Limit { get; set; } = 100;
    public float Score => Mathf.Min(points, Limit);
    public Feeling Feeling => taste.FeelingAt(Score);
    /// For the developer readout: the last thing that happened.
    public string Last => log.Count > 0 ? log[log.Count - 1] : "";

    public GuestSatisfaction(CustomerTaste rules)
    {
        taste = rules;
        points = rules.start;
    }

    public bool Had(SatisfactionEvent e, object about = null) => counted.Contains((e, about));

    /// The same event about the same thing counts only once, whoever reports it and however often.
    public bool Apply(SatisfactionEvent e, object about = null)
    {
        if (!counted.Add((e, about))) return false;
        var rule = taste.Rule(e);
        if (rule == null) return true;
        Change(rule.points, rule.because);
        log.Add($"{rule.points:+0;-0;0} {e}");
        return true;
    }

    /// Called every frame of a wait: nothing at first, then slowly more and more.
    public void Wait(string what, CustomerTaste.Patience rule, float waited, float dt)
    {
        waits.TryGetValue(what, out float gone);
        float now = Mathf.Min(rule.PerSecond(waited) * dt, rule.most - gone);
        if (now <= 0) return;
        waits[what] = gone + now;
        Change(-now, Grievance.Waiting);
    }

    /// Immediately drops satisfaction to 0 (Angry) for an egregious incident like getting hit by a beach ball.
    public void ForceAngry(string reason)
    {
        if (points > 0) Change(-points, Grievance.Mess);
        log.Add($"-100 {reason}");
    }

    void Change(float by, Grievance because)
    {
        points = Mathf.Clamp(points + by, 0, 100);
        if (by >= 0) return;
        lost.TryGetValue(because, out float before);
        lost[because] = before - by;
    }

    /// What annoyed them the most.
    public Grievance Worst
    {
        get
        {
            var worst = Grievance.Anything;
            float most = 0;
            foreach (var (g, points) in lost) if (points > most) { most = points; worst = g; }
            return worst;
        }
    }

    /// The whole visit in short lines.
    public List<string> Story()
    {
        var all = new List<string>(log);
        foreach (var (what, points) in waits) all.Add($"-{points:0} Waiting for {what}");
        return all;
    }
}
