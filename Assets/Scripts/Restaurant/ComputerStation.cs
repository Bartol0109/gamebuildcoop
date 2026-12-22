using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// The desk in the store room: sit down and look through the places on offer. The page is drawn on the screen itself.
public class ComputerStation : Station
{
    [Header("The computer")]
    public PlaceOffer[] offers = new PlaceOffer[0];
    public Canvas screen;
    [Tooltip("Shown while nobody sits here.")]
    public CanvasGroup idle;
    public Image picture;
    public Text title, description, facts, price, count, money;
    public Button previous, next, buy, close;
    [Tooltip("Small pictures along the bottom, one for each offer.")]
    public Button[] small = new Button[0];
    public RectTransform mark;
    [Tooltip("Supplies and places, and the two buttons to change between them.")]
    public GameObject[] pages = new GameObject[0];
    public Button[] tabs = new Button[0];
    public Color tabOpen = new Color(1, .95f, .84f), tabShut = new Color(.78f, .6f, .42f);

    [Header("At the desk")]
    public Transform chair, mouse;
    [Tooltip("How far the chair stands turned away while nobody uses it.")]
    public float turned = 32;

    public int Shown { get; private set; }
    public int Page { get; private set; }

    RectTransform sheet;
    Vector3 mouseHome;
    Quaternion chairHome;
    Vector2 pictureHome;
    float sitting, slide, side = 1;

    void Awake()
    {
        mouseHome = mouse.localPosition;
        chairHome = chair.localRotation;
        sheet = picture.rectTransform;
        pictureHome = sheet.anchoredPosition;
        previous.onClick.AddListener(() => Turn(-1));
        next.onClick.AddListener(() => Turn(1));
        buy.onClick.AddListener(() => { GameUI.Say("Nothing is for sale yet"); GameAudio.Play(Sfx.No); });
        close.onClick.AddListener(Leave);
        for (int i = 0; i < small.Length; i++) { int n = i; small[i].onClick.AddListener(() => Open(n)); }
        for (int i = 0; i < tabs.Length; i++) { int n = i; tabs[i].onClick.AddListener(() => { Show(n); GameAudio.Play(Sfx.Click); }); }
    }

    void Show(int page)
    {
        Page = page;
        for (int i = 0; i < pages.Length; i++) { pages[i].SetActive(i == page); tabs[i].targetGraphic.color = i == page ? tabOpen : tabShut; }
    }

    void Start()
    {
        screen.worldCamera = Camera.main;
        Show(0);
        RestaurantEconomy.Instance.Changed += Moved;
        Moved(0, null);
        Open(0);
        Pose();
    }

    void OnDestroy() { if (RestaurantEconomy.Instance) RestaurantEconomy.Instance.Changed -= Moved; }

    void Moved(float by, OrderRecord from) => money.text = RestaurantEconomy.Text(RestaurantEconomy.Instance.Balance);

    void Turn(int by) => Open((Shown + by + offers.Length) % offers.Length, by);

    void Open(int n, int from = 0)
    {
        side = from != 0 ? from : n < Shown ? -1 : 1;
        Shown = n;
        slide = 1;
        var o = offers[n];
        picture.sprite = o.picture;
        title.text = o.displayName;
        description.text = o.description;
        facts.text = $"Room for {o.tables} tables";
        price.text = o.price > 0 ? RestaurantEconomy.Text(o.price) : "Price to be announced";
        count.text = $"{n + 1} / {offers.Length}";
        mark.SetParent(small[n].transform, false);
        mark.SetAsFirstSibling();
    }

    public override bool ClearView => true;

    protected override void Entered() => GameAudio.Play(Sfx.Boot, transform.position);

    protected override void Update()
    {
        base.Update();
        float dt = Time.deltaTime;
        if (dt == 0) return;
        bool here = Active == this;
        sitting = Mathf.MoveTowards(sitting, here ? 1 : 0, dt / .7f);
        slide = Mathf.MoveTowards(slide, 0, dt / .32f);
        Pose();
        Vector3 to = mouseHome;
        if (here && Player.Camera.IsFocused)
        {
            Vector2 p = Player.Input.PointerPosition;       // the one on the desk goes where the cursor goes
            to += mouse.parent.InverseTransformVector(transform.right * (.5f - Mathf.Clamp01(p.x / Screen.width)) + transform.forward * (.5f - Mathf.Clamp01(p.y / Screen.height))) * .11f;
        }
        mouse.localPosition = Vector3.Lerp(mouse.localPosition, to, 1 - Mathf.Exp(-20 * dt));
    }

    void Pose()
    {
        float k = sitting * sitting * (3 - 2 * sitting);
        chair.localRotation = chairHome * Quaternion.Euler(0, turned * (1 - k), 0);
        idle.alpha = 1 - Mathf.Clamp01(sitting * 2.2f - 1.2f);
        idle.blocksRaycasts = idle.alpha > .05f;
        float s = slide * slide;
        sheet.anchoredPosition = pictureHome + Vector2.right * (side * s * 46);
        picture.color = new Color(1, 1, 1, 1 - s);
    }

    public override void Clear() => Leave();

    // nothing is picked up or put down here
    protected override bool Accepts(Carryable item) => false;
    protected override bool HasRoom(Carryable item) => false;
    protected override void PutAway(Carryable item) { }
    protected override void Offers(List<Offer> list) { }
    protected override void PickUp(Offer offer) { }
    protected override bool Snap(Vector3 point, out Vector3 spot) { spot = point; return false; }
    protected override void Released(Transform thing, Carryable item, bool snapped, Vector3 spot) { }
}
