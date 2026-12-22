using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// The robot from the Tech Market. It takes over the place of the AI waiter and works next to a player who waits on tables, so that
/// the restaurant goes on while nobody is there. Its place is in the store room: there it is switched on, and it goes back there when it is
/// switched off or the battery runs low. Nobody tips it, and its guests are never more than content.
/// The work itself is in WaiterAI; here are its looks, the switch and the battery.
[DefaultExecutionOrder(60)]
public class WaiterRobot : Interactable
{
    /// Hours on the clock: half a working day.
    public const float Life = 6;
    public const float BatteryPrice = 30;
    /// Enough to get home; it doesn't work with less.
    public const float Reserve = .05f;
    const float Low = .2f;

    /// Between the computer and the kegs, with its back to the wall.
    static readonly Vector3 Home = new Vector3(17.95f, .06f, .15f);

    public static WaiterRobot Instance { get; private set; }
    public static readonly string[] Names = { "Classic Red", "Ocean Teal", "Midnight Gold" };

    public int Variant { get; private set; }
    public bool On { get; private set; }
    /// 0 - 1.
    public float Charge { get; private set; } = 1;
    /// New batteries the player has with him.
    public int Batteries { get; private set; }
    public bool Works => On && Charge > Reserve;
    /// Where it stands while it is off.
    public Transform Dock { get; private set; }
    bool AtHome => (brain.transform.position - Dock.position).sqrMagnitude < .3f;
    public RobotShelves Shelves { get; private set; }

    WaiterAI brain;
    Transform icon;
    Image fill;
    Text percent;
    Renderer[] faces;
    bool lit = true;
    float lastHour;

    static readonly Color Cream = new Color(.98f, .92f, .8f), Brown = new Color(.29f, .17f, .1f), Good = new Color(.42f, .72f, .3f), Half = new Color(.95f, .68f, .2f), Empty = new Color(.85f, .25f, .18f);

    /// A robot that looks like this stands in the store room from now on, switched off.
    public static WaiterRobot Employ(GameObject looks, int variant)
    {
        var waiter = StaffManager.Instance ? StaffManager.Instance.waiter : null;
        if (!waiter || Instance) return Instance;
        foreach (var r in waiter.GetComponentsInChildren<Renderer>(true)) r.enabled = false;

        var root = new GameObject("Waiter Robot").transform;
        root.SetParent(waiter.transform, false);
        Vector3 big = waiter.transform.lossyScale;
        root.localScale = new Vector3(1 / big.x, 1 / big.y, 1 / big.z);
        root.gameObject.SetActive(false);
        var body = Instantiate(looks, root);
        body.SetActive(true);
        body.name = "Robot";
        foreach (var i in body.GetComponentsInChildren<Interactable>(true)) Destroy(i);
        foreach (var c in body.GetComponentsInChildren<Collider>(true)) Destroy(c);
        body.transform.localPosition = Vector3.zero;
        body.transform.localRotation = looks.transform.localRotation;
        body.transform.localScale = looks.transform.lossyScale;

        var shelves = root.gameObject.AddComponent<RobotShelves>();
        for (int i = 1; i <= 4; i++)
        {
            var slot = body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "TraySlot_" + i);
            if (slot) shelves.shelves.Add(slot);
        }
        var robot = root.gameObject.AddComponent<WaiterRobot>();
        robot.Shelves = shelves;
        robot.Variant = variant;
        robot.brain = waiter;
        robot.faces = body.GetComponentsInChildren<Renderer>(true);
        robot.glowing = body.GetComponentsInChildren<MeshFilter>(true);
        robot.focusRadius = .4f;
        robot.reach = 2.6f;
        robot.focus = new GameObject("Focus").transform;
        robot.focus.SetParent(root, false);
        robot.focus.localPosition = new Vector3(0, 1.3f, 0);
        robot.Dock = new GameObject("Robot Place").transform;
        robot.Dock.position = Home;
        ScooterVisuals.Box("Mat Trim", robot.Dock, new Vector3(0, .004f, 0), new Vector3(.86f, .008f, .82f), Vector3.zero, ScooterVisuals.MakeMatTrimMat(), GameLayers.World, null);
        ScooterVisuals.Box("Mat", robot.Dock, new Vector3(0, .006f, 0), new Vector3(.78f, .008f, .74f), Vector3.zero, ScooterVisuals.MakeMatBaseMat(), GameLayers.World, null);
        robot.BuildIcon();
        Instance = robot;
        root.gameObject.SetActive(true);
        waiter.Become(robot);
        return robot;
    }

    public void Restore(bool on, float charge, int batteries)
    {
        On = on;
        Charge = Mathf.Clamp(charge, Reserve, 1);
        Batteries = batteries;
    }

    void Start() => lastHour = DayCycle.Instance.Hour;
    void OnDestroy() { if (Instance == this) Instance = null; }

    // ------------------------------------------------------------------ the switch and the battery
    public override string Prompt(PlayerInteractor p)
    {
        if (Charge <= Reserve) return Batteries > 0 ? $"Put In New Battery ({Batteries})" : $"Battery empty, the Tech Market sells new ones for {BeachClub.Whole(BatteryPrice)}";
        return Charge <= Low && Batteries > 0 ? $"Put In New Battery ({Batteries})" : On ? "Turn Robot Off" : "Turn Robot On";
    }

    public override bool Usable(PlayerInteractor p) => Charge > Reserve || Batteries > 0;

    public override void Interact(PlayerInteractor p)
    {
        if (!Usable(p)) return;
        if (Batteries > 0 && Charge <= Low)
        {
            Batteries--;
            Charge = 1;
            On = true;
            GameAudio.Play(Sfx.Lock, Focus);
            GameAudio.Play(Sfx.Done, Focus);
            GameUI.Say("New battery! The robot is back at work");
            return;
        }
        On = !On;
        GameAudio.Play(Sfx.Click, Focus);
        GameUI.Say(On ? "The robot is at work" : "The robot goes back to the store room");
    }

    public void AddBattery() => Batteries++;

    void Drain()
    {
        float hour = DayCycle.Instance.Hour, gone = hour - lastHour;
        lastHour = hour;
        var restaurant = RestaurantManager.Instance;
        if (!Works || gone <= 0 || gone > 1 || !restaurant.IsOpen && restaurant.guests.ActiveCount == 0) return;
        float before = Charge;
        Charge = Mathf.Max(Reserve, Charge - gone * (1 - Reserve) / Life);
        if (Charge <= Reserve) { GameUI.Say("Robot battery at 5%! It goes back to the store room"); GameAudio.Play(Sfx.No); }
        else if (before > Low && Charge <= Low) { GameUI.Say("The robot's battery is almost empty"); GameAudio.Play(Sfx.Bell); }
    }

    // ------------------------------------------------------------------ what one sees
    void Update()
    {
        Drain();
        bool awake = Works || !AtHome;
        if (lit != awake) Light(awake);
    }

    /// The screen and the lamps are dark while it stands at home.
    void Light(bool on)
    {
        lit = on;
        var dark = new MaterialPropertyBlock();
        foreach (string s in new[] { "_BaseColor", "_Color" }) dark.SetColor(s, new Color(.05f, .06f, .07f));
        dark.SetColor("_EmissionColor", Color.black);
        foreach (var r in faces)
            for (int i = 0; i < r.sharedMaterials.Length; i++)
                if (r.sharedMaterials[i] && (r.sharedMaterials[i].name.Contains("Screen") || r.sharedMaterials[i].name.Contains("LED"))) r.SetPropertyBlock(on ? null : dark, i);
    }

    /// After the body of the waiter has moved: the robot glides where it walks, and everything on the trays with it.
    void LateUpdate()
    {
        transform.SetPositionAndRotation(brain.transform.position, brain.Body.Facing);
        Shelves.Follow();

        var eye = Camera.main;
        if (!eye) return;
        icon.position = transform.position + Vector3.up * 1.98f;
        icon.rotation = Quaternion.LookRotation(icon.position - eye.transform.position);
        fill.fillAmount = Charge;
        fill.color = Charge <= Low ? Empty : Charge <= .5f ? Half : Good;
        percent.text = $"{Mathf.RoundToInt(Charge * 100)}%";
        float beat = Charge <= Low ? 1 + .08f * Mathf.Sin(Time.time * 6) : 1;
        icon.localScale = Vector3.one * (.0022f * beat);
    }

    /// A battery lying on its side.
    void BuildIcon()
    {
        var canvas = new GameObject("Battery", typeof(RectTransform), typeof(Canvas));
        icon = canvas.transform;
        icon.SetParent(transform, false);
        canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        ((RectTransform)icon).sizeDelta = new Vector2(220, 100);
        Box(Brown, 0, 0, 200, 92);
        Box(Brown, 104, 0, 22, 44);
        Box(Cream, 0, 0, 186, 78);
        Box(Brown, 0, 0, 174, 66);
        fill = Box(Good, 0, 0, 166, 58);
        fill.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one / 2);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        var words = new GameObject("Percent", typeof(RectTransform));
        words.transform.SetParent(icon, false);
        ((RectTransform)words.transform).sizeDelta = new Vector2(180, 70);
        percent = words.AddComponent<Text>();
        percent.font = GameUI.Instance ? GameUI.Instance.toastText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        percent.fontStyle = FontStyle.Bold;
        percent.fontSize = 42;
        percent.alignment = TextAnchor.MiddleCenter;
        percent.color = Cream;
        var line = words.AddComponent<Outline>();
        line.effectColor = new Color(.2f, .09f, .03f, .9f);
        line.effectDistance = new Vector2(2, -2);

        Image Box(Color color, float x, float y, float w, float h)
        {
            var go = new GameObject("Part", typeof(RectTransform), typeof(Image));
            var r = (RectTransform)go.transform;
            r.SetParent(icon, false);
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(w, h);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
    }
}
