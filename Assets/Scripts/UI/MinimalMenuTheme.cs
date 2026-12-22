using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Gives the windows the look of MinimalHudTheme: cream cards, orange badges, white buttons. The scenes and prefabs stay as they are; everything is changed when they load.
public class MinimalMenuTheme : MonoBehaviour
{
    static readonly Color White = Color.white;
    static Color Ink => MinimalHudSprites.Ink;
    static Color Muted => MinimalHudSprites.Muted;
    static Color Orange => MinimalHudSprites.Orange;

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
        if (FindAnyObjectByType<MinimalMenuTheme>()) return;
        var menu = FindAnyObjectByType<MainMenu>();
        var ui = FindAnyObjectByType<GameUI>();
        if (!menu && !ui) return;
        new GameObject("MinimalMenuTheme").AddComponent<MinimalMenuTheme>();
        if (menu)
        {
            Dress(menu.transform);
            First(menu);
            Jobs(menu);
        }
        if (!ui) return;
        if (ui.order) Dress(ui.order.transform);
        if (ui.pause)
        {
            Dress(ui.pause.transform);
            Pause(ui.pause);
        }
        Talk(ui);
        var station = ui.GetComponentInChildren<StationPanel>(true);
        if (station)
        {
            if (station.recipe) Dress(station.recipe.transform);
            if (station.waste) Dress(station.waste.transform);
        }
        var day = ui.GetComponentInChildren<DayScreen>(true);
        if (day) Dress(day.transform);
    }

    /// One frame later the HUD has its own new look, so this can build on it.
    void Start()
    {
        var clock = FindAnyObjectByType<ClockHud>();
        var money = FindAnyObjectByType<MoneyHud>();
        if (!clock && !money) return;
        var m = gameObject.AddComponent<HudMotion>();
        m.reputation = FindAnyObjectByType<ReputationHud>();
        m.stock = FindAnyObjectByType<StockHud>();
        m.money = money;
        if (money) { m.purse = (RectTransform)money.transform; m.purseBack = money.GetComponent<Image>(); }
        var card = clock && clock.day ? clock.day.transform.parent as RectTransform : null;
        if (card && card.name == "MinimalStatusCard")
        {
            m.card = card;
            if (card.Find("DayBadge") is RectTransform badge)
            {
                Vector2 at = badge.anchoredPosition + new Vector2(badge.sizeDelta.x, -badge.sizeDelta.y) / 2;
                badge.sizeDelta = Vector2.one * 26;
                badge.anchoredPosition = at + new Vector2(-13, 13);
                Image Round(string name, Color c)
                {
                    var i = Picture(name, card, MenuSprites.Ring, c, 0, 0, 38, 38);
                    i.rectTransform.anchorMin = i.rectTransform.anchorMax = new Vector2(0, 1);
                    i.rectTransform.anchoredPosition = at;
                    i.transform.SetSiblingIndex(badge.GetSiblingIndex());
                    return i;
                }
                Round("Day Ring Back", MinimalHudSprites.Track);
                m.ring = Round("Day Ring", Orange);
                m.ring.type = Image.Type.Filled;
                m.ring.fillMethod = Image.FillMethod.Radial360;
                m.ring.fillOrigin = (int)Image.Origin360.Top;
                m.ring.fillAmount = 0;
                Pop(badge.GetComponentInChildren<Text>(), .5f);
            }
        }
        if (m.stock)
        {
            foreach (var r in m.stock.rows) if (r != null) Pop(r.left, .4f);
            if (m.stock.more) m.stock.more.color = White;      // it stands on the world, not on a card
        }
        var orders = FindAnyObjectByType<ActiveOrdersHud>();
        if (orders && orders.ticket && orders.ticket.line) Pop(orders.ticket.line.amount, .35f);
    }

    static void Pop(Text t, float by) { if (t && !t.GetComponent<PopOnChange>()) t.gameObject.AddComponent<PopOnChange>().by = by; }

    // ------------------------------------------------------------------ building blocks
    static RectTransform Area(string name, Transform parent, float x, float y, float w, float h)
    {
        var r = (RectTransform)new GameObject(name, typeof(RectTransform)) { layer = 5 }.transform;
        r.SetParent(parent, false);
        r.sizeDelta = new Vector2(w, h);
        r.anchoredPosition = new Vector2(x, y);
        return r;
    }
    static Image Picture(string name, Transform parent, Sprite sprite, Color color, float x, float y, float w, float h)
    {
        var i = Area(name, parent, x, y, w, h).gameObject.AddComponent<Image>();
        Set(i, sprite, color);
        i.raycastTarget = false;
        return i;
    }
    static void Set(Image i, Sprite sprite, Color color)
    {
        i.sprite = sprite;
        i.type = sprite.border == Vector4.zero ? Image.Type.Simple : Image.Type.Sliced;
        i.pixelsPerUnitMultiplier = 1;
        i.color = color;
    }
    static Text Words(string name, Transform parent, Text like, string words, int size, Color color, float x, float y, float w, float h, TextAnchor align)
    {
        var t = Area(name, parent, x, y, w, h).gameObject.AddComponent<Text>();
        t.font = like.font;
        t.fontStyle = FontStyle.Bold;
        t.fontSize = size;
        t.text = words;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        return t;
    }
    /// The round orange sign with a picture in it.
    static Image Badge(Transform parent, string glyph, float x, float y, float size)
    {
        var b = Picture("Badge", parent, MinimalHudSprites.Circle, Orange, x, y, size, size);
        Picture("Glyph", b.transform, MenuSprites.Glyph(glyph), White, 0, 0, size * .72f, size * .72f);
        return b;
    }
    static void Place(Component c, float x, float y, float w, float h)
    {
        var r = (RectTransform)c.transform;
        r.anchoredPosition = new Vector2(x, y);
        r.sizeDelta = new Vector2(w, h);
    }

    // ------------------------------------------------------------------ everything below 'root'
    public static void Dress(Transform root)
    {
        var buttons = new HashSet<GameObject>(root.GetComponentsInChildren<UIButton>(true).Select(b => b.gameObject));
        foreach (var t in root.GetComponentsInChildren<Text>(true))
        {
            foreach (var s in t.GetComponents<Shadow>()) Destroy(s);
            t.color = t.color.a < .9f ? Muted : Ink;
        }
        foreach (var i in root.GetComponentsInChildren<Image>(true))
        {
            if (buttons.Contains(i.gameObject) || !i.sprite) continue;
            var slider = i.GetComponentInParent<Slider>(true);
            switch (i.sprite.name)
            {
                case "panel": Set(i, MenuSprites.Window, White); break;
                case "title": i.enabled = false; break;
                case "card": Set(i, MenuSprites.Soft, White); break;
                case "groove":
                    Set(i, MinimalHudSprites.Bar, MinimalHudSprites.Track);
                    if (slider) i.rectTransform.sizeDelta = new Vector2(i.rectTransform.sizeDelta.x, 14);
                    break;
                case "bar":
                    Set(i, MinimalHudSprites.Bar, Orange);
                    if (slider) ((RectTransform)i.transform.parent).sizeDelta = new Vector2(416, 14);
                    break;
                case "knob":
                    Set(i, MenuSprites.Knob, White);
                    if (slider && !slider.GetComponent<SliderFeel>()) slider.gameObject.AddComponent<SliderFeel>().knob = i.rectTransform;
                    break;
                case "key": Set(i, MinimalHudSprites.Keycap, White); break;
            }
        }
        foreach (var board in root.GetComponentsInChildren<Image>(true).Where(i => i.name == "Board" && i.sprite == MenuSprites.Window).ToArray()) Header(board);
        foreach (var b in buttons) Button(b);
        foreach (var s in root.GetComponentsInChildren<SettingsPage>(true))
            foreach (var t in new[] { s.masterText, s.musicText, s.effectsText, s.sensitivityText, s.qualityText, s.sizeText, s.fullscreenText }) Pop(t, .16f);
    }

    static string HeadGlyph(string title) =>
        title == "Settings" ? "Gear" : title.StartsWith("Dev") ? "Tools" : title.StartsWith("TABLE") ? "Tray" : title.Contains("BAIT") ? "Fish" : "Burger";

    /// The title goes from its plate on the edge into the card, next to a round sign.
    static void Header(Image board)
    {
        Transform page = board.transform.parent;
        var title = page.Find("Title")?.GetComponent<Text>();
        if (!title) return;
        float top = board.rectTransform.anchoredPosition.y + board.rectTransform.sizeDelta.y / 2, w = board.rectTransform.sizeDelta.x;
        var plate = page.Find("Plate")?.GetComponent<Image>();
        if (!plate) { title.rectTransform.anchoredPosition = new Vector2(0, top - 72); return; }
        Set(plate, MinimalHudSprites.Circle, Orange);
        Place(plate, -w / 2 + 66, top - 50, 54, 54);
        Picture("Glyph", plate.transform, MenuSprites.Glyph(HeadGlyph(title.text)), White, 0, 0, 40, 40);
        title.fontSize = 34;
        title.alignment = TextAnchor.MiddleLeft;
        Place(title, 54, top - 50, w - 100, 60);
    }

    static readonly Dictionary<string, string> glyphs = new Dictionary<string, string>
    {
        ["Play"] = "Play", ["Resume Game"] = "Play", ["New Game"] = "Plus", ["Save Game"] = "Disk", ["Load Game"] = "Folder", ["Slot"] = "Disk", ["Beach Cafe"] = "Cup", ["Co-op"] = "Friends", ["Invite Friends"] = "Friends", ["Invite"] = "Friends", ["Host Game"] = "Home", ["Join Game"] = "Friends", ["Settings"] = "Gear", ["Developer Tools"] = "Tools",
        ["Main Menu"] = "Home", ["Quit Game"] = "Exit", ["Back"] = "Back", ["Close"] = "Cross", ["Accept"] = "Check", ["Finish"] = "Check", ["Discard"] = "Cross", ["Throw Fries"] = "Cross", ["Waiter"] = "Tray", ["Chef"] = "Hat", ["Bartender"] = "Glass",
    };

    static void Button(GameObject b)
    {
        var face = b.GetComponent<Image>();
        if (!face || !face.sprite || b.GetComponent<MenuButton>()) return;
        string was = face.sprite.name;
        var rect = (RectTransform)b.transform;
        var label = b.transform.Find("Label")?.GetComponent<Text>();
        bool primary = was == "button_gold" || was == "button_green", key = was == "key", card = was == "card";
        Set(face, primary ? MenuSprites.Bright : key ? MinimalHudSprites.Keycap : MenuSprites.Soft, White);

        var m = b.AddComponent<MenuButton>();
        m.primary = primary;
        if (!b.TryGetComponent<CanvasGroup>(out _)) m.group = b.AddComponent<CanvasGroup>();
        m.fill = Picture("Fill", b.transform, card ? MenuSprites.Frame : primary ? MenuSprites.Soft : key ? MinimalHudSprites.KeycapOrange : MenuSprites.Bright, new Color(1, 1, 1, 0), 0, 0, 0, 0);
        m.fill.rectTransform.anchorMin = Vector2.zero;
        m.fill.rectTransform.anchorMax = Vector2.one;
        m.fill.transform.SetAsFirstSibling();
        if (card || !label) return;

        m.label = label;
        m.ink = primary ? White : Ink;
        m.inkOver = White;
        m.labelMin = new Vector2(8, 0);
        m.labelMax = new Vector2(-8, 1);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        if (!key) label.fontSize = Mathf.RoundToInt(label.fontSize * .84f);
        if (rect.sizeDelta.x < 200 || !glyphs.TryGetValue(b.name, out string glyph)) return;

        float size = Mathf.Min(50, rect.sizeDelta.y * .62f);
        m.badge = Badge(b.transform, glyph, 0, 0, size);
        m.badge.rectTransform.anchorMin = m.badge.rectTransform.anchorMax = new Vector2(0, .5f);
        m.badge.rectTransform.anchoredPosition = new Vector2(18 + size / 2, 1);
        m.glyph = m.badge.transform.GetChild(0).GetComponent<Image>();
        (m.plate, m.mark) = primary ? (White, Orange) : (Orange, White);
        (m.plateOver, m.markOver) = (White, Orange);
        m.labelMin = new Vector2(18 + size + 16, 0);
        m.labelMax = new Vector2(-12, 1);
        label.alignment = TextAnchor.MiddleLeft;
    }

    // ------------------------------------------------------------------ for pages that are made in code
    public static void Card(Transform page, float w, float h)
    {
        var board = Picture("Board", page, MenuSprites.Window, White, 0, 0, w, h);
        board.raycastTarget = true;
        board.transform.SetAsFirstSibling();
    }
    public static Image Sign(Transform page, string glyph, float x, float y, float size) => Badge(page, glyph, x, y, size);
    public static Text Line(string name, Transform parent, Text like, int size, bool muted, float x, float y, float w, float h) =>
        Words(name, parent, like, "", size, muted ? Muted : Ink, x, y, w, h, TextAnchor.MiddleLeft);
    /// A place to type something.
    public static Image Field(string name, Transform parent, float x, float y, float w, float h)
    {
        var i = Picture(name, parent, MenuSprites.Soft, new Color(.93f, .91f, .87f), x, y, w, h);
        i.raycastTarget = true;
        return i;
    }
    /// A white button with a sign, like the others.
    public static Button Make(string name, Transform parent, Text like, int size, float x, float y, float w, float h)
    {
        var face = Picture(name, parent, MenuSprites.Soft, White, x, y, w, h);
        face.raycastTarget = true;
        var b = face.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.targetGraphic = face;
        Words("Label", face.transform, like, "", Mathf.RoundToInt(size / .84f), Ink, 0, 0, 0, 0, TextAnchor.MiddleLeft);
        face.gameObject.AddComponent<UIButton>().hover = 1.02f;
        Button(face.gameObject);
        return b;
    }

    // ------------------------------------------------------------------ what people say and wait for
    static void Talk(GameUI ui)
    {
        if (ui.comments && ui.comments.bubble)
        {
            var b = ui.comments.bubble;
            Set(b.GetComponent<Image>(), MinimalHudSprites.Pill, White);
            b.sizeDelta = new Vector2(b.sizeDelta.x, 60);
            if (b.Find("Tail") is RectTransform tail)
            {
                Set(tail.GetComponent<Image>(), MenuSprites.Tail, White);
                tail.sizeDelta = new Vector2(28, 21);
                tail.anchoredPosition = new Vector2(0, 6.5f);
            }
            var words = b.GetComponentInChildren<Text>(true);
            words.fontSize = 23;
            words.color = Ink;
        }
        if (!ui.statuses || !ui.statuses.label) return;
        ui.statuses.distance = new Vector2(5, 7);
        ui.statuses.faceDistance = new Vector2(9, 12);
        var tag = ui.statuses.label;
        var pill = Picture("Pill", tag, MinimalHudSprites.Pill, White, 0, 0, 44, 42);
        pill.transform.SetAsFirstSibling();
        var line = tag.GetComponentInChildren<Text>(true);
        foreach (var s in line.GetComponents<Shadow>()) Destroy(s);
        line.color = Ink;
        line.fontSize = 19;
        if (tag.Find("Face") is RectTransform face) face.sizeDelta = Vector2.one * 32;
    }

    // ------------------------------------------------------------------ the first page of the main menu
    static void First(MainMenu menu)
    {
        Transform page = menu.main.transform;
        const float x = -620, w = 520;
        menu.main.from = new Vector2(-280, 0);
        var title = page.Find("Title").GetComponent<Text>();
        var board = Picture("Board", page, MenuSprites.Window, White, x, 0, w, 600);
        board.raycastTarget = true;
        board.transform.SetAsFirstSibling();
        var badge = Badge(page, "Burger", x - w / 2 + 84, 0, 92);
        title.text = "We Got\nan Order!";
        title.fontSize = 46;
        title.lineSpacing = .82f;
        title.alignment = TextAnchor.MiddleLeft;
        Place(title, x + 74, 0, w - 180, 110);

        var stack = menu.main.gameObject.AddComponent<MenuStack>();
        stack.board = board.rectTransform;
        stack.head = new[] { badge.rectTransform, title.rectTransform };
        stack.headAt = new[] { 88f, 88f };
        stack.items = new[] { "Play", "New Game", "Load Game", "Co-op", "Beach Cafe", "Settings", "Quit Game" }.Select(n => page.Find(n) as RectTransform).Where(r => r).ToArray();
        foreach (var r in stack.items) { r.sizeDelta = new Vector2(w - 64, 80); r.SetAsLastSibling(); }
        (stack.x, stack.top, stack.height, stack.gap) = (x, 164, 80, 12);
        stack.screen = (RectTransform)menu.transform;
        stack.Lay();
    }

    static void Jobs(MainMenu menu)
    {
        Transform page = menu.roles.transform;
        var title = page.Find("Title").GetComponent<Text>();
        title.fontSize = 38;
        title.rectTransform.anchoredPosition = new Vector2(34, 436);
        float wide = title.preferredWidth;
        Picture("Head", page, MenuSprites.Window, White, 0, 436, wide + 160, 96).transform.SetAsFirstSibling();
        Badge(page, "Burger", -wide / 2 - 34, 437, 54);
        var note = page.Find("Note").GetComponent<Text>();
        note.color = White;
        note.fontSize = 22;
        Vector2 at = note.rectTransform.anchoredPosition;
        Picture("Note Back", page, MinimalHudSprites.DarkPill, White, at.x, at.y, note.preferredWidth + 48, 46).transform.SetSiblingIndex(note.transform.GetSiblingIndex());
        note.rectTransform.anchoredPosition = page.Find("Note Back").GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -472);

        // every job is one big button: sign, name, and below it what there is to do
        const float w = 430, h = 148, sign = 84, left = 24 + sign + 20;
        foreach (Transform t in page)
        {
            if (t.name != "Back") continue;
            if (t.GetComponent<MenuButton>()) Place(t, -460 - w / 2 + 110, -472, 220, 72);
            else t.gameObject.SetActive(false);      // the old card behind it
        }
        var texts = page.GetComponentsInChildren<Text>(true).Where(t => t.name == "What").ToArray();
        foreach (var j in menu.jobs)
        {
            var m = j.button.GetComponent<MenuButton>();
            var rect = (RectTransform)j.button.transform;
            var what = texts.OrderBy(t => Mathf.Abs(t.rectTransform.anchoredPosition.x - rect.anchoredPosition.x)).First();
            Set(j.button.GetComponent<Image>(), MenuSprites.Window, White);
            Set(m.fill, MenuSprites.Bright, new Color(1, 1, 1, 0));
            m.fill.rectTransform.offsetMin = Vector2.one * 5;
            m.fill.rectTransform.offsetMax = Vector2.one * -5;
            m.primary = false;
            m.ink = Ink;
            (m.plate, m.mark) = (Orange, White);
            Place(rect, rect.anchoredPosition.x, -340, w, h);
            m.badge.rectTransform.sizeDelta = Vector2.one * sign;
            m.badge.rectTransform.anchoredPosition = new Vector2(24 + sign / 2, 1);
            m.glyph.rectTransform.sizeDelta = Vector2.one * (sign * .7f);
            m.label.fontSize = 32;
            m.labelMin = new Vector2(left, 78);
            m.labelMax = new Vector2(-16, -20);
            var r = what.rectTransform;
            r.SetParent(rect, false);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(left, 20);
            r.offsetMax = new Vector2(-14, -72);
            what.alignment = TextAnchor.UpperLeft;
            what.fontSize = 19;
            what.horizontalOverflow = HorizontalWrapMode.Overflow;
            m.more = what;
            m.moreAt = r.anchoredPosition;
            (m.moreInk, m.moreOver) = (Muted, new Color(1, .96f, .9f));
        }
    }

    // ------------------------------------------------------------------ the pause menu
    static void Pause(PauseMenu pause)
    {
        Transform page = pause.main.transform;
        const float w = 520;
        if (pause.shade.TryGetComponent<Image>(out var shade)) shade.color = new Color(.1f, .11f, .12f, .55f);
        var board = page.Find("Board").GetComponent<Image>();
        board.rectTransform.sizeDelta = new Vector2(w, 700);
        var title = page.Find("Title").GetComponent<Text>();
        title.text = "Paused";
        title.fontSize = 40;
        title.alignment = TextAnchor.MiddleLeft;
        Place(title, 60, 0, w - 180, 50);
        var badge = Badge(page, "Pause", -w / 2 + 70, 0, 72);
        var status = page.gameObject.AddComponent<PauseStatus>();
        status.day = Words("Day", page, title, "", 20, Muted, 60, 0, w - 180, 28, TextAnchor.MiddleLeft);

        (RectTransform, Text) Chip(int i, Sprite sprite, Color color, string letter)
        {
            const float wide = (w - 64 - 24) / 3;
            var c = Picture("Chip", page, MenuSprites.Soft, White, (i - 1) * (wide + 12), 0, wide, 54);
            var icon = Picture("Icon", c.transform, sprite, color, -wide / 2 + 27, 1, 28, 28);
            if (letter != "") Words("Letter", icon.transform, title, letter, 16, new Color(.48f, .3f, 0), 0, 0, 28, 28, TextAnchor.MiddleCenter);
            return (c.rectTransform, Words("Value", c.transform, title, "", 19, Ink, 17, 1, wide - 50, 40, TextAnchor.MiddleCenter));
        }
        RectTransform a, b, d;
        (a, status.clock) = Chip(0, MenuSprites.Glyph("Clock"), Orange, "");
        (b, status.stars) = Chip(1, MenuSprites.Glyph("Star"), MinimalHudSprites.Gold, "");
        (d, status.money) = Chip(2, MinimalHudSprites.Coin, White, "\u20AC");

        var stack = page.gameObject.AddComponent<MenuStack>();
        stack.board = board.rectTransform;
        stack.head = new[] { badge.rectTransform, title.rectTransform, status.day.rectTransform, a, b, d };
        stack.headAt = new[] { 74f, 60f, 95f, 154f, 154f, 154f };
        stack.items = new[] { pause.resume, pause.invite, pause.save, pause.load, pause.openSettings, pause.openDeveloper, pause.mainMenu, pause.quit }.Select(q => (RectTransform)q.transform).ToArray();
        foreach (var r in stack.items) r.sizeDelta = new Vector2(w - 64, 76);
        (stack.top, stack.height, stack.gap, stack.middle) = (200, 76, 11, 40);
        stack.Lay();
    }
}
