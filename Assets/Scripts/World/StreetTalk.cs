using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Lets the player say hello to somebody on the street or the beach. Everybody has a character that stays the same: most are kind, some
/// joke, and some would rather be left alone. Nobody forgets a beach ball in the face very soon.
/// IslandLife puts it on whoever goes out. '|' in a line is a pause: the rest is said a moment later.
public class StreetTalk : Interactable
{
    enum Character { Kind, Joker, Rude }

    const float Above = .8f;

    static readonly string[] kind =
    {
        "Hello there!|What a lovely day!", "Hi! Nice to see you!", "Good to see you, neighbour!", "Hey, my favourite waiter!", "Hello, hello!|How is the restaurant doing?",
        "Oh, hi! You just made my day.", "Hey! Love the bow tie!", "Hi! I was just thinking about burgers.", "Hello! Save me a table tonight, okay?", "Hey you!|Don't work too hard!",
        "Hi there! Isn't this island beautiful?", "Hello, sunshine!", "Hey! Best burgers on the island, I tell everyone.", "Good day to you!|Say hi to the chef for me!",
    };
    static readonly string[] joker =
    {
        "Hi! Is this where I order?|Just kidding. Two burgers, please.", "Hello! I'd stand up straighter, but it's my day off.", "Hey! Did you lose your restaurant?",
        "A waiter on the loose!|Somebody call the kitchen!", "Hi! I'm not lost, I'm exploring.", "Hello! The seagulls told me about you.", "Hey! I'd shake your hand, but mine is all sand.",
        "Hi! Do you deliver to deck chairs?", "Hello!|That's all. I practised that one.", "Hey! If anyone asks, I was at the gym.",
    };
    static readonly string[] rude =
    {
        "What do you want?", "Do I know you?", "Not now.", "Ugh. People.", "Keep walking, bow tie.", "Did I ask?", "Shouldn't you be carrying plates?", "I came here for the silence.|And then you showed up.",
        "Wow. A talking waiter.", "Save it for the tips.", "No, I don't want to see the menu.", "Hi. Bye.", "My day was going so well.", "Talk to the fish. They have to listen.",
        "Is that how you greet everyone?|No wonder it's empty.", "Move, you're blocking my sun.",
    };
    static readonly string[] again = { "We just did this.", "Hello. Again.", "You already said that.", "Are you stuck?", "Yes, yes. Hello.", "Still me. Still here." };
    static readonly string[] fedUp = { "Stop it. Seriously.", "One more hello and I scream!", "Leave me alone already!", "Go greet a palm tree!" };
    static readonly string[] rain = { "Hello! Lovely weather for ducks.", "Hi! Can't stop, I'm melting!", "Hey! You'll catch a cold out here!", "Hello! Is it dry in your restaurant?" };
    static readonly string[] night = { "Good evening!", "Hey! Beautiful stars tonight.", "Evening! Still working?", "Hi! Can't sleep either?" };
    static readonly string[] famous = { "You're from the burger place!|Everybody talks about it!", "Hey, it's the famous waiter!", "Hello! I heard your place is fantastic." };
    static readonly string[] infamous = { "Oh. You work at THAT restaurant.", "I read your reviews.|I laughed. Then I cried.", "Hi. No, I won't eat there again." };
    static readonly string[] grudge = { "Not you again, ball kid!", "Oh no. Where is the ball?", "Don't you \"hello\" me. My head still hurts!", "I remember you. And that ball.", "Say sorry first!" };
    static readonly string[] sleepy = { "Shh. I'm sunbathing.", "Mmh? Oh, hi.|Five more minutes.", "Hello from down here!", "Bring me a juice and we can talk.", "You're standing in my sun." };

    static readonly string[] hit =
    {
        "You little kid with that ball!", "Hey! Watch it with that ball!", "Ow! My face!", "Who threw that?!|YOU threw that!", "Are you five years old?!", "Do I look like a goal to you?!",
        "That's not funny!", "My hat! My beautiful head!", "Go play somewhere else, kid!", "Does your mother know you're out here?!", "I felt that in my teeth!", "Really? A beach ball? Really?!",
    };
    static readonly string[] hitAgain =
    {
        "AGAIN?! You little menace!", "That's it! That ball is mine now!", "Do that once more, I dare you!", "I'm telling your boss!", "I'll pop that thing!", "Are you doing this on purpose?!",
        "Twice! TWICE!", "I'm calling your mother!",
    };
    static readonly string[] hitAtTable =
    {
        "You little kid with that ball!", "I'm trying to EAT here!", "There's a ball in my lunch!", "What kind of restaurant is this?!", "I ordered a burger, not a ball!", "Is that on the menu too?!",
        "One star! For the ball!", "Put that ball away and bring my food!",
    };
    static readonly string[] hitAtWork =
    {
        "Hey! I'm working here!", "Are we playing or cooking?!", "Not in the restaurant, kid!", "I get paid too little for this.", "Throw that again and you do the dishes!", "Do I throw things at YOU?!",
    };
    static readonly string[] hitInShop =
    {
        "You break it, you buy it!", "Hey! This is a shop, not a stadium!", "You little kid with that ball!", "Out! The ball goes OUT!", "Balls stay outside, kid!", "I hope you're paying for that!",
    };
    static readonly string[] sporty = { "Ha! Good shot!|Now aim for the sea.", "Nice throw! I wasn't ready!", "Ooh, are we playing?" };

    static readonly List<string> recent = new List<string>();

    Guest body;
    CustomerController customer;
    Character character;
    int hellos, hits;
    float forgets, forgives = -1, ready;
    Coroutine saying;

    /// For tests.
    public string Report => $"{character} hellos {hellos} hits {hits}";

    public static StreetTalk On(CustomerController c)
    {
        if (c.TryGetComponent(out StreetTalk t)) return t;
        t = c.gameObject.AddComponent<StreetTalk>();
        t.customer = c;
        t.body = c.Body;
        t.focus = c.Body.head;
        t.focusRadius = .42f;
        t.reach = 3.4f;
        float r = Random.value;
        t.character = r < .45f ? Character.Kind : r < .65f ? Character.Joker : Character.Rude;
        return t;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        saying = null;
        if (body) body.Feel(Feeling.Neutral);
    }

    bool Out => customer && !customer.enabled && body && body.isActiveAndEnabled && (IslandLife.Instance && IslandLife.Instance.IsBorrowed(customer) || CoveLife.Has(customer));

    /// In somebody else's game the host answers.
    bool OutThere => customer && !customer.enabled && body && body.gameObject.activeInHierarchy;

    public override string Prompt(PlayerInteractor player) => (Coop.IsGuest ? OutThere : Out) && Time.time >= ready ? "Say Hello" : null;

    public override void Interact(PlayerInteractor player)
    {
        if (Coop.IsGuest) { ready = Time.time + 3.5f; Coop.Ask(Coop.Wish.Hello, customer); return; }
        SayHello(player.Eye);
    }

    public void SayHello(Vector3 eye)
    {
        if (!Out || Time.time < ready) return;
        ready = Time.time + 3.5f;
        if (Time.time > forgets) hellos = 0;
        forgets = Time.time + 40;
        hellos++;
        bool angry = Time.time < forgives, mean = angry || hellos > 3 || character == Character.Rude;
        string[] lines = angry ? grudge : hellos > 3 ? fedUp : hellos > 1 ? again : character == Character.Rude ? rude : character == Character.Joker ? joker : kind;
        if (hellos == 1 && !angry)
        {
            float score = RestaurantReputation.Instance ? RestaurantReputation.Instance.Score : 50;
            var day = DayCycle.Instance;
            if (body.IsReclined && Random.value < .6f) lines = sleepy;
            else if (mean) { if (score < 30 && Random.value < .4f) lines = infamous; }
            else if (Weather.Raining && Random.value < .6f) lines = rain;
            else if (day && day.Night && Random.value < .6f) lines = night;
            else if (score > 65 && Random.value < .35f) lines = famous;
        }
        React(eye, lines, mean ? Feeling.Angry : Feeling.Happy);
        if (mean) { if (Random.value < .6f) body.ShakeHead(); }
        else if (!body.IsLounging) body.Hello(eye);
        else body.Nod();
        if (character == Character.Joker && !mean) body.Laugh(1.3f);
        GameAudio.Play(mean ? Sfx.No : Sfx.Accept, body.head.position);
    }

    /// The beach ball.
    public void Struck(Vector3 from)
    {
        if (!Out) return;
        hits = Time.time < forgives ? hits + 1 : 1;
        ready = Time.time + 2.5f;
        if (hits == 1 && character == Character.Joker && Random.value < .5f)
        {
            React(from, sporty, Feeling.Happy);
            body.Laugh(1.5f);
            return;
        }
        forgives = Time.time + 90;
        React(from, hits > 1 ? hitAgain : hit, Feeling.Angry);
        body.ShakeHead();
        GameAudio.Play(Sfx.No, body.head.position);
    }

    /// Guests in the restaurant have their own temper; these are only the words.
    public static string AtTable(bool seated) => Pick(seated ? hitAtTable : hit);

    /// Somebody who works: cook, bartender, shopkeeper.
    public static void StruckAtWork(Guest who, Vector3 from)
    {
        if (!GameUI.Instance) return;
        GameUI.Instance.comments.Say(who.head, Above, Pick(who.GetComponent<StaffAI>() ? hitAtWork : hitInShop));
        who.Talk(from, 1.6f);
        GameAudio.Play(Sfx.No, who.head.position);
        who.StartCoroutine(Sulk(who));
    }
    static IEnumerator Sulk(Guest who)
    {
        who.Feel(Feeling.Angry);
        yield return new WaitForSeconds(4);
        who.Feel(Feeling.Neutral);
    }

    static string Pick(string[] lines)
    {
        string words = lines[Random.Range(0, lines.Length)];
        for (int i = 0; i < 12 && recent.Contains(words); i++) words = lines[Random.Range(0, lines.Length)];
        recent.Add(words);
        if (recent.Count > 12) recent.RemoveAt(0);
        return words;
    }

    void React(Vector3 to, string[] lines, Feeling feeling)
    {
        if (saying != null) StopCoroutine(saying);
        var parts = Pick(lines).Split('|');
        float stop = 2.2f + parts.Length * 1.9f;
        if (CoveLife.Has(customer)) CoveLife.Instance.Stop(customer, to, stop, feeling == Feeling.Angry);
        else IslandLife.Instance.Stop(customer, to, stop, feeling == Feeling.Angry);
        saying = StartCoroutine(Speaking(to, parts, feeling));
    }

    IEnumerator Speaking(Vector3 to, string[] parts, Feeling feeling)
    {
        body.Feel(feeling);
        foreach (var words in parts)
        {
            if (GameUI.Instance) GameUI.Instance.comments.Say(body.head, customer.bubble ? customer.bubble.above : Above, words);
            if (body.IsLounging) body.LookAt(to, 2.4f); else body.Talk(to, Mathf.Clamp(words.Length * .06f, .8f, 2));
            yield return new WaitForSeconds(2.1f);
        }
        yield return new WaitForSeconds(feeling == Feeling.Angry ? 3 : 1);
        // whoever has become a guest in the meantime has other feelings now
        body.Feel(customer.enabled ? customer.Feeling : Feeling.Neutral);
        saying = null;
    }
}
