using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Beach Market scooter display in the corner between the Burger Buns (€10) shelf
/// and the front window / red basket stack. Sells the matte Mediterranean low-poly
/// scooter for €1000 and parks the purchased RideableScooter outside Beach Market.
[SelectionBase]
public class ScooterShopDisplay : Interactable
{
    public const float ScooterPrice = 1000f;

    // Verified Beach Market Inside coordinates (X=-4.06 left wall, Z=3.76 front wall,
    // Burger Buns shelf Z<=2.15, Baskets X>=-1.84) — zero overlap or clipping.
    static readonly Vector3 DisplayLocalPos = new Vector3(-2.95f, 0f, 2.90f);
    const float DisplayLocalYaw = 128f;

    // Wooden price sign right beside the mat, facing customers walking in from the aisle/door
    static readonly Vector3 SignLocalPos = new Vector3(-2.38f, 0f, 2.58f);
    const float SignLocalYaw = 135f;

    // Exterior parking spot on the pavement outside Beach Market (clear of sliding doors & flower boxes),
    // pointing along the road and a little away from the shop, so one can ride straight off
    static readonly Vector3 SpawnOutsideLocalPos = new Vector3(-2.15f, 0f, 5.15f);
    const float SpawnOutsideLocalYaw = 62f;

    public const string EditorPreviewName = "EditorPreview";

    [Header("Variation")]
    public ScooterVariant variant = ScooterVariant.OriginalTeal;
    public float scooterPrice = ScooterPrice;
    public string displayName = "Scooter";
    [Tooltip("Side-by-side parking offset index outside the shop so multiple bought scooters don't overlap.")]
    public int parkSlotIndex;

    [Header("In a shop with its own stand (Tech Market)")]
    [Tooltip("The price on the wall. With it, no mat and no wooden sign are made here.")]
    public Text price;
    [Tooltip("Where the scooter waits after it is bought.")]
    public Transform park;
    public string where = "outside Beach Market";
    public Shopkeeper keeper;

    Transform beachMarketRoot;
    GameObject displayScooterGo;
    Collider displayCollider;
    Text signPriceText;
    bool purchased;
    bool built;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void HookSceneLoad()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryInstall();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryInstall();

    /// Fallback for scenes that don't have the display placed yet. In Restaurant.unity the
    /// "Scooter Shop Display" object is a real scene object, so this finds it and skips.
    static void TryInstall()
    {
        if (FindAnyObjectByType<ScooterShopDisplay>()) return;
        var market = GameObject.Find("Beach Market");
        if (!market) return;
        CreateAt(market.transform.Find("Inside") ?? market.transform);
    }

    /// Creates the display object at its verified spot (used by the runtime fallback and the editor placer).
    public static ScooterShopDisplay CreateAt(Transform inside)
    {
        var go = new GameObject("Scooter Shop Display");
        go.layer = GameLayers.World;
        go.transform.SetParent(inside, false);
        go.transform.localPosition = DisplayLocalPos;
        go.transform.localRotation = Quaternion.Euler(0f, DisplayLocalYaw, 0f);
        return go.AddComponent<ScooterShopDisplay>();
    }

    void Awake()
    {
        if (!Application.isPlaying) return;
        // Remove the edit-mode preview if it survived (e.g. Enter Play Mode without scene reload)
        var preview = transform.Find(EditorPreviewName);
        if (preview) Destroy(preview.gameObject);
        if (!beachMarketRoot) beachMarketRoot = FindMarketRoot();
        if (!built) BuildDisplay(transform, runtime: true);
    }

    Transform FindMarketRoot()
    {
        for (var t = transform.parent; t; t = t.parent)
            if (t.name == "Beach Market") return t;
        var market = GameObject.Find("Beach Market");
        return market ? market.transform : transform.root;
    }

    /// Edit-mode only: builds the same visuals under a DontSave child so the display is visible
    /// in Scene view without serialising runtime meshes/materials into the scene file.
    public void BuildEditorPreview()
    {
        if (Application.isPlaying) return;
        var old = transform.Find(EditorPreviewName);
        if (old) DestroyImmediate(old.gameObject);
        var previewGo = new GameObject(EditorPreviewName);
        previewGo.layer = GameLayers.World;
        previewGo.transform.SetParent(transform, false);
        BuildDisplay(previewGo.transform, runtime: false);
        foreach (var t in previewGo.GetComponentsInChildren<Transform>(true))
            t.gameObject.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
    }

    void BuildDisplay(Transform container, bool runtime)
    {
        if (runtime)
        {
            built = true;
            focusRadius = 0.55f;
            reach = 2.8f;
            priority = 1.5f;

            var focusGo = new GameObject("Focus");
            focusGo.transform.SetParent(transform, false);
            focusGo.transform.localPosition = new Vector3(0f, 0.58f, 0f);
            focus = focusGo.transform;
        }

        // ---- Woven display mat with coastal teal trim (1.28m x 0.72m)
        if (!price)
        {
            ScooterVisuals.Box("MatTrim", container, new Vector3(0f, 0.005f, 0f), new Vector3(0.72f, 0.010f, 1.28f), Vector3.zero, ScooterVisuals.MakeMatTrimMat(), GameLayers.World, null);
            ScooterVisuals.Box("MatBase", container, new Vector3(0f, 0.007f, 0f), new Vector3(0.64f, 0.010f, 1.20f), Vector3.zero, ScooterVisuals.MakeMatBaseMat(), GameLayers.World, null);
        }

        // ---- Display Scooter on its kickstand
        var scooterGo = new GameObject("DisplayScooter");
        scooterGo.layer = GameLayers.World;
        scooterGo.transform.SetParent(container, false);
        scooterGo.transform.localPosition = new Vector3(0f, 0.012f, 0f);
        scooterGo.transform.localRotation = Quaternion.identity;

        var rig = ScooterVisuals.Build(scooterGo.transform, GameLayers.World, parkedLean: true, variant: variant);

        if (runtime)
        {
            displayScooterGo = scooterGo;
            glowing = rig.meshes;

            // Solid collider around the display scooter so the player doesn't clip through it
            var box = scooterGo.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.54f, 0f);
            box.size = new Vector3(0.46f, 1.08f, 1.12f);
            displayCollider = box;
        }

        // ---- Wooden Price Sign ("SCOOTER €1000") beside the mat
        if (price) signPriceText = runtime ? price : null;
        else BuildWoodenSign(container, runtime);
    }

    void BuildWoodenSign(Transform container, bool runtime)
    {
        // Sign is a child of the display so it moves with it; its pose relative to the display
        // matches the original Beach Market Inside placement exactly.
        var signRoot = new GameObject("Scooter Price Sign");
        signRoot.layer = GameLayers.World;
        signRoot.transform.SetParent(container, false);
        var inv = Quaternion.Inverse(Quaternion.Euler(0f, DisplayLocalYaw, 0f));
        signRoot.transform.localPosition = inv * (SignLocalPos - DisplayLocalPos);
        signRoot.transform.localRotation = Quaternion.Euler(0f, SignLocalYaw - DisplayLocalYaw, 0f);

        // Dark wood base + upright pole + angled wooden plank
        ScooterVisuals.Cyl("SignBase", signRoot.transform, new Vector3(0f, 0.015f, 0f), 0.13f, 0.03f, Vector3.zero, ScooterVisuals.MakeWoodDarkMat(), GameLayers.World, null);
        ScooterVisuals.Cyl("SignPole", signRoot.transform, new Vector3(0f, 0.42f, 0f), 0.022f, 0.82f, Vector3.zero, ScooterVisuals.MakeWoodDarkMat(), GameLayers.World, null);

        var boardHolder = new GameObject("BoardHolder").transform;
        boardHolder.SetParent(signRoot.transform, false);
        boardHolder.localPosition = new Vector3(0f, 0.86f, 0f);
        boardHolder.localRotation = Quaternion.Euler(-16f, 0f, 0f);

        ScooterVisuals.Box("WoodPlank", boardHolder, Vector3.zero, new Vector3(0.56f, 0.22f, 0.028f), Vector3.zero, ScooterVisuals.MakeWoodPlankMat(), GameLayers.World, null);
        ScooterVisuals.Box("WoodTrimTop", boardHolder, new Vector3(0f,  0.112f, 0f), new Vector3(0.58f, 0.016f, 0.034f), Vector3.zero, ScooterVisuals.MakeWoodDarkMat(), GameLayers.World, null);
        ScooterVisuals.Box("WoodTrimBot", boardHolder, new Vector3(0f, -0.112f, 0f), new Vector3(0.58f, 0.016f, 0.034f), Vector3.zero, ScooterVisuals.MakeWoodDarkMat(), GameLayers.World, null);

        // World-space Canvas facing +Z (front of plank toward customer)
        var canvasGo = new GameObject("SignCanvas");
        canvasGo.transform.SetParent(boardHolder, false);
        canvasGo.transform.localPosition = new Vector3(0f, 0f, 0.016f);
        canvasGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        canvasGo.transform.localScale = Vector3.one * 0.001f;

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rt = canvasGo.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(540f, 200f);

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

        var titleGo = new GameObject("Title");
        titleGo.transform.SetParent(canvasGo.transform, false);
        var titleRt = titleGo.AddComponent<RectTransform>();
        titleRt.anchoredPosition = new Vector2(0f, 44f);
        titleRt.sizeDelta = new Vector2(520f, 84f);
        var titleTxt = titleGo.AddComponent<Text>();
        titleTxt.font = font;
        titleTxt.text = ScooterVisuals.SignTitle(variant);
        titleTxt.fontSize = 62;
        titleTxt.fontStyle = FontStyle.Bold;
        titleTxt.alignment = TextAnchor.MiddleCenter;
        titleTxt.color = new Color(0.96f, 0.93f, 0.86f, 1f);

        var priceGo = new GameObject("Price");
        priceGo.transform.SetParent(canvasGo.transform, false);
        var priceRt = priceGo.AddComponent<RectTransform>();
        priceRt.anchoredPosition = new Vector2(0f, -42f);
        priceRt.sizeDelta = new Vector2(520f, 90f);
        signPriceText = priceGo.AddComponent<Text>();
        signPriceText.font = font;
        signPriceText.text = "€" + Mathf.RoundToInt(EffectivePrice());
        signPriceText.fontSize = 74;
        signPriceText.fontStyle = FontStyle.Bold;
        signPriceText.alignment = TextAnchor.MiddleCenter;
        signPriceText.color = new Color(1f, 0.84f, 0.35f, 1f);
        if (!runtime) signPriceText = null;
    }

    public override bool ClickToo => true;

    float EffectivePrice() => scooterPrice > 0f ? scooterPrice : ScooterVisuals.DefaultPrice(variant);

    string EffectiveName() => string.IsNullOrEmpty(displayName) || displayName == "Scooter"
        ? ScooterVisuals.FriendlyName(variant)
        : displayName;

    public override string Prompt(PlayerInteractor player)
    {
        if (purchased) return null;
        float cost = EffectivePrice();
        string label = EffectiveName();
        float money = RestaurantEconomy.Instance ? RestaurantEconomy.Instance.Balance : 0f;
        return money + 0.001f >= cost
            ? $"Buy {label} — €{Mathf.RoundToInt(cost)}"
            : $"Need €{Mathf.RoundToInt(cost)} to buy {label}";
    }

    public override bool Usable(PlayerInteractor player)
    {
        if (purchased) return false;
        return RestaurantEconomy.Instance && RestaurantEconomy.Instance.Balance + 0.001f >= EffectivePrice();
    }

    public override void Interact(PlayerInteractor player)
    {
        if (purchased) return;
        float cost = EffectivePrice();
        string label = EffectiveName();
        var econ = RestaurantEconomy.Instance;
        if (!econ || econ.Balance + 0.001f < cost)
        {
            GameAudio.Play(Sfx.No, Focus);
            GameUI.Say($"Need €{Mathf.RoundToInt(cost)} to buy {label}");
            return;
        }

        econ.Add(-cost);
        MarkSold();

        GameAudio.Play(Sfx.Cash, Focus);
        GameUI.Say($"{label} bought! Parked {where}");
        if (keeper) keeper.Thank();

        SpawnPurchasedScooter();
    }

    public bool Sold => purchased;

    /// Takes the scooter off its stand; also for one that was bought in a saved game.
    public void MarkSold()
    {
        purchased = true;
        if (displayScooterGo) displayScooterGo.SetActive(false);
        if (displayCollider) displayCollider.enabled = false;
        glowing = new MeshFilter[0];

        if (signPriceText)
        {
            signPriceText.text = "SOLD!";
            signPriceText.color = new Color(0.17f, 0.70f, 0.64f, 1f);
        }
    }

    void SpawnPurchasedScooter()
    {
        Vector3 worldPos;
        Quaternion worldRot;
        if (park)
        {
            worldPos = park.position + park.right * (parkSlotIndex * 0.95f);
            worldRot = park.rotation;
        }
        else if (beachMarketRoot)
        {
            worldPos = beachMarketRoot.TransformPoint(SpawnOutsideLocalPos);
            worldRot = beachMarketRoot.rotation * Quaternion.Euler(0f, SpawnOutsideLocalYaw, 0f);
        }
        else
        {
            worldPos = transform.position + transform.forward * 4f;
            worldRot = transform.rotation;
        }

        // Snap cleanly onto the pavement outside Beach Market
        if (Physics.Raycast(worldPos + Vector3.up * 2.5f, Vector3.down, out var hit, 8f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
            worldPos.y = hit.point.y;

        RideableScooter.Create(worldPos, worldRot, variant);
    }
}

