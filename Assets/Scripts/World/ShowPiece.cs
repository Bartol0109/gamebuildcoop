/// Something in a shop that can only be looked at for now.
public class ShowPiece : Interactable
{
    public string words = "Coming soon";

    public override string Prompt(PlayerInteractor player) => words;
    public override bool Usable(PlayerInteractor player) => false;
    public override void Interact(PlayerInteractor player) => GameAudio.Play(Sfx.No, Focus);
}
