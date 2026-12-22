using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// The first screen: play, settings, quit. Play leads along the beach to the three jobs; picking one starts the game.
public class MainMenu : MonoBehaviour
{
    [Serializable]
    public class Job
    {
        public PlayerRole role;
        public Button button;
        [Tooltip("Who stands above the button.")]
        public Guest person;
        public Transform spot;
    }

    public UIPanel main, settings, roles;
    public Button play, openSettings, quit, settingsBack, rolesBack;
    public CanvasGroup curtain;
    public Transform view;
    [Tooltip("Where the camera goes to choose a job.")]
    public Transform rolesView;
    public float travel = 1.1f;
    public Job[] jobs;

    Vector3 home;
    Vector2 lean;
    Quaternion look;
    Job over;
    bool leaving, straight;
    float clock, way, leaveIn, sure;
    /// Only there when there is a game to go on with.
    Button newGame;
    SavePage saves;
    CoopPage together;

    void Awake()
    {
        PlayControl.Hold(this);
        GameUI.Prepare(FindAnyObjectByType<InputSystemUIInputModule>());
        home = view.position;
        look = view.rotation;
        OfferSaved(SaveGame.Peek());
        OfferCafe();
        OfferLoading();
        OfferCoop();
        play.onClick.AddListener(() =>
        {
            if (SaveGame.Peek() != null) GoOn(0);
            else { SaveGame.StartNew(false); Turn(roles); }
        });
        openSettings.onClick.AddListener(() => Turn(settings));
        settingsBack.onClick.AddListener(() => Turn(main));
        rolesBack.onClick.AddListener(() => { if (Coop.IsGuest) Coop.Leave(null); Turn(main); });
        quit.onClick.AddListener(SceneLoader.Quit);
        foreach (var j in jobs) { var job = j; j.button.onClick.AddListener(() => Choose(job)); }
        curtain.alpha = 1;
        Turn(Coop.Notice != null ? together.Panel : main);
    }

    void Start()
    {
        foreach (var j in jobs) j.person.Appear(j.spot.position, j.spot.position + j.spot.forward);
        // the sand here is only a picture: the ball would sink into it
        foreach (var b in FindObjectsByType<BeachBall>(FindObjectsSortMode.None))
        {
            b.enabled = false;
            if (b.TryGetComponent<Rigidbody>(out var body)) body.isKinematic = true;
        }
    }

    void OnDestroy() => PlayControl.Release(this);

    static Text Label(Button b) => b.GetComponentInChildren<Text>(true);

    /// Straight into a saved game, with the job the player has there.
    void GoOn(int slot)
    {
        if (leaving) return;
        SaveGame.Open(slot);
        leaving = straight = true;
        leaveIn = 0;
    }

    void OfferLoading()
    {
        if (!SaveGame.Any()) return;
        var load = Instantiate(openSettings, openSettings.transform.parent);
        load.name = "Load Game";
        Label(load).text = "Load Game";
        load.onClick.AddListener(() =>
        {
            if (!saves) saves = SavePage.Create(settings, false, () => Turn(main), (slot, _) => GoOn(slot));
            saves.Open(false);
            Turn(saves.Panel);
        });
    }

    /// Playing with friends. A host starts his game with the usual buttons; a guest picks a job and goes along.
    void OfferCoop()
    {
        var b = Instantiate(openSettings, openSettings.transform.parent);
        b.name = "Co-op";
        Label(b).text = "Co-op";
        together = CoopPage.Create(settings, () => Turn(main), () => { }, GoAlong);
        b.onClick.AddListener(() => { together.Open(); Turn(together.Panel); });
    }

    /// A friend who has played here before goes on with his job; a new one picks his.
    void GoAlong()
    {
        if (Coop.Instance.Before == null) { Turn(roles); return; }
        leaving = straight = true;
        leaveIn = 0;
    }

    /// Play becomes Continue, and New Game comes in below it.
    void OfferSaved(SaveGame.Data saved)
    {
        if (saved == null) return;
        RectTransform first = (RectTransform)play.transform, second = (RectTransform)openSettings.transform, third = (RectTransform)quit.transform;
        newGame = Instantiate(openSettings, openSettings.transform.parent);
        newGame.name = "New Game";
        Label(newGame).text = "New Game";
        newGame.onClick.AddListener(StartOver);
        Vector2 step = second.anchoredPosition - first.anchoredPosition;
        second.anchoredPosition += step;
        third.anchoredPosition += step;
        Label(play).lineSpacing = Label(newGame).lineSpacing = .72f;      // for two lines on one button
        Label(play).text = $"Continue\n<size=23>Day {saved.day}  -  {RestaurantEconomy.Text(saved.Money)}</size>";
    }

    /// One more button under the others: the beach café, a place of its own.
    void OfferCafe()
    {
        RectTransform above = (RectTransform)quit.transform, before = (RectTransform)openSettings.transform;
        var cafe = Instantiate(openSettings, openSettings.transform.parent);
        cafe.name = "Beach Cafe";
        Label(cafe).text = "Beach Café";
        ((RectTransform)cafe.transform).anchoredPosition = above.anchoredPosition + (above.anchoredPosition - before.anchoredPosition) / (newGame ? 2 : 1);
        cafe.onClick.AddListener(() =>
        {
            if (leaving) return;
            leaving = true;
            PlayerRoles.Chosen = PlayerRole.DefaultPlayer;
            enabled = false;
            SceneLoader.Load(SceneLoader.BeachCafe);
        });
    }

    /// Asks once more on the button itself: a new game takes the place of the autosave. The slots stay.
    void StartOver()
    {
        if (sure <= 0)
        {
            sure = 5;
            Label(newGame).text = "<size=34>Start a new game?</size>\n<size=23>Replaces the autosave. Click again</size>";
            return;
        }
        sure = 0;
        Label(newGame).text = "New Game";
        SaveGame.StartNew(true);
        Turn(roles);
    }

    void Turn(UIPanel page)
    {
        if (leaving) return;
        foreach (var p in new[] { main, settings, roles }) p.Show(p == page);
        if (saves) saves.Panel.Show(saves.Panel == page);
        if (together) together.Panel.Show(together.Panel == page);
    }

    void Choose(Job job)
    {
        if (leaving) return;
        PlayerRoles.Chosen = job.role;
        leaving = true;
        leaveIn = .75f;
        foreach (var j in jobs)
        {
            j.person.LookAt(j == job ? view.position : job.person.EyePosition, 3);
            if (j != job) { j.person.Nod(); continue; }
            j.person.Feel(Feeling.Happy);
            j.person.Laugh(1.1f);
        }
    }

    /// Whoever the cursor is on waves; the others look over.
    void Greet()
    {
        Job now = null;
        if (roles.IsOpen && way > .75f && Mouse.current != null)
            foreach (var j in jobs) if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)j.button.transform, Mouse.current.position.ReadValue())) now = j;
        if (now == over) return;
        over = now;
        foreach (var j in jobs)
        {
            j.person.Feel(j == now ? Feeling.Happy : Feeling.Neutral);
            if (now != null) j.person.LookAt(j == now ? view.position : now.person.EyePosition, j == now ? 4 : 1.5f);
            if (j == now) j.person.Hello(view.position);
        }
    }

    void Update()
    {
        clock += Time.deltaTime;
        if (sure > 0 && (sure -= Time.deltaTime) <= 0) Label(newGame).text = "New Game";
        way = Mathf.MoveTowards(way, roles.IsOpen || leaving && !straight ? 1 : 0, Time.deltaTime / travel);
        float k = Mathf.SmoothStep(0, 1, way);
        // the view follows the cursor a little
        Vector2 to = Mouse.current != null ? Mouse.current.position.ReadValue() / new Vector2(Screen.width, Screen.height) * 2 - Vector2.one : Vector2.zero;
        lean = Vector2.Lerp(lean, Vector2.ClampMagnitude(to, 1.4f) * Mathf.Lerp(1.8f, .7f, k), 1 - Mathf.Exp(-3.5f * Time.deltaTime));
        view.position = Vector3.Lerp(home, rolesView.position, k);
        view.rotation = Quaternion.Slerp(look, rolesView.rotation, k) * Quaternion.Euler(Mathf.Sin(clock * .23f) * .5f - lean.y * .6f, Mathf.Sin(clock * .17f) * Mathf.Lerp(1.6f, .35f, k) + lean.x, 0);
        if (!leaving)
        {
            Greet();
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !main.IsOpen) { if (Coop.IsGuest) Coop.Leave(null); Turn(main); }
        }
        bool close = leaving && (leaveIn -= Time.unscaledDeltaTime) <= 0;
        curtain.alpha = Mathf.MoveTowards(curtain.alpha, close ? 1 : 0, Time.unscaledDeltaTime / .45f);
        curtain.blocksRaycasts = leaving;
        if (!close || curtain.alpha < 1) return;
        enabled = false;
        SceneLoader.Load(SceneLoader.Restaurant);
    }
}
