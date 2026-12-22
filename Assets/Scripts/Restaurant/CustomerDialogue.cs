using System;
using UnityEngine;

/// When a guest says something. To add a moment, add it here and call DialogueDirector.Trigger with it.
public enum DialogueEvent
{
    WaitingToOrder, WaitingTooLong, WaitingForFood, WaitingForDrinks, OrderTaken, FoodDroppedNearby, DrinkDroppedNearby, OrderReceived, MealFinished, CustomerLeaving,
    Greeted, QuickService, TurnedAngry, WalkedOut,
}

[Flags] public enum Feelings { Any = 0, Angry = 1, Neutral = 2, Happy = 4 }

/// Everything guests can say, by occasion. New lines are typed in here; no code needs to change.
/// What they say about mistakes in their food is in Customer Taste.
[CreateAssetMenu(menuName = "Restaurant/Customer Dialogue")]
public class CustomerDialogue : ScriptableObject
{
    [Serializable]
    public class Group
    {
        public string name;
        public DialogueEvent on;
        [Tooltip("How long they have been waiting: 0 = normal, 1 = a little impatient, 2 = annoyed, 3 = very annoyed. From - to.")]
        public Vector2Int mood = new Vector2Int(0, 3);
        [Tooltip("Only said by guests who are this happy, 0 - 100, from - to.")]
        public Vector2 satisfaction = new Vector2(0, 100);
        [Tooltip("Only said in these moods.")]
        public Feelings feelings;
        [Tooltip("Only said by guests who are unhappy mostly about this.")]
        public Grievance because;
        [Tooltip("Seconds until the same guest can use this group again.")]
        public float cooldown = 25;
        [Range(0, 1)] public float chance = 1;
        [Tooltip("0 waits for a quiet moment. 1 may follow closely on somebody else. 2 is always heard.")]
        public int priority;
        public string[] lines;

        public bool Fits(CustomerController c) =>
            (feelings == Feelings.Any || (feelings & (Feelings)(1 << (int)c.Feeling)) != 0) && (because == Grievance.Anything || because == c.Grievance)
            && c.Satisfaction >= satisfaction.x && c.Satisfaction <= satisfaction.y;
    }

    [Header("Waiting, in seconds, until mood 1, 2 and 3")]
    public Vector3 impatience = new Vector3(30, 60, 120);
    [Tooltip("The same after the order was taken: cooking takes a while, and everybody knows that.")]
    public Vector3 foodImpatience = new Vector3(90, 120, 180);

    [Header("How often")]
    [Tooltip("Pause after any comment, in the whole restaurant.")]
    public float pause = 5;
    [Tooltip("Pause for the guest who just spoke, from - to.")]
    public Vector2 guestPause = new Vector2(16, 28);
    public int atOnce = 2;
    [Tooltip("The last few lines aren't used again.")]
    public int remember = 8;

    [Header("Something falls on the floor")]
    public float noticeDistance = 7;
    public int mostReactions = 2;

    public Group[] groups =
    {
        new Group { name = "Waiting to order, relaxed", on = DialogueEvent.WaitingToOrder, mood = new Vector2Int(0, 0), feelings = Feelings.Neutral | Feelings.Happy, chance = .35f, lines = new[] {
            "At least the weather is nice.", "I could really use a drink.", "Nice place. I think.", "So many burgers, so little time." } },
        new Group { name = "Waiting to order, impatient", on = DialogueEvent.WaitingToOrder, mood = new Vector2Int(1, 1), lines = new[] {
            "I'm getting hungry.", "Any chance of getting served?", "Anyone seen the waiter?", "Hello? Anyone?", "Should I wave again?" } },
        new Group { name = "Waiting to order, annoyed", on = DialogueEvent.WaitingToOrder, mood = new Vector2Int(2, 3), lines = new[] {
            "Can someone take my order?", "Is anyone working here?", "Did they forget about me?", "I'm still waiting, you know.", "Am I invisible?" } },
        new Group { name = "Waiting for food, relaxed", on = DialogueEvent.WaitingForFood, mood = new Vector2Int(0, 0), feelings = Feelings.Neutral | Feelings.Happy, chance = .35f, lines = new[] {
            "That kitchen looks busy.", "I hope the food is worth it.", "This better be a good burger.", "I can almost smell it." } },
        new Group { name = "Waiting for food, impatient", on = DialogueEvent.WaitingForFood, mood = new Vector2Int(1, 1), lines = new[] {
            "Hopefully it's coming soon.", "Maybe the kitchen is busy.", "Are they still cooking?", "I wonder what's happening in there.", "Is my order ready yet?" } },
        new Group { name = "Waiting for food, annoyed", on = DialogueEvent.WaitingForFood, mood = new Vector2Int(2, 2), lines = new[] {
            "What's taking so long?", "I'm starving over here.", "How much longer?", "I think they forgot my order.", "Come on, I'm hungry." } },
        new Group { name = "Waiting for food, very annoyed", on = DialogueEvent.WaitingForFood, mood = new Vector2Int(3, 3), lines = new[] {
            "Where the hell is my food?", "Are they raising the cow first?", "I'm starting to lose patience.", "I'll be a fossil before that burger comes." } },
        new Group { name = "Waiting for drinks", on = DialogueEvent.WaitingForDrinks, mood = new Vector2Int(0, 1), chance = .6f, lines = new[] {
            "I could really use a drink.", "A little something to drink, maybe?", "My throat is drier than the beach." } },
        new Group { name = "Waiting for drinks, annoyed", on = DialogueEvent.WaitingForDrinks, mood = new Vector2Int(2, 3), lines = new[] {
            "Are they squeezing every orange by hand?", "I ordered a juice, not a desert.", "Is the sea water free, at least?" } },
        new Group { name = "Waiting too long", on = DialogueEvent.WaitingTooLong, mood = new Vector2Int(2, 3), lines = new[] {
            "This is taking forever.", "I've been waiting for ages.", "I haven't got all day." } },
        new Group { name = "Order taken late", on = DialogueEvent.OrderTaken, mood = new Vector2Int(1, 3), priority = 1, chance = .8f, lines = new[] {
            "Finally, some movement!", "Oh, hello there!", "I was about to eat the menu." } },

        new Group { name = "Food on the floor", on = DialogueEvent.FoodDroppedNearby, priority = 1, cooldown = 10, lines = new[] {
            "I hope that's not mine.", "Well, that's not good.", "Please tell me that's not my burger.", "Oops.", "That doesn't look very hygienic.", "Are they seriously going to serve that?",
            "Glad that's not my food.", "Someone's having a bad day.", "Five-second rule, huh?", "That burger had a rough landing.", "Please make me a fresh one.", "There goes someone's lunch.",
            "That's unfortunate.", "Nice catch... almost.", "I didn't see anything.", "Well, there goes the tip.", "Is this part of the service?", "That's one way to serve a burger.", "I suddenly lost my appetite." } },
        new Group { name = "Drink on the floor", on = DialogueEvent.DrinkDroppedNearby, priority = 1, cooldown = 10, lines = new[] {
            "Someone get a mop.", "Oops.", "Well, that's not good.", "Nice catch... almost.", "I hope that's not mine.", "Is this part of the service?", "The floor was thirsty too.", "That's unfortunate." } },

        new Group { name = "Good food arrives", on = DialogueEvent.OrderReceived, priority = 2, cooldown = 0, lines = new[] {
            "That looks delicious!", "Now that's a burger.", "Smells amazing.", "Thank you!", "Looks pretty good.", "Exactly what I wanted.", "This looks great.", "Time to eat!" } },
        new Group { name = "Good food arrives late", on = DialogueEvent.OrderReceived, mood = new Vector2Int(2, 3), priority = 2, cooldown = 0, lines = new[] { "Finally!", "Worth the wait.", "It does exist!" } },

        new Group { name = "Good meal", on = DialogueEvent.MealFinished, satisfaction = new Vector2(78, 100), priority = 2, cooldown = 0, lines = new[] {
            "That was really good.", "I'd come here again.", "Great burger!", "That hit the spot.", "Delicious!", "I'm full." } },
        new Group { name = "Good meal, quick service", on = DialogueEvent.MealFinished, mood = new Vector2Int(0, 1), satisfaction = new Vector2(78, 100), priority = 2, cooldown = 0, lines = new[] { "Pretty good service.", "That was quick, too!" } },
        new Group { name = "All right", on = DialogueEvent.MealFinished, satisfaction = new Vector2(50, 78), priority = 2, cooldown = 0, lines = new[] { "Not bad at all.", "I'm full.", "It was fine." } },
        new Group { name = "Slow service", on = DialogueEvent.MealFinished, mood = new Vector2Int(2, 3), satisfaction = new Vector2(0, 78), priority = 2, cooldown = 0, lines = new[] { "Bring a book next time.", "Good thing I had nothing else planned." } },

        new Group { name = "Leaving happy", on = DialogueEvent.CustomerLeaving, satisfaction = new Vector2(75, 100), chance = .5f, lines = new[] { "See you next time!", "Bye, everyone!", "Back to the beach." } },
        new Group { name = "Leaving unhappy", on = DialogueEvent.CustomerLeaving, satisfaction = new Vector2(0, 45), chance = .6f, lines = new[] { "I'll cook at home tomorrow.", "My review will be... detailed." } },

        // ---- a welcome, and good service
        new Group { name = "Greeted", on = DialogueEvent.Greeted, priority = 2, cooldown = 0, lines = new[] {
            "Hello!", "Hi there!", "Good afternoon!", "Hey!", "Thank you!", "Nice to be here.", "Lovely place!", "Hello, how are you?", "Thanks for the welcome!", "Glad to be here." } },
        new Group { name = "Quick service", on = DialogueEvent.QuickService, priority = 2, cooldown = 60, feelings = Feelings.Neutral | Feelings.Happy, lines = new[] {
            "Great service!", "That was quick!", "Now that's good service." } },

        // ---- happy
        new Group { name = "Happy, waiting to order", on = DialogueEvent.WaitingToOrder, mood = new Vector2Int(0, 0), feelings = Feelings.Happy, chance = .5f, lines = new[] {
            "This place is pretty nice.", "Lovely restaurant.", "Everything looks great." } },
        new Group { name = "Happy, waiting for food", on = DialogueEvent.WaitingForFood, mood = new Vector2Int(0, 0), feelings = Feelings.Happy, chance = .5f, lines = new[] {
            "This place is pretty nice.", "I'm enjoying this.", "Lovely restaurant.", "Everything looks great." } },
        new Group { name = "Happy, after the meal", on = DialogueEvent.MealFinished, feelings = Feelings.Happy, priority = 2, cooldown = 0, lines = new[] { "I'd definitely come back.", "Now that's good service.", "Lovely restaurant." } },

        // ---- neither nor
        new Group { name = "Neutral, waiting to order", on = DialogueEvent.WaitingToOrder, mood = new Vector2Int(0, 0), feelings = Feelings.Neutral, chance = .35f, lines = new[] { "It's alright.", "Pretty average so far." } },
        new Group { name = "Neutral, waiting for food", on = DialogueEvent.WaitingForFood, mood = new Vector2Int(0, 1), feelings = Feelings.Neutral, chance = .4f, lines = new[] {
            "Let's see how the food is.", "Hopefully it's good.", "Pretty average so far.", "It's alright." } },
        new Group { name = "Neutral, after the meal", on = DialogueEvent.MealFinished, feelings = Feelings.Neutral, priority = 2, cooldown = 0, lines = new[] { "Not bad.", "I guess it's fine.", "Nothing special.", "Could be better." } },

        // ---- angry, and about what
        new Group { name = "Angry, nobody takes the order", on = DialogueEvent.WaitingToOrder, feelings = Feelings.Angry, because = Grievance.Waiting, lines = new[] {
            "Is anyone even working here?", "What kind of service is this?", "I've been waiting forever.", "I should've gone somewhere else." } },
        new Group { name = "Angry, no food", on = DialogueEvent.WaitingForFood, feelings = Feelings.Angry, because = Grievance.Waiting, lines = new[] {
            "Where the hell is my food?", "This is ridiculous.", "I've been waiting forever.", "Absolutely unbelievable.", "I should've gone somewhere else." } },
        new Group { name = "Angry, no drinks", on = DialogueEvent.WaitingForDrinks, feelings = Feelings.Angry, because = Grievance.Waiting, lines = new[] { "This is ridiculous.", "What kind of service is this?", "I've been waiting forever." } },
        new Group { name = "Turns angry from waiting", on = DialogueEvent.TurnedAngry, because = Grievance.Waiting, priority = 1, cooldown = 0, lines = new[] { "This is ridiculous.", "What kind of service is this?", "Absolutely unbelievable." } },
        new Group { name = "Turns angry from a mess", on = DialogueEvent.TurnedAngry, because = Grievance.Mess, priority = 1, cooldown = 0, lines = new[] { "This place is a mess.", "Do they ever clean up in here?" } },
        new Group { name = "Angry, after the meal, waited", on = DialogueEvent.MealFinished, feelings = Feelings.Angry, because = Grievance.Waiting, priority = 2, cooldown = 0, lines = new[] { "Worst service I've had in a while.", "I should've gone somewhere else." } },
        new Group { name = "Walking out", on = DialogueEvent.WalkedOut, priority = 2, cooldown = 0, lines = new[] {
            "For this, you get a bad review!", "One star. And that's generous.", "That's it, I'm leaving!", "Enjoy your one-star review.", "Everyone will hear about this!", "I want to speak to the manager. Never mind, I'm leaving." } },
        new Group { name = "Walking out, waited", on = DialogueEvent.WalkedOut, because = Grievance.Waiting, priority = 2, cooldown = 0, lines = new[] {
            "Forget it, I'll eat somewhere else!", "Waited forever, got nothing. One star!", "I'm writing a review. I had plenty of time to think about it." } },
        new Group { name = "Walking out, food", on = DialogueEvent.WalkedOut, because = Grievance.Food, priority = 2, cooldown = 0, lines = new[] { "The seagulls can have that burger. One star!", "My review will start with that burger." } },
        new Group { name = "Leaving angry", on = DialogueEvent.CustomerLeaving, feelings = Feelings.Angry, priority = 1, lines = new[] { "I don't think I'll be coming back." } },
        new Group { name = "Leaving angry, waited", on = DialogueEvent.CustomerLeaving, feelings = Feelings.Angry, because = Grievance.Waiting, priority = 1, lines = new[] { "Worst service I've had in a while.", "I don't think I'll be coming back." } },
    };
}
