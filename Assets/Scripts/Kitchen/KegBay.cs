using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Under-counter Beer Keg Bay directly beneath the existing Beer Tap.
/// - Starts with 1 full keg (20/20) seated and connected.
/// - Allows disconnecting the coupler/hose at any time (blocks pouring immediately), removing the keg,
///   disposing empty kegs in TrashBin, and bringing fresh kegs from the store room (Keg Corner) or DeliveryVan.
/// - Displays a compact warm espresso-brown & cream circular Beer-Level Icon right beside the Beer Tap.
public class KegBay : Interactable
{
    public static KegBay Instance { get; private set; }

    public DrinkStation tap;
    public Supply beerSupply;

    public BeerKeg SeatedKeg { get; private set; }
    public bool Connected { get; private set; }
    public int Pours => (SeatedKeg && Connected) ? SeatedKeg.pours : 0;
    public bool CanPour => SeatedKeg != null && Connected && !SeatedKeg.IsEmpty;

    public string BlockedPrompt =>
        !SeatedKeg ? "No beer keg — bring one from store room"
        : !Connected ? "Connect the beer keg under the tap"
        : "Beer keg empty — swap keg under tap";

    public static int ConnectedPours(Supply s) =>
        Instance && s && Instance.beerSupply == s && Instance.SeatedKeg && Instance.Connected
            ? Instance.SeatedKeg.pours
            : 0;

    Transform baySeat;
    Transform couplerPivot;
    readonly List<Transform> hoseSegments = new List<Transform>();
    Vector3 hoseAnchorTop;

    // Warm Mediterranean Espresso & Cream Tap-Side Badge UI
    Image badgeRing, badgeLiquid, badgeFoam, badgeEmptyX, badgePillBg;
    Text badgeCount, badgeStatus;
    RectTransform badgeRoot;
    float pulseClock;
    bool busy;

    static readonly Color EspressoBg  = new Color(0.29f, 0.17f, 0.10f, 0.98f);
    static readonly Color EspressoDk  = new Color(0.21f, 0.12f, 0.07f, 1.00f);
    static readonly Color CreamCol    = new Color(0.95f, 0.90f, 0.79f, 1.00f);
    static readonly Color BeerGold    = new Color(0.90f, 0.61f, 0.17f, 1.00f);
    static readonly Color FoamCream   = new Color(1.00f, 0.97f, 0.89f, 1.00f);
    static readonly Color OliveGreen  = new Color(0.42f, 0.62f, 0.32f, 1.00f);
    static readonly Color WarmOchre   = new Color(0.85f, 0.54f, 0.17f, 1.00f);
    static readonly Color Terracotta  = new Color(0.78f, 0.29f, 0.21f, 1.00f);

    static Sprite circleSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void HookSceneLoad()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AttachToBeerTap();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachToBeerTap();

    static void AttachToBeerTap()
    {
        var tapGo = GameObject.Find("Beer Tap");
        if (!tapGo) return;
        var drinkStation = tapGo.GetComponent<DrinkStation>();
        if (!drinkStation) return;
        if (tapGo.GetComponentInChildren<KegBay>()) return;

        var bayGo = new GameObject("Keg Bay");
        bayGo.transform.SetParent(tapGo.transform, false);
        bayGo.transform.localPosition = Vector3.zero;
        var bay = bayGo.AddComponent<KegBay>();
        bay.tap = drinkStation;
        drinkStation.Keg = bay;
    }

    void Start()
    {
        Instance = this;
        if (!tap) tap = GetComponentInParent<DrinkStation>();
        if (tap) tap.Keg = this;

        if (tap && tap.drink && tap.drink.product)
            beerSupply = StockManager.Of(tap.drink.product);

        focusRadius = 0.32f;
        reach = 2.6f;

        HideLegacyBeerStockTag();
        BuildBayHardware();
        BuildTapLevelBadge();

        // in the game of a friend the keg itself comes from the host, this one only knows how much is in it
        if (Coop.IsGuest)
        {
            told = BeerKeg.Create(baySeat.position, baySeat.rotation);
            told.gameObject.SetActive(false);
            RefreshBadge();
            return;
        }

        // Start a fresh session with 1 full keg (20/20) already seated & connected under the tap!
        int cap = beerSupply && beerSupply.perPack > 0 ? beerSupply.perPack : BeerKeg.DefaultCapacity;
        if (beerSupply && StockManager.Instance && StockManager.Instance.Portions(beerSupply) >= cap)
            StockManager.Use(beerSupply, cap * beerSupply.pieces);

        var startKeg = BeerKeg.Create(baySeat.position, baySeat.rotation, cap, cap);
        SeatKegImmediate(startKeg, connect: true);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (tap && tap.Keg == this) tap.Keg = null;
    }

    void HideLegacyBeerStockTag()
    {
        // Hide the old Stock Beer Keg sign on Beer Tap so it doesn't overlap our warm circular KegLevelBadge
        var oldTag = GameObject.Find("Stock Beer Keg");
        if (oldTag) oldTag.SetActive(false);
    }

    BeerKeg told;

    /// In the game of a friend: what the host says about it.
    public void Told(bool seated, bool connected, int pours, int capacity)
    {
        if (!told) return;
        SeatedKeg = seated ? told : null;
        Connected = connected;
        told.capacity = Mathf.Max(1, capacity);
        told.pours = pours;
        RefreshBadge();
    }

    /// As it was saved: so many beers left, or no keg at all below zero.
    public void Restore(int pours)
    {
        if (pours < 0)
        {
            if (SeatedKeg) Destroy(SeatedKeg.gameObject);
            SeatedKeg = null;
            Connected = false;
        }
        else if (SeatedKeg) SeatedKeg.SetPours(pours);
        RefreshBadge();
    }

    // ------------------------------------------------------------------ Pour Draw (Called by DrinkStation)
    public bool Draw()
    {
        if (!CanPour) return false;
        if (!SeatedKeg.ConsumeOne()) return false;
        RefreshBadge();

        if (SeatedKeg.pours == 4)
        {
            Coop.SayToAll("Beer keg running low (4 pints left)", Sfx.Bell);
        }
        else if (SeatedKeg.pours == 0)
        {
            Coop.SayToAll("Beer keg is empty! Swap the keg under the tap", Sfx.No);
        }
        return true;
    }

    // ------------------------------------------------------------------ Interactable (Under-Counter Bay)
    // Positioned at the open front of the bay beneath the Beer Tap (floor is y = -0.90m relative to Beer Tap at 0.96m)
    public override Vector3 Focus => transform.TransformPoint(new Vector3(0f, -0.50f, -0.18f));
    public override bool ClickToo => true;

    public override bool Takes(Carryable item)
    {
        if (busy || SeatedKeg || !item) return false;
        if (item.TryGetComponent(out BeerKeg keg)) return !keg.IsEmpty;
        if (item.TryGetComponent(out SupplyBox box)) return IsFreshBeerKegBox(box);
        return false;
    }

    public override string Prompt(PlayerInteractor p)
    {
        if (busy) return null;

        if (SeatedKeg)
        {
            if (Connected)
            {
                if (!p.HandFree) return "Free your hand to disconnect keg";
                return SeatedKeg.IsEmpty ? "Disconnect Empty Keg" : $"Disconnect Beer Keg ({SeatedKeg.pours}/{SeatedKeg.capacity})";
            }
            // Seated & Disconnected -> ready to remove!
            if (!p.CanTake(SeatedKeg.Item)) return "Needs both hands to remove keg";
            return SeatedKeg.IsEmpty ? "Remove Empty Keg" : $"Remove Beer Keg ({SeatedKeg.pours}/{SeatedKeg.capacity})";
        }

        // Bay is empty -> accept a carried BeerKeg or delivered Beer Keg SupplyBox
        var heldKeg = p.Holds<BeerKeg>();
        if (heldKeg)
            return heldKeg.IsEmpty ? "Keg is empty — throw in trash" : $"Connect Beer Keg ({heldKeg.pours}/{heldKeg.capacity})";

        var heldBox = p.Holds<SupplyBox>();
        if (heldBox && IsFreshBeerKegBox(heldBox))
            return "Connect Fresh Beer Keg";

        return "Empty keg bay — bring a keg from store room";
    }

    public override bool Usable(PlayerInteractor p)
    {
        if (busy) return false;
        if (SeatedKeg)
            return Connected ? p.HandFree : p.CanTake(SeatedKeg.Item);

        var heldKeg = p.Holds<BeerKeg>();
        if (heldKeg) return !heldKeg.IsEmpty;

        var heldBox = p.Holds<SupplyBox>();
        return heldBox && IsFreshBeerKegBox(heldBox);
    }

    public override void Interact(PlayerInteractor p)
    {
        if (!Usable(p)) return;

        // 1) Disconnect seated keg
        if (SeatedKeg && Connected)
        {
            Connected = false;
            GameAudio.Play(Sfx.Click, couplerPivot.position);
            RefreshBadge();
            return;
        }

        // 2) Remove disconnected keg into player's hands
        if (SeatedKeg && !Connected)
        {
            var keg = SeatedKeg;
            SeatedKeg = null;
            keg.Seated = false;
            keg.Item.Pin(false);
            if (p.Give(keg.Item))
                GameAudio.Play(Sfx.Keg, baySeat.position);
            else
            {
                // Fallback: re-seat if hands unexpectedly full
                SeatedKeg = keg;
                keg.Seated = true;
                keg.Item.Pin(true);
            }
            RefreshBadge();
            return;
        }

        // 3) Connect a carried physical BeerKeg
        var carriedKeg = p.Holds<BeerKeg>();
        if (carriedKeg && !carriedKeg.IsEmpty)
        {
            p.Take(carriedKeg.Item);
            StartCoroutine(SlideAndConnect(carriedKeg));
            return;
        }

        // 4) Connect a freshly delivered Beer Keg SupplyBox directly from DeliveryVan!
        var carriedBox = p.Holds<SupplyBox>();
        if (carriedBox && IsFreshBeerKegBox(carriedBox))
        {
            p.Take(carriedBox.Item);
            Vector3 spawnPos = carriedBox.transform.position;
            Quaternion spawnRot = carriedBox.transform.rotation;
            int cap = beerSupply && beerSupply.perPack > 0 ? beerSupply.perPack : BeerKeg.DefaultCapacity;
            Destroy(carriedBox.gameObject);
            var fresh = BeerKeg.Create(spawnPos, spawnRot, cap, cap);
            StartCoroutine(SlideAndConnect(fresh));
        }
    }

    bool IsFreshBeerKegBox(SupplyBox box) =>
        box && !box.flaps && box.cargo != null && box.cargo.Count > 0 && box.cargo[0].supply != null && box.cargo[0].supply.keg;

    void SeatKegImmediate(BeerKeg keg, bool connect)
    {
        SeatedKeg = keg;
        keg.Seated = true;
        keg.Item.Pin(true);
        keg.transform.SetPositionAndRotation(baySeat.position, baySeat.rotation);
        Connected = connect;
        RefreshBadge();
    }

    IEnumerator SlideAndConnect(BeerKeg keg)
    {
        busy = true;
        keg.Seated = true;
        keg.Item.Pin(true);
        yield return StartCoroutine(SupplyBox.Hop(keg.transform, baySeat.position, baySeat.rotation, 1f, 0.06f, 0.35f));
        SeatedKeg = keg;
        Connected = true;
        GameAudio.Play(Sfx.Keg, baySeat.position);
        GameAudio.Play(Sfx.Click, couplerPivot.position);
        busy = false;
        RefreshBadge();
    }

    // ------------------------------------------------------------------ Under-Counter Coupler & Curved Hose Hardware
    void BuildBayHardware()
    {
        // Floor is at y = 0.06m (Beer Tap is at y = 0.96m -> local y = -0.90m + 0.028m floor tray = -0.872m)
        baySeat = new GameObject("KegSeat").transform;
        baySeat.SetParent(transform, false);
        baySeat.localPosition = new Vector3(0f, -0.872f, 0.02f);
        baySeat.localRotation = Quaternion.identity;

        hoseAnchorTop = new Vector3(0f, -0.02f, 0.03f);

        Material matBrass  = MakeMat("CouplerBrass",  new Color(0.71f, 0.54f, 0.22f), 0.35f, 0.40f);
        Material matRubber = MakeMat("CouplerRubber", new Color(0.17f, 0.17f, 0.16f), 0.00f, 0.18f);
        Material matSteel  = MakeMat("CouplerSteel",  new Color(0.45f, 0.48f, 0.51f), 0.25f, 0.30f);

        // Matte brass Sankey coupler + black handle lever
        couplerPivot = new GameObject("SankeyCoupler").transform;
        couplerPivot.SetParent(transform, false);
        couplerPivot.localPosition = new Vector3(0f, -0.302f, 0.02f);

        AddPart(PrimitiveType.Cylinder, "CouplerBody",   couplerPivot, new Vector3(0f, 0.035f, 0f), new Vector3(0.074f, 0.036f, 0.074f), matBrass);
        AddPart(PrimitiveType.Cube,     "CouplerHandle", couplerPivot, new Vector3(0.062f, 0.060f, 0f), new Vector3(0.095f, 0.020f, 0.022f), matRubber, Quaternion.Euler(0f, 0f, 14f));
        AddPart(PrimitiveType.Cylinder, "TopFitting",    couplerPivot, new Vector3(0f, 0.082f, 0f), new Vector3(0.032f, 0.020f, 0.032f), matSteel);

        // 8-segment dynamic curved matte dark rubber hose from coupler up into the granite counter
        hoseSegments.Clear();
        for (int i = 0; i < 8; i++)
        {
            var seg = AddPart(PrimitiveType.Cylinder, $"HoseSeg_{i}", transform, Vector3.zero, new Vector3(0.020f, 0.03f, 0.020f), matRubber);
            hoseSegments.Add(seg.transform);
        }
        UpdateCouplerAndHose(1f);
    }

    void Update()
    {
        // Smoothly animate Sankey coupler & rubber hose between connected (on keg) and disconnected (tucked under counter)
        Vector3 targetPos = Connected ? new Vector3(0f, -0.302f, 0.02f) : new Vector3(0.11f, -0.165f, 0.08f);
        Quaternion targetRot = Connected ? Quaternion.identity : Quaternion.Euler(22f, 0f, -35f);
        if (couplerPivot)
        {
            float k = 1f - Mathf.Exp(-12f * Time.deltaTime);
            couplerPivot.localPosition = Vector3.Lerp(couplerPivot.localPosition, targetPos, k);
            couplerPivot.localRotation = Quaternion.Slerp(couplerPivot.localRotation, targetRot, k);
            UpdateCouplerAndHose(k);
        }

        // Gentle warm pulse on the tap-side badge when low (<= 4 pints), empty, or disconnected
        if (badgeRoot)
        {
            bool alert = !CanPour || (SeatedKeg && SeatedKeg.pours <= 4);
            if (alert)
            {
                pulseClock += Time.deltaTime * 4.5f;
                float s = 1f + 0.045f * Mathf.Sin(pulseClock);
                badgeRoot.localScale = Vector3.one * (0.00055f * s);
            }
            else
            {
                pulseClock = 0f;
                badgeRoot.localScale = Vector3.one * 0.00055f;
            }
        }
    }

    void UpdateCouplerAndHose(float _)
    {
        if (!couplerPivot || hoseSegments.Count == 0) return;
        Vector3 p0 = couplerPivot.localPosition + couplerPivot.localRotation * new Vector3(0f, 0.095f, 0f);
        Vector3 p3 = hoseAnchorTop;
        Vector3 p1 = p0 + new Vector3(-0.07f, 0.08f, 0.05f);
        Vector3 p2 = p3 + new Vector3( 0.05f, -0.07f, 0.05f);

        int n = hoseSegments.Count;
        Vector3 prev = p0;
        for (int i = 0; i < n; i++)
        {
            float t = (i + 1f) / n;
            float u = 1f - t;
            Vector3 cur = (u * u * u) * p0 + (3f * u * u * t) * p1 + (3f * u * t * t) * p2 + (t * t * t) * p3;
            Vector3 mid = (prev + cur) * 0.5f;
            Vector3 diff = cur - prev;
            float len = Mathf.Max(0.005f, diff.magnitude);
            var seg = hoseSegments[i];
            seg.localPosition = mid;
            seg.localRotation = Quaternion.FromToRotation(Vector3.up, diff / len);
            seg.localScale = new Vector3(0.020f, len * 0.56f, 0.020f);
            prev = cur;
        }
    }

    // ------------------------------------------------------------------ Warm Espresso & Cream Tap-Side Beer-Level Badge
    void BuildTapLevelBadge()
    {
        EnsureCircleSprite();
        Font font = FindGameFont();

        var canvasGo = new GameObject("KegLevelBadge", typeof(RectTransform), typeof(Canvas));
        canvasGo.transform.SetParent(transform, false);
        badgeRoot = (RectTransform)canvasGo.transform;
        // Mounted cleanly to the right of the Beer Tap column, facing -Z toward the bartender
        badgeRoot.localPosition = new Vector3(0.21f, 0.25f, -0.03f);
        badgeRoot.localRotation = Quaternion.identity;
        badgeRoot.localScale = Vector3.one * 0.00055f;
        badgeRoot.sizeDelta = new Vector2(260f, 340f);
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

        // Outer espresso rim + crisp warm cream border + espresso interior (matches 'Take a mug first'!)
        MakeUiImg("Rim",    badgeRoot, Vector2.zero, new Vector2(268f, 348f), EspressoDk, null);
        MakeUiImg("Border", badgeRoot, Vector2.zero, new Vector2(256f, 336f), CreamCol,   null);
        MakeUiImg("CardBg", badgeRoot, Vector2.zero, new Vector2(244f, 324f), EspressoBg, null);

        // Circular progress ring + dark circle backing
        MakeUiImg("RingBg", badgeRoot, new Vector2(0f, 52f), new Vector2(182f, 182f), EspressoDk, circleSprite);
        badgeRing = MakeUiImg("RingFill", badgeRoot, new Vector2(0f, 52f), new Vector2(174f, 174f), OliveGreen, circleSprite);
        badgeRing.type = Image.Type.Filled;
        badgeRing.fillMethod = Image.FillMethod.Radial360;
        badgeRing.fillOrigin = (int)Image.Origin360.Top;
        badgeRing.fillClockwise = true;
        MakeUiImg("InnerDisk", badgeRoot, new Vector2(0f, 52f), new Vector2(150f, 150f), EspressoBg, circleSprite);

        // Keg silhouette inside the circle with dynamic beer liquid + cream foam!
        MakeUiImg("KegFrame",   badgeRoot, new Vector2(0f, 49f), new Vector2(76f, 96f), CreamCol,   null);
        MakeUiImg("KegInner",   badgeRoot, new Vector2(0f, 49f), new Vector2(68f, 88f), EspressoDk, null);
        MakeUiImg("KegCoupler", badgeRoot, new Vector2(0f, 101f), new Vector2(28f, 12f), BeerGold, null);

        badgeLiquid = MakeUiImg("BeerLiquid", badgeRoot, new Vector2(0f, 49f), new Vector2(62f, 82f), BeerGold, null);
        badgeLiquid.type = Image.Type.Filled;
        badgeLiquid.fillMethod = Image.FillMethod.Vertical;
        badgeLiquid.fillOrigin = (int)Image.OriginVertical.Bottom;

        badgeFoam = MakeUiImg("BeerFoam", badgeRoot, new Vector2(0f, 84f), new Vector2(62f, 10f), FoamCream, null);

        // Keg ribs
        MakeUiImg("Rib1", badgeRoot, new Vector2(0f, 70f), new Vector2(82f, 4f), CreamCol, null);
        MakeUiImg("Rib2", badgeRoot, new Vector2(0f, 28f), new Vector2(82f, 4f), CreamCol, null);

        // Empty / Disconnected crisp terracotta X overlay
        var xGo = new GameObject("EmptyX", typeof(RectTransform), typeof(Image));
        var xRt = (RectTransform)xGo.transform;
        xRt.SetParent(badgeRoot, false);
        xRt.anchoredPosition = new Vector2(0f, 49f);
        xRt.sizeDelta = new Vector2(54f, 10f);
        xRt.localRotation = Quaternion.Euler(0f, 0f, 45f);
        badgeEmptyX = xGo.GetComponent<Image>();
        badgeEmptyX.color = Terracotta;
        var x2 = MakeUiImg("EmptyX2", xRt, Vector2.zero, new Vector2(54f, 10f), Terracotta, null);
        x2.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);

        // Remaining pints count ("20 / 20")
        badgeCount = MakeUiText("Count", badgeRoot, font, "20 / 20", 34, CreamCol, new Vector2(0f, -66f), new Vector2(220f, 44f));

        // Compact warm status pill ("READY" / "HALF KEG" / "LOW BEER" / "SWAP KEG" / "UNPLUGGED")
        MakeUiImg("PillBorder", badgeRoot, new Vector2(0f, -118f), new Vector2(208f, 48f), CreamCol, null);
        badgePillBg = MakeUiImg("PillBg", badgeRoot, new Vector2(0f, -118f), new Vector2(200f, 40f), OliveGreen, null);
        badgeStatus = MakeUiText("Status", badgePillBg.rectTransform, font, "READY", 22, FoamCream, Vector2.zero, new Vector2(194f, 36f));
    }

    void RefreshBadge()
    {
        if (!badgeCount) return;

        int pours = SeatedKeg ? SeatedKeg.pours : 0;
        int cap = SeatedKeg ? SeatedKeg.capacity : BeerKeg.DefaultCapacity;
        float fill = (SeatedKeg && Connected && cap > 0) ? Mathf.Clamp01((float)pours / cap) : 0f;

        Color accent;
        string status;
        if (!SeatedKeg)
        {
            accent = Terracotta;
            status = "NO KEG";
        }
        else if (!Connected)
        {
            accent = Terracotta;
            status = "UNPLUGGED";
        }
        else if (pours <= 0)
        {
            accent = Terracotta;
            status = "SWAP KEG";
        }
        else if (pours <= 4)
        {
            accent = WarmOchre;
            status = "LOW BEER";
        }
        else if (pours <= cap / 2)
        {
            accent = WarmOchre;
            status = "HALF KEG";
        }
        else
        {
            accent = OliveGreen;
            status = "READY";
        }

        badgeCount.text = SeatedKeg ? $"{pours} / {cap}" : $"0 / {cap}";
        badgeStatus.text = status;
        badgePillBg.color = accent;
        badgeRing.color = accent;
        badgeRing.fillAmount = fill > 0f ? fill : 1f;

        bool hasFlow = CanPour;
        badgeLiquid.fillAmount = fill;
        badgeLiquid.color = pours <= 4 ? WarmOchre : BeerGold;
        badgeFoam.gameObject.SetActive(hasFlow && fill > 0.06f);
        if (hasFlow)
            badgeFoam.rectTransform.anchoredPosition = new Vector2(0f, 8f + 82f * fill - 4f);

        badgeEmptyX.gameObject.SetActive(!hasFlow);
    }

    // ------------------------------------------------------------------ Helpers
    static GameObject AddPart(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot ?? Quaternion.identity;
        go.transform.localScale = scale;
        var c = go.GetComponent<Collider>();
        if (c) Destroy(c);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    static Material MakeMat(string name, Color color, float metallic, float smoothness)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = new Material(shader) { name = name, color = color };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        return mat;
    }

    static Image MakeUiImg(string name, RectTransform parent, Vector2 pos, Vector2 size, Color color, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.color = color;
        if (sprite) img.sprite = sprite;
        return img;
    }

    static Text MakeUiText(string name, RectTransform parent, Font font, string text, int size, Color color, Vector2 pos, Vector2 box)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        var t = go.GetComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = FontStyle.Bold;
        t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        return t;
    }

    static Font FindGameFont()
    {
        var anyText = FindAnyObjectByType<Text>();
        return (anyText && anyText.font) ? anyText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    static void EnsureCircleSprite()
    {
        if (circleSprite) return;
        const int S = 128;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        var pixels = new Color32[S * S];
        float c = (S - 1) * 0.5f;
        float r = S * 0.48f;
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                float a = Mathf.Clamp01(r - d + 0.5f);
                pixels[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        circleSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
    }
}
