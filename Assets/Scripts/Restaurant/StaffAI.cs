using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;

/// What every AI employee can do: walk to an exact spot, reach, lift, carry and put down, and say something.
/// What to do next is up to each job. The body is the same as a guest's.
[RequireComponent(typeof(Guest))]
public abstract class StaffAI : MonoBehaviour
{
    [Header("Tempo, in seconds from - to")]
    public float walkSpeed = .88f;
    [Tooltip("Moving one thing from here to there.")]
    public Vector2 handTime = new Vector2(.5f, .75f);
    [Tooltip("A breath between two things.")]
    public Vector2 pause = new Vector2(.25f, .6f);

    [Header("Getting stuck")]
    public float patience = 9;
    public int tries = 4;

    [Header("Places")]
    public Transform idleSpot;
    [Tooltip("From the head bone to just over the hair; what they say appears there.")]
    public float above = .8f;

    public Guest Body { get; private set; }
    /// What is being carried right now.
    public Carryable Holding => carried ? carried : null;
    public abstract PlayerRole Role { get; }
    /// What it is doing, for the developer tools.
    public abstract string Doing { get; }
    public virtual bool OnDuty => StaffManager.Instance && StaffManager.Instance.AiMayWork(Role);

    protected Carryable carried;
    protected bool there, hurry;
    /// The way is blocked, trying another one.
    protected bool Recovering { get; private set; }
    protected GuestRoom Room { get; private set; }
    string lastWords;

    protected virtual void Awake()
    {
        Body = GetComponent<Guest>();
        Room = FindAnyObjectByType<GuestRoom>();
        Body.Join(Room);
        Body.Nimble = true;
        if (Role != PlayerRole.DefaultPlayer) Body.CarryAbove = 1.14f;
        Body.walkSpeed = walkSpeed;
    }

    /// How much faster than usual everything is done right now.
    protected virtual float Own => 1;
    /// Everybody hurries on a day with waves.
    protected float Tempo => Own * RestaurantManager.Hurry;

    protected virtual void Start() => Restart();

    /// Puts everything down, forgets everything and starts again at the idle spot.
    public void Restart()
    {
        gameObject.SetActive(true);
        StopAllCoroutines();
        Room.GoRound(this, false);
        Recovering = false;
        PutEverythingBack();
        Body.StopWalking();
        Body.Appear(idleSpot.position, idleSpot.position + idleSpot.forward);
        Body.Lean(0);
        Body.LetGo();
        Fresh();
        StartCoroutine(Live());
    }

    /// A player has this job now: everything is put down, and the place is free.
    public void GoHome()
    {
        StopAllCoroutines();
        PutEverythingBack();
        Straighten();
        Body.StopWalking();
        gameObject.SetActive(false);
    }

    /// Don't wait for the next look at the orders.
    public void CheckOrdersNow() => hurry = true;

    protected abstract void Fresh();
    protected abstract IEnumerator Live();
    /// Nothing may disappear or stay reserved, whatever the reason for stopping.
    protected abstract void PutEverythingBack();

    protected virtual void OnDisable()
    {
        if (Room) Room.GoRound(this, false);
        if (OrderManager.Instance) PutEverythingBack();
    }

    // ------------------------------------------------------------------ moving about
    protected bool gaveUp;

    /// In front of a station, 'along' metres to the right of its middle. Always on the floor, however high the station stands.
    protected Vector3 Before(Transform station, float along = 0, float back = -.63f)
    {
        Vector3 p = station.position + station.right * along + station.forward * back;
        p.y = idleSpot.position.y;
        return p;
    }

    protected WaitForSeconds For(Vector2 range) => new WaitForSeconds(Random.Range(range.x, range.y) / Tempo);

    /// Sets 'there'. When the player blocks the way it looks for another one, then steps back and tries again,
    /// and gives up after a few times, so nothing hangs.
    /// As soon as 'vain' says that there is nothing left to do there, it stops on the spot and sets 'gaveUp'.
    protected IEnumerator Go(Vector3 spot, float face, System.Func<bool> vain = null)
    {
        there = gaveUp = false;
        for (int i = 0; i < tries; i++)
        {
            float most = patience + Vector3.Distance(transform.position, spot) / walkSpeed;
            Body.WorkAt(spot, face);
            for (float t = 0; Body.Busy && t < most && !(Body.Stuck && t > 1.5f); t += Time.deltaTime)
            {
                if (vain != null && vain()) { gaveUp = true; break; }
                Body.Pace = Tempo;
                Hold();
                yield return null;
            }
            if (gaveUp) { Body.StopWalking(); yield return null; break; }
            if (Body.Arrived && !Body.Busy) { there = true; break; }
            Recovering = true;
            Room.GoRound(this, true);
            if (i == 0)
            {
                Body.StopWalking();
                for (float t = 0; t < .25f; t += Time.deltaTime) { Hold(); yield return null; }       // until the floor has changed
                continue;
            }
            Vector2 side = Random.insideUnitCircle * .7f;
            Body.Go(Vector3.Lerp(transform.position, idleSpot.position, .35f) + new Vector3(side.x, 0, side.y));
            for (float t = 0; Body.Busy && t < 1.6f; t += Time.deltaTime) { Hold(); yield return null; }
            Body.StopWalking();
        }
        Room.GoRound(this, false);
        Recovering = false;
    }

    /// What is carried stays in front of the chest.
    protected void Hold()
    {
        if (!carried) return;
        float k = 1 - Mathf.Exp(-12 * Time.deltaTime);
        carried.transform.SetPositionAndRotation(Vector3.Lerp(carried.transform.position, HoldAt(carried), k), Quaternion.Slerp(carried.transform.rotation, Quaternion.Euler(0, carried.transform.eulerAngles.y, 0), k));
    }

    float LeanTo(Vector3 p)
    {
        Vector3 d = p - transform.position;
        d.y = 0;
        return Mathf.Lerp(2, 20, Mathf.InverseLerp(.4f, .95f, d.magnitude));
    }

    protected IEnumerator Reach(Vector3 p)
    {
        Body.LookAt(p, 1.2f);
        Body.Lean(LeanTo(p));
        Body.ReachOut(p + Vector3.up * .05f);
        yield return For(handTime);
    }

    /// Without arms, things glide from place to place.
    protected virtual bool Arms => true;

    /// Bottles are carried a little lower, so that they are not in front of the face.
    static bool Tall(Carryable item) => item.Girth < .06f || item.onPalm;
    Vector3 HoldAt(Carryable item) => Body.HoldPoint - Vector3.up * (Tall(item) ? .08f : 0);

    /// Up from where it lies, to the chest.
    protected IEnumerator Lift(Carryable item)
    {
        carried = item;
        if (!Arms) { GameAudio.Play(Sfx.Pick, item.transform.position); yield break; }
        if (item.handle && !item.TryGetComponent(out Cup _)) Body.Grasp(item.handle, .01f, 0, false); else Body.Grasp(item.transform, item.Girth, item.plate || item.onPalm ? .012f : item.height / 2, false);
        GameAudio.Play(Sfx.Pick, item.transform.position);
        Body.Lean(0);
        if (Tall(item)) yield return new WaitForSeconds(.45f / Tempo);      // the hand closes around it first
        yield return Move(item.transform, HoldAt(item), .06f);
    }

    protected IEnumerator Move(Transform t, Vector3 to, float arc)
    {
        Vector3 from = t.position;
        Body.LookAt(to, 1);
        Body.Lean(LeanTo(to));
        float seconds = Random.Range(handTime.x, handTime.y) / Tempo;
        for (float k = 0; k < 1; k += Time.deltaTime / seconds)
        {
            if (!t) yield break;
            t.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, k)) + Vector3.up * (arc * Mathf.Sin(k * Mathf.PI));
            yield return null;
        }
        if (t) t.position = to;
    }

    /// The hand is empty again and the back straight.
    protected void Straighten()
    {
        Body.Lean(0);
        Body.LetGo();
    }

    /// One of these lines, never the same twice in a row; to the player, if nobody else is meant.
    protected void Say(string[] lines, Vector3? to = null)
    {
        if (lines.Length == 0 || !GameUI.Instance) return;
        string words = lines[Random.Range(0, lines.Length)];
        for (int i = 0; i < 8 && words == lastWords; i++) words = lines[Random.Range(0, lines.Length)];
        lastWords = words;
        GameUI.Instance.comments.Say(Body.head, above, words);
        Body.Talk(to ?? Room.PlayerEye, 1.5f);
    }
}
