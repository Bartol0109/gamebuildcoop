using System.Collections.Generic;
using UnityEngine;

/// Finds what the player is looking at and uses it. When there is something to use, the key belongs
/// to that; otherwise it is left to the tray.
[RequireComponent(typeof(WaiterInput), typeof(WaiterGrab), typeof(WaiterTrayControl)), DefaultExecutionOrder(-45)]
public class PlayerInteractor : MonoBehaviour
{
    public Transform view;
    public ServingTray tray;
    public Material glow;
    [Tooltip("How far beside a thing one may look, in degrees.")]
    public float forgiveness = 3;

    public Interactable Target { get; private set; }
    public string Prompt { get; private set; } = "";
    public bool Usable { get; private set; }
    public WaiterCamera Camera { get; private set; }
    public WaiterInput Input { get; private set; }
    public WaiterGrab Grab { get; private set; }
    public PlayerRoles Roles { get; private set; }
    public Vector3 Eye => view.position;

    /// At the host of a co-op game: this is not the player here but the hands of a friend.
    public RemoteHands Remote { get; private set; }
    public bool IsRemote => Remote != null;
    public void Become(RemoteHands who, Transform eyes, PlayerRoles roles) => (Remote, view, Roles) = (who, eyes, roles);

    WaiterTrayControl trayControl;
    float strength;
    Interactable lit;

    void Awake()
    {
        Input = GetComponent<WaiterInput>();
        Grab = GetComponent<WaiterGrab>();
        Roles = GetComponent<PlayerRoles>();
        trayControl = GetComponent<WaiterTrayControl>();
        Camera = view.GetComponent<WaiterCamera>();
    }

    // ------------------------------------------------------------------ what the player carries
    /// Able to take one more thing: without the tray there are two hands for that.
    public bool HandFree => IsRemote ? Remote.HandFree : Grab.HasFreeHand;
    public Carryable InHand => IsRemote ? Remote.InHand : Grab.Current == WaiterGrab.State.Holding ? Grab.Held : null;

    /// Could take this as well; something bulky needs both hands.
    public bool CanTake(Carryable item) => IsRemote ? Remote.CanTake(item) : Grab.CanTake(item);
    /// Something carried with both hands.
    public Carryable Both => IsRemote ? Remote.Both : Grab.Both;

    /// For him alone, wherever he plays; also when it is said a while after he did something.
    public void Hear(string words)
    {
        var before = Coop.Speaker;
        Coop.Speaker = IsRemote ? Remote.Mate : null;
        try { GameUI.Say(words); } finally { Coop.Speaker = before; }
    }

    /// What is in the working hand, then what is in the other one.
    public IEnumerable<Carryable> Hands
    {
        get
        {
            if (IsRemote) { foreach (var item in Remote.Hands.ToArray()) if (item) yield return item; yield break; }
            foreach (var item in new List<Carryable>(Grab.All)) if (item != Grab.Held || InHand) yield return item;
        }
    }

    /// The first thing of that kind in either hand, or null.
    public T Holds<T>() where T : Component
    {
        foreach (var item in Hands) if (item.TryGetComponent(out T found)) return found;
        return null;
    }

    /// The hands first, then the tray.
    public IEnumerable<Carryable> Carried()
    {
        foreach (var item in Hands) yield return item;
        if (IsRemote) { foreach (var i in Remote.Load.ToArray()) if (i) yield return i; yield break; }
        if (tray.IsCarried) foreach (var i in tray.Items) if (i && i.IsFree) yield return i;
    }

    public bool Give(Carryable item) => IsRemote ? Remote.Give(item) : Grab.Give(item);

    /// Takes it out of the hand or off the tray; the caller decides where it goes.
    public void Take(Carryable item)
    {
        if (IsRemote) { Remote.Take(item); return; }
        Grab.Surrender(item);
        item.SetOnTray(false);
    }

    // ------------------------------------------------------------------ looking and using
    /// Switched off while riding: nothing may stay offered on the screen.
    void OnDisable()
    {
        Target = lit = null;
        Prompt = "";
        Usable = false;
    }

    void Update()
    {
        Find();
        if (Target && Usable)
        {
            // with something in the hand a click also puts down, so only straight at it counts
            bool click = Input.GrabPressed && (Target.ClickToo && HandFree && !Grab.Hovered && (!InHand || Target.Miss(view.position, view.forward) < 0) || AnyTaken());
            if (Input.TrayPressed || click)
            {
                Input.TrayPressed = false;
                if (click) Input.GrabPressed = false;
                if (!CoopCast.Use(Target)) Target.Interact(this);
            }
        }
        if (Target && lit != Target)
        {
            if (lit) lit.Glow(glow, 0);
            lit = Target;
            strength = 0;
        }
        strength = Mathf.MoveTowards(strength, Target && Usable ? 1 : 0, Time.deltaTime * 6);
        if (!lit) return;
        lit.Glow(glow, strength * (.8f + .2f * Mathf.Sin(Time.time * 5)));
        if (!Target && strength == 0) lit = null;
    }

    bool AnyTaken()
    {
        if (CoopCast.Answer(Target, out var a)) return a.takes;
        foreach (var item in Hands) if (Target.Takes(item)) return true;
        return false;
    }

    void Find()
    {
        Interactable best = null;
        string text = "";
        if (PlayControl.Walking && !trayControl.Aiming && !trayControl.LookingAtTray && (HandFree || InHand))
        {
            float bestMiss = forgiveness;
            Vector3 eye = view.position, forward = view.forward;
            foreach (var i in Interactable.All)
            {
                Vector3 to = i.Focus - eye;
                if (to.magnitude > i.reach + i.focusRadius) continue;
                float off = i.Miss(eye, forward), miss = Mathf.Max(off, -4) + to.magnitude * .6f - (i == Target ? 1.2f : 0) - (off < 0 ? i.priority : 0);
                if (miss >= bestMiss) continue;
                if (Physics.Linecast(eye, i.Focus, out var hit, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(i.transform) && (hit.point - i.Focus).magnitude > i.focusRadius
                    && !(i is Station { User: Component busy } && busy && hit.transform.IsChildOf(busy.transform))) continue;     // whoever works there doesn't hide it
                string prompt = CoopCast.Answer(i, out var a) ? a.prompt : i.Prompt(this);
                if (prompt == null) continue;
                best = i;
                bestMiss = miss;
                text = prompt;
            }
        }
        Target = best;
        Prompt = text;
        Usable = best && (CoopCast.Answer(best, out var told) ? told.usable : best.Usable(this));
    }
}
