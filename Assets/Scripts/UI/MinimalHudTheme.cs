using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Applies the minimalist cream-pill gameplay HUD theme cleanly at runtime without touching the minimap or menus.
public class MinimalHudTheme : MonoBehaviour
{
    static MinimalHudTheme instance;

    ClockHud clock;
    Text dayBadge;
    string lastDay;

    MoneyHud money;
    CanvasGroup changePill, notePill;
    RectTransform changePillRect, notePillRect;
    GameObject escPill;
    PauseMenu pauseMenu;

    ActiveOrdersHud activeOrders;
    RectTransform stockRect, statusRect;
    float stockY = -172f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryInstall();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryInstall();

    static void TryInstall()
    {
        if (instance) return;
        var waiter = FindAnyObjectByType<WaiterHud>();
        var moneyHud = FindAnyObjectByType<MoneyHud>();
        if (!waiter && !moneyHud) return;

        var host = new GameObject("MinimalHudTheme");
        instance = host.AddComponent<MinimalHudTheme>();
        instance.Apply(waiter, moneyHud);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Apply(WaiterHud waiter, MoneyHud moneyHud)
    {
        var clockHud = FindAnyObjectByType<ClockHud>();
        var repHud = FindAnyObjectByType<ReputationHud>();
        var ordersHud = FindAnyObjectByType<ActiveOrdersHud>();
        var stockHud = FindAnyObjectByType<StockHud>();
        var basketHud = FindAnyObjectByType<BasketHud>();
        var gameUi = FindAnyObjectByType<GameUI>();
        var station = FindAnyObjectByType<StationPanel>();
        pauseMenu = FindAnyObjectByType<PauseMenu>();

        Font font = FindFont(waiter, moneyHud, clockHud, gameUi);

        if (waiter)
        {
            StyleCrosshairAndPrompt(waiter);
            StyleHelp(waiter);
        }

        if (clockHud || repHud)
            StyleTopLeftCard(waiter ? waiter.transform : (clockHud ? clockHud.transform.parent : repHud.transform.parent), clockHud, repHud, font);

        if (moneyHud)
            StyleMoney(moneyHud, font);

        if (ordersHud)
            StyleActiveOrders(ordersHud);

        if (stockHud)
            StyleStock(stockHud);

        if (gameUi)
            StyleToast(gameUi);

        if (basketHud)
            StyleBasket(basketHud);

        if (station)
            StyleStation(station);
    }

    static Font FindFont(WaiterHud waiter, MoneyHud moneyHud, ClockHud clockHud, GameUI gameUi)
    {
        if (moneyHud && moneyHud.amount && moneyHud.amount.font) return moneyHud.amount.font;
        if (clockHud && clockHud.time && clockHud.time.font) return clockHud.time.font;
        if (waiter && waiter.prompt && waiter.prompt.font) return waiter.prompt.font;
        if (gameUi && gameUi.toastText && gameUi.toastText.font) return gameUi.toastText.font;
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    // ------------------------------------------------------------------ top-left: Day + Time + Reputation
    void StyleTopLeftCard(Transform hudRoot, ClockHud clockHud, ReputationHud repHud, Font font)
    {
        clock = clockHud;

        var cardGo = new GameObject("MinimalStatusCard", typeof(RectTransform), typeof(Image));
        var card = (RectTransform)cardGo.transform;
        card.SetParent(hudRoot, false);
        statusRect = card;
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0f, 1f);
        card.anchoredPosition = new Vector2(24f, -22f);
        card.sizeDelta = new Vector2(332f, 124f);
        var cardImg = cardGo.GetComponent<Image>();
        cardImg.sprite = MinimalHudSprites.Card;
        cardImg.type = Image.Type.Sliced;
        cardImg.color = Color.white;
        cardImg.raycastTarget = false;

        if (clockHud)
        {
            var oldBg = clockHud.GetComponent<Image>();
            if (oldBg) oldBg.enabled = false;

            clockHud.normal = MinimalHudSprites.Ink;
            clockHud.closing = MinimalHudSprites.Red;

            // Orange circular day badge
            var badgeGo = new GameObject("DayBadge", typeof(RectTransform), typeof(Image));
            var badge = (RectTransform)badgeGo.transform;
            badge.SetParent(card, false);
            badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(0f, 1f);
            badge.anchoredPosition = new Vector2(16f, -15f);
            badge.sizeDelta = new Vector2(28f, 28f);
            var badgeImg = badgeGo.GetComponent<Image>();
            badgeImg.sprite = MinimalHudSprites.Circle;
            badgeImg.color = MinimalHudSprites.Orange;
            badgeImg.raycastTarget = false;

            var numGo = new GameObject("Num", typeof(RectTransform), typeof(Text));
            var numRt = (RectTransform)numGo.transform;
            numRt.SetParent(badge, false);
            numRt.anchorMin = Vector2.zero;
            numRt.anchorMax = Vector2.one;
            numRt.offsetMin = Vector2.zero;
            numRt.offsetMax = Vector2.zero;
            dayBadge = numGo.GetComponent<Text>();
            dayBadge.font = font;
            dayBadge.fontSize = 16;
            dayBadge.fontStyle = FontStyle.Bold;
            dayBadge.alignment = TextAnchor.MiddleCenter;
            dayBadge.color = Color.white;
            dayBadge.text = "1";
            dayBadge.raycastTarget = false;

            if (clockHud.day)
            {
                var rt = clockHud.day.rectTransform;
                rt.SetParent(card, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(54f, -13f);
                rt.sizeDelta = new Vector2(120f, 32f);
                clockHud.day.fontSize = 22;
                clockHud.day.fontStyle = FontStyle.Bold;
                clockHud.day.alignment = TextAnchor.MiddleLeft;
                clockHud.day.color = MinimalHudSprites.Ink;
                StripEffects(clockHud.day);
            }

            if (clockHud.icon)
            {
                var rt = clockHud.icon.rectTransform;
                rt.SetParent(card, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-102f, -13f);
                rt.sizeDelta = new Vector2(30f, 30f);
                clockHud.icon.preserveAspect = true;
            }

            if (clockHud.time)
            {
                var rt = clockHud.time.rectTransform;
                rt.SetParent(card, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-16f, -13f);
                rt.sizeDelta = new Vector2(84f, 32f);
                clockHud.time.fontSize = 22;
                clockHud.time.fontStyle = FontStyle.Bold;
                clockHud.time.alignment = TextAnchor.MiddleRight;
                clockHud.time.color = MinimalHudSprites.Ink;
                StripEffects(clockHud.time);
            }
        }

        if (repHud)
        {
            var oldBg = repHud.GetComponent<Image>();
            if (oldBg) oldBg.enabled = false;

            repHud.up = MinimalHudSprites.Green;
            repHud.down = MinimalHudSprites.Red;

            // Label "Reputation"
            var lblGo = new GameObject("RepLabel", typeof(RectTransform), typeof(Text));
            var lblRt = (RectTransform)lblGo.transform;
            lblRt.SetParent(card, false);
            lblRt.anchorMin = lblRt.anchorMax = lblRt.pivot = new Vector2(0f, 1f);
            lblRt.anchoredPosition = new Vector2(18f, -56f);
            lblRt.sizeDelta = new Vector2(150f, 26f);
            var lbl = lblGo.GetComponent<Text>();
            lbl.font = font;
            lbl.text = "Reputation";
            lbl.fontSize = 17;
            lbl.fontStyle = FontStyle.Bold;
            lbl.alignment = TextAnchor.MiddleLeft;
            lbl.color = MinimalHudSprites.Muted;
            lbl.raycastTarget = false;

            var star = repHud.transform.Find("Star") as RectTransform;
            if (star)
            {
                star.gameObject.SetActive(false);
            }

            if (repHud.score)
            {
                var rt = repHud.score.rectTransform;
                rt.SetParent(card, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-16f, -56f);
                rt.sizeDelta = new Vector2(44f, 26f);
                repHud.score.fontSize = 19;
                repHud.score.fontStyle = FontStyle.Bold;
                repHud.score.alignment = TextAnchor.MiddleRight;
                repHud.score.color = MinimalHudSprites.Ink;
                StripEffects(repHud.score);
            }

            var groove = repHud.transform.Find("Groove") as RectTransform;
            if (groove)
            {
                groove.gameObject.SetActive(false);
                groove.SetParent(card, false);
                groove.anchorMin = groove.anchorMax = groove.pivot = new Vector2(0f, 1f);
                groove.anchoredPosition = new Vector2(18f, -86f);
                groove.sizeDelta = new Vector2(296f, 8f);
                var gImg = groove.GetComponent<Image>();
                if (gImg)
                {
                    gImg.sprite = MinimalHudSprites.Bar;
                    gImg.type = Image.Type.Sliced;
                    gImg.color = MinimalHudSprites.Track;
                }
            }

            // five stars between the label and the number
            var lit = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                Image Star(string name, Transform parent, Color color)
                {
                    var go = new GameObject(name, typeof(RectTransform), typeof(Image));
                    go.transform.SetParent(parent, false);
                    var image = go.GetComponent<Image>();
                    image.sprite = MenuSprites.Glyph("Star");
                    image.color = color;
                    image.raycastTarget = false;
                    return image;
                }
                var place = Star("RepStar" + (i + 1), card, MinimalHudSprites.Track).rectTransform;
                place.anchorMin = place.anchorMax = new Vector2(0f, 1f);
                place.pivot = new Vector2(.5f, .5f);
                place.anchoredPosition = new Vector2(136f + i * 29f, -68f);
                place.sizeDelta = new Vector2(32f, 32f);
                lit[i] = Star("Lit", place, MinimalHudSprites.Gold);
                lit[i].rectTransform.anchorMin = Vector2.zero;
                lit[i].rectTransform.anchorMax = Vector2.one;
                lit[i].rectTransform.offsetMin = lit[i].rectTransform.offsetMax = Vector2.zero;
                lit[i].type = Image.Type.Filled;
                lit[i].fillMethod = Image.FillMethod.Horizontal;
                lit[i].fillAmount = 0;
            }
            repHud.row = lit;

            if (repHud.stars)
            {
                repHud.stars.gameObject.SetActive(false);
                var rt = repHud.stars.rectTransform;
                rt.SetParent(card, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(18f, -86f);
                rt.sizeDelta = new Vector2(296f, 8f);
                repHud.stars.sprite = MinimalHudSprites.Bar;
                repHud.stars.type = Image.Type.Filled;
                repHud.stars.fillMethod = Image.FillMethod.Horizontal;
                repHud.stars.color = MinimalHudSprites.Orange;
            }

            if (repHud.change)
            {
                var rt = repHud.change.rectTransform;
                rt.SetParent(card, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(18f, -89f);
                rt.sizeDelta = new Vector2(240f, 24f);
                repHud.change.fontSize = 15;
                repHud.change.fontStyle = FontStyle.Bold;
                repHud.change.alignment = TextAnchor.MiddleLeft;
                StripEffects(repHud.change);
            }
        }
    }

    // ------------------------------------------------------------------ top-right: Money + [ESC] Pause
    void StyleMoney(MoneyHud moneyHud, Font font)
    {
        money = moneyHud;
        moneyHud.up = MinimalHudSprites.Green;
        moneyHud.down = MinimalHudSprites.Red;
        moneyHud.tip = MinimalHudSprites.Gold;

        var rt = (RectTransform)moneyHud.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one;
        rt.anchoredPosition = new Vector2(-24f, -22f);
        rt.sizeDelta = new Vector2(214f, 52f);

        var bg = moneyHud.GetComponent<Image>();
        if (bg)
        {
            bg.sprite = MinimalHudSprites.Pill;
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;
        }

        if (moneyHud.icon)
        {
            moneyHud.icon.anchorMin = moneyHud.icon.anchorMax = moneyHud.icon.pivot = new Vector2(0f, 0.5f);
            moneyHud.icon.anchoredPosition = new Vector2(10f, 0f);
            moneyHud.icon.sizeDelta = new Vector2(34f, 34f);
            var coinImg = moneyHud.icon.GetComponent<Image>();
            if (coinImg)
            {
                coinImg.sprite = MinimalHudSprites.Coin;
                coinImg.type = Image.Type.Simple;
                coinImg.color = Color.white;
            }
            if (!moneyHud.icon.Find("Euro"))
            {
                var euroGo = new GameObject("Euro", typeof(RectTransform), typeof(Text));
                var euroRt = (RectTransform)euroGo.transform;
                euroRt.SetParent(moneyHud.icon, false);
                euroRt.anchorMin = Vector2.zero;
                euroRt.anchorMax = Vector2.one;
                euroRt.offsetMin = Vector2.zero;
                euroRt.offsetMax = Vector2.zero;
                var euro = euroGo.GetComponent<Text>();
                euro.font = font;
                euro.text = "\u20AC";
                euro.fontSize = 19;
                euro.fontStyle = FontStyle.Bold;
                euro.alignment = TextAnchor.MiddleCenter;
                euro.color = new Color(0.48f, 0.30f, 0f, 1f);
                euro.raycastTarget = false;
            }
        }

        if (moneyHud.amount)
        {
            var art = moneyHud.amount.rectTransform;
            art.anchorMin = art.anchorMax = art.pivot = new Vector2(1f, 0.5f);
            art.anchoredPosition = new Vector2(-18f, 0f);
            art.sizeDelta = new Vector2(146f, 40f);
            moneyHud.amount.fontSize = 23;
            moneyHud.amount.fontStyle = FontStyle.Bold;
            moneyHud.amount.alignment = TextAnchor.MiddleRight;
            moneyHud.amount.color = MinimalHudSprites.Ink;
            StripEffects(moneyHud.amount);
        }

        // Cream sub-pills for change and tip/short note
        if (moneyHud.change)
        {
            (changePill, changePillRect) = WrapSubPill("ChangePill", rt, moneyHud.change, new Vector2(0f, -60f), new Vector2(110f, 30f));
            moneyHud.change.fontSize = 15;
            moneyHud.change.fontStyle = FontStyle.Bold;
            StripEffects(moneyHud.change);
        }

        if (moneyHud.note)
        {
            (notePill, notePillRect) = WrapSubPill("NotePill", rt, moneyHud.note, new Vector2(-118f, -60f), new Vector2(110f, 30f));
            moneyHud.note.fontSize = 15;
            moneyHud.note.fontStyle = FontStyle.Bold;
            StripEffects(moneyHud.note);
        }

        // Subtle dark [ESC] Pause pill underneath
        var escGo = new GameObject("MinimalEscPill", typeof(RectTransform), typeof(Image));
        var escRt = (RectTransform)escGo.transform;
        escRt.SetParent(rt.parent, false);
        escRt.anchorMin = escRt.anchorMax = escRt.pivot = Vector2.one;
        escRt.anchoredPosition = new Vector2(-24f, -118f);
        escRt.sizeDelta = new Vector2(134f, 40f);
        var escBg = escGo.GetComponent<Image>();
        escBg.sprite = MinimalHudSprites.DarkPill;
        escBg.type = Image.Type.Sliced;
        escBg.color = Color.white;
        escBg.raycastTarget = false;

        var capGo = new GameObject("Key", typeof(RectTransform), typeof(Image));
        var capRt = (RectTransform)capGo.transform;
        capRt.SetParent(escRt, false);
        capRt.anchorMin = capRt.anchorMax = capRt.pivot = new Vector2(0f, 0.5f);
        capRt.anchoredPosition = new Vector2(6f, 0f);
        capRt.sizeDelta = new Vector2(46f, 28f);
        var capImg = capGo.GetComponent<Image>();
        capImg.sprite = MinimalHudSprites.Keycap;
        capImg.type = Image.Type.Sliced;
        capImg.color = Color.white;
        capImg.raycastTarget = false;

        var capTxtGo = new GameObject("Letter", typeof(RectTransform), typeof(Text));
        var capTxtRt = (RectTransform)capTxtGo.transform;
        capTxtRt.SetParent(capRt, false);
        capTxtRt.anchorMin = Vector2.zero;
        capTxtRt.anchorMax = Vector2.one;
        capTxtRt.offsetMin = Vector2.zero;
        capTxtRt.offsetMax = Vector2.zero;
        var capTxt = capTxtGo.GetComponent<Text>();
        capTxt.font = font;
        capTxt.text = "ESC";
        capTxt.fontSize = 14;
        capTxt.fontStyle = FontStyle.Bold;
        capTxt.alignment = TextAnchor.MiddleCenter;
        capTxt.color = MinimalHudSprites.Ink;
        capTxt.raycastTarget = false;

        var pauseTxtGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
        var pauseTxtRt = (RectTransform)pauseTxtGo.transform;
        pauseTxtRt.SetParent(escRt, false);
        pauseTxtRt.anchorMin = pauseTxtRt.anchorMax = pauseTxtRt.pivot = new Vector2(0f, 0.5f);
        pauseTxtRt.anchoredPosition = new Vector2(60f, 0f);
        pauseTxtRt.sizeDelta = new Vector2(68f, 30f);
        var pauseTxt = pauseTxtGo.GetComponent<Text>();
        pauseTxt.font = font;
        pauseTxt.text = "Pause";
        pauseTxt.fontSize = 17;
        pauseTxt.fontStyle = FontStyle.Bold;
        pauseTxt.alignment = TextAnchor.MiddleLeft;
        pauseTxt.color = Color.white;
        pauseTxt.raycastTarget = false;

        escPill = escGo;
    }

    static (CanvasGroup, RectTransform) WrapSubPill(string name, Transform parent, Text label, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.sprite = MinimalHudSprites.Pill;
        img.type = Image.Type.Sliced;
        img.color = Color.white;
        img.raycastTarget = false;
        var cg = go.GetComponent<CanvasGroup>();
        cg.blocksRaycasts = false;
        cg.alpha = 0f;

        var lrt = label.rectTransform;
        lrt.SetParent(rt, false);
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(8f, 0f);
        lrt.offsetMax = new Vector2(-8f, 0f);
        label.alignment = TextAnchor.MiddleCenter;
        return (cg, rt);
    }

    // ------------------------------------------------------------------ left: Active Orders
    void StyleActiveOrders(ActiveOrdersHud ordersHud)
    {
        activeOrders = ordersHud;
        ordersHud.top = 172f;
        ordersHud.spacing = 98f;

        var t = ordersHud.ticket;
        if (!t) return;
        t.width = 384f;
        t.lineWidth = 64f;
        t.head = 84f;
        t.tail = 12f;

        var trt = (RectTransform)t.transform;
        trt.anchorMin = trt.anchorMax = trt.pivot = Vector2.one;
        trt.sizeDelta = new Vector2(224f, 88f);

        var board = t.transform.Find("Board") as RectTransform;
        if (board)
        {
            board.anchorMin = Vector2.zero;
            board.anchorMax = Vector2.one;
            board.offsetMin = Vector2.zero;
            board.offsetMax = Vector2.zero;
            var img = board.GetComponent<Image>();
            if (img)
            {
                img.sprite = MinimalHudSprites.Card;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }
        }

        var plate = t.transform.Find("Plate") as RectTransform;
        if (plate)
        {
            plate.anchorMin = plate.anchorMax = plate.pivot = new Vector2(0f, 0.5f);
            plate.anchoredPosition = new Vector2(13f, 1f);
            plate.sizeDelta = new Vector2(62f, 62f);
            var img = plate.GetComponent<Image>();
            if (img)
            {
                img.sprite = MinimalHudSprites.KeycapOrange;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }

            var word = t.transform.Find("Word")?.GetComponent<Text>();
            if (word)
            {
                word.rectTransform.SetParent(plate, false);
                word.rectTransform.anchorMin = word.rectTransform.anchorMax = word.rectTransform.pivot = new Vector2(0.5f, 1f);
                word.rectTransform.anchoredPosition = new Vector2(0f, -7f);
                word.rectTransform.sizeDelta = new Vector2(56f, 18f);
                word.fontSize = 12;
                word.fontStyle = FontStyle.Bold;
                word.color = Color.white;
                StripEffects(word);
            }

            if (t.table)
            {
                t.table.rectTransform.SetParent(plate, false);
                t.table.rectTransform.anchorMin = t.table.rectTransform.anchorMax = t.table.rectTransform.pivot = new Vector2(0.5f, 0f);
                t.table.rectTransform.anchoredPosition = new Vector2(0f, 7f);
                t.table.rectTransform.sizeDelta = new Vector2(56f, 32f);
                t.table.fontSize = 25;
                t.table.fontStyle = FontStyle.Bold;
                t.table.color = Color.white;
                StripEffects(t.table);
            }
        }

        if (t.line)
        {
            var lrt = (RectTransform)t.line.transform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0f, 0.5f);
            lrt.anchoredPosition = new Vector2(0f, 1f);
            if (t.line.icon)
            {
                t.line.icon.rectTransform.anchoredPosition = new Vector2(0f, 11f);
                t.line.icon.rectTransform.sizeDelta = new Vector2(44f, 44f);
            }
            if (t.line.amount)
            {
                t.line.amount.color = MinimalHudSprites.Ink;
                t.line.amount.fontSize = 17;
                t.line.amount.rectTransform.anchoredPosition = new Vector2(0f, -25f);
                t.line.amount.rectTransform.sizeDelta = new Vector2(60f, 24f);
                t.line.amount.fontStyle = FontStyle.Bold;
                StripEffects(t.line.amount);
            }
        }
    }

    // ------------------------------------------------------------------ left: Stock (Running Low)
    void StyleStock(StockHud stock)
    {
        stock.fine = MinimalHudSprites.Ink;
        stock.gone = MinimalHudSprites.Red;

        stockRect = (RectTransform)stock.transform;
        stockRect.anchorMin = stockRect.anchorMax = stockRect.pivot = new Vector2(0f, 1f);
        stockRect.anchoredPosition = new Vector2(24f, -172f);
        stockRect.sizeDelta = new Vector2(60f, 360f);

        for (int i = 0; i < stock.rows.Length; i++)
        {
            var r = stock.rows[i];
            if (r == null || !r.group) continue;
            var rrt = (RectTransform)r.group.transform;
            rrt.anchorMin = rrt.anchorMax = rrt.pivot = new Vector2(0f, 1f);
            rrt.anchoredPosition = new Vector2(0f, i * -68f);       // one below the other
            rrt.sizeDelta = new Vector2(60f, 60f);

            var bg = rrt.GetComponent<Image>();
            if (bg)
            {
                bg.sprite = MinimalHudSprites.Card;
                bg.type = Image.Type.Sliced;
                bg.color = Color.white;
            }
            if (r.icon)
            {
                r.icon.rectTransform.anchoredPosition = new Vector2(0f, 4f);
                r.icon.rectTransform.sizeDelta = new Vector2(40f, 40f);
            }
            if (r.badge)
            {
                r.badge.sprite = MinimalHudSprites.Bar;
                r.badge.type = Image.Type.Sliced;
                r.badge.rectTransform.anchoredPosition = new Vector2(14f, -18f);
                r.badge.rectTransform.sizeDelta = new Vector2(32f, 22f);
            }
            if (r.left)
            {
                r.left.color = Color.white;
                r.left.fontSize = 15;
                r.left.fontStyle = FontStyle.Bold;
                StripEffects(r.left);
            }
        }

        if (stock.more)
        {
            var mrt = stock.more.rectTransform;
            mrt.anchorMin = mrt.anchorMax = mrt.pivot = new Vector2(0f, 1f);
            mrt.anchoredPosition = new Vector2(0f, stock.rows.Length * -68f + 4f);
            mrt.sizeDelta = new Vector2(60f, 28f);
            stock.more.alignment = TextAnchor.MiddleCenter;
            stock.more.color = Color.white;
            stock.more.fontSize = 18;
            stock.more.fontStyle = FontStyle.Bold;
        }
    }

    // ------------------------------------------------------------------ center: Crosshair, Prompt, Careful walk
    void StyleCrosshairAndPrompt(WaiterHud waiter)
    {
        if (waiter.dot)
        {
            if (waiter.dot is Image dotImg)
            {
                dotImg.sprite = MinimalHudSprites.Circle;
                dotImg.type = Image.Type.Simple;
            }
            waiter.dot.rectTransform.sizeDelta = new Vector2(9f, 9f);
            var outline = waiter.dot.GetComponent<Outline>() ?? waiter.dot.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.38f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
        }

        if (waiter.promptBoard)
        {
            waiter.promptBoard.sizeDelta = new Vector2(waiter.promptBoard.sizeDelta.x, 54f);
            var bg = waiter.promptBoard.GetComponent<Image>();
            if (bg)
            {
                bg.sprite = MinimalHudSprites.Pill;
                bg.type = Image.Type.Sliced;
                bg.color = Color.white;
            }
        }

        if (waiter.key)
        {
            var krt = (RectTransform)waiter.key.transform;
            krt.anchoredPosition = new Vector2(14f, 0f);
            krt.sizeDelta = new Vector2(36f, 36f);
            var kimg = waiter.key.GetComponent<Image>();
            if (kimg)
            {
                kimg.sprite = MinimalHudSprites.KeycapOrange;
                kimg.type = Image.Type.Sliced;
                kimg.color = Color.white;
            }
            var letter = waiter.key.GetComponentInChildren<Text>();
            if (letter)
            {
                letter.color = Color.white;
                letter.fontSize = 20;
                letter.fontStyle = FontStyle.Bold;
                letter.rectTransform.anchoredPosition = Vector2.zero;
                StripEffects(letter);
            }
        }

        if (waiter.prompt)
        {
            waiter.prompt.color = MinimalHudSprites.Ink;
            waiter.prompt.fontSize = 22;
            waiter.prompt.fontStyle = FontStyle.Bold;
            waiter.prompt.rectTransform.anchoredPosition = new Vector2(waiter.prompt.rectTransform.anchoredPosition.x, 0f);
            StripEffects(waiter.prompt);
        }

        if (waiter.slow)
        {
            var srt = (RectTransform)waiter.slow.transform;
            srt.sizeDelta = new Vector2(196f, 44f);
            var bg = waiter.slow.GetComponent<Image>();
            if (bg)
            {
                bg.sprite = MinimalHudSprites.Pill;
                bg.type = Image.Type.Sliced;
                bg.color = Color.white;
            }
            var stxt = waiter.slow.GetComponentInChildren<Text>();
            if (stxt)
            {
                stxt.color = MinimalHudSprites.Ink;
                stxt.fontSize = 18;
                stxt.fontStyle = FontStyle.Bold;
                stxt.rectTransform.anchoredPosition = Vector2.zero;
                StripEffects(stxt);
            }
        }
    }

    // ------------------------------------------------------------------ bottom-left: Controls help (above minimap)
    void StyleHelp(WaiterHud waiter)
    {
        if (!waiter.help) return;
        var helpRt = (RectTransform)waiter.help.transform;
        helpRt.anchoredPosition = new Vector2(24f, 24f);

        var keys = new List<RectTransform>();
        var texts = new List<Text>();
        for (int i = 0; i < helpRt.childCount; i++)
        {
            var child = helpRt.GetChild(i);
            if (child.name == "Key") keys.Add((RectTransform)child);
            else if (child.name == "Text" && child.TryGetComponent<Text>(out var t)) texts.Add(t);
        }

        int rows = Mathf.Min(keys.Count, texts.Count);
        for (int i = 0; i < rows; i++)
        {
            float y = (rows - 1 - i) * 40f;
            var keyRt = keys[i];
            var txt = texts[i];

            txt.fontSize = 16;
            txt.fontStyle = FontStyle.Bold;
            txt.color = Color.white;
            StripEffects(txt);

            float keyW = Mathf.Max(46f, (keyRt.GetComponentInChildren<Text>()?.text.Length ?? 1) * 12f + 22f);
            float pillW = keyW + txt.preferredWidth + 30f;

            var rowGo = new GameObject($"RowPill_{i}", typeof(RectTransform), typeof(Image));
            var rowRt = (RectTransform)rowGo.transform;
            rowRt.SetParent(helpRt, false);
            rowRt.anchorMin = rowRt.anchorMax = rowRt.pivot = Vector2.zero;
            rowRt.anchoredPosition = new Vector2(0f, y);
            rowRt.sizeDelta = new Vector2(pillW, 34f);
            var rowImg = rowGo.GetComponent<Image>();
            rowImg.sprite = MinimalHudSprites.DarkPill;
            rowImg.type = Image.Type.Sliced;
            rowImg.color = Color.white;
            rowImg.raycastTarget = false;

            keyRt.SetParent(rowRt, false);
            keyRt.anchorMin = keyRt.anchorMax = keyRt.pivot = new Vector2(0f, 0.5f);
            keyRt.anchoredPosition = new Vector2(5f, 0f);
            keyRt.sizeDelta = new Vector2(keyW, 24f);
            var kimg = keyRt.GetComponent<Image>();
            if (kimg)
            {
                kimg.sprite = MinimalHudSprites.Keycap;
                kimg.type = Image.Type.Sliced;
                kimg.color = Color.white;
            }
            var letter = keyRt.GetComponentInChildren<Text>();
            if (letter)
            {
                letter.fontSize = 13;
                letter.fontStyle = FontStyle.Bold;
                letter.color = MinimalHudSprites.Ink;
                letter.rectTransform.sizeDelta = new Vector2(keyW, 24f);
                letter.rectTransform.anchoredPosition = Vector2.zero;
                StripEffects(letter);
            }

            txt.rectTransform.SetParent(rowRt, false);
            txt.rectTransform.anchorMin = txt.rectTransform.anchorMax = txt.rectTransform.pivot = new Vector2(0f, 0.5f);
            txt.rectTransform.anchoredPosition = new Vector2(keyW + 14f, 0f);
            txt.rectTransform.sizeDelta = new Vector2(txt.preferredWidth + 16f, 30f);
        }
    }

    // ------------------------------------------------------------------ top-center: Toast
    void StyleToast(GameUI gameUi)
    {
        if (!gameUi.toast) return;
        var rt = (RectTransform)gameUi.toast.transform;
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, 54f);
        var board = gameUi.toast.transform.Find("Board")?.GetComponent<Image>();
        if (board)
        {
            board.sprite = MinimalHudSprites.Pill;
            board.type = Image.Type.Sliced;
            board.color = Color.white;
        }
        if (gameUi.toastText)
        {
            gameUi.toastText.color = MinimalHudSprites.Ink;
            gameUi.toastText.fontSize = 21;
            gameUi.toastText.fontStyle = FontStyle.Bold;
            gameUi.toastText.rectTransform.anchoredPosition = Vector2.zero;
            StripEffects(gameUi.toastText);
        }
    }

    // ------------------------------------------------------------------ bottom-right: Basket
    void StyleBasket(BasketHud basket)
    {
        var board = basket.transform.Find("Board")?.GetComponent<Image>();
        if (board)
        {
            board.sprite = MinimalHudSprites.Card;
            board.type = Image.Type.Sliced;
            board.color = Color.white;
        }
        var title = basket.transform.Find("Title")?.GetComponent<Text>();
        if (title)
        {
            title.color = MinimalHudSprites.Orange;
            title.fontSize = 18;
            title.fontStyle = FontStyle.Bold;
            StripEffects(title);
        }
        if (basket.lines)
        {
            basket.lines.color = MinimalHudSprites.Ink;
            basket.lines.fontSize = 19;
            StripEffects(basket.lines);
        }
        if (basket.total)
        {
            basket.total.fontSize = 20;
            basket.total.fontStyle = FontStyle.Bold;
            StripEffects(basket.total);
        }
    }

    // ------------------------------------------------------------------ kitchen: Station hint & gauge
    void StyleStation(StationPanel station)
    {
        if (station.gauge)
        {
            var back = station.gauge.transform.Find("Back")?.GetComponent<Image>();
            if (back)
            {
                back.sprite = MinimalHudSprites.Circle;
                back.color = new Color(0.10f, 0.11f, 0.12f, 0.65f);
            }
        }

        if (station.hint)
        {
            var rt = (RectTransform)station.hint.transform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, 54f);
            var board = station.hint.transform.Find("Board")?.GetComponent<Image>();
            if (board)
            {
                board.sprite = MinimalHudSprites.Pill;
                board.type = Image.Type.Sliced;
                board.color = Color.white;
            }
            if (station.hintText)
            {
                station.hintText.color = MinimalHudSprites.Ink;
                station.hintText.fontSize = 20;
                station.hintText.fontStyle = FontStyle.Bold;
                StripEffects(station.hintText);
            }
            var esc = station.hint.transform.Find("Key");
            if (esc)
            {
                var kimg = esc.GetComponent<Image>();
                if (kimg)
                {
                    kimg.sprite = MinimalHudSprites.KeycapOrange;
                    kimg.type = Image.Type.Sliced;
                    kimg.color = Color.white;
                }
                var letter = esc.Find("Letter")?.GetComponent<Text>();
                if (letter) { letter.color = Color.white; StripEffects(letter); }
                var exit = esc.Find("Exit")?.GetComponent<Text>();
                if (exit) { exit.color = MinimalHudSprites.Ink; StripEffects(exit); }
            }
        }
    }

    static void StripEffects(Component c)
    {
        foreach (var s in c.GetComponents<Shadow>()) Destroy(s);
    }

    void LateUpdate()
    {
        // Keep the circular day-number badge synced with ClockHud.day
        if (clock && clock.day && dayBadge && clock.day.text != lastDay)
        {
            lastDay = clock.day.text;
            string digits = "";
            foreach (char ch in lastDay) if (char.IsDigit(ch)) digits += ch;
            if (digits.Length > 0) dayBadge.text = digits;
        }

        // Sync money change/tip pill backgrounds with their text fade
        if (money)
        {
            if (changePill && money.change)
            {
                bool has = !string.IsNullOrEmpty(money.change.text);
                changePill.alpha = has ? money.change.color.a : 0f;
                if (has) changePillRect.sizeDelta = new Vector2(Mathf.Max(82f, money.change.preferredWidth + 24f), 30f);
            }
            if (notePill && money.note)
            {
                bool has = !string.IsNullOrEmpty(money.note.text);
                notePill.alpha = has ? money.note.color.a : 0f;
                if (has)
                {
                    float offset = changePillRect ? changePillRect.sizeDelta.x + 8f : 118f;
                    notePillRect.anchoredPosition = new Vector2(-offset, -60f);
                    notePillRect.sizeDelta = new Vector2(Mathf.Max(82f, money.note.preferredWidth + 24f), 30f);
                }
            }
        }

        if (escPill)
            escPill.SetActive(PlayControl.Walking && (!pauseMenu || !pauseMenu.IsOpen));

        if (stockRect)
        {
            // right below the card, however tall that is at the moment
            float wantY = statusRect ? statusRect.anchoredPosition.y - statusRect.sizeDelta.y - 14f : -172f;
            stockY = Mathf.Lerp(stockY, wantY, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            stockRect.anchoredPosition = new Vector2(24f, stockY);
        }
    }
}

