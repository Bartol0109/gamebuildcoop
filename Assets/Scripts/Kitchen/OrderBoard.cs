using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// Wall-mounted Kitchen Display System (KDS) LCD Monitor replacing the old wooden corkboard.
/// Mounted cleanly between the left kitchen window (x=+0.81m) and the exhaust hood (x=+3.12m) with >= 0.21m clearance on both sides.
/// Displays active kitchen orders in compact horizontal rows (like the right-side HUD notifications) with live timers & statuses.
public class OrderBoard : MonoBehaviour
{
    // Kept serialized so existing scene references stay intact without missing-field warnings
    public OrderCard card;
    public Transform first;
    public float spacing = .485f;
    public int places = 6;
    public Text more;

    readonly List<OrderCard> cards = new List<OrderCard>();
    public IReadOnlyList<OrderCard> Cards => cards;

    // LCD Monitor world placement & dimensions (verified zero collision with window & exhaust hood)
    static readonly Vector3 MonitorWorldPos = new Vector3(1.96f, 2.12f, 9.28f);
    const float OuterWidth  = 1.88f;   // x: [1.02 .. 2.90] -> 0.21m clear of window (+0.81), 0.22m clear of hood (+3.12)
    const float OuterHeight = 1.06f;   // y: [1.59 .. 2.65] -> cleanly above prep counter & backsplash, below ceiling
    const float ScreenWidth = 1.76f;   // 1760 px at 0.001 scale
    const float ScreenHeight = 0.94f;  //  940 px at 0.001 scale
    const int MaxVisibleRows = 7;
    const float LateSeconds = 120f;
    const float WarnSeconds = 60f;

    // KDS palette
    static readonly Color ChassisCol    = new Color(0.09f, 0.10f, 0.13f, 1f);
    static readonly Color BezelCol      = new Color(0.15f, 0.17f, 0.22f, 1f);
    static readonly Color BracketCol    = new Color(0.11f, 0.13f, 0.16f, 1f);
    static readonly Color ScreenBgCol   = new Color(0.055f, 0.075f, 0.105f, 1f);
    static readonly Color HeaderBgCol   = new Color(0.085f, 0.115f, 0.165f, 1f);
    static readonly Color AccentLineCol = new Color(0.18f, 0.72f, 0.88f, 0.85f);
    static readonly Color RowBgEven     = new Color(0.105f, 0.145f, 0.205f, 0.98f);
    static readonly Color RowBgOdd      = new Color(0.090f, 0.125f, 0.180f, 0.98f);
    static readonly Color TableBadgeCol = new Color(0.16f, 0.23f, 0.34f, 1f);
    static readonly Color TextPrimary   = new Color(0.95f, 0.97f, 1.00f, 1f);
    static readonly Color TextSecondary = new Color(0.70f, 0.78f, 0.88f, 1f);
    static readonly Color TextMuted     = new Color(0.48f, 0.56f, 0.67f, 1f);
    static readonly Color QtyGold       = new Color(0.99f, 0.78f, 0.24f, 1f);
    static readonly Color TimerWarn     = new Color(0.98f, 0.72f, 0.20f, 1f);
    static readonly Color TimerLate     = new Color(0.95f, 0.27f, 0.25f, 1f);

    static readonly Color StatusPending    = new Color(0.50f, 0.43f, 0.36f, 1f);
    static readonly Color StatusInProgress = new Color(0.92f, 0.55f, 0.14f, 1f);
    static readonly Color StatusReady      = new Color(0.22f, 0.68f, 0.34f, 1f);
    static readonly Color StatusDelivered  = new Color(0.24f, 0.52f, 0.82f, 1f);

    class LcdRow
    {
        public GameObject root;
        public Image bg, accentBar, icon, statusBg;
        public Text orderId, tableText, itemName, qtyText, ingredients, timerText, statusText;
        public Order.Line line;
        public int lastSec = -1;
        public PrepStatus lastStatus = (PrepStatus)(-1);
    }

    readonly List<LcdRow> rows = new List<LcdRow>(MaxVisibleRows);
    readonly HashSet<Order.Line> seenLines = new HashSet<Order.Line>();
    readonly StringBuilder sb = new StringBuilder(160);

    Font uiFont;
    Text headerCountText;
    Text overflowText;
    GameObject emptyStateObj;
    float timerAccum;

    void Start()
    {
        // Grab the game's crisp font before hiding the old corkboard UI
        uiFont = (more && more.font) ? more.font
               : (card && card.title && card.title.font) ? card.title.font
               : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        HideLegacyCorkboard();
        transform.position = MonitorWorldPos;
        transform.rotation = Quaternion.identity;

        BuildLcdMonitor();

        if (OrderManager.Instance)
            OrderManager.Instance.Changed += Refresh;
        Refresh();
    }

    void OnDestroy()
    {
        if (OrderManager.Instance) OrderManager.Instance.Changed -= Refresh;
    }

    void HideLegacyCorkboard()
    {
        // Hide every existing child of Order Board (wooden corkboard mesh, pins, ORDERS sign, Cards, More)
        for (int i = 0; i < transform.childCount; i++)
            transform.GetChild(i).gameObject.SetActive(false);

        if (card) card.gameObject.SetActive(false);
        if (more) more.text = "";
    }

    // ------------------------------------------------------------------ 3D Wall-Mounted LCD Hardware + World-Space Canvas
    void BuildLcdMonitor()
    {
        var monitor = new GameObject("KitchenLcdMonitor").transform;
        monitor.SetParent(transform, false);

        Material matChassis = MakeMat("KdsChassis", ChassisCol, 0.25f, 0.35f);
        Material matBezel   = MakeMat("KdsBezel",   BezelCol,   0.35f, 0.45f);
        Material matBracket = MakeMat("KdsBracket", BracketCol, 0.45f, 0.30f);
        Material matScreen  = MakeMat("KdsScreen",  ScreenBgCol, 0.05f, 0.15f);
        Material matLed     = MakeMat("KdsLed",     new Color(0.14f, 0.88f, 0.42f, 1f), 0f, 0.2f, emissive: true);

        // Wall-mount VESA bracket flush against the kitchen wall (z = 0)
        MakeBox("WallBracket", monitor, new Vector3(0f, 0f, -0.015f), new Vector3(0.58f, 0.36f, 0.03f), matBracket);
        // Main monitor rear chassis
        MakeBox("Chassis",     monitor, new Vector3(0f, 0f, -0.048f), new Vector3(OuterWidth, OuterHeight, 0.042f), matChassis);
        // LCD dark backing panel (recessed cleanly behind the 4 bezel bars - zero coplanar z-fighting!)
        MakeBox("ScreenBack",  monitor, new Vector3(0f, 0f, -0.072f), new Vector3(ScreenWidth + 0.01f, ScreenHeight + 0.01f, 0.008f), matScreen);

        // 4 separate raised bezel bars around the screen (top, bottom chin, left, right)
        float bH = (OuterHeight - ScreenHeight) * 0.5f; // 0.06m
        float bW = (OuterWidth - ScreenWidth) * 0.5f;   // 0.06m
        MakeBox("BezelTop",    monitor, new Vector3(0f,  (ScreenHeight + bH) * 0.5f, -0.076f), new Vector3(OuterWidth, bH, 0.018f), matBezel);
        MakeBox("BezelBottom", monitor, new Vector3(0f, -(ScreenHeight + bH) * 0.5f, -0.076f), new Vector3(OuterWidth, bH, 0.018f), matBezel);
        MakeBox("BezelLeft",   monitor, new Vector3(-(ScreenWidth + bW) * 0.5f, 0f,  -0.076f), new Vector3(bW, ScreenHeight, 0.018f), matBezel);
        MakeBox("BezelRight",  monitor, new Vector3( (ScreenWidth + bW) * 0.5f, 0f,  -0.076f), new Vector3(bW, ScreenHeight, 0.018f), matBezel);

        // Subtle glowing green power LED on the bottom-right bezel chin
        MakeBox("PowerLed",    monitor, new Vector3(OuterWidth * 0.5f - 0.10f, -(ScreenHeight + bH) * 0.5f, -0.086f), new Vector3(0.026f, 0.010f, 0.006f), matLed);

        // World-space UI Canvas sitting cleanly 6mm in front of ScreenBack (facing -Z into the kitchen)
        var canvasGo = new GameObject("LcdCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(monitor, false);
        var canvasRt = (RectTransform)canvasGo.transform;
        canvasRt.localPosition = new Vector3(0f, 0f, -0.079f);
        canvasRt.localRotation = Quaternion.identity;
        canvasRt.localScale = Vector3.one * 0.001f;
        canvasRt.sizeDelta = new Vector2(1760f, 940f);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;

        // Screen background fill
        CreateRect("Bg", canvasRt, Vector2.zero, new Vector2(1760f, 940f), ScreenBgCol);

        // ---- Header Bar (top 78 px)
        var header = CreateRect("Header", canvasRt, new Vector2(0f, 431f), new Vector2(1760f, 78f), HeaderBgCol);
        CreateRect("HeaderAccent", canvasRt, new Vector2(0f, 391f), new Vector2(1760f, 4f), AccentLineCol);
        CreateRect("LiveDot", header, new Vector2(-836f, 0f), new Vector2(18f, 18f), new Color(0.18f, 0.88f, 0.45f, 1f));
        CreateText("Title", header, "KITCHEN ORDERS", 38, FontStyle.Bold, TextPrimary, new Vector2(-580f, 0f), new Vector2(460f, 60f), TextAnchor.MiddleLeft);

        overflowText = CreateText("Overflow", header, "", 28, FontStyle.Bold, TimerWarn, new Vector2(360f, 0f), new Vector2(340f, 54f), TextAnchor.MiddleRight);
        var countPill = CreateRect("CountPill", header, new Vector2(735f, 0f), new Vector2(230f, 48f), TableBadgeCol);
        headerCountText = CreateText("CountText", countPill, "ALL CLEAR", 28, FontStyle.Bold, TextPrimary, Vector2.zero, new Vector2(220f, 44f), TextAnchor.MiddleCenter);

        // ---- Empty State
        emptyStateObj = new GameObject("EmptyState", typeof(RectTransform));
        var emptyRt = (RectTransform)emptyStateObj.transform;
        emptyRt.SetParent(canvasRt, false);
        emptyRt.anchoredPosition = new Vector2(0f, -35f);
        emptyRt.sizeDelta = new Vector2(900f, 140f);
        CreateText("EmptyTitle", emptyRt, "NO ACTIVE ORDERS", 46, FontStyle.Bold, TextMuted, new Vector2(0f, 18f), new Vector2(800f, 64f), TextAnchor.MiddleCenter);
        CreateText("EmptySub", emptyRt, "New kitchen orders will appear here automatically", 26, FontStyle.Normal, new Color(0.36f, 0.44f, 0.55f, 1f), new Vector2(0f, -34f), new Vector2(860f, 44f), TextAnchor.MiddleCenter);

        // ---- Pre-build 7 pooled compact horizontal order rows (zero runtime GC!)
        const float RowW = 1712f;
        const float RowH = 108f;
        const float RowGap = 10f;
        const float StartY = 326f;

        for (int i = 0; i < MaxVisibleRows; i++)
        {
            float y = StartY - i * (RowH + RowGap);
            Color rowBgCol = (i % 2 == 0) ? RowBgEven : RowBgOdd;
            var rRt = CreateRect($"OrderRow_{i}", canvasRt, new Vector2(0f, y), new Vector2(RowW, RowH), rowBgCol);

            var r = new LcdRow
            {
                root = rRt.gameObject,
                bg = rRt.GetComponent<Image>(),
            };

            // Left colored status accent bar
            r.accentBar = CreateRect("Accent", rRt, new Vector2(-RowW * 0.5f + 6f, 0f), new Vector2(12f, RowH), StatusPending).GetComponent<Image>();

            // Order #id + Table badge
            r.orderId = CreateText("Id", rRt, "#1", 34, FontStyle.Bold, TextSecondary, new Vector2(-786f, 0f), new Vector2(96f, 56f), TextAnchor.MiddleCenter);
            var tblBg = CreateRect("TableBadge", rRt, new Vector2(-650f, 0f), new Vector2(154f, 58f), TableBadgeCol);
            r.tableText = CreateText("TableText", tblBg, "TBL 1", 30, FontStyle.Bold, TextPrimary, Vector2.zero, new Vector2(146f, 50f), TextAnchor.MiddleCenter);

            // Product icon
            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            var iconRt = (RectTransform)iconGo.transform;
            iconRt.SetParent(rRt, false);
            iconRt.anchoredPosition = new Vector2(-516f, 0f);
            iconRt.sizeDelta = new Vector2(78f, 78f);
            r.icon = iconGo.GetComponent<Image>();
            r.icon.preserveAspect = true;

            // Item name + quantity
            r.itemName = CreateText("ItemName", rRt, "Burger", 36, FontStyle.Bold, TextPrimary, new Vector2(-334f, 18f), new Vector2(260f, 48f), TextAnchor.MiddleLeft);
            r.qtyText  = CreateText("Qty",      rRt, "x1",     34, FontStyle.Bold, QtyGold,     new Vector2(-334f, -24f), new Vector2(120f, 42f), TextAnchor.MiddleLeft);

            // Compact horizontal ingredients / steps strip (middle column)
            r.ingredients = CreateText("Ingredients", rRt, "", 25, FontStyle.Normal, TextSecondary, new Vector2(128f, 0f), new Vector2(650f, 92f), TextAnchor.MiddleLeft);
            r.ingredients.horizontalOverflow = HorizontalWrapMode.Wrap;
            r.ingredients.verticalOverflow = VerticalWrapMode.Truncate;
            r.ingredients.lineSpacing = 1.08f;

            // Live wait timer
            r.timerText = CreateText("Timer", rRt, "0:00", 36, FontStyle.Bold, TextPrimary, new Vector2(548f, 0f), new Vector2(130f, 56f), TextAnchor.MiddleRight);

            // Status pill badge
            var stRt = CreateRect("StatusPill", rRt, new Vector2(732f, 0f), new Vector2(210f, 58f), StatusPending);
            r.statusBg = stRt.GetComponent<Image>();
            r.statusText = CreateText("StatusText", stRt, "PENDING", 27, FontStyle.Bold, Color.white, Vector2.zero, new Vector2(200f, 48f), TextAnchor.MiddleCenter);

            r.root.SetActive(false);
            rows.Add(r);
        }
    }

    // ------------------------------------------------------------------ Live Refresh & Timers
    void Refresh()
    {
        if (!OrderManager.Instance) return;
        var all = OrderManager.Instance.Kitchen.ToList();

        // Play subtle chime when a brand-new order arrives on screen
        bool anyNew = false;
        for (int i = 0; i < all.Count; i++)
            if (seenLines.Add(all[i])) anyNew = true;
        seenLines.RemoveWhere(l => !all.Contains(l));
        if (anyNew) GameAudio.Play(Sfx.Place, transform.position);

        int visible = Mathf.Min(all.Count, MaxVisibleRows);
        if (emptyStateObj) emptyStateObj.SetActive(visible == 0);

        if (headerCountText)
            headerCountText.text = all.Count == 0 ? "ALL CLEAR" : all.Count == 1 ? "1 ACTIVE" : $"{all.Count} ACTIVE";

        int hidden = all.Count - visible;
        if (overflowText)
            overflowText.text = hidden > 0 ? $"+{hidden} more in queue" : "";

        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            if (i >= visible)
            {
                r.line = null;
                r.root.SetActive(false);
                continue;
            }

            var line = all[i];
            r.root.SetActive(true);
            if (r.line != line)
            {
                r.line = line;
                r.lastSec = -1;
                r.lastStatus = (PrepStatus)(-1);

                r.orderId.text = $"#{line.order.id}";
                r.tableText.text = $"TABLE {line.order.table}";
                r.itemName.text = line.product ? line.product.displayName : "Order";
                r.qtyText.text = $"x{line.count}";
                if (r.icon && line.product) r.icon.sprite = line.product.icon;
                r.ingredients.text = FormatRecipeCompact(line.Recipe);
            }
            r.tableText.text = $"TABLE {line.order.table}";      // guests move when it rains
            UpdateRowDynamic(r);
        }
    }

    void Update()
    {
        timerAccum += Time.deltaTime;
        if (timerAccum < 0.25f) return;
        timerAccum = 0f;

        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].line != null && rows[i].root.activeSelf)
                UpdateRowDynamic(rows[i]);
        }
    }

    void UpdateRowDynamic(LcdRow r)
    {
        var line = r.line;
        if (line == null) return;

        var st = line.Status;
        if (st != r.lastStatus)
        {
            r.lastStatus = st;
            (string label, Color col) = st switch
            {
                PrepStatus.InProgress => ("COOKING",   StatusInProgress),
                PrepStatus.Ready      => ("READY",     StatusReady),
                PrepStatus.Delivered  => ("DELIVERED", StatusDelivered),
                _                     => ("PENDING",   StatusPending),
            };
            r.statusText.text = label;
            r.statusBg.color = col;
            r.accentBar.color = col;
        }

        if (st == PrepStatus.Delivered) return;
        int sec = Mathf.Max(0, (int)(Time.time - line.order.acceptedAt));
        if (sec != r.lastSec)
        {
            r.lastSec = sec;
            r.timerText.text = $"{sec / 60}:{sec % 60:00}";
            r.timerText.color = sec >= LateSeconds ? TimerLate : sec >= WarnSeconds ? TimerWarn : TextPrimary;
        }
    }

    string FormatRecipeCompact(Recipe recipe)
    {
        if (!recipe || recipe.steps == null || recipe.steps.Length == 0)
            return "Standard prep";

        if (recipe.steps.Length == 1)
            return recipe.steps[0] ? recipe.steps[0].displayName : "Standard prep";

        // List layers bottom-to-top in compact numbered form: "1 Bottom Bun  ·  2 Cooked Patty  ·  3 Cheese ..."
        sb.Clear();
        for (int i = 0; i < recipe.steps.Length; i++)
        {
            if (!recipe.steps[i]) continue;
            if (sb.Length > 0) sb.Append("  ·  ");
            sb.Append(i + 1).Append(' ').Append(recipe.steps[i].displayName);
        }
        return sb.ToString();
    }

    // ------------------------------------------------------------------ Helpers
    static GameObject MakeBox(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        var col = go.GetComponent<Collider>();
        if (col) Destroy(col);
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    static Material MakeMat(string name, Color color, float metallic, float smoothness, bool emissive = false)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = new Material(shader) { name = name, color = color };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (emissive && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 2.4f);
        }
        return mat;
    }

    static RectTransform CreateRect(string name, RectTransform parent, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        go.GetComponent<Image>().color = color;
        return rt;
    }

    Text CreateText(string name, RectTransform parent, string value, int fontSize, FontStyle style, Color color, Vector2 pos, Vector2 size, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var t = go.GetComponent<Text>();
        t.font = uiFont;
        t.text = value;
        t.fontSize = fontSize;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }
}
