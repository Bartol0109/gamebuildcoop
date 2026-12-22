using UnityEngine;

/// In the game of a friend: something of the host's that is used with the key and not only taken with a click. A box or a keg is picked up here;
/// what the robot does is up to the host.
public class CoopStand : Interactable
{
    Carryable item;
    string words;

    public void Be(Carryable what, string says)
    {
        (item, words, focusRadius) = (what, says, .24f);
    }

    public void BeRobot()
    {
        if (focus) return;
        focus = new GameObject("Focus").transform;
        focus.SetParent(transform, false);
        focus.localPosition = new Vector3(0, 1.3f, 0);
        (focusRadius, reach) = (.4f, 2.6f);
    }

    public override Vector3 Focus => item ? transform.position + transform.up * (item.height / 2) : base.Focus;
    public override string Prompt(PlayerInteractor p) => !item || !item.IsFree ? null : p.CanTake(item) ? words : "Needs both hands, put everything else down first";
    public override bool Usable(PlayerInteractor p) => item && item.IsFree && p.CanTake(item);
    public override void Interact(PlayerInteractor p) { if (Usable(p) && p.Give(item)) GameAudio.Play(Sfx.Box, transform.position); }
}
