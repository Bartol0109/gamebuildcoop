using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Lets guests comment on what happens, one or two at a time, and never the same line twice in a row.
public class DialogueDirector : MonoBehaviour
{
    public static DialogueDirector Instance { get; private set; }

    public CustomerDialogue book;
    public bool talking = true;

    readonly Dictionary<(CustomerController, CustomerDialogue.Group), float> used = new Dictionary<(CustomerController, CustomerDialogue.Group), float>();
    readonly Dictionary<CustomerController, float> quiet = new Dictionary<CustomerController, float>();
    readonly List<string> recent = new List<string>();
    readonly List<(float at, CustomerController who, DialogueEvent what)> soon = new List<(float, CustomerController, DialogueEvent)>();
    GuestRoom guests;
    float next, look;

    void Awake()
    {
        Instance = this;
        guests = FindAnyObjectByType<GuestRoom>();
    }

    void OnEnable() => Carryable.FellOnFloor += Dropped;
    void OnDisable() => Carryable.FellOnFloor -= Dropped;

    static CommentBubbles Bubbles => GameUI.Instance ? GameUI.Instance.comments : null;

    static int Mood(Vector3 limits, float waited) => waited < limits.x ? 0 : waited < limits.y ? 1 : waited < limits.z ? 2 : 3;

    /// How impatient they are about this: the table service, the food, the drinks, or whichever was worse.
    int Mood(DialogueEvent e, CustomerController c)
    {
        int order = Mood(book.impatience, c.WaitedToOrder / c.Calmness);
        return e switch
        {
            DialogueEvent.WaitingToOrder or DialogueEvent.OrderTaken => order,
            DialogueEvent.MealFinished or DialogueEvent.WaitingTooLong => Mathf.Max(order, Mood(book.foodImpatience, c.WaitedForAll / c.Calmness)),
            DialogueEvent.WaitingForDrinks => Mood(book.foodImpatience, c.WaitedForDrinks / c.Calmness),
            _ => Mood(book.foodImpatience, c.WaitedForFood / c.Calmness),
        };
    }

    /// Says something that fits, if this is a good moment. 'now' ignores all pauses; only the developer tools use it.
    public bool Trigger(DialogueEvent e, CustomerController who, bool now = false)
    {
        if (!talking || !who || !Bubbles) return false;
        int mood = Mood(e, who);
        var fits = book.groups.Where(g => g.on == e && mood >= g.mood.x && mood <= g.mood.y && g.Fits(who)
            && (now || !used.TryGetValue((who, g), out float until) || Time.time >= until)).ToList();
        if (fits.Count == 0) return false;
        if (!now)
        {
            int p = fits.Max(g => g.priority);
            bool busy = Bubbles.Count >= book.atOnce || Time.time < next || quiet.TryGetValue(who, out float q) && Time.time < q;
            if (p == 0 && busy || p == 1 && Bubbles.Count > book.atOnce) return false;
            fits.RemoveAll(g => Random.value > g.chance);
        }
        var lines = fits.SelectMany(g => g.lines.Select(l => (g, l))).ToList();
        // nobody praises a burger they never had
        if (e is DialogueEvent.OrderReceived or DialogueEvent.MealFinished && !who.OrderedFood) lines.RemoveAll(l => l.l.ToLowerInvariant().Contains("burger"));
        var fresh = lines.Where(l => !recent.Contains(l.l)).ToList();
        if (fresh.Count > 0) lines = fresh;
        if (lines.Count == 0) return false;
        var (group, line) = lines[Random.Range(0, lines.Count)];
        used[(who, group)] = Time.time + group.cooldown;
        Speak(who, line);
        return true;
    }

    /// For words that were chosen elsewhere, such as what is wrong with a burger.
    public void Speak(CustomerController who, string words)
    {
        if (!talking || string.IsNullOrEmpty(words) || !Bubbles) return;
        recent.Add(words);
        if (recent.Count > book.remember) recent.RemoveAt(0);
        next = Time.time + book.pause;
        quiet[who] = Time.time + Random.Range(book.guestPause.x, book.guestPause.y);
        Bubbles.Say(who.Body.head, who.bubble.above, words);
    }

    void Update()
    {
        for (int i = soon.Count - 1; i >= 0; i--)
            if (Time.time >= soon[i].at) { var s = soon[i]; soon.RemoveAt(i); if (s.who.Seated) Trigger(s.what, s.who); }

        if ((look -= Time.deltaTime) > 0) return;
        look = Random.Range(1.2f, 2.8f);
        if (Time.time < next) return;
        var waiting = guests.Customers.Where(c => c.WaitsFor != null).ToList();
        if (waiting.Count > 0) Waiting(waiting[Random.Range(0, waiting.Count)]);
    }

    bool Waiting(CustomerController c, bool now = false)
    {
        var e = c.WaitsFor.Value;
        if (Mood(e, c) >= 2 && Random.value < .3f) e = DialogueEvent.WaitingTooLong;
        return Trigger(e, c, now);
    }

    /// Guests close by who can see it react after a moment, not all of them.
    void Dropped(Carryable item, Vector3 at)
    {
        bool drink = item.TryGetComponent(out Cup cup);
        if (drink && cup.Empty) return;
        React(item, at, drink ? DialogueEvent.DrinkDroppedNearby : DialogueEvent.FoodDroppedNearby);
    }

    /// Everybody who saw it thinks less of the place, but only a few say so.
    void React(Carryable item, Vector3 at, DialogueEvent e)
    {
        int n = 0;
        foreach (var c in guests.Customers.Where(c => c.Seated).OrderBy(c => (c.transform.position - at).sqrMagnitude))
        {
            if ((c.transform.position - at).magnitude > book.noticeDistance) break;
            if (Physics.Linecast(c.Body.EyePosition, at + Vector3.up * .35f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
            if (e == DialogueEvent.FoodDroppedNearby) c.Experience(SatisfactionEvent.FoodDroppedNearby, item);
            c.Body.LookAt(at, 2);
            if (n >= book.mostReactions) continue;
            if (n > 0 && Random.value < .5f) continue;
            soon.Add((Time.time + Random.Range(.4f, .9f) + n * 1.6f, c, e));
            n++;
        }
    }

    // ------------------------------------------------------------------ for the developer tools
    public string TestWaiting(Vector3 near)
    {
        var c = guests.Customers.Where(g => g.WaitsFor != null).OrderBy(g => (g.transform.position - near).sqrMagnitude).FirstOrDefault();
        return !c ? "Nobody is waiting" : Waiting(c, true) ? $"{c.name} says something" : "Nothing to say";
    }

    public string TestDrop(Vector3 near)
    {
        var c = guests.Customers.Where(g => g.Seated).OrderBy(g => (g.transform.position - near).sqrMagnitude).FirstOrDefault();
        return !c ? "Nobody is sitting at a table" : Trigger(DialogueEvent.FoodDroppedNearby, c, true) ? $"{c.name} reacts" : "Nothing to say";
    }
}
