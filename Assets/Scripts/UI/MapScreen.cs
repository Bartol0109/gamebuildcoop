using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// An old scroll with the map: a small one in the corner, and a big one on M. North is always up and the player in the middle.
/// He can go on walking and driving with the big one open; the mouse wheel shows more or less of it, up to both islands.
/// Holding M puts the small one away, and holding it again brings it back; the game remembers that.
/// One prefab (Resources/Map UI, made by Editor/MapBuilder together with the picture of the islands) that comes into the restaurant scene by itself.
public class MapScreen : MonoBehaviour
{
    const string Prefab = "Map UI", Remember = "map.away";

    public static MapScreen Instance { get; private set; }

    [Tooltip("The piece of the world on the picture, in metres: x and z of its corner, width and depth.")]
    public Rect world;
    [Header("In the corner")]
    public CanvasGroup corner;
    public RawImage small;
    public RectTransform smallSigns, smallArrow, smallBadge;
    [Tooltip("From its middle to where signs may still stand: not on the rolls or the torn edge.")]
    public Vector2 smallEdge;
    [Tooltip("How many metres it shows, on foot and on a vehicle.")]
    public float walking = 40, riding = 66;
    [Tooltip("Seconds M is held to put it away or bring it back.")]
    public float hold = .5f;
    [Header("The big one")]
    public UIPanel panel;
    public RawImage big;
    public RectTransform bigSigns, bigArrow, bigBadge;
    public Vector2 bigEdge;
    [Tooltip("Metres across: when it opens, and the least and the most.")]
    public float opens = 70, nearest = 40, widest = 290;
    [Tooltip("What is in the middle when all of it is shown: x and z.")]
    public Vector2 middle = new Vector2(-38, 44);
    [Header("Pictures of the places")]
    public Sprite restaurant, market, fishShop, boat, scooter, tech, beach, tackle, hotZone, cafe;

    class Mark
    {
        public Transform what;
        public RectTransform small, big;
        public bool moves, always;
    }

    readonly List<Mark> marks = new List<Mark>();
    WaiterMotor player;
    MotorBoat boatThere;
    RideableScooter scooterThere;
    float shows, look, wanted, wide, held = -1;      // below zero: M is not down, or has done its work
    RectTransform help;
    Vector2 helpAt;
    float room;

    public bool IsOpen { get; private set; }

    /// The small map is put away.
    public bool Away { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
        Install();
    }

    static void Loaded(Scene scene, LoadSceneMode mode) => Install();

    static void Install()
    {
        if (FindAnyObjectByType<MapScreen>() || !FindAnyObjectByType<WaiterMotor>() || !FindAnyObjectByType<GameUI>()) return;
        var prefab = Resources.Load<MapScreen>(Prefab);
        if (prefab) Instantiate(prefab).name = Prefab;
    }

    void Awake()
    {
        Instance = this;
        Away = PlayerPrefs.GetInt(Remember, 0) == 1;
        if (Away) corner.alpha = 0;
        shows = walking;
        wanted = wide = opens;
    }

    void Start()
    {
        player = FindAnyObjectByType<WaiterMotor>();
        var hud = FindAnyObjectByType<WaiterHud>();
        if (hud && hud.help)
        {
            help = (RectTransform)hud.help.transform;
            helpAt = help.anchoredPosition;
            room = Away ? 0 : 1;
        }

        smallBadge.gameObject.SetActive(false);
        bigBadge.gameObject.SetActive(false);
        var bar = FindAnyObjectByType<TrayMat>();
        if (bar) Add(bar.transform, restaurant, "Restaurant", true, always: true);
        var shop = GameObject.Find("Beach Market");
        if (shop) Add(shop.transform, market, "Beach Market", true);
        if (TechMarket.Instance) Add(TechMarket.Instance.transform, tech, "Tech Market", true);
        if (BeachClub.Instance) Add(BeachClub.Instance.seller.transform, beach, "Beach Rental", true);
        if (CafeIsland.Instance) Add(CafeIsland.Instance.coffeePlace.parent, cafe, "Cove Bar", true);
        if (!FishIsland.Instance) return;
        var fish = FishIsland.Instance.transform.Find("Islet/Fish Shop");
        if (fish) Add(fish, fishShop, "Fish Shop", true);
        if (FishingGear.Instance) Add(FishingGear.Instance.transform, tackle, "Bait & Tackle", true);
        if (HotZones.Instance) foreach (var z in HotZones.Instance.All) Add(z.buoy, hotZone, "Hot Zone", false, moves: true);
        boatThere = FishIsland.Instance.boat;
        Add(boatThere.transform, boat, "Boat", false, moves: true);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Add(Transform what, Sprite picture, string words, bool above, bool moves = false, bool always = false)
    {
        RectTransform Copy(RectTransform badge)
        {
            var b = Instantiate(badge, badge.parent);
            b.gameObject.SetActive(true);
            b.SetSiblingIndex(badge.GetSiblingIndex() + 1);
            b.name = words;
            b.Find("Picture").GetComponent<Image>().sprite = picture;
            var label = b.Find("Label");
            if (!label) return b;
            label.GetComponent<Text>().text = words;
            var r = (RectTransform)label;
            if (above) r.anchoredPosition = new Vector2(r.anchoredPosition.x, -r.anchoredPosition.y);
            return b;
        }
        marks.Add(new Mark { what = what, small = Copy(smallBadge), big = Copy(bigBadge), moves = moves, always = always });
    }

    public void Open()
    {
        if (IsOpen || !PlayControl.Walking) return;
        IsOpen = true;
        panel.Show(true);
        GameAudio.Play(Sfx.Pick);
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        panel.Show(false);
    }

    void Update()
    {
        Key();
        if (IsOpen && !PlayControl.Walking) Close();       // a window or a kitchen station needs the room

        float dt = Time.unscaledDeltaTime;
        if (IsOpen && Mouse.current != null)
        {
            float wheel = Mouse.current.scroll.ReadValue().y;
            if (wheel != 0) wanted = Mathf.Clamp(wanted * (wheel > 0 ? 1 / 1.22f : 1.22f), nearest, widest);
        }
        wide = Mathf.Lerp(wide, wanted, 1 - Mathf.Exp(-12 * dt));
        corner.alpha = Mathf.MoveTowards(corner.alpha, PlayControl.Walking && !IsOpen && !Away ? 1 : 0, dt * 7);
        if (!help) return;
        // the reminder of the keys stands above the small map, or in its place
        room = Mathf.MoveTowards(room, Away ? 0 : 1, dt * 5);
        help.anchoredPosition = helpAt + Vector2.up * (Mathf.SmoothStep(0, 1, room) * (((RectTransform)corner.transform).sizeDelta.y + 10));
    }

    /// A short press is for the big map, so it counts when the key comes up; a long one is for the small map.
    void Key()
    {
        var key = Keyboard.current?.mKey;
        var button = Gamepad.current?.selectButton;
        if (Time.timeScale <= 0 || !IsOpen && !PlayControl.Walking) { held = -1; return; }
        if (key != null && key.wasPressedThisFrame || button != null && button.wasPressedThisFrame) { held = 0; return; }
        if (held < 0) return;
        if (key != null && key.isPressed || button != null && button.isPressed)
        {
            held += Mathf.Min(Time.unscaledDeltaTime, .05f);       // a hitch of the game is not a long press
            if (held < hold) return;
            held = -1;
            PutAway(!Away);
        }
        else
        {
            held = -1;
            if (IsOpen) Close(); else Open();
        }
    }

    public void PutAway(bool away)
    {
        Away = away;
        PlayerPrefs.SetInt(Remember, away ? 1 : 0);
        PlayerPrefs.Save();
        Close();
        GameAudio.Play(Sfx.Pick);
        if (away) GameUI.Say("Hold M to bring the map back");
    }

    void LateUpdate()
    {
        if (!player) return;
        if (!scooterThere && (look -= Time.unscaledDeltaTime) < 0)
        {
            look = 1;
            scooterThere = FindAnyObjectByType<RideableScooter>();
            if (scooterThere) Add(scooterThere.transform, scooter, "Scooter", false, moves: true);
        }
        Vector3 p = player.transform.position;
        Vector2 here = new Vector2(p.x, p.z);
        shows = Mathf.Lerp(shows, player.Ride != null ? riding : walking, 1 - Mathf.Exp(-2.5f * Time.unscaledDeltaTime));
        var turn = Quaternion.Euler(0, 0, -player.Yaw);

        if (corner.alpha > 0)
        {
            float scale = small.rectTransform.rect.width / shows;
            Look(small, here, scale);
            smallArrow.localRotation = turn;
            foreach (var m in marks) Place(m, m.small, at => (at - here) * scale, smallEdge, 34, 1);
        }
        if (!panel.gameObject.activeSelf) return;
        {
            Vector2 half = bigEdge;
            float scale = big.rectTransform.rect.width / wide;
            // the more it shows, the more it is about the islands and not about him
            Vector2 centre = Vector2.Lerp(here, middle, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(widest * .5f, widest, wide)));
            Look(big, centre, scale);
            Vector2 me = (here - centre) * scale;
            bigArrow.anchoredPosition = new Vector2(Mathf.Clamp(me.x, -half.x, half.x), Mathf.Clamp(me.y, -half.y, half.y));
            bigArrow.localRotation = turn;
            float less = Mathf.Lerp(1, .62f, Mathf.InverseLerp(opens, widest, wide));        // little islands, little signs
            foreach (var m in marks) Place(m, m.big, at => (at - centre) * scale, bigEdge, 62 * less, less);
        }
    }

    /// Turns the picture so that this place is in the middle, with so many pixels to the metre.
    void Look(RawImage paper, Vector2 at, float scale)
    {
        Vector2 size = paper.rectTransform.rect.size / scale;
        float w = size.x / world.width, h = size.y / world.height;
        paper.uvRect = new Rect((at.x - world.x) / world.width - w / 2, (at.y - world.y) / world.height - h / 2, w, h);
    }

    /// 'edge' is how far from the middle a badge may stand, 'apart' how close two badges may come.
    void Place(Mark m, RectTransform badge, System.Func<Vector2, Vector2> paper, Vector2 edge, float apart, float scale)
    {
        bool there = m.what && !(player.Ride is Component ride && ride.transform == m.what);      // what he sits on is where the arrow is
        Vector2 at = default;
        if (there)
        {
            at = paper(new Vector2(m.what.position.x, m.what.position.z));
            if (m.moves)
                foreach (var other in marks)
                {
                    if (other.moves || !other.what) continue;
                    Vector2 d = at - paper(new Vector2(other.what.position.x, other.what.position.z));
                    if (d.magnitude < apart) at += (d == Vector2.zero ? Vector2.right : d.normalized) * (apart - d.magnitude);
                }
            float over = Mathf.Max(Mathf.Abs(at.x) / edge.x, Mathf.Abs(at.y) / edge.y);
            if (over > 1 && (m.always || over < 1.15f)) at /= over;       // the way home, or only just outside
            else if (over > 1) there = false;
        }
        if (badge.gameObject.activeSelf != there) badge.gameObject.SetActive(there);
        badge.anchoredPosition = at;
        badge.localScale = Vector3.one * scale;
    }
}
