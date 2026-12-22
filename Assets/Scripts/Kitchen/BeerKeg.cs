using UnityEngine;

/// A physical, two-handed beer keg that can be seated in KegBay, carried around, set down, stored on Keg Corner,
/// or thrown into TrashBin once empty (0/20). Preserves remaining pours when carried.
[RequireComponent(typeof(Carryable))]
public class BeerKeg : Interactable
{
    public const int DefaultCapacity = 20;

    public int capacity = DefaultCapacity;
    public int pours = DefaultCapacity;
    public bool Seated { get; set; }
    public bool IsEmpty => pours <= 0;
    public float Fill01 => capacity > 0 ? Mathf.Clamp01((float)pours / capacity) : 0f;
    public Carryable Item { get; private set; }

    Renderer bandRenderer, stripeRenderer;
    GameObject emptyCap;

    // Matte Mediterranean materials matching the game's worn shaders (zero glossy chrome glare)
    static Material matPewter, matPewterDark, matAmber, matEmptyTan, matCream, matFoam, matTerracotta;

    public static BeerKeg Create(Vector3 position, Quaternion rotation, int initialPours = DefaultCapacity, int cap = DefaultCapacity)
    {
        EnsureMaterials();
        var go = new GameObject("Physical Beer Keg");
        go.layer = GameLayers.Carryable;
        go.transform.SetPositionAndRotation(position, rotation);

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 4.5f;
        rb.linearDamping = 1.2f;
        rb.angularDamping = 2.0f;

        var col = go.AddComponent<CapsuleCollider>();
        col.radius = 0.20f;
        col.height = 0.57f;
        col.center = new Vector3(0f, 0.285f, 0f);

        var carry = go.AddComponent<Carryable>();
        carry.displayName = "Beer Keg";
        carry.radius = 0.20f;
        carry.height = 0.57f;
        carry.bulky = true;
        carry.returnDelay = 0f;

        var visual = new GameObject("Visual").transform;
        visual.SetParent(go.transform, false);
        carry.visual = visual;

        var keg = go.AddComponent<BeerKeg>();
        keg.capacity = Mathf.Max(1, cap);
        keg.pours = Mathf.Clamp(initialPours, 0, keg.capacity);
        keg.focusRadius = 0.24f;
        keg.reach = 2.4f;
        keg.BuildMesh(visual);
        keg.glowing = visual.GetComponentsInChildren<MeshFilter>(true);
        keg.RefreshVisual();
        return keg;
    }

    void Awake() => Item = GetComponent<Carryable>();

    public bool ConsumeOne()
    {
        if (pours <= 0) return false;
        pours--;
        RefreshVisual();
        return true;
    }

    public void SetPours(int value)
    {
        pours = Mathf.Clamp(value, 0, capacity);
        RefreshVisual();
    }

    public void RefreshVisual()
    {
        if (!Item) Item = GetComponent<Carryable>();
        bool empty = IsEmpty;
        if (Item)
        {
            Item.disposable = empty;
            Item.displayName = empty ? "Empty Beer Keg" : $"Beer Keg ({pours}/{capacity})";
        }
        if (bandRenderer) bandRenderer.sharedMaterial = empty ? matEmptyTan : matAmber;
        if (stripeRenderer) stripeRenderer.sharedMaterial = empty ? matEmptyTan : matAmber;
        if (emptyCap) emptyCap.SetActive(empty);
    }

    // ------------------------------------------------------------------ Interactable (when standing free on floor)
    public override Vector3 Focus => transform.position + transform.up * 0.29f;
    public override bool ClickToo => true;

    public override string Prompt(PlayerInteractor p)
    {
        if (Seated || !Item || !Item.IsFree) return null;
        return p.CanTake(Item)
            ? $"Pick up {Item.displayName}"
            : "Needs both hands, put everything else down first";
    }

    public override bool Usable(PlayerInteractor p) => !Seated && Item && Item.IsFree && p.CanTake(Item);

    public override void Interact(PlayerInteractor p)
    {
        if (!Usable(p)) return;
        if (p.Give(Item)) GameAudio.Play(Sfx.Keg, transform.position);
    }

    // ------------------------------------------------------------------ Stylized Matte Low-Poly Keg Mesh (0.40m D x 0.57m H)
    void BuildMesh(Transform parent)
    {
        // Lower & upper matte pewter barrel sections + rolling chimes
        AddCyl("LowerBody",  parent, new Vector3(0f, 0.100f, 0f), 0.194f, 0.200f, matPewter);
        AddCyl("ChimeBot",   parent, new Vector3(0f, 0.032f, 0f), 0.202f, 0.056f, matPewter);
        AddCyl("RibLow",     parent, new Vector3(0f, 0.175f, 0f), 0.208f, 0.030f, matPewter);
        AddCyl("UpperBody",  parent, new Vector3(0f, 0.465f, 0f), 0.194f, 0.170f, matPewter);
        AddCyl("RibHigh",    parent, new Vector3(0f, 0.395f, 0f), 0.208f, 0.030f, matPewter);
        AddCyl("ChimeTop",   parent, new Vector3(0f, 0.540f, 0f), 0.202f, 0.060f, matPewter);
        AddCyl("TopRecess",  parent, new Vector3(0f, 0.520f, 0f), 0.176f, 0.018f, matPewterDark);
        AddCyl("ValveSpear", parent, new Vector3(0f, 0.545f, 0f), 0.042f, 0.040f, matPewterDark);

        // Center brewery band (swaps between warm golden-amber when full and dusty tan when empty)
        bandRenderer = AddCyl("Band", parent, new Vector3(0f, 0.285f, 0f), 0.199f, 0.185f, matAmber).GetComponent<Renderer>();

        // Front warm cream brewery label + beer stripe + foam cap (facing -Z toward bartender)
        AddBox("Label",  parent, new Vector3(0f, 0.285f, -0.198f), new Vector3(0.175f, 0.135f, 0.012f), matCream);
        stripeRenderer = AddBox("Stripe", parent, new Vector3(0f, 0.278f, -0.205f), new Vector3(0.135f, 0.082f, 0.005f), matAmber).GetComponent<Renderer>();
        AddBox("Foam",   parent, new Vector3(0f, 0.324f, -0.206f), new Vector3(0.135f, 0.022f, 0.006f), matFoam);

        // Two side grip cutouts on the top rim
        AddBox("GripL", parent, new Vector3(-0.188f, 0.542f, 0f), new Vector3(0.028f, 0.026f, 0.082f), matPewterDark);
        AddBox("GripR", parent, new Vector3( 0.188f, 0.542f, 0f), new Vector3(0.028f, 0.026f, 0.082f), matPewterDark);

        // Muted terracotta empty cap shown only when pours == 0
        emptyCap = AddCyl("EmptyCap", parent, new Vector3(0f, 0.566f, 0f), 0.048f, 0.026f, matTerracotta);
        emptyCap.SetActive(false);
    }

    static GameObject AddCyl(string name, Transform parent, Vector3 pos, float radius, float height, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.layer = GameLayers.Carryable;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
        var c = go.GetComponent<Collider>();
        if (c) Destroy(c);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    static GameObject AddBox(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.layer = GameLayers.Carryable;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        var c = go.GetComponent<Collider>();
        if (c) Destroy(c);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    static void EnsureMaterials()
    {
        if (matPewter) return;
        matPewter     = MakeMat("KegMattePewter",    new Color(0.66f, 0.68f, 0.71f), 0.22f, 0.30f);
        matPewterDark = MakeMat("KegMattePewterDk",  new Color(0.43f, 0.46f, 0.49f), 0.25f, 0.28f);
        matAmber      = MakeMat("KegWarmAmber",      new Color(0.88f, 0.59f, 0.16f), 0.00f, 0.30f);
        matEmptyTan   = MakeMat("KegEmptyTan",       new Color(0.59f, 0.54f, 0.47f), 0.00f, 0.22f);
        matCream      = MakeMat("KegWarmCream",      new Color(0.95f, 0.90f, 0.80f), 0.00f, 0.28f);
        matFoam       = MakeMat("KegFoam",           new Color(1.00f, 0.98f, 0.92f), 0.00f, 0.35f);
        matTerracotta = MakeMat("KegTerracottaCap",  new Color(0.77f, 0.31f, 0.22f), 0.00f, 0.30f);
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
}
