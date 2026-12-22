using System.Collections.Generic;
using UnityEngine;

/// Procedural matte Mediterranean low-poly scooter visuals matching Tools/make_scooter.py.
/// Guarantees zero missing meshes or pink URP shaders on first Play, with animated steering,
/// spinning wheels, and folding kickstand pivots.
public enum ScooterVariant
{
    OriginalTeal = 0,
    RacingRed = 1,
    MidnightGold = 2,
}

public static class ScooterVisuals
{
    public static string SignTitle(ScooterVariant v) => v switch
    {
        ScooterVariant.RacingRed => "RACING RED",
        ScooterVariant.MidnightGold => "MIDNIGHT GOLD",
        _ => "SCOOTER",
    };

    public static string FriendlyName(ScooterVariant v) => v switch
    {
        ScooterVariant.RacingRed => "Racing Red Scooter",
        ScooterVariant.MidnightGold => "Midnight Gold Scooter",
        _ => "Teal Scooter",
    };

    public static float DefaultPrice(ScooterVariant v) => v switch
    {
        ScooterVariant.MidnightGold => 1200f,
        _ => 1000f,
    };
    public const float WheelRadius = 0.105f;
    /// Height of the ribs on the deck, where the feet stand.
    public const float DeckTop = 0.137f;
    public const float ParkedLeanDeg = 4.5f;

    public struct Rig
    {
        public Transform visualRoot;
        public Transform steeringPivot;
        public Transform frontWheel;
        public Transform rearWheel;
        public Transform kickstandPivot;
        public Transform leftGrip, rightGrip;
        public MeshFilter[] meshes;
    }

    public static Material MakeWoodPlankMat() => MakeMat("ScooterWoodPlank", Hex("8E5D38"), 0.00f, 0.18f);
    public static Material MakeWoodDarkMat()  => MakeMat("ScooterWoodDark",  Hex("5C3A21"), 0.00f, 0.16f);
    public static Material MakeMatBaseMat()   => MakeMat("ScooterMatBase",   Hex("D6C3A1"), 0.00f, 0.14f);
    public static Material MakeMatTrimMat()   => MakeMat("ScooterMatTrim",   Hex("2BB3A3"), 0.00f, 0.20f);

    /// Builds the matte Mediterranean low-poly scooter under parent.
    /// Local space: +Z = front, -Z = rear, +Y = up, X = width. Ground contact at Y = 0.
    public static Rig Build(Transform parent, int layer, bool parkedLean, ScooterVariant variant = ScooterVariant.OriginalTeal)
    {
        Material matTeal, matTealDk, matCream, matMetalDark, matMetalMid, matPewter, matCoral;
        switch (variant)
        {
            case ScooterVariant.RacingRed:
                matTeal      = MakeMat("ScooterFrameRed",      Hex("D62828"), 0.10f, 0.36f);
                matTealDk    = MakeMat("ScooterFrameRedDk",    Hex("9B1B1B"), 0.08f, 0.28f);
                matCream     = MakeMat("ScooterRedStripe",     Hex("ECEFF2"), 0.06f, 0.30f);
                matMetalDark = MakeMat("ScooterRedMetalDark",  Hex("1F2227"), 0.16f, 0.26f);
                matMetalMid  = MakeMat("ScooterRedMetalMid",   Hex("4A5058"), 0.22f, 0.32f);
                matPewter    = MakeMat("ScooterRedRim",        Hex("CFD6DE"), 0.30f, 0.42f);
                matCoral     = MakeMat("ScooterRedAccent",     Hex("FF595E"), 0.06f, 0.32f);
                break;
            case ScooterVariant.MidnightGold:
                matTeal      = MakeMat("ScooterFrameObsidian", Hex("1A1C21"), 0.16f, 0.34f);
                matTealDk    = MakeMat("ScooterFrameObsidDk",  Hex("121418"), 0.14f, 0.26f);
                matCream     = MakeMat("ScooterGoldTrim",      Hex("D9A83E"), 0.78f, 0.66f);
                matMetalDark = MakeMat("ScooterGoldMetalDark", Hex("17191D"), 0.20f, 0.28f);
                matMetalMid  = MakeMat("ScooterGoldMetalMid",  Hex("363940"), 0.28f, 0.34f);
                matPewter    = MakeMat("ScooterGoldRim",       Hex("E3B94F"), 0.82f, 0.70f);
                matCoral     = MakeMat("ScooterGoldAccent",    Hex("F0C75E"), 0.75f, 0.68f);
                break;
            default:
                matTeal      = MakeMat("ScooterFrameTeal",     Hex("2BB3A3"), 0.06f, 0.26f);
                matTealDk    = MakeMat("ScooterFrameTealDk",   Hex("1F8E81"), 0.06f, 0.22f);
                matCream     = MakeMat("ScooterCream",         Hex("F4ECDC"), 0.00f, 0.22f);
                matMetalDark = MakeMat("ScooterMetalDark",     Hex("2E3339"), 0.14f, 0.24f);
                matMetalMid  = MakeMat("ScooterMetalMid",      Hex("555D66"), 0.18f, 0.28f);
                matPewter    = MakeMat("ScooterPewter",        Hex("B8C0C8"), 0.22f, 0.32f);
                matCoral     = MakeMat("ScooterCoralRed",      Hex("E5484D"), 0.04f, 0.26f);
                break;
        }
        var matTire      = MakeMat("ScooterTire",        Hex("202227"), 0.00f, 0.12f);
        var matGrip      = MakeMat("ScooterGrip",        Hex("272A30"), 0.00f, 0.10f);
        var matHeadlight = MakeMat("ScooterHeadlight",   Hex("FFF4D2"), 0.00f, 0.60f, emissive: true);
        var matDash      = MakeMat("ScooterDash",        Hex("1A2428"), 0.05f, 0.45f);

        var meshes = new List<MeshFilter>();

        var root = new GameObject("VisualRoot").transform;
        root.SetParent(parent, false);
        root.localPosition = Vector3.zero;
        root.localRotation = parkedLean ? Quaternion.Euler(0f, 0f, ParkedLeanDeg) : Quaternion.identity;

        const float yRear = -0.42f;
        const float yFront = 0.44f;
        const float deckY = 0.108f;

        // ---- Rear Wheel (spins around local X)
        var rearWheel = new GameObject("RearWheel").transform;
        rearWheel.SetParent(root, false);
        rearWheel.localPosition = new Vector3(0f, WheelRadius, yRear);
        BuildWheel(rearWheel, layer, meshes, matTire, matPewter, matTeal, matMetalDark, matMetalMid);

        // ---- Rear Fork Arms & Axle Caps
        for (int sx = -1; sx <= 1; sx += 2)
        {
            Box("RearFork", root, new Vector3(sx * 0.052f, 0.105f, -0.34f), new Vector3(0.022f, 0.036f, 0.20f), Vector3.zero, matMetalDark, layer, meshes);
            Cyl("RearCap",  root, new Vector3(sx * 0.064f, WheelRadius, yRear), 0.016f, 0.018f, new Vector3(0f, 0f, 90f), matCoral, layer, meshes);
        }

        // ---- Standing Deck (under-tray, teal body, cream side stripes, dark grip + ribs)
        Box("BatteryTray", root, new Vector3(0f, deckY - 0.020f, -0.02f), new Vector3(0.142f, 0.026f, 0.56f), Vector3.zero, matMetalDark, layer, meshes);
        Box("DeckTeal",    root, new Vector3(0f, deckY + 0.004f, -0.02f), new Vector3(0.168f, 0.030f, 0.58f), Vector3.zero, matTeal, layer, meshes);
        for (int sx = -1; sx <= 1; sx += 2)
            Box("DeckStripe", root, new Vector3(sx * 0.085f, deckY + 0.004f, -0.02f), new Vector3(0.006f, 0.010f, 0.46f), Vector3.zero, matCream, layer, meshes);
        Box("DeckGrip", root, new Vector3(0f, deckY + 0.022f, -0.03f), new Vector3(0.136f, 0.009f, 0.50f), Vector3.zero, matGrip, layer, meshes);
        for (int i = -3; i <= 3; i++)
            Box("GripRib", root, new Vector3(0f, deckY + 0.027f, -0.03f + i * 0.065f), new Vector3(0.112f, 0.004f, 0.014f), Vector3.zero, matMetalDark, layer, meshes);

        // ---- Curved Rear Mudguard + Coral Taillight
        Box("Fender0", root, new Vector3(0f, 0.175f, yRear + 0.105f), new Vector3(0.078f, 0.018f, 0.082f), new Vector3(-40f, 0f, 0f), matTealDk, layer, meshes);
        Box("Fender1", root, new Vector3(0f, 0.222f, yRear + 0.045f), new Vector3(0.078f, 0.018f, 0.082f), new Vector3(-12f, 0f, 0f), matTealDk, layer, meshes);
        Box("Fender2", root, new Vector3(0f, 0.225f, yRear - 0.030f), new Vector3(0.078f, 0.018f, 0.082f), new Vector3( 18f, 0f, 0f), matTealDk, layer, meshes);
        Box("Fender3", root, new Vector3(0f, 0.188f, yRear - 0.092f), new Vector3(0.078f, 0.018f, 0.082f), new Vector3( 48f, 0f, 0f), matTealDk, layer, meshes);
        Box("Taillight", root, new Vector3(0f, 0.168f, yRear - 0.112f), new Vector3(0.044f, 0.030f, 0.022f), new Vector3(48f, 0f, 0f), matCoral, layer, meshes);

        // ---- Neck Gusset & Folding Hinge Collar (fixed to frame)
        Tube("Neck", root, new Vector3(0f, deckY + 0.008f, 0.24f), new Vector3(0f, 0.275f, 0.365f), 0.030f, matTeal, layer, meshes);
        Cyl("FoldCollar", root, new Vector3(0f, 0.305f, 0.375f), 0.036f, 0.065f, new Vector3(-14f, 0f, 0f), matMetalMid, layer, meshes);
        Box("FoldLatch",  root, new Vector3(0f, 0.305f, 0.335f), new Vector3(0.024f, 0.024f, 0.045f), new Vector3(-14f, 0f, 0f), matCoral, layer, meshes);

        // ---- Steering Assembly Pivot (raked 14 deg back so steering rotates around the headtube)
        var steerHolder = new GameObject("SteeringAxis").transform;
        steerHolder.SetParent(root, false);
        steerHolder.localPosition = new Vector3(0f, 0.30f, 0.382f);
        steerHolder.localRotation = Quaternion.Euler(-14f, 0f, 0f);

        var steeringPivot = new GameObject("SteeringPivot").transform;
        steeringPivot.SetParent(steerHolder, false);
        steeringPivot.localPosition = Vector3.zero;
        steeringPivot.localRotation = Quaternion.identity;

        Transform steerWorld = new GameObject("SteerGeometry").transform;
        steerWorld.SetParent(steeringPivot, false);
        steerWorld.localRotation = Quaternion.Euler(14f, 0f, 0f);
        steerWorld.localPosition = Quaternion.Euler(14f, 0f, 0f) * new Vector3(0f, -0.30f, -0.382f);

        // Front Wheel (spins around local X inside steering assembly)
        var frontWheel = new GameObject("FrontWheel").transform;
        frontWheel.SetParent(steerWorld, false);
        frontWheel.localPosition = new Vector3(0f, WheelRadius, yFront);
        BuildWheel(frontWheel, layer, meshes, matTire, matPewter, matTeal, matMetalDark, matMetalMid);

        // Front Fork & Short Front Fender
        Box("ForkCrown", steerWorld, new Vector3(0f, 0.255f, 0.395f), new Vector3(0.095f, 0.030f, 0.044f), new Vector3(-14f, 0f, 0f), matMetalDark, layer, meshes);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            Tube("ForkBlade", steerWorld, new Vector3(sx * 0.044f, 0.255f, 0.398f), new Vector3(sx * 0.044f, WheelRadius, yFront), 0.0135f, matMetalDark, layer, meshes);
            Box("ForkAccent", steerWorld, new Vector3(sx * 0.049f, 0.175f, 0.420f), new Vector3(0.006f, 0.012f, 0.036f), new Vector3(-14f, 0f, 0f), matCoral, layer, meshes);
        }
        Box("FrontFender", steerWorld, new Vector3(0f, 0.215f, yFront - 0.055f), new Vector3(0.074f, 0.015f, 0.105f), new Vector3(-26f, 0f, 0f), matTealDk, layer, meshes);

        // Steering Column / Stem
        Vector3 stemTop = new Vector3(0f, 1.045f, 0.205f);
        Tube("StemCore",  steerWorld, new Vector3(0f, 0.315f, 0.378f), stemTop, 0.021f, matMetalDark, layer, meshes);
        Tube("StemTeal",  steerWorld, new Vector3(0f, 0.470f, 0.340f), new Vector3(0f, 0.875f, 0.245f), 0.024f, matTeal, layer, meshes);
        Tube("StemCream", steerWorld, new Vector3(0f, 0.840f, 0.253f), new Vector3(0f, 0.885f, 0.242f), 0.0255f, matCream, layer, meshes);

        // T-Bar Handlebar, Dash Pod, Headlight, Grips, Brake Lever, Bell, Throttle
        float barY = stemTop.y + 0.012f;
        float barZ = stemTop.z;
        Box("DashPod",    steerWorld, new Vector3(0f, barY + 0.005f, barZ), new Vector3(0.078f, 0.046f, 0.072f), new Vector3(-10f, 0f, 0f), matMetalDark, layer, meshes);
        Box("DashScreen", steerWorld, new Vector3(0f, barY + 0.028f, barZ - 0.004f), new Vector3(0.048f, 0.008f, 0.046f), new Vector3(-10f, 0f, 0f), matDash, layer, meshes);
        Cyl("Headlight",  steerWorld, new Vector3(0f, barY + 0.002f, barZ + 0.040f), 0.019f, 0.020f, new Vector3(82f, 0f, 0f), matHeadlight, layer, meshes);
        Cyl("Handlebar",  steerWorld, new Vector3(0f, barY, barZ), 0.014f, 0.45f, new Vector3(0f, 0f, 90f), matMetalDark, layer, meshes);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            Cyl("Grip",   steerWorld, new Vector3(sx * 0.168f, barY, barZ), 0.0195f, 0.125f, new Vector3(0f, 0f, 90f), matGrip, layer, meshes);
            Cyl("EndCap", steerWorld, new Vector3(sx * 0.232f, barY, barZ), 0.019f, 0.012f, new Vector3(0f, 0f, 90f), matTeal, layer, meshes);
        }
        var grips = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            grips[i] = new GameObject(i == 0 ? "HandL" : "HandR").transform;
            grips[i].SetParent(steerWorld, false);
            grips[i].localPosition = new Vector3((i * 2 - 1) * 0.168f, barY, barZ);
        }
        Box("BrakeLever", steerWorld, new Vector3(-0.115f, barY - 0.008f, barZ + 0.036f), new Vector3(0.078f, 0.010f, 0.016f), new Vector3(0f, -14f, 0f), matMetalMid, layer, meshes);
        Cyl("Bell",       steerWorld, new Vector3(-0.075f, barY + 0.026f, barZ + 0.006f), 0.016f, 0.014f, Vector3.zero, matCoral, layer, meshes);
        Box("Throttle",   steerWorld, new Vector3( 0.088f, barY - 0.006f, barZ - 0.018f), new Vector3(0.024f, 0.014f, 0.026f), Vector3.zero, matTeal, layer, meshes);

        // ---- Side Kickstand Pivot (deploys down when parked, tucks up when riding)
        var kickstandPivot = new GameObject("KickstandPivot").transform;
        kickstandPivot.SetParent(root, false);
        kickstandPivot.localPosition = new Vector3(-0.076f, deckY - 0.022f, -0.14f);
        Tube("KickstandLeg", kickstandPivot, Vector3.zero, new Vector3(-0.079f, -(deckY - 0.030f), -0.08f), 0.0085f, matMetalDark, layer, meshes);
        Cyl("KickstandFoot", kickstandPivot, new Vector3(-0.082f, -(deckY - 0.028f), -0.084f), 0.015f, 0.012f, Vector3.zero, matGrip, layer, meshes);

        return new Rig
        {
            visualRoot = root,
            steeringPivot = steeringPivot,
            frontWheel = frontWheel,
            rearWheel = rearWheel,
            kickstandPivot = kickstandPivot,
            leftGrip = grips[0],
            rightGrip = grips[1],
            meshes = meshes.ToArray(),
        };
    }

    static void BuildWheel(Transform wheelPivot, int layer, List<MeshFilter> meshes,
        Material matTire, Material matPewter, Material matTeal, Material matMetalDark, Material matMetalMid)
    {
        const float w = 0.058f;
        Cyl("Tire",    wheelPivot, Vector3.zero, WheelRadius, w, new Vector3(0f, 0f, 90f), matTire, layer, meshes);
        Cyl("Rim",     wheelPivot, Vector3.zero, WheelRadius * 0.56f, w + 0.008f, new Vector3(0f, 0f, 90f), matPewter, layer, meshes);
        Cyl("HubTeal", wheelPivot, Vector3.zero, WheelRadius * 0.30f, w + 0.016f, new Vector3(0f, 0f, 90f), matTeal, layer, meshes);
        Cyl("AxleNut", wheelPivot, Vector3.zero, WheelRadius * 0.14f, w + 0.026f, new Vector3(0f, 0f, 90f), matMetalDark, layer, meshes);
        Box("Spoke",   wheelPivot, Vector3.zero, new Vector3(w + 0.010f, WheelRadius * 0.92f, 0.016f), Vector3.zero, matMetalMid, layer, meshes);
    }

    public static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Vector3 euler, Material mat, int layer, List<MeshFilter> meshes)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.layer = layer;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = size;
        StripCollider(go);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (meshes != null) meshes.Add(go.GetComponent<MeshFilter>());
        return go;
    }

    public static GameObject Cyl(string name, Transform parent, Vector3 pos, float radius, float height, Vector3 euler, Material mat, int layer, List<MeshFilter> meshes)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.layer = layer;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
        StripCollider(go);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (meshes != null) meshes.Add(go.GetComponent<MeshFilter>());
        return go;
    }

    public static GameObject Tube(string name, Transform parent, Vector3 p0, Vector3 p1, float radius, Material mat, int layer, List<MeshFilter> meshes)
    {
        Vector3 d = p1 - p0;
        float len = d.magnitude;
        if (len < 1e-4f) return null;
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.layer = layer;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = (p0 + p1) * 0.5f;
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
        go.transform.localScale = new Vector3(radius * 2f, len * 0.5f, radius * 2f);
        StripCollider(go);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (meshes != null) meshes.Add(go.GetComponent<MeshFilter>());
        return go;
    }

    static void StripCollider(GameObject go)
    {
        var c = go.GetComponent<Collider>();
        if (!c) return;
        c.enabled = false;
        if (Application.isPlaying) Object.Destroy(c); else Object.DestroyImmediate(c);
    }

    static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.white;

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
            mat.SetColor("_EmissionColor", color * 0.9f);
        }
        return mat;
    }
}
