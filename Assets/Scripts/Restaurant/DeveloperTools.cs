using System;
using System.Collections.Generic;
using UnityEngine;

/// Shortcuts for testing. Nothing in the game uses this: untick 'allowed', or delete the object, and only the button
/// in the pause menu disappears. A finished (non-development) build never shows it.
public class DeveloperTools : MonoBehaviour
{
    public bool allowed = true;
    public Carryable rawPatty, burger, fries, emptyCup, coffeeCup, mug;
    public Drink juice, coffee, beer;

    static DeveloperTools instance;
    public static bool Available => instance && instance.allowed && (Application.isEditor || Debug.isDebugBuild);

    PlayerInteractor player;
    RestaurantManager restaurant;

    void Awake()
    {
        instance = this;
        player = FindAnyObjectByType<PlayerInteractor>();
        restaurant = FindAnyObjectByType<RestaurantManager>();
    }

    void Update()
    {
        if (Available && PlayControl.Walking && UnityEngine.InputSystem.Keyboard.current is { } keys && keys.f9Key.wasPressedThisFrame) Fly();
    }

    string Fly()
    {
        var motor = player.Input.GetComponent<WaiterMotor>();
        if (motor.Ride != null || !motor.enabled) return "Get off first";
        motor.Fly(!motor.Flying);
        return motor.Flying ? "Flying: Space up, Ctrl down, Shift fast. F9 lands" : "Back on the ground";
    }

    /// Every tool: what the button says, and what it does. A new tool is a new line here.
    public IEnumerable<(string name, Func<string> use)> Tools => new (string, Func<string>)[]
    {
        ("Fly (F9)", Fly),
        ("Switch to Chef", () => Switch(PlayerRole.Chef)),
        ("Switch to Waiter", () => Switch(PlayerRole.DefaultPlayer)),
        ("Switch to Bartender", () => Switch(PlayerRole.Bartender)),
        ("Spawn Test Customer", SpawnCustomer),
        ("Clear All Customers", () => { restaurant.guests.Clear(); return "All customers are gone"; }),
        ("Open Restaurant", () => { restaurant.Open(); return "The restaurant is open"; }),
        ("Close Restaurant", () => { restaurant.Close(); return "The restaurant is closed"; }),
        ("Reset Cooking Stations", ResetStations),
        ("Clear Active Orders", () => { OrderManager.Instance.Clear(); return "Orders cleared, the customers will order again"; }),
        ("Spawn Raw Patty", () => Spawn(rawPatty).name + " spawned"),
        ("Spawn Cooked Patty", () =>
        {
            var p = Spawn(rawPatty).GetComponent<Patty>();
            p.SetHeat(p.profile.cookedAt + 1);
            return "Cooked patty spawned";
        }),
        ("Spawn Classic Burger", () => Spawn(burger).name + " spawned"),
        ("Spawn Fries", () => Spawn(fries).name + " spawned"),
        ("Show Food Quality", () => Toggle("Food quality", Readout.Quality = !Readout.Quality)),
        ("Inspect Burger Ingredients", () => Toggle("Burger ingredients", Readout.Ingredients = !Readout.Ingredients)),
        ("Show Recipe Differences", () => Toggle("Recipe differences", Readout.Differences = !Readout.Differences)),
        ("Show Customer Satisfaction", () => Toggle("Customer satisfaction", Readout.Satisfaction = !Readout.Satisfaction)),
        ("Show Completed Order Results", () => Toggle("Completed orders", Readout.Results = !Readout.Results)),
        ("Spawn Regular Juice", () => { Spawn(emptyCup).GetComponent<Cup>().Pour(juice, 1); return "Regular Juice spawned"; }),

        ("Spawn Espresso", () => { Spawn(coffeeCup).GetComponent<Cup>().Pour(coffee, 1); return "Espresso spawned"; }),
        ("Spawn Beer", () => { Spawn(mug).GetComponent<Cup>().Pour(beer, 1); return "Beer spawned"; }),
        ("Bring Dirty Dishes", () => { var d = DishStation.Instance; while (d.Dirty < d.most) d.Bring(); return "The dish station is full"; }),
        ("Spawn Random Burger", () =>
        {
            var d = Spawn(burger).GetComponent<Dish>();
            d.recipe = RecipeManager.Instance.ToOrder(d.GetComponent<Servable>().product);
            return "With " + string.Join(", ", System.Linq.Enumerable.Select(d.recipe.Filling, i => i.displayName));
        }),

        ("Enable AI Chef", () => { Staff.aiChef = true; return Staff.HasPlayer(PlayerRole.Chef) ? "Enabled; works as soon as no player is the chef" : "The AI chef is working"; }),
        ("Disable AI Chef", () => { Staff.aiChef = false; return "The AI chef finishes what is in hand and stops"; }),
        ("Spawn AI Chef", () => { if (Staff.chef.isActiveAndEnabled) return "The AI chef is already here; there is only one"; Staff.chef.Restart(); return "The AI chef is here"; }),
        ("Reset AI Chef", () => { Staff.chef.Restart(); return "The AI chef starts again"; }),
        ("Force AI Chef To Check Orders", () => { Staff.chef.CheckOrdersNow(); return Staff.AiMayWork(PlayerRole.Chef) ? "Checking" : "The AI chef is off duty"; }),
        ("Enable AI Bartender", () => { Staff.aiBartender = true; return Staff.HasPlayer(PlayerRole.Bartender) ? "Enabled; works as soon as no player is the bartender" : "The AI bartender is working"; }),
        ("Disable AI Bartender", () => { Staff.aiBartender = false; return "The AI bartender finishes what is in hand and stops"; }),
        ("Reset AI Bartender", () => { Staff.bartender.Restart(); return "The AI bartender starts again"; }),
        ("Enable AI Waiter", () => { Staff.aiWaiter = true; return Staff.HasPlayer(PlayerRole.DefaultPlayer) ? "Enabled; works as soon as no player is a waiter" : "The AI waiter is working"; }),
        ("Disable AI Waiter", () => { Staff.aiWaiter = false; return "The AI waiter finishes what is in hand and stops"; }),
        ("Reset AI Waiter", () => { if (Staff.HasPlayer(PlayerRole.DefaultPlayer)) return "You are the waiter"; Staff.waiter.Restart(); return "The AI waiter starts again"; }),
        ("Toggle Customer Status Text", () => Toggle("Customer status", GameUI.Instance.statuses.Visible = !GameUI.Instance.statuses.Visible)),
        ("Toggle Customer Dialogue", () => Toggle("Customer dialogue", DialogueDirector.Instance.talking = !DialogueDirector.Instance.talking)),
        ("Trigger Waiting Customer Dialogue", () => DialogueDirector.Instance.TestWaiting(player.Eye)),
        ("Trigger Dropped Food Reaction", () => DialogueDirector.Instance.TestDrop(player.Eye)),
        ("Greet Nearest Customer", () => Nearest(c => c.CanGreet) is { } c ? $"{(c.Greet(player.Eye) ? "Greeted" : "Too late for")} {c.name}" : "Nobody is coming in right now"),
        ("Cheer Up Nearest Customer", () => Nudge(SatisfactionEvent.ExcellentFood)),
        ("Annoy Nearest Customer", () => Nudge(SatisfactionEvent.PoorFood)),
        ("Reset Reputation", () => { RestaurantReputation.Instance.Restart(); return $"Reputation: {RestaurantReputation.Instance.Score:0}"; }),
        ("Add 100 Money", () => { RestaurantEconomy.Instance.Add(100); return $"Money: {RestaurantEconomy.Text(RestaurantEconomy.Instance.Balance)}"; }),
        ("Reset Money", () => { RestaurantEconomy.Instance.Restart(); return $"Money: {RestaurantEconomy.Text(RestaurantEconomy.Instance.Balance)}"; }),
        ("Use Up Most Supplies", () => { StockManager.Instance.SetAll(StockManager.Instance.low); return $"{StockManager.Instance.low} of everything left"; }),
        ("Refill Supplies", () => { StockManager.Instance.SetAll(StockManager.Instance.start); return $"{StockManager.Instance.start} of everything"; }),
        ("Skip One Hour", () => { DayCycle.Instance.Advance(1); return "It is " + DayCycle.Instance.Clock; }),
        ("Sunny Weather", () => { Weather.Instance.Set(WeatherKind.Sunny, true); return "Sunny"; }),
        ("Cloudy Weather", () => { Weather.Instance.Set(WeatherKind.Cloudy, true); return "Cloudy"; }),
        ("Rainy Weather", () => { Weather.Instance.Set(WeatherKind.Rainy, true); return "It is raining"; }),
        ("Show AI Current State", () => Toggle("AI employees", Readout.Employees = !Readout.Employees)),
        ("Show Workstation Reservations", () => Toggle("Workstations", Readout.Reservations = !Readout.Reservations)),
        ("Show Patty Stack Capacity", () => Toggle("Patty stacks", Readout.Stacks = !Readout.Stacks)),
        ("Show Kitchen Pass Capacity", () => Toggle("Kitchen pass", Readout.Pass = !Readout.Pass)),
    };

    static StaffManager Staff => StaffManager.Instance;

    static DeveloperReadout Readout => GameUI.Instance.readout;
    static string Toggle(string what, bool on) => $"{what}: {(on ? "shown in the game" : "hidden")}";

    string Switch(PlayerRole role)
    {
        player.Roles.Set(role);
        return "You are now: " + PlayerRoles.Name(role);
    }

    CustomerController Nearest(Predicate<CustomerController> fits)
    {
        CustomerController best = null;
        foreach (var c in restaurant.guests.Customers)
            if (fits(c) && (!best || (c.transform.position - player.Eye).sqrMagnitude < (best.transform.position - player.Eye).sqrMagnitude)) best = c;
        return best;
    }

    string Nudge(SatisfactionEvent e)
    {
        var c = Nearest(_ => true);
        if (!c) return "There are no customers";
        c.Experience(e, new object());
        return $"{c.name}: {c.Satisfaction:0}, {c.Feeling}";
    }

    string SpawnCustomer()
    {
        if (restaurant.seating.FreeSeats <= restaurant.guests.StandingWithoutSeat) return "There is no free chair";
        if (restaurant.guests.ActiveCount >= restaurant.MaxCustomers) return $"There are already {restaurant.guests.ActiveCount} customers; a better reputation brings more";
        return restaurant.guests.Spawn(true) ? "A customer is on the way" : "Nobody is left to come";
    }

    static string ResetStations()
    {
        foreach (var s in FindObjectsByType<Station>(FindObjectsInactive.Exclude)) s.Clear();
        foreach (var s in FindObjectsByType<CoffeeGrinder>(FindObjectsInactive.Exclude)) s.Clear();
        foreach (var s in FindObjectsByType<CupMachine>(FindObjectsInactive.Exclude)) s.Clear();
        return "Cooking stations are clean";
    }

    /// Into the free hand, or else onto whatever is in front of the player.
    Carryable Spawn(Carryable prefab)
    {
        Vector3 ahead = player.Input.transform.position + player.Input.GetComponent<WaiterMotor>().YawRotation * Vector3.forward * .8f;
        Vector3 spot = ahead + Vector3.up * .1f;
        if (Physics.SphereCast(ahead + Vector3.up * 1.7f, prefab.radius, Vector3.down, out var hit, 1.7f, GameLayers.WorldMask | GameLayers.ItemMask, QueryTriggerInteraction.Ignore))
            spot = new Vector3(ahead.x, hit.point.y + .03f, ahead.z);
        var item = Instantiate(prefab, spot, Quaternion.identity);
        item.name = prefab.name;
        player.Give(item);
        return item;
    }
}
