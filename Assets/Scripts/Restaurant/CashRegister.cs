using UnityEngine;
using UnityEngine.UI;

/// Stands on the bar. One click and it opens and shows how much money there is; that is all it does.
public class CashRegister : Interactable
{
    public Transform drawer;
    [Tooltip("How far the drawer comes out, towards the bartender.")]
    public float opens = .17f;
    public float stays = 4;
    [Tooltip("One for each side of the bar.")]
    public Text[] displays = new Text[0];

    [Tooltip("The till of the shop: opens when somebody pays there, and doesn't know how much money the restaurant has.")]
    public bool shop;

    public bool Open => left > 0;

    Vector3 home;
    float left, out_, speed;

    void Awake()
    {
        home = drawer.localPosition;
        Show("");
    }

    void Start() => RestaurantEconomy.Instance.Changed += Moved;
    void OnDestroy() { if (RestaurantEconomy.Instance) RestaurantEconomy.Instance.Changed -= Moved; }

    void Moved(float by, OrderRecord from) { if (Open && !shop) Show(RestaurantEconomy.Text(RestaurantEconomy.Instance.Balance)); }

    void Show(string words) { foreach (var d in displays) d.text = words; }

    /// Opens and shows this.
    public void Ring(string words)
    {
        GameAudio.Play(Sfx.Cash, transform.position);
        left = stays;
        Show(words);
    }

    public override string Prompt(PlayerInteractor player) => shop ? null : "Check Money";
    public override bool ClickToo => true;
    public override bool ClearView => true;

    public override void Interact(PlayerInteractor player)
    {
        if (!Open) GameAudio.Play(Sfx.Cash, transform.position);
        left = stays;
        Show(RestaurantEconomy.Text(RestaurantEconomy.Instance.Balance));
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, .033f);
        if (dt == 0) return;
        if (left > 0 && (left -= dt) <= 0) { Show(""); GameAudio.Play(Sfx.Place, transform.position); }
        // a spring: it shoots out, rebounds a little, and slides back
        float to = Open ? 1 : 0;
        speed += ((to - out_) * 190 - speed * 17) * dt;
        out_ += speed * dt;
        if (out_ < 0) { out_ = 0; speed = 0; }
        drawer.localPosition = home + drawer.parent.InverseTransformVector(transform.forward * (opens * out_));
    }
}
