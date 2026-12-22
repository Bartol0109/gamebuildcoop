using UnityEngine;

/// Stands behind the counter, greets whoever comes in, and says thank you.
[RequireComponent(typeof(Guest))]
public class Shopkeeper : MonoBehaviour
{
    public float sees = 5.2f;
    [Tooltip("From the head bone to just over the hair.")]
    public float above = .8f;
    public string[] hellos = { "Welcome to Beach Market!", "Hello! Baskets are by the door.", "Fresh tomatoes today!", "Good to see you, chef!" };
    public string[] thanks = { "Thank you! Mind your back!", "Bon appetit to your guests!", "See you soon!", "That box is heavier than it looks!" };

    Guest body;
    WaiterMotor player;
    bool met;
    float next, working;

    void Start()
    {
        body = GetComponent<Guest>();
        body.Appear(transform.position, transform.position + transform.forward);
        body.LetGo(true);
        player = FindAnyObjectByType<WaiterMotor>();
    }

    Vector3 Eyes => player.transform.position + Vector3.up * 1.5f;

    public void Work(Vector3 at, float seconds)
    {
        working = seconds;
        body.LookAt(at, seconds);
        body.ReachOut(at + Vector3.up * .25f);
    }

    public void Thank() => Say(thanks);

    void Say(string[] lines) => Tell(lines[Random.Range(0, lines.Length)]);

    public void Tell(string line)
    {
        GameUI.Instance.comments.Say(body.head, above, line);
        body.Talk(Eyes, 1.6f);
    }

    void Update()
    {
        if (working > 0 && (working -= Time.deltaTime) <= 0) body.LetGo(true);
        if (!player) return;
        float away = Vector3.Distance(player.transform.position, transform.position);
        if (!met && away < sees) { met = true; Say(hellos); body.Nod(); }
        if (met && away > sees * 2.2f) met = false;
        if ((next -= Time.deltaTime) > 0) return;
        next = Random.Range(2.5f, 5);
        if (away < sees) body.LookAt(Eyes, 2); else body.LookAround(2);
    }
}