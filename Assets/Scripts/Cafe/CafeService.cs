using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// Runs the beach café: guests come along the boardwalk and the beach, sit down, want a drink and maybe something
/// from the fast-food window, eat, pay and go. The player orders food at the window and pours drinks at the bar.
public class CafeService : MonoBehaviour
{
    public static CafeService Instance { get; private set; }

    public NavMeshData floor;
    public Guest[] guests;
    public CafeTable[] tables;
    [Tooltip("Where guests come from and go back to.")]
    public Transform[] ways;
    public Product[] drinks, food;
    [Tooltip("How many sit here at most, and seconds between two arrivals.")]
    public int most = 12;
    public Vector2 arrivals = new Vector2(5, 11);
    public float patience = 170, eating = 14;

    [Header("Food window")]
    public Transform[] sill;
    public float cookTime = 7;

    [Header("Screen")]
    public Text money, note;
    public CanvasGroup pause;

    public float Money { get; private set; }

    NavMeshDataInstance loaded;
    readonly Queue<Product> cooking = new Queue<Product>();
    float nextGuest = 1, cookLeft, noteLeft;

    void Awake() => Instance = this;
    void OnEnable() { if (floor) loaded = NavMesh.AddNavMeshData(floor); }
    void OnDisable() { loaded.Remove(); }

    void Start()
    {
        pause.alpha = 0;
        Say("Guests are coming: drinks at the bar, food from the window menu");
    }

    void Update()
    {
        Pause();
        money.text = $"€{Money:0.00}";
        if ((noteLeft -= Time.deltaTime) <= 0) note.text = "";

        if ((nextGuest -= Time.deltaTime) <= 0)
        {
            nextGuest = Random.Range(arrivals.x, arrivals.y);
            Arrive();
        }
        if (cooking.Count > 0 && (cookLeft -= Time.deltaTime) <= 0) Serve();
    }

    public void Say(string text, float seconds = 4)
    {
        note.text = text;
        noteLeft = seconds;
    }

    public void Earn(float amount, Vector3 at)
    {
        Money += amount;
        GameAudio.Play(Sfx.Cash, at);
        Say($"+€{amount:0.00}", 2);
    }

    // ------------------------------------------------------------------ the food window
    public int Cooking => cooking.Count;

    public void Order(Product dish)
    {
        if (cooking.Count == 0) cookLeft = cookTime;
        cooking.Enqueue(dish);
        GameAudio.Play(Sfx.Click);
        Say($"{dish.displayName} is on its way ({cooking.Count} cooking)", 2.5f);
    }

    /// Puts the next dish on a free place of the sill; with none free it waits.
    void Serve()
    {
        foreach (var spot in sill)
        {
            bool taken = false;
            foreach (var c in Carryable.All) if (c.IsFree && (c.transform.position - spot.position).sqrMagnitude < .04f) taken = true;
            if (taken) continue;
            var dish = cooking.Dequeue();
            Make(dish, spot.position, spot.rotation);
            GameAudio.Play(Sfx.Bell, spot.position);
            Say($"{dish.displayName} is ready at the window", 3);
            cookLeft = cookTime;
            return;
        }
        cookLeft = 1;
    }

    /// A finished product, ready to carry.
    public static Carryable Make(Product p, Vector3 at, Quaternion turn, Drink drink = null)
    {
        var item = Instantiate(p.prefab, at, turn);
        item.name = p.displayName;
        if (drink && item.TryGetComponent(out Cup cup)) cup.Pour(drink, 1);
        if (item.TryGetComponent(out Servable s)) s.product = p;
        return item;
    }

    public static float Price(Product p) => p.price > 0 ? p.price : p.fried ? 3.5f : 7;

    // ------------------------------------------------------------------ guests
    void Arrive()
    {
        int sitting = 0;
        foreach (var t in tables) sitting += t.Guests;
        if (sitting >= most) return;
        Guest who = null;
        var free = new List<Guest>();
        foreach (var g in guests) if (!g.gameObject.activeSelf) free.Add(g);
        if (free.Count == 0) return;
        who = free[Random.Range(0, free.Count)];
        var seats = new List<Seat>();
        foreach (var t in tables) foreach (var s in t.seats) if (!s.Taken) seats.Add(s);
        if (seats.Count == 0) return;
        StartCoroutine(Visit(who, seats[Random.Range(0, seats.Count)]));
    }

    IEnumerator Visit(Guest g, Seat seat)
    {
        var from = ways[Random.Range(0, ways.Length)];
        var table = seat.table.GetComponent<CafeTable>();
        g.Appear(from.position, seat.transform.position);
        g.TakeChair(seat);
        for (float t = 0; t < 120 && g.Current != Guest.State.Seated; t += Time.deltaTime) yield return null;
        if (g.Current != Guest.State.Seated) { g.Vanish(); yield break; }

        var wish = new CafeTable.Wish { guest = g };
        wish.wants.Add(drinks[Random.Range(0, drinks.Length)]);
        if (Random.value < .6f) wish.wants.Add(food[Random.Range(0, food.Length)]);
        if (Random.value < .15f) wish.wants.Add(drinks[Random.Range(0, drinks.Length)]);
        table.Add(wish);
        g.Feel(Feeling.Neutral);

        for (float t = 0; t < patience && wish.wants.Count > 0; t += Time.deltaTime)
        {
            if (t > patience * .6f) g.Feel(Feeling.Angry);
            yield return null;
        }
        bool happy = wish.wants.Count == 0;
        if (happy)
        {
            g.Feel(Feeling.Happy);
            g.Eat(wish.got, eating);
            yield return null;
            for (float t = 0; t < eating + 30 && g.Busy; t += Time.deltaTime) yield return null;
            Earn(wish.bill * Random.Range(1.05f, 1.2f), g.transform.position);
        }
        else Say("A guest gave up waiting and left", 3);
        table.Remove(wish);

        g.StandUp();
        yield return null;
        for (float t = 0; t < 20 && g.Busy; t += Time.deltaTime) yield return null;
        foreach (var s in wish.got) if (s) Destroy(s.gameObject);
        g.Go(ways[Random.Range(0, ways.Length)].position);
        yield return null;
        for (float t = 0; t < 90 && g.Busy; t += Time.deltaTime) yield return null;
        g.Vanish();
    }

    // ------------------------------------------------------------------ pause
    bool paused;

    void Pause()
    {
        var k = Keyboard.current;
        if (k == null) return;
        if (k.escapeKey.wasPressedThisFrame) Paused(!paused);
        else if (paused && k.enterKey.wasPressedThisFrame) { Paused(false); SceneLoader.Load(SceneLoader.MainMenu); }
    }

    void Paused(bool on)
    {
        paused = on;
        pause.alpha = on ? 1 : 0;
        Time.timeScale = on ? 0 : 1;
        if (on) PlayControl.Hold(this); else PlayControl.Release(this);
        if (!on) PlayControl.ApplyCursor();
    }

    void OnDestroy()
    {
        if (paused) { Time.timeScale = 1; PlayControl.Release(this); }
    }
}
