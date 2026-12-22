using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// The interface: dark brown bars, cream cards and golden buttons from Assets/UI.
public static partial class PlayerSceneBuilder
{
    static readonly Color Ink = new Color(.27f, .14f, .05f), Cream = new Color(1, .95f, .82f), Faint = new Color(.27f, .14f, .05f, .75f);
    static readonly Color Bar = new Color(.36f, .2f, .13f), Pale = new Color(.5f, .34f, .22f);
    static readonly Vector2 Centre = new Vector2(.5f, .5f);

    static Sprite Icon(string name) => Picture("Assets/UI/Icons/" + name + ".png", 0);
    static Sprite Wood(string name, int border = 0) => Picture("Assets/UI/Wood/" + name + ".png", name == "panel" ? 80 : name == "plank" || name.StartsWith("button") ? 30 : name == "card" ? 28 : border);
    static Font letters;
    static Font Letters => letters ? letters : letters = AssetDatabase.LoadAssetAtPath<Font>("Assets/UI/Fonts/BeachRounded.ttf");

    static Sprite Picture(string path, int border)
    {
        if (AssetImporter.GetAtPath(path) is not TextureImporter t) throw new FileNotFoundException(path);
        var b = new Vector4(border, border, border, border);
        if (t.textureType != TextureImporterType.Sprite || t.spriteImportMode != SpriteImportMode.Single || border > 0 && t.spriteBorder != b || t.textureCompression != TextureImporterCompression.Uncompressed)
        {
            t.textureType = TextureImporterType.Sprite;
            t.spriteImportMode = SpriteImportMode.Single;
            if (border > 0) t.spriteBorder = b;
            t.mipmapEnabled = true;
            t.alphaIsTransparency = true;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.wrapMode = TextureWrapMode.Clamp;
            t.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // ------------------------------------------------------------------ pieces
    static RectTransform Area(string name, Transform parent, float x, float y, float w, float h, Vector2? anchor = null)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.gameObject.layer = 5;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = anchor ?? Centre;
        r.anchoredPosition = new Vector2(x, y);
        r.sizeDelta = new Vector2(w, h);
        return r;
    }

    static RectTransform Cover(string name, Transform parent)
    {
        var r = Area(name, parent, 0, 0, 0, 0);
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        return r;
    }

    static Image Draw(string name, Transform parent, Sprite sprite, float x, float y, float w, float h, Vector2? anchor = null, bool blocks = false)
    {
        var i = Area(name, parent, x, y, w, h, anchor).gameObject.AddComponent<Image>();
        i.sprite = sprite;
        i.type = sprite && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        i.raycastTarget = blocks;
        return i;
    }

    static Text Write(string name, Transform parent, string words, int size, Color color, float x, float y, float w, float h, TextAnchor align = TextAnchor.MiddleCenter, bool raised = false)
    {
        var t = Area(name, parent, x, y, w, h).gameObject.AddComponent<Text>();
        t.font = Letters;
        t.fontStyle = FontStyle.Bold;
        t.fontSize = size;
        t.text = words;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        if (!raised) return t;
        var line = t.gameObject.AddComponent<Outline>();
        line.effectColor = new Color(.2f, .09f, .03f, .9f);
        line.effectDistance = new Vector2(2.2f, -2.2f);
        return t;
    }

    static Button Press(string name, Transform parent, string sprite, string words, int size, Color color, float x, float y, float w, float h)
    {
        var face = Draw(name, parent, Wood(sprite, sprite == "key" ? 18 : 26), x, y, w, h, null, true);
        var b = face.gameObject.AddComponent<Button>();
        b.targetGraphic = face;
        b.transition = Selectable.Transition.None;      // UIButton does the moving
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        face.gameObject.AddComponent<UIButton>();
        Write("Label", face.transform, words, size, color, 0, sprite == "key" ? 1 : 3, w - 28, h - 12);
        return b;
    }

    static UIPanel Window(string name, Transform parent, Vector2 from, float x, float y, float w, float h, Vector2? anchor = null)
    {
        var r = Area(name, parent, x, y, w, h, anchor);
        r.gameObject.AddComponent<CanvasGroup>();
        var p = r.gameObject.AddComponent<UIPanel>();
        p.from = from;
        return p;
    }

    /// A cream sheet in a brown frame, with a golden plate for the title on its upper edge.
    static Text Sheet(Transform parent, string title, int size, float w, float h, float plate)
    {
        Draw("Board", parent, Wood("panel"), 0, 0, w, h, null, true);
        Draw("Plate", parent, Wood("button_gold"), 0, h / 2 - 12, plate, 88);
        return Write("Title", parent, title, size, Ink, 0, h / 2 - 9, plate - 30, 70);
    }

    static void Fit(Component board, Text text, float room, float narrowest)
    {
        var f = board.gameObject.AddComponent<FitWidth>();
        f.text = text;
        f.room = room;
        f.narrowest = narrowest;
    }

    static Canvas Screen_(string name, Transform parent, int order)
    {
        var r = new GameObject(name, typeof(RectTransform)) { layer = 5 };
        r.transform.SetParent(parent, false);
        var canvas = r.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = r.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1;
        r.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    static void Events(Transform parent)
    {
        var e = new GameObject("Event System");
        e.transform.SetParent(parent, false);
        e.AddComponent<EventSystem>();
        e.AddComponent<InputSystemUIInputModule>();
    }

    // ------------------------------------------------------------------ around the crosshair
    static void BuildHud(Transform rig, PlayerInteractor interactor, WaiterTrayControl control)
    {
        var t = Screen_("HUD", rig, 0).transform;
        t.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
        var hud = t.gameObject.AddComponent<WaiterHud>();
        hud.interactor = interactor;
        hud.grab = interactor.GetComponent<WaiterGrab>();
        hud.input = interactor.GetComponent<WaiterInput>();
        hud.motor = interactor.GetComponent<WaiterMotor>();
        hud.trayControl = control;

        var dot = Draw("Dot", t, AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"), 0, 0, 9, 9);
        dot.type = Image.Type.Simple;
        hud.dot = dot;

        var prompt = Area("Prompt", t, 0, -118, 10, 10);
        hud.promptGroup = prompt.gameObject.AddComponent<CanvasGroup>();
        hud.promptGroup.alpha = 0;
        var board = Draw("Board", prompt, Wood("plank", 26), 0, 0, 300, 66);
        hud.promptBoard = board.rectTransform;
        var key = Draw("Key", board.transform, Wood("key", 18), 20, 2, 48, 48, new Vector2(0, .5f));
        Write("Letter", key.transform, "E", 28, Ink, 0, 2, 44, 44);
        hud.key = key.gameObject;
        hud.prompt = Write("Text", board.transform, "", 29, Cream, 0, 3, 900, 50);

        var slow = Draw("Careful walk", t, Wood("plank", 26), 0, 26, 220, 54, new Vector2(.5f, 0));
        Write("Text", slow.transform, "Careful walk", 23, Cream, 0, 2, 200, 40);
        hud.slow = slow.gameObject.AddComponent<CanvasGroup>();
        hud.slow.alpha = 0;

        var fame = Draw("Reputation", t, Wood("plank"), 240, -22, 196, 56, new Vector2(0, 1));
        var reputation = fame.gameObject.AddComponent<ReputationHud>();
        Draw("Star", fame.transform, Icon("star"), -74, 3, 62, 62);
        reputation.score = Write("Score", fame.transform, "50", 25, Cream, -22, 2, 48, 44);
        Draw("Groove", fame.transform, Wood("groove", 15), 44, 2, 84, 22);
        reputation.stars = Draw("Fill", fame.transform, Wood("bar", 15), 44, 2, 76, 14);
        reputation.stars.color = new Color(1, .79f, .23f);
        reputation.stars.type = Image.Type.Filled;
        reputation.stars.fillMethod = Image.FillMethod.Horizontal;
        reputation.change = Write("Change", fame.transform, "", 23, Cream, -22, -44, 120, 30, TextAnchor.MiddleCenter, true);

        BuildStockHud(t);
        BuildClock(t);

        var help = Area("Help", t, 28, 28, 760, 250, Vector2.zero);
        hud.help = help.gameObject.AddComponent<CanvasGroup>();
        string[,] lines =
        {
            { "WASD", "Move      Shift  run      C  careful walk" }, { "LMB", "Pick up or put down" }, { "E", "Use      Hold  leave the tray" },
            { "Q", "Change hands      RMB + mouse  balance" },
        };
        for (int i = 0; i < lines.GetLength(0); i++)
        {
            float y = 123 - i * 41;
            var cap = Draw("Key", help, Wood("key", 18), 0, y, 92, 36, Vector2.zero);
            Write("Letter", cap.transform, lines[i, 0], 19, Ink, 0, 2, 92, 34);
            var line = Write("Text", help, lines[i, 1], 22, Cream, 0, 0, 640, 36, TextAnchor.MiddleLeft, true);
            line.rectTransform.anchorMin = line.rectTransform.anchorMax = line.rectTransform.pivot = Vector2.zero;
            line.rectTransform.anchoredPosition = new Vector2(106, y);
        }
    }

    // ------------------------------------------------------------------ the windows
    static void BuildGameUi()
    {
        var root = Screen_("Game UI", null, 10).transform;
        Events(root);
        var ui = root.gameObject.AddComponent<GameUI>();

        // ---- kitchen
        var kitchen = Cover("Kitchen", root);
        var station = kitchen.gameObject.AddComponent<StationPanel>();
        var gauge = Area("Gauge", kitchen, 0, 0, 64, 64);
        Draw("Back", gauge, Wood("round"), 0, 0, 60, 60).color = new Color(.16f, .08f, .03f, .78f);
        station.gauge = gauge.gameObject.AddComponent<CookingGauge>();
        var ring = Draw("Ring", gauge, Wood("ring"), 0, 0, 56, 56);
        ring.type = Image.Type.Filled;
        ring.fillMethod = Image.FillMethod.Radial360;
        ring.fillOrigin = (int)Image.Origin360.Top;
        station.gauge.ring = ring;
        station.gauge.label = Write("State", gauge, "Cooking", 20, Cream, 0, -44, 160, 28, TextAnchor.MiddleCenter, true);

        station.hint = Window("Hint", kitchen, new Vector2(0, -80), 0, 26, 1280, 62, new Vector2(.5f, 0));
        var strip = Cover("Board", station.hint.transform).gameObject.AddComponent<Image>();
        strip.sprite = Wood("plank");
        strip.type = Image.Type.Sliced;
        strip.raycastTarget = false;
        station.hintText = Write("Text", station.hint.transform, "", 23, Cream, -62, 2, 1080, 56);
        Fit(station.hint, station.hintText, 220, 420);
        var esc = Draw("Key", station.hint.transform, Wood("key", 18), -84, 1, 60, 42, new Vector2(1, .5f));
        Write("Letter", esc.transform, "Esc", 21, Ink, 0, 2, 60, 40);
        Write("Exit", esc.transform, "Exit", 23, Cream, 64, 1, 60, 50, TextAnchor.MiddleLeft);

        station.stacks = Write("Patties", kitchen, "", 24, Cream, 0, 0, 320, 36, TextAnchor.MiddleCenter, true);

        station.recipe = Window("Recipe", kitchen, new Vector2(-260, 0), 14, 20, 429, 469, new Vector2(0, .5f));
        var sheet = Area("Sheet", station.recipe.transform, 0, 0, 640, 700);
        sheet.localScale = Vector3.one * .67f;
        station.recipeTitle = Sheet(sheet, "CLASSIC BURGER", 42, 640, 690, 380);
        var row = Area("Row", sheet, 0, 214, 560, 62);
        station.row = row.gameObject.AddComponent<RecipeRow>();
        station.row.marker = Draw("Next", row, Wood("bar", 15), 0, 0, 556, 60);
        station.row.marker.color = new Color(1, .93f, .6f, .55f);
        station.row.icon = Draw("Icon", row, Icon("burger"), -226, 0, 60, 60);
        station.row.label = Write("Name", row, "", 32, Ink, 20, 0, 400, 50, TextAnchor.MiddleLeft);
        station.row.check = Draw("Check", row, Wood("check"), 226, 0, 52, 52);
        station.row.cross = Draw("Cross", row, Wood("cross"), 226, 0, 52, 52);
        station.rowHeight = 66;
        station.note = Write("Note", sheet, "", 31, Ink, 0, -190, 580, 50);
        station.finish = Press("Finish", sheet, "button_green", "Finish Burger", 34, Cream, -104, -274, 326, 88);
        station.discard = Press("Discard", sheet, "button_red", "Throw Away", 30, Cream, 172, -274, 210, 88);
        station.waste = Window("Spoiled Fries", kitchen, new Vector2(0, -80), 0, 104, 330, 84, new Vector2(.5f, 0));
        station.throwFries = Press("Throw Fries", station.waste.transform, "button_red", "Throw Fries Away", 28, Cream, 0, 0, 320, 78);

        // ---- what guests say
        var talk = Cover("Comments", root);
        talk.SetAsFirstSibling();
        ui.comments = talk.gameObject.AddComponent<CommentBubbles>();
        var bubble = Draw("Bubble", talk, Wood("speech", 24), 0, 0, 300, 66, new Vector2(.5f, 0));
        bubble.gameObject.AddComponent<CanvasGroup>();
        var tail = Draw("Tail", bubble.transform, Wood("speech_tail"), 0, 4, 30, 24, new Vector2(.5f, 1));
        tail.rectTransform.anchorMin = tail.rectTransform.anchorMax = new Vector2(.5f, 0);
        Write("Words", bubble.transform, "", 27, Ink, 0, 1, 900, 50);
        ui.comments.bubble = bubble.rectTransform;

        // ---- what they are doing
        var states = Cover("Customer Status", root);
        states.SetAsFirstSibling();
        ui.statuses = states.gameObject.AddComponent<CustomerStatusTexts>();
        var tag = Area("Status", states, 0, 0, 320, 34, new Vector2(.5f, 0));
        var fade = Write("Text", tag, "", 23, Cream, 0, 0, 420, 34, TextAnchor.MiddleCenter, true).gameObject.AddComponent<CanvasGroup>();
        fade.alpha = 0;
        fade.blocksRaycasts = false;
        Draw("Face", tag, Wood("face_neutral"), 0, 0, 40, 40);
        ui.statuses.faces = new[] { Wood("face_angry"), Wood("face_neutral"), Wood("face_happy") };
        ui.statuses.label = tag;

        // ---- numbers for testing
        var readout = Cover("Developer Readout", root);
        ui.readout = readout.gameObject.AddComponent<DeveloperReadout>();
        var slate = Draw("Board", readout, Wood("bar", 15), -24, 112, 470, 200, new Vector2(1, 0));
        slate.color = new Color(.13f, .07f, .03f, .82f);
        ui.readout.board = slate.gameObject;
        var numbers = Write("Text", slate.transform, "", 19, Cream, 0, 0, 430, 0, TextAnchor.UpperLeft);
        numbers.fontStyle = FontStyle.Normal;
        numbers.rectTransform.anchorMin = new Vector2(.5f, 0);
        numbers.rectTransform.anchorMax = new Vector2(.5f, 1);
        numbers.rectTransform.sizeDelta = new Vector2(430, -36);
        ui.readout.text = numbers;

        // ---- the money
        var purse = Draw("Money", root, Wood("plank"), 24, -22, 196, 56, new Vector2(0, 1));
        var money = purse.gameObject.AddComponent<MoneyHud>();
        money.icon = Draw("Icon", purse.transform, Icon("coin"), -74, 2, 60, 60).rectTransform;
        money.amount = Write("Amount", purse.transform, "", 25, Cream, 24, 2, 130, 44);
        money.change = Write("Change", purse.transform, "", 25, Cream, 0, -46, 190, 32, TextAnchor.MiddleCenter, true);
        money.note = Write("Note", purse.transform, "", 20, Cream, 0, -74, 190, 28, TextAnchor.MiddleCenter, true);

        BuildBasketHud(root);

        // ---- active orders
        var orders = Cover("Active Orders", root).gameObject.AddComponent<ActiveOrdersHud>();
        var ticket = Area("Ticket", orders.transform, -24, 0, 330, 96, Vector2.one);
        orders.ticket = ticket.gameObject.AddComponent<OrderTicket>();
        Draw("Board", ticket, Wood("card"), 0, 0, 330, 96);
        Draw("Plate", ticket, Wood("button_gold"), -121, 1, 74, 78);
        Write("Word", ticket, "Table", 16, Ink, -121, 22, 70, 22);
        orders.ticket.table = Write("Number", ticket, "1", 38, Ink, -121, -8, 70, 44);
        orders.ticket.line = Line(ticket, 38, 2, 66, 50, 0, 23);

        // ---- taking an order
        var panel = Window("Order", root, new Vector2(0, -90), 0, 0, 640, 700);
        var order = ui.order = panel.gameObject.AddComponent<OrderPanel>();
        order.title = Sheet(panel.transform, "TABLE 1", 42, 640, 690, 300);
        order.subtitle = Write("Subtitle", panel.transform, "I would like:", 31, Faint, 0, 206, 500, 50, TextAnchor.MiddleLeft);
        order.total = Write("Total", panel.transform, "", 34, Ink, 0, 206, 500, 50, TextAnchor.MiddleRight);
        order.line = Line(panel.transform, 0, 106, 540, 112, 34, 40);
        order.lineHeight = 128;
        order.line.part = Draw("Part", order.line.transform, Icon("part_cheese"), -120, -24, 44, 44);
        order.line.part.preserveAspect = true;
        order.accept = Press("Accept", panel.transform, "button_green", "Accept Order", 33, Cream, -134, -262, 290, 84);
        order.close = Press("Close", panel.transform, "button_red", "Close", 33, Cream, 134, -262, 220, 84);
        RectTransform Part(string name) => (RectTransform)panel.transform.Find(name);
        order.board = Part("Board");
        order.upper = new[] { Part("Plate"), Part("Title"), Part("Subtitle"), Part("Total"), Part("Line") };
        order.lower = new[] { Part("Accept"), Part("Close") };
        order.accept.GetComponentInChildren<Text>().rectTransform.sizeDelta = new Vector2(280, 70);

        // ---- notices
        ui.toast = Window("Notice", root, new Vector2(0, 110), 0, -22, 720, 72, new Vector2(.5f, 1));
        ui.toast.GetComponent<CanvasGroup>().blocksRaycasts = false;
        var slip = Cover("Board", ui.toast.transform).gameObject.AddComponent<Image>();
        slip.sprite = Wood("button_gold");
        slip.type = Image.Type.Sliced;
        slip.raycastTarget = false;
        ui.toastText = Write("Text", ui.toast.transform, "", 27, Ink, 0, 3, 660, 56);
        Fit(ui.toast, ui.toastText, 80, 260);

        BuildDayScreen(root);

        // ---- pause
        var pauseRoot = Cover("Pause", root);
        var pause = ui.pause = pauseRoot.gameObject.AddComponent<PauseMenu>();
        var shade = Cover("Shade", pauseRoot).gameObject.AddComponent<Image>();
        shade.color = new Color(.09f, .05f, .02f, .58f);
        pause.shade = shade.gameObject.AddComponent<CanvasGroup>();
        pause.main = Window("Menu", pauseRoot, new Vector2(0, 120), 0, -40, 580, 700);
        Draw("Board", pause.main.transform, Wood("panel"), 0, 0, 580, 700, null, true);
        Draw("Sign", pause.main.transform, Wood("title"), 0, 330, 700, 172);
        Write("Title", pause.main.transform, "PAUSED", 60, Ink, 0, 349, 500, 90);
        Button Item(string words, int i) => Press(words, pause.main.transform, i == 0 ? "button_gold" : "button", words, 34, Ink, 0, 186 - i * 104, 420, 86);
        pause.resume = Item("Resume Game", 0);
        pause.openSettings = Item("Settings", 1);
        pause.openDeveloper = Item("Developer Tools", 2);
        pause.mainMenu = Item("Main Menu", 3);
        pause.quit = Item("Quit Game", 4);
        (pause.settings, pause.settingsBack) = BuildSettings(pauseRoot);
        (pause.developer, pause.developerBack) = Page("Developer Tools", pauseRoot);
        var dev = pause.developer.gameObject.AddComponent<DeveloperPage>();
        dev.button = Press("Tool", pause.developer.transform, "button", "Tool", 14, Ink, -385, 268, 150, 55);
        dev.columns = 6;
        dev.spacing = new Vector2(154, 58);
        dev.status = Write("Status", pause.developer.transform, "", 22, Ink, 0, -240, 860, 34);

        foreach (var p in root.GetComponentsInChildren<UIPanel>(true)) p.gameObject.SetActive(false);
        Directory.CreateDirectory(Prefabs + "UI");
        PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject, Prefabs + "UI/Game UI.prefab", InteractionMode.AutomatedAction);
    }

    /// A product with its icon. Without room for a name it becomes a small icon and a number.
    static OrderLine Line(Transform parent, float x, float y, float width, float icon, int nameSize, int amountSize)
    {
        var r = Area("Line", parent, x, y, width, icon);
        var line = r.gameObject.AddComponent<OrderLine>();
        if (nameSize > 0)
        {
            Draw("Back", r, Wood("card"), 0, 0, width, icon);
            line.icon = Draw("Icon", r, null, -width / 2 + 62, 0, icon - 8, icon - 8);
            line.label = Write("Name", r, "", nameSize, Ink, 5, 0, 290, 60, TextAnchor.MiddleLeft);
            line.amount = Write("Amount", r, "x1", amountSize, Ink, width / 2 - 84, 15, 100, 60);
            line.price = Write("Price", r, "", 26, Ink, width / 2 - 84, -27, 120, 36);
            line.check = Draw("Check", r, Wood("check"), width / 2 - 26, 0, 50, 50);
        }
        else
        {
            line.icon = Draw("Icon", r, null, 0, 11, icon, icon);
            line.amount = Write("Amount", r, "0/1", amountSize, Ink, 0, -30, 64, 26);
            line.check = Draw("Check", r, Wood("check"), 18, 24, 30, 30);
        }
        line.icon.preserveAspect = true;
        return line;
    }

    /// What the computer in the store room shows: one place at a time, all of them small along the bottom.
    static void BuildPlacesPage(ComputerStation desk, Transform whole)
    {
        Color teal = Bar, light = new Color(1, .95f, .84f), sky = new Color(.95f, .84f, .64f), dark = Ink, grey = Pale;
        Image Plain(string name, Transform parent, Color color, float x, float y, float w, float h) { var i = Draw(name, parent, null, x, y, w, h); i.color = color; return i; }

        Plain("Page", whole, light, 0, 0, 620, 360);
        Plain("Header", whole, teal, 0, 160, 620, 40);
        var burger = Draw("Logo", whole, Icon("burger"), -288, 160, 30, 30);
        burger.preserveAspect = true;
        desk.tabs = new[] { ("Supplies", -208f), ("Places", -92f) }.Select(q =>
        {
            var face = Draw(q.Item1 + " Tab", whole, null, q.Item2, 157, 112, 34, null, true);
            var b = face.gameObject.AddComponent<Button>();
            b.targetGraphic = face;
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            Write("Label", face.transform, q.Item1, 17, dark, 0, 0, 108, 30);
            return b;
        }).ToArray();
        Draw("Money", whole, Icon("coin"), 148, 161, 26, 26).preserveAspect = true;
        desk.money = Write("Balance", whole, "", 17, light, 220, 160, 108, 30, TextAnchor.MiddleLeft);
        desk.close = Press("Close", whole, "button_red", "X", 15, Cream, 291, 160, 34, 28);
        var supplies = Area("Supplies", whole, 0, 0, 620, 360);
        BuildWebShop(supplies);
        Transform page = Area("Places", whole, 0, 0, 620, 360);
        desk.pages = new[] { supplies.gameObject, page.gameObject };
        desk.close.GetComponentInChildren<Text>().rectTransform.sizeDelta = new Vector2(30, 24);

        var frame = Plain("Frame", page, sky, -138, 30, 264, 200);
        frame.gameObject.AddComponent<RectMask2D>();
        desk.picture = Draw("Picture", frame.transform, null, 0, 0, 290, 181);
        desk.picture.preserveAspect = true;
        var soon = Draw("Soon", frame.transform, Wood("plank", 26), -70, 84, 112, 25);
        Write("Text", soon.transform, "Coming soon", 13, Cream, 0, 1, 110, 22);
        desk.count = Write("Count", frame.transform, "", 13, dark, 108, -88, 60, 20);
        Button Arrow(string name, string words, float x)
        {
            var b = Press(name, page, "button_gold", words, 24, Ink, x, 30, 34, 62);
            b.GetComponentInChildren<Text>().rectTransform.sizeDelta = new Vector2(34, 50);
            return b;
        }
        desk.previous = Arrow("Previous", "<", -290);
        desk.next = Arrow("Next", ">", 14);

        desk.title = Write("Title", page, "", 25, dark, 172, 112, 250, 34, TextAnchor.MiddleLeft);
        desk.facts = Write("Facts", page, "", 14, teal, 172, 86, 250, 22, TextAnchor.MiddleLeft);
        desk.description = Write("Description", page, "", 15, grey, 172, 34, 250, 72, TextAnchor.UpperLeft);
        desk.description.fontStyle = FontStyle.Normal;
        desk.price = Write("Price", page, "", 16, dark, 172, -18, 250, 24, TextAnchor.MiddleLeft);
        desk.buy = Press("Buy", page, "button_gold", "Not for sale yet", 16, Ink, 137, -51, 180, 40);

        Plain("Shelf", page, new Color(.93f, .82f, .64f), 0, -130, 620, 100);
        desk.small = desk.offers.Select((o, i) =>
        {
            var face = Draw(o.displayName, page, Wood("bar", 15), (i - (desk.offers.Length - 1) / 2f) * 99, -130, 90, 66, null, true);
            var b = face.gameObject.AddComponent<Button>();
            b.targetGraphic = face;
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            face.gameObject.AddComponent<UIButton>();
            Draw("Picture", face.transform, o.picture, 0, 0, 80, 50).preserveAspect = true;
            return b;
        }).ToArray();
        var mark = Draw("Mark", desk.small[0].transform, Wood("bar", 15), 0, 0, 90, 66);
        mark.color = new Color(1, .78f, .2f);
        desk.mark = mark.rectTransform;

        var idle = Plain("Idle", whole, teal, 0, 0, 620, 360);
        idle.raycastTarget = true;
        desk.idle = idle.gameObject.AddComponent<CanvasGroup>();
        Draw("Logo", idle.transform, Icon("burger"), 0, 46, 130, 130).preserveAspect = true;
        Write("Words", idle.transform, "Beach Market online", 36, light, 0, -54, 600, 50);
        Write("More", idle.transform, "Supplies brought to your door", 20, sky, 0, -94, 600, 40);
    }

    /// A wide board with a title plate and a way back.
    static (UIPanel, Button) Page(string title, Transform parent)
    {
        var p = Window(title, parent, new Vector2(0, -90), 0, -10, 1000, 760);
        Sheet(p.transform, title, 40, 1000, 760, 420);
        return (p, Press("Back", p.transform, "button_red", "Back", 34, Cream, 0, -298, 260, 84));
    }

    static (UIPanel, Button) BuildSettings(Transform parent)
    {
        var (panel, back) = Page("Settings", parent);
        var s = panel.gameObject.AddComponent<SettingsPage>();
        float y = 268;
        (Slider, Text) Slide(string name)
        {
            Write(name, panel.transform, name, 28, Ink, -252, y, 340, 60, TextAnchor.MiddleLeft);
            var r = Area(name + " Slider", panel.transform, 110, y, 430, 56);
            var hit = r.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            Draw("Groove", r, Wood("groove", 15), 0, 0, 430, 32);
            var fillArea = Area("Fill Area", r, 0, 0, 416, 18);
            var fill = Draw("Fill", fillArea, Wood("bar", 8), 0, 0, 0, 0);
            fill.color = new Color(1, .77f, .16f);
            fill.pixelsPerUnitMultiplier = 1.8f;
            var slideArea = Area("Handle Area", r, 0, 0, 386, 56);
            var knob = Draw("Knob", slideArea, Wood("knob"), 0, 0, 52, 0, null, true);
            knob.preserveAspect = true;
            var slider = r.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = knob.rectTransform;
            slider.targetGraphic = knob;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.value = .5f;
            fill.rectTransform.sizeDelta = Vector2.zero;
            knob.rectTransform.sizeDelta = new Vector2(52, 0);
            var value = Write("Value", panel.transform, "100%", 27, Ink, 396, y, 120, 60);
            y -= 78;
            return (slider, value);
        }
        (Button, Button, Text) Step(string name)
        {
            Write(name, panel.transform, name, 28, Ink, -252, y, 340, 60, TextAnchor.MiddleLeft);
            Draw("Groove", panel.transform, Wood("groove", 15), 110, y, 300, 50);
            var less = Press(name + " Less", panel.transform, "key", "<", 32, Ink, -74, y, 58, 58);
            var more = Press(name + " More", panel.transform, "key", ">", 32, Ink, 294, y, 58, 58);
            var value = Write("Value", panel.transform, "", 28, Cream, 110, y, 290, 50);
            y -= 78;
            return (less, more, value);
        }
        (s.master, s.masterText) = Slide("Master Volume");
        (s.music, s.musicText) = Slide("Music Volume");
        (s.effects, s.effectsText) = Slide("SFX Volume");
        (s.sensitivity, s.sensitivityText) = Slide("Mouse Sensitivity");
        (s.qualityLess, s.qualityMore, s.qualityText) = Step("Graphics Quality");
        (s.sizeLess, s.sizeMore, s.sizeText) = Step("Resolution");
        (s.fullscreenLess, s.fullscreenMore, s.fullscreenText) = Step("Fullscreen");
        return (panel, back);
    }

    static void BuildMenuUi(Transform camera)
    {
        var root = Screen_("Main Menu", null, 10).transform;
        Events(root);
        var menu = root.gameObject.AddComponent<MainMenu>();
        menu.view = camera;
        menu.main = Window("Menu", root, new Vector2(0, 160), 0, 0, 1100, 1080);
        Draw("Sign", menu.main.transform, Wood("title"), 0, 310, 1100, 270);
        Write("Title", menu.main.transform, "WE GOT AN ORDER!", 82, Ink, 0, 338, 880, 130);
        Button Item(string words, int i) => Press(words, menu.main.transform, i == 0 ? "button_gold" : "button", words, 40, Ink, 0, 20 - i * 116, 440, 96);
        menu.play = Item("Play", 0);
        menu.openSettings = Item("Settings", 1);
        menu.quit = Item("Quit Game", 2);
        (menu.settings, menu.settingsBack) = BuildSettings(root);

        // ---- which job?
        menu.roles = Window("Roles", root, new Vector2(0, -120), 0, 0, 1500, 1080);
        var board = menu.roles.transform;
        Draw("Sign", board, Wood("title"), 0, 420, 900, 190);
        Write("Title", board, "What is your job today?", 46, Ink, 0, 440, 720, 80);
        MainMenu.Job Job(PlayerRole role, string words, string what, float x)
        {
            Draw("Back", board, Wood("card"), x, -338, 420, 190);
            Write("What", board, what, 25, Ink, x, -386, 380, 76);
            return new MainMenu.Job { role = role, button = Press(words, board, "button_gold", words, 42, Ink, x, -288, 388, 88) };
        }
        menu.jobs = new[]
        {
            Job(PlayerRole.DefaultPlayer, "Waiter", "Take the orders and bring\neverything to the tables", -460),
            Job(PlayerRole.Chef, "Chef", "Grill the meat and\nstack the burgers", 0),
            Job(PlayerRole.Bartender, "Bartender", "Pour juice and beer,\nand brew the coffee", 460),
        };
        Write("Note", board, "AI staff does the other two jobs.", 26, Cream, 0, -481, 900, 50, TextAnchor.MiddleCenter, true);
        menu.rolesBack = Press("Back", board, "button", "Back", 32, Ink, -550, -481, 220, 72);

        var curtain = Cover("Curtain", root).gameObject.AddComponent<Image>();
        curtain.color = new Color(.12f, .07f, .03f);
        menu.curtain = curtain.gameObject.AddComponent<CanvasGroup>();
        menu.main.gameObject.SetActive(false);
        menu.settings.gameObject.SetActive(false);
        menu.roles.gameObject.SetActive(false);
    }
}
