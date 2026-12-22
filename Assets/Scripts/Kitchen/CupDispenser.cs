using UnityEngine;

/// The pile of clean cups.
public class CupDispenser : Interactable
{
    public Carryable cup;

    public override bool ClickToo => true;
    public override bool ClearView => true;
    public override string Prompt(PlayerInteractor p) => p.HandFree ? "Take " + cup.displayName : null;

    public override void Interact(PlayerInteractor p)
    {
        if (p.HandFree) p.Give(Take());
    }

    /// A clean one, for whoever asks.
    public Carryable Take()
    {
        var c = Instantiate(cup, Focus, Quaternion.identity);
        c.name = cup.name;
        GameAudio.Play(Sfx.Cup, Focus);
        return c;
    }
}
