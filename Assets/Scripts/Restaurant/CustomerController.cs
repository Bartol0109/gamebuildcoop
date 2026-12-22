using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public enum CustomerState
{
    Despawned, Spawning, EnteringRestaurant, FindingSeat, WalkingToSeat, SittingDown, WaitingToOrder, CallingWaiter,
    OrderAccepted, WaitingForFood, Eating, StandingUp, LeavingRestaurant,
    /// On the way to a table under the roof, with everything that was on the old one.
    ChangingTable,
}

/// What one guest is doing in the restaurant, step by step. The body that does it is Guest.
[RequireComponent(typeof(Guest)), DefaultExecutionOrder(35)]
public partial class CustomerController : Interactable
{
    /// The same for all guests; set on the Guests object.
    [Serializable]
    public class Habits
    {
        [Tooltip("Seconds at the table before waving for the waiter.")]
        public float patience = 30;
        [Tooltip("Pause between two waves, from - to.")]
        public Vector2 waveEvery = new Vector2(3.5f, 6.5f);
        [Tooltip("Angry guests wait only this part of the pause, and wave for their food, too.")]
        [Range(.1f, 1)] public float angryWaves = .55f;
        [Tooltip("Seconds somebody stays angry before they get up and leave, from - to. Taking the order or bringing something starts it again.")]
        public Vector2 angryFor = new Vector2(25, 40);
        [Tooltip("The status warns this many seconds before.")]
        public float warning = 10;
        [Tooltip("How much faster than usual they storm out.")]
        public float stormOut = 1.35f;
        [Tooltip("Whoever was served by a robot is never happier than this: neutral, so there is no tip.")]
        public float robotLimit = 55;
        [Tooltip("This part of them is angry about it in the end.")]
        [Range(0, 1)] public float robotGrudge = .08f;
        [Tooltip("Seconds a meal takes.")]
        public float eatingTime = 26;
        [Tooltip("Seconds at the table after the last bite, from - to.")]
        public Vector2 restAfterMeal = new Vector2(2, 5);
        [Tooltip("Two who came together have each other to talk to: they can wait this many times as long.")]
        public float couplePatience = 1.4f;
        [Tooltip("Seconds somebody waits at the table for the other one to finish eating, at most.")]
        public float waitForFriend = 25;
    }

    /// Who they came with, if anybody.
    public CustomerController Friend { get; private set; }
    /// The chair a friend kept for them.
    Seat kept;
    /// How long they can wait, compared to others.
    public float Calmness => (Friend ? Ways.couplePatience : 1) * RestaurantManager.Patience;

    public void ComeWith(CustomerController friend)
    {
        Friend = friend;
        friend.Friend = this;
        Calm();
        friend.Calm();
    }

    void FindSeat(SeatingManager seating)
    {
        Seat seat = kept;
        kept = null;
        if (!seat && Friend && !Friend.HasSeat && !Friend.kept && Friend.State is CustomerState.Spawning or CustomerState.EnteringRestaurant or CustomerState.FindingSeat
            && seating.ReservePair(Body, Friend.Body, out seat, out var other)) Friend.kept = other;
        if (seat || seating.Reserve(Body, out seat)) { Body.TakeChair(seat); Set(CustomerState.WalkingToSeat); }
    }

    /// Nobody needs to keep a chair for this one any more.
    void LetChairGo()
    {
        if (kept && kept.Taken == Body) kept.Taken = null;
        kept = null;
    }

    public SpeechBubble bubble;

    public CustomerState State { get; private set; }
    /// A new number for every visit.
    public int Id { get; private set; }
    /// Seconds in this state.
    public float Since { get; private set; }
    public Order Order { get; private set; }
    public Guest Body { get; private set; }
    public bool HasSeat => Body.Seat || kept;
    /// Sitting with nothing to do but talk; angry guests aren't in the mood.
    public bool Chatty => Feeling != Feeling.Angry && (State is CustomerState.WaitingToOrder or CustomerState.WaitingForFood && Body.Idle);

    GuestRoom room;
    bool invited;
    float pause, wave;
    int landing;
    readonly List<Servable> dishes = new List<Servable>();

    // ---- what they think of it
    static int visits;
    readonly List<FoodReport> reports = new List<FoodReport>();
    readonly HashSet<Servable> refused = new HashSet<Servable>();
    float cameAt = -1, satAt = -1, orderedAt = -1, servedAt = -1, foodAt = -1, drinksAt = -1, firstAt = -1;
    GuestSatisfaction mood;
    bool badFood, walkedOut;
    float fuse;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetVisits() => visits = 0;

    static float Between(float from, float to) => from < 0 ? 0 : (to < 0 ? Time.time : to) - from;
    /// From the door to the chair; on the chair until somebody took the order; then until the food, the drinks and all of it was on the table.
    public float WaitedToSit => Between(cameAt, satAt);
    public float WaitedToOrder => Between(satAt, orderedAt);
    public float WaitedForFood => OrderedFood ? Between(orderedAt, foodAt) : 0;
    public float WaitedForDrinks => OrderedDrinks ? Between(orderedAt, drinksAt) : 0;
    public float WaitedForAll => Between(orderedAt, servedAt);

    /// 0 - 100, so far.
    public float Satisfaction => mood?.Score ?? 0;
    public Feeling Feeling => Coop.IsGuest ? toldFeeling : mood?.Feeling ?? Feeling.Neutral;
    public Grievance Grievance => mood?.Worst ?? Grievance.Anything;
    public string LastImpression => mood?.Last ?? "";
    public bool WasGreeted => mood != null && mood.Had(SatisfactionEvent.Greeted);

    /// A robot took the order or brought something.
    public void MeetRobot() { if (mood != null) mood.Limit = Mathf.Min(mood.Limit, Ways.robotLimit); }

    /// Something happened that this guest cares about. 'about' is what it happened with: the same thing counts only once.
    public bool Experience(SatisfactionEvent e, object about = null) => mood != null && mood.Apply(e, about);

    static DialogueDirector Talk => DialogueDirector.Instance;

    /// At the table, until they get up.
    public bool Seated => State is >= CustomerState.WaitingToOrder and <= CustomerState.Eating;
    public bool OrderedFood => Order != null && Order.lines.Exists(l => l.InKitchen);
    public bool OrderedDrinks => Order != null && Order.lines.Exists(l => !l.InKitchen);
    bool FoodMissing => Order.lines.Exists(l => l.InKitchen && !l.Done);
    bool DrinksMissing => Order.lines.Exists(l => !l.InKitchen && !l.Done);

    /// What they are waiting for at the moment, if anything.
    public DialogueEvent? WaitsFor => State switch
    {
        CustomerState.WaitingToOrder or CustomerState.CallingWaiter => DialogueEvent.WaitingToOrder,
        CustomerState.WaitingForFood when !Order.Complete => FoodMissing ? DialogueEvent.WaitingForFood : DialogueEvent.WaitingForDrinks,
        _ => null,
    };

    bool TooLong => Feeling == Feeling.Angry && Grievance == Grievance.Waiting;
    /// Angry, and still waiting for something.
    bool Fuming => Feeling == Feeling.Angry && (State is CustomerState.WaitingToOrder or CustomerState.CallingWaiter || State == CustomerState.WaitingForFood && !Order.Complete);

    /// The line over their head: what they are waiting for. The mood is shown in front of it.
    public string StatusText => Coop.IsGuest ? toldStatus : Fuming && fuse < Ways.warning ? "About to leave" : State switch
    {
        CustomerState.EnteringRestaurant or CustomerState.FindingSeat or CustomerState.WalkingToSeat => room.Restaurant.IsOutside(transform.position) ? "" : !WasGreeted ? "Waiting for greeting" : HasSeat ? "Going to the table" : "Looking for a seat",
        CustomerState.SittingDown => "Sitting down",
        CustomerState.WaitingToOrder or CustomerState.CallingWaiter => TooLong ? "Waiting too long" : State == CustomerState.WaitingToOrder ? "Ready to order" : "Waiting to order",
        CustomerState.OrderAccepted or CustomerState.WaitingForFood => Order.Complete ? "Enjoying the meal" : TooLong ? "Waiting too long" : FoodMissing ? "Waiting for food" : "Waiting for drinks",
        CustomerState.Eating => !Body.Busy || refused.Count >= dishes.Count ? "Finished eating" : badFood ? "Eating" : "Enjoying the meal",
        CustomerState.StandingUp => "Leaving",
        CustomerState.ChangingTable => "Getting out of the rain",
        CustomerState.LeavingRestaurant => satAt < 0 ? "" : "Leaving",
        _ => "",
    };

    Habits Ways => room.habits;

    public void Join(GuestRoom r) { room = r; Body = GetComponent<Guest>(); }

    // ------------------------------------------------------------------ the steps
    void Set(CustomerState s)
    {
        State = s;
        Since = 0;
        bubble.Show(s == CustomerState.CallingWaiter);
    }

    /// 'wasInvited' guests come in even while the rope is up; only the developer tools do that.
    public void Spawn(Vector3 from, bool wasInvited, bool keepPose = false, HouseDoor house = null)
    {
        invited = wasInvited;
        Order = null;
        landing = 0;
        Id = ++visits;
        cameAt = satAt = orderedAt = servedAt = foodAt = drinksAt = firstAt = -1;
        reports.Clear();
        refused.Clear();
        badFood = walkedOut = false;
        earlier = 0;
        Friend = null;
        LetChairGo();
        Calm();
        mood = new GuestSatisfaction(FoodManager.Instance.taste);
        felt = Feeling.Neutral;
        if (house) Body.AppearIn(house);
        else if (!keepPose) Body.Appear(from, room.Restaurant.inside.position);
        Body.Feel(felt);
        Set(CustomerState.Spawning);
    }

    void Update()
    {
        Since += Time.deltaTime;
        if (Coop.IsGuest) return;       // the host decides
        var restaurant = room.Restaurant;
        if (cameAt < 0 && !restaurant.IsOutside(transform.position)) cameAt = Time.time;
        Feel();
        if (Fume() || Shelter()) return;
        switch (State)
        {
            case CustomerState.Spawning:
                Body.Go(restaurant.inside.position + Random.insideUnitSphere * .3f);
                Set(CustomerState.EnteringRestaurant);
                break;

            case CustomerState.EnteringRestaurant:
                if (!invited && !restaurant.IsOpen && restaurant.IsOutside(transform.position)) GoHome();    // closed while still in the street
                else if (!Body.Busy) { pause = Random.Range(.7f, 1.4f); Body.LookAround(pause); Set(CustomerState.FindingSeat); }
                break;

            case CustomerState.FindingSeat:
                if (Since < pause) break;
                FindSeat(restaurant.seating);
                if (State != CustomerState.FindingSeat) break;
                if (Since > 12) GoHome();
                else { pause = Since + 1.5f; Body.LookAround(1.5f); }
                break;

            case CustomerState.WalkingToSeat:
                if (Body.Current != Guest.State.Settling) break;
                if (!WasGreeted) Experience(SatisfactionEvent.NotGreeted);
                Set(CustomerState.SittingDown);
                break;

            case CustomerState.SittingDown:
                if (!Body.Idle) break;
                Order = OrderManager.Instance.Create(this, Body.Seat.number, Friend);
                satAt = Time.time;
                Set(CustomerState.WaitingToOrder);
                break;

            case CustomerState.WaitingToOrder:
                if (Since >= Ways.patience * Calmness) { wave = 0; Set(CustomerState.CallingWaiter); GameAudio.Play(Sfx.Bell, transform.position); }
                break;

            case CustomerState.CallingWaiter:
                Wave();
                break;

            case CustomerState.OrderAccepted:
                if (Since > 1.4f) { wave = 2; Set(CustomerState.WaitingForFood); }
                break;

            case CustomerState.WaitingForFood:
                if (!Order.Complete && Feeling == Feeling.Angry && landing == 0) Wave();
                if (!Order.Complete || landing > 0 || Since < .5f || Time.time < servedAt + 2.4f) break;
                Body.Eat(meal = Edible(), Ways.eatingTime);
                Set(CustomerState.Eating);
                break;

            case CustomerState.Eating:
                if (Body.Busy) break;
                if (pause < 0) pause = Since + Random.Range(Ways.restAfterMeal.x, Ways.restAfterMeal.y);
                if (Since < pause) break;
                // they came together, so they leave together
                if (Friend && Friend.State == CustomerState.Eating && Friend.Body.Busy && Since < pause + Ways.waitForFriend) break;
                Judge();
                Body.StandUp();
                Set(CustomerState.StandingUp);
                break;

            case CustomerState.StandingUp:
                if (Body.Busy) break;
                ClearTable();
                if (!walkedOut) Talk.Trigger(DialogueEvent.CustomerLeaving, this);
                GoHome();
                break;

            case CustomerState.LeavingRestaurant:
                if (Body.Busy || !Body.Home && room.Sees(transform.position) && Since < 90) break;
                Remove();
                break;
        }
        if (State != CustomerState.Eating && State != CustomerState.FindingSeat) pause = -1;
    }

    void Wave()
    {
        if ((wave -= Time.deltaTime) > 0) return;
        float seconds = Random.Range(2.2f, 3.4f);
        Body.CallWaiter(room.WaiterEye, seconds);
        wave = seconds + Random.Range(Ways.waveEvery.x, Ways.waveEvery.y) * (Feeling == Feeling.Angry ? Ways.angryWaves : 1);
    }

    Feeling felt;

    /// Waiting slowly costs points; when that or anything else changes the mood, it shows.
    void Feel()
    {
        var taste = FoodManager.Instance.taste;
        if (State is CustomerState.WaitingToOrder or CustomerState.CallingWaiter) mood.Wait("the waiter", taste.orderPatience, WaitedToOrder / Calmness, Time.deltaTime);
        else if (State is CustomerState.OrderAccepted or CustomerState.WaitingForFood && !Order.Complete)
        {
            if (FoodMissing) mood.Wait("food", taste.foodPatience, WaitedForFood / Calmness, Time.deltaTime);
            else mood.Wait("drinks", taste.drinkPatience, WaitedForDrinks / Calmness, Time.deltaTime);
            if (firstAt >= 0 && Time.time - firstAt > taste.incompleteAfter * Calmness) Experience(SatisfactionEvent.OrderIncomplete, Order);
        }
        if (felt == Feeling) return;
        felt = Feeling;
        Body.Feel(felt);
        if (felt != Feeling.Angry || !Seated) return;
        Body.ShakeHead();
        Talk.Trigger(DialogueEvent.TurnedAngry, this);
    }

    /// Immediately turns this guest angry when hit by a thrown beach ball.
    public void HitByBall()
    {
        if (State == CustomerState.Despawned) return;
        mood?.ForceAngry("hit by beach ball");
        felt = Feeling.Angry;
        if (Body)
        {
            Body.Feel(Feeling.Angry);
            Body.ShakeHead();
            if (room) Body.LookAt(room.WaiterEye, 3f);
        }
        fuse = Mathf.Min(fuse, 8f);
        GameAudio.Play(Sfx.No, transform.position);
        Talk.Speak(this, StreetTalk.AtTable(Seated));
    }
    void Calm() => fuse = Random.Range(Ways.angryFor.x, Ways.angryFor.y) * Calmness;

    /// Enough is enough: an angry guest doesn't wait for ever. True when they have just got up.
    bool Fume()
    {
        if (!Fuming) { if (Feeling != Feeling.Angry) fuse = Mathf.Max(fuse, Ways.angryFor.x); return false; }
        // somebody is talking to them, or bringing something at this very moment
        var window = GameUI.Instance.order;
        if (window.IsOpen && window.Shown == Order || landing > 0 || (fuse -= Time.deltaTime) > 0) return false;
        walkedOut = true;
        Body.LowerArms();
        Body.ShakeHead();
        Body.Pace = Ways.stormOut;
        Talk.Trigger(DialogueEvent.WalkedOut, this);
        GameAudio.Play(Sfx.No, transform.position);
        Record(ServiceResult.WalkedOut);
        OrderManager.Instance.Remove(Order);
        Body.StandUp();
        Set(CustomerState.StandingUp);
        return true;
    }

    void GoHome()
    {
        LetChairGo();
        var island = IslandLife.Instance;
        if (island && island.HomeOf(Body, Friend ? Friend.Body : null) is { } door) Body.GoHome(door, Body.Pace);
        else Body.Go(room.Exit(transform.position));
        Set(CustomerState.LeavingRestaurant);
    }

    /// On the street again, on the way home.
    public bool Homeward => State == CustomerState.LeavingRestaurant && room.Restaurant.IsOutside(transform.position);

    /// Gone at once, with everything that belonged to them.
    public void Remove()
    {
        StopAllCoroutines();
        if (Order != null) OrderManager.Instance.Remove(Order);
        Order = null;
        LetChairGo();
        inHands.Clear();
        nerve = -1;
        if (Friend && Friend.Friend == this) Friend.Friend = null;
        Friend = null;
        foreach (var d in dishes) if (d) Destroy(d.gameObject);
        dishes.Clear();
        Set(CustomerState.Despawned);
        Body.Vanish();
        room.Returned(this);
    }

    /// The order was thrown away, so this guest has to be asked again.
    public void AskAgain()
    {
        if (State != CustomerState.OrderAccepted && State != CustomerState.WaitingForFood) return;
        foreach (var d in dishes) if (d) Destroy(d.gameObject);
        dishes.Clear();
        Order = OrderManager.Instance.Create(this, Body.Seat.number, Friend);
        reports.Clear();
        badFood = false;
        satAt = Time.time;
        orderedAt = servedAt = foodAt = drinksAt = firstAt = -1;
        Set(CustomerState.WaitingToOrder);
    }

    // ------------------------------------------------------------------ eating, or not
    /// Looks at each plate once more and pushes away what nobody could eat.
    List<Servable> Edible()
    {
        var taste = FoodManager.Instance.taste;
        var eat = new List<Servable>();
        for (int i = 0; i < dishes.Count; i++)
        {
            if (!dishes[i]) continue;
            if (!taste.Refuses(reports[i])) { eat.Add(dishes[i]); continue; }
            refused.Add(dishes[i]);
            badFood = true;
            Experience(SatisfactionEvent.FoodRefused, dishes[i]);
            Body.ShakeHead();
            Talk.Speak(this, taste.Refusal());
            GameAudio.Play(Sfx.No, transform.position);
        }
        return eat;
    }

    /// The last word, and the record of how it went.
    void Judge()
    {
        if (mood.Limit < 100 && Random.value < Ways.robotGrudge) mood.Limit = FoodManager.Instance.taste.neutralFrom - 10;
        string bad = FoodManager.Instance.taste.Farewell(Feeling, reports);
        if (bad != "") Talk.Speak(this, bad); else Talk.Trigger(DialogueEvent.MealFinished, this);
        if (Feeling == Feeling.Happy) Body.Laugh(1.2f); else if (Feeling == Feeling.Angry) Body.ShakeHead();
        Record(null);
    }

    void Record(ServiceResult? result)
    {
        float happy = Satisfaction;
        var record = new OrderRecord
        {
            orderId = Order.id, customerId = Id, customer = name, table = Order.table, secondsToSeat = WaitedToSit, secondsToOrder = WaitedToOrder,
            secondsToFood = WaitedForFood, secondsToDrinks = WaitedForDrinks, secondsToComplete = WaitedForAll,
            satisfaction = happy, feeling = Feeling, greeted = WasGreeted, story = mood.Story(), finishedAt = Time.time,
        };
        foreach (var l in Order.lines)
        {
            var wish = new OrderRecord.Ordered { product = l.product.displayName, count = l.count };
            if (l.recipe) foreach (var i in l.recipe.steps) wish.ingredients.Add(i.displayName);
            record.ordered.Add(wish);
        }
        bool flawless = true;
        float bill = 0;
        for (int i = 0; i < reports.Count; i++)
        {
            var r = reports[i];
            if (!refused.Contains(dishes[i])) bill += Order.Find(r.product).Price;
            var d = new OrderRecord.Delivered { product = r.product.displayName, quality = r.score, grade = r.grade, refused = refused.Contains(dishes[i]), ingredients = r.ingredients };
            foreach (var issue in r.issues) d.problems.Add(issue.ToString());
            flawless &= r.issues.Count == 0;
            record.foodQuality += r.score / reports.Count;
            record.delivered.Add(d);
        }
        record.result = result ?? (refused.Count > 0 ? ServiceResult.FoodRefused : !flawless ? ServiceResult.ServedWithProblems : happy >= 90 ? ServiceResult.Perfect : ServiceResult.Served);
        // who walks out pays nothing, and nobody pays for what went back
        if (result != ServiceResult.WalkedOut) RestaurantEconomy.Instance.Settle(record, bill + earlier);
        if (record.paid > 0) GameAudio.Play(Sfx.Cash, transform.position);
        OrderHistory.Instance.Add(record);
    }

    // ------------------------------------------------------------------ a welcome at the door
    /// From the door until they start to sit down, once.
    public bool CanGreet => Coop.IsGuest ? toldGreet : State is CustomerState.EnteringRestaurant or CustomerState.FindingSeat or CustomerState.WalkingToSeat && Body.Current == Guest.State.Walking
        && !WasGreeted && !room.Restaurant.IsOutside(transform.position);

    /// Anybody on the staff can do this; false when it is too late or somebody already did. The guest doesn't stop for it.
    public bool Greet(Vector3 from)
    {
        if (!CanGreet || !Experience(SatisfactionEvent.Greeted)) return false;
        Body.Hello(from);
        Talk.Trigger(DialogueEvent.Greeted, this);
        return true;
    }

    // ------------------------------------------------------------------ the waiter comes
    public bool CanOrder => State is CustomerState.WaitingToOrder or CustomerState.CallingWaiter;
    bool IsWaiting => State is CustomerState.OrderAccepted or CustomerState.WaitingForFood && !Order.Complete;
    public bool CanBeServed => IsWaiting;

    /// Their own burger first, otherwise anything of that kind.
    public Servable Wanted(PlayerInteractor p)
    {
        Servable any = null;
        foreach (var c in p.Carried())
        {
            if (!c.TryGetComponent(out Servable s) || !s.product || !Order.Wants(s.product)) continue;
            if (s.For != null && s.For.order == Order) return s;
            if (!any) any = s;
        }
        return any;
    }

    public override string Prompt(PlayerInteractor p) => CanGreet ? "Greet Customer" : CanOrder ? "Take Order" : !IsWaiting ? null : p.InHand || Wanted(p) ? "Serve Customer" : "View Order";

    public override void Interact(PlayerInteractor p)
    {
        if (Coop.IsGuest) { AskHost(p); return; }
        if (CanGreet) { if (Greet(p.Eye)) GameAudio.Play(Sfx.Accept); return; }
        Body.LookAt(p.Eye, 3);
        if (IsWaiting && (p.InHand || Wanted(p))) Serve(p);
        else GameUI.Instance.ShowOrder(Order);
    }

    public void Accept()
    {
        if (Coop.IsGuest) { if (CanOrder) Coop.Ask(Coop.Wish.Accept, this); return; }
        if (!CanOrder || !OrderManager.Instance.Accept(Order)) return;
        Body.Nod();
        Body.LowerArms();
        orderedAt = Time.time;
        Calm();
        Set(CustomerState.OrderAccepted);
        GameAudio.Play(Sfx.Accept);
        bool quick = WaitedToOrder <= FoodManager.Instance.taste.fastOrder && Experience(SatisfactionEvent.OrderTakenFast, Order);
        if (!quick || Random.value < .5f || !Talk.Trigger(DialogueEvent.QuickService, this)) Talk.Trigger(DialogueEvent.OrderTaken, this);
    }

    /// A click does it too, if they want what is in the hand.
    public override bool Takes(Carryable item) => IsWaiting && item.TryGetComponent(out Servable s) && s.product && Order.Wants(s.product);

    public void Serve(PlayerInteractor p)
    {
        var dish = Wanted(p);
        if (!dish)
        {
            var mine = p.InHand.GetComponent<Servable>();
            string name = mine && mine.product ? mine.product.displayName : p.InHand.displayName;
            Refuse(!mine || !mine.product ? $"{name} isn't ready to serve" : Order.Find(mine.product) != null ? $"They already have their {name}" : $"They didn't order {name}");
            return;
        }
        if (!Place(dish, out _)) Refuse("Make some room on the table first"); else Bring(dish, p);
    }

    /// Puts it on the table. Anybody on the staff can do this; false when it isn't wanted any more or there is no room for it.
    public bool Bring(Servable dish, PlayerInteractor from = null)
    {
        if (!IsWaiting || !Order.Wants(dish.product) || !Place(dish, out Vector3 spot)) return false;
        var wish = Order.Find(dish.product).recipe;
        if (!OrderManager.Instance.Deliver(Order, dish)) return false;
        if (from) from.Take(dish.Item);
        dish.Item.Pin(true);
        var report = FoodManager.Instance.quality.Evaluate(dish, wish);
        dishes.Add(dish);
        reports.Add(report);
        if (firstAt < 0) firstAt = Time.time;
        if (foodAt < 0 && !FoodMissing) foodAt = Time.time;
        if (drinksAt < 0 && !DrinksMissing) drinksAt = Time.time;
        if (Order.Complete) servedAt = Time.time;
        Body.LowerArms();
        Calm();
        landing++;
        StartCoroutine(PutDown(dish, spot, report));
        return true;
    }

    static void Refuse(string why)
    {
        GameUI.Say(why);
        GameAudio.Play(Sfx.No);
    }

    /// Food straight in front of the guest, drinks beside it.
    bool Place(Servable dish, out Vector3 spot) => Place(dish, Body.Seat, out spot);

    bool Place(Servable dish, Seat seat, out Vector3 spot)
    {
        // fries alone stand where the burger would
        bool alone = dish.product.fried && Order != null && !Order.lines.Exists(l => l.InKitchen && !l.product.fried);
        var places = TableTop.Places(dish.Item, alone);
        foreach (var place in places)
        {
            spot = TableTop.Spot(seat, place);
            if (Free(spot, 0)) return true;
        }
        // a full table: the nearest free spot on this guest's part of it; if need be the rims overlap a little
        float best = 9;
        spot = default;
        for (float squeeze = 0; squeeze < .07f && best == 9; squeeze += .03f)
        for (float o = -.36f; o < .225f - dish.Item.radius; o += .03f)
            for (float a = .07f; a < .44f; a += .03f)
            {
                float far = (new Vector2(o, a) - places[0]).magnitude;
                if (!dish.Item.plate && a < .28f && Mathf.Abs(o) < .25f + dish.Item.radius * .5f) far += .3f;      // that is where the hands go to the food
                if (far >= best || a < dish.Item.radius + .01f) continue;
                Vector3 p = TableTop.Spot(seat, new Vector2(o, a));
                if (!Free(p, squeeze)) continue;
                best = far;
                spot = p;
            }
        return best < 9;

        bool Free(Vector3 p, float overlap)
        {
            foreach (var c in Carryable.All)
            {
                if (c == dish.Item || inHands.Count > 0 && c.TryGetComponent(out Servable s) && inHands.Contains(s) || c.IsHeld || c.IsBroken || c.IsOnTray) continue;
                Vector3 d = c.transform.position - p;
                if (Mathf.Abs(d.y) < .25f && new Vector2(d.x, d.z).magnitude < c.radius + dish.Item.radius - .005f - overlap) return false;
            }
            return TableTop.Clear(seat.table, p, dish.Item.radius - overlap) && !room.TrayOn(p, dish.Item.radius);
        }
    }

    IEnumerator PutDown(Servable dish, Vector3 spot, FoodReport report)
    {
        Transform t = dish.transform;
        Vector3 from = t.position;
        Quaternion turn = t.rotation, face = TableTop.Facing(Body.Seat, dish.Item, spot);
        TableTop.Expect(Body.Seat.table, dish.Item, spot);
        for (float k = 0; k < 1; k += Time.deltaTime / .42f)
        {
            float s = Mathf.SmoothStep(0, 1, k);
            t.SetPositionAndRotation(Vector3.Lerp(from, spot, s) + Vector3.up * (.14f * Mathf.Sin(k * Mathf.PI)), Quaternion.Slerp(turn, face, s));
            yield return null;
        }
        t.SetPositionAndRotation(spot, face);
        dish.Item.Squash(2);
        GameAudio.Play(dish.Cup ? Sfx.Cup : Sfx.Place, spot);
        GameAudio.Play(Sfx.Served);
        landing--;
        Body.LookAt(spot, 1.6f);
        yield return new WaitForSeconds(.35f);
        React(dish, report);
    }

    /// The first impression. A drink is hardly worth a word, food is.
    void React(Servable dish, FoodReport report)
    {
        bool food = dish.product.kind == Product.Kind.Food;
        if (report.grade >= FoodGrade.Good) Body.Nod(); else Body.ShakeHead();
        bool quick = Value(dish, report, food);
        string wrong = FoodManager.Instance.taste.Complaint(report);
        if (wrong != "") Talk.Speak(this, wrong);
        else if (food && !(quick && Random.value < .4f && Talk.Trigger(DialogueEvent.QuickService, this))) Talk.Trigger(DialogueEvent.OrderReceived, this);
        if (wrong == "" && report.grade == FoodGrade.Excellent && food && Feeling != Feeling.Angry) Body.Laugh(.9f);
    }

    /// What this plate or glass does to the mood. Nobody is grateful for getting a bad burger quickly. True when the food was quick.
    bool Value(Servable dish, FoodReport report, bool food)
    {
        var taste = FoodManager.Instance.taste;
        if (food && CustomerTaste.Verdict(report.grade) is { } verdict) Experience(verdict, dish);
        if (food && report.grade <= FoodGrade.Poor) badFood = true;
        bool quick = OrderedFood && !FoodMissing && !badFood && WaitedForFood <= taste.fastFood && Experience(SatisfactionEvent.FoodFast, Order);
        if (OrderedDrinks && !DrinksMissing && WaitedForDrinks <= taste.fastDrink) Experience(SatisfactionEvent.DrinkFast, Order);
        if (Order.Complete && !badFood) Experience(SatisfactionEvent.OrderComplete, Order);
        return quick;
    }

    /// Empty cups go with the guest, the plates to where they are washed.
    void ClearTable()
    {
        foreach (var d in dishes)
        {
            if (!d) continue;
            if (d.Item.plate && DishStation.Instance) DishStation.Instance.Bring();
            Destroy(d.gameObject);
        }
        dishes.Clear();
    }

    // ------------------------------------------------------------------ highlight
    SkinnedMeshRenderer skin;
    MaterialPropertyBlock tint;

    public override void Glow(Material material, float strength)
    {
        skin ??= GetComponentInChildren<SkinnedMeshRenderer>();
        tint ??= new MaterialPropertyBlock();
        tint.SetColor("_BaseColor", Color.LerpUnclamped(Color.white, new Color(1.5f, 1.38f, 1.12f), strength * .6f));
        skin.SetPropertyBlock(strength > 0 ? tint : null);
    }
}
