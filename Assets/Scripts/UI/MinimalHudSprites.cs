using UnityEngine;

/// Procedural SDF anti-aliased 9-slice sprites and color palette for the minimalist gameplay HUD.
public static class MinimalHudSprites
{
    public static readonly Color Cream  = new Color(0.984f, 0.969f, 0.933f, 0.97f);  // #FBF7EE
    public static readonly Color Border = new Color(0.894f, 0.855f, 0.776f, 1.00f);  // #E4DAC6
    public static readonly Color Shadow = new Color(0.220f, 0.165f, 0.086f, 0.18f);
    public static readonly Color Ink    = new Color(0.169f, 0.157f, 0.137f, 1.00f);  // #2B2823
    public static readonly Color Muted  = new Color(0.471f, 0.447f, 0.400f, 1.00f);  // #787266
    public static readonly Color Orange = new Color(0.961f, 0.510f, 0.086f, 1.00f);  // #F58216
    public static readonly Color OrangeDark = new Color(0.816f, 0.404f, 0.031f, 1f); // #D06708
    public static readonly Color Track  = new Color(0.922f, 0.890f, 0.824f, 1.00f);  // #EBE3D2
    public static readonly Color Green  = new Color(0.180f, 0.545f, 0.341f, 1.00f);  // #2E8B57
    public static readonly Color Gold   = new Color(0.769f, 0.518f, 0.043f, 1.00f);  // #C4840B
    public static readonly Color Red    = new Color(0.788f, 0.231f, 0.169f, 1.00f);  // #C93B2B
    public static readonly Color Dark   = new Color(0.102f, 0.110f, 0.118f, 0.56f);  // rgba(26,28,30,0.56)
    public static readonly Color DarkBorder = new Color(1f, 1f, 1f, 0.12f);
    public static readonly Color White  = Color.white;

    static Sprite card, pill, darkPill, keycap, keycapOrange, circle, bar, coin;

    public static Sprite Card => card ? card : card = MakeRounded(64, 16f, 1.5f, 2f, Cream, Border, Shadow, 20);
    public static Sprite Pill => pill ? pill : pill = MakeRounded(64, 24f, 1.5f, 2f, Cream, Border, Shadow, 28);
    public static Sprite DarkPill => darkPill ? darkPill : darkPill = MakeRounded(64, 14f, 1f, 0f, Dark, DarkBorder, Color.clear, 18);
    public static Sprite Keycap => keycap ? keycap : keycap = MakeRounded(48, 9f, 1f, 2f, Cream, Border, new Color(0f, 0f, 0f, 0.22f), 12);
    public static Sprite KeycapOrange => keycapOrange ? keycapOrange : keycapOrange = MakeRounded(48, 9f, 1f, 2f, Orange, OrangeDark, new Color(0.45f, 0.2f, 0f, 0.22f), 12);
    public static Sprite Bar => bar ? bar : bar = MakeRounded(32, 6f, 0f, 0f, White, White, Color.clear, 8);
    public static Sprite Circle => circle ? circle : circle = MakeCircle(64, White, Color.clear, 0f);
    public static Sprite Coin => coin ? coin : coin = MakeCoin(64);

    public static Sprite MakeRounded(int size, float radius, float borderPx, float shadowY, Color fill, Color border, Color shadow, int slice)
    {
        var tex = NewTex(size, size);
        float half = size * 0.5f;
        float pad = shadowY > 0 ? 3f : 1f;
        float bx = half - pad - radius;
        float by = half - pad - radius;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f - half;
                float py = y + 0.5f - half;

                float d = RoundedBoxSdf(px, py - shadowY * 0.5f, bx, by, radius);
                Color col = Color.clear;

                if (shadowY > 0 && shadow.a > 0f)
                {
                    float ds = RoundedBoxSdf(px, py + shadowY * 0.7f, bx, by, radius);
                    float sa = Mathf.Clamp01(0.5f - ds / 2.2f) * shadow.a;
                    col = new Color(shadow.r, shadow.g, shadow.b, sa);
                }

                float bodyA = Mathf.Clamp01(0.5f - d);
                if (bodyA > 0f)
                {
                    Color src = fill;
                    if (borderPx > 0f)
                    {
                        float innerA = Mathf.Clamp01(0.5f - (d + borderPx));
                        src = Color.Lerp(border, fill, innerA);
                    }
                    src.a *= bodyA;
                    col = AlphaOver(src, col);
                }
                tex.SetPixel(x, y, col);
            }
        }
        tex.Apply(false, true);
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(slice, slice, slice, slice));
        sp.hideFlags = HideFlags.DontSave;
        return sp;
    }

    static Sprite MakeCircle(int size, Color fill, Color border, float borderPx)
    {
        var tex = NewTex(size, size);
        float half = size * 0.5f;
        float r = half - 1.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) - r;
                float a = Mathf.Clamp01(0.5f - d);
                Color c = fill;
                if (borderPx > 0f)
                {
                    float inner = Mathf.Clamp01(0.5f - (d + borderPx));
                    c = Color.Lerp(border, fill, inner);
                }
                c.a *= a;
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply(false, true);
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        sp.hideFlags = HideFlags.DontSave;
        return sp;
    }

    static Sprite MakeCoin(int size)
    {
        var tex = NewTex(size, size);
        float half = size * 0.5f;
        float r = half - 2f;
        Color hi = new Color(1.00f, 0.89f, 0.48f, 1f);
        Color lo = new Color(0.90f, 0.64f, 0.07f, 1f);
        Color rim = new Color(0.79f, 0.54f, 0.05f, 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float dy = y + 0.5f - half;
                float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
                float a = Mathf.Clamp01(0.5f - d);
                if (a <= 0f) { tex.SetPixel(x, y, Color.clear); continue; }
                float t = Mathf.Clamp01(0.5f - (dy - dx * 0.4f) / (r * 2f));
                Color c = Color.Lerp(hi, lo, t);
                float inner = Mathf.Clamp01(0.5f - (d + 3f));
                c = Color.Lerp(rim, c, inner);
                c.a = a;
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply(false, true);
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        sp.hideFlags = HideFlags.DontSave;
        return sp;
    }

    static float RoundedBoxSdf(float px, float py, float bx, float by, float r)
    {
        float qx = Mathf.Abs(px) - bx;
        float qy = Mathf.Abs(py) - by;
        float outDist = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
        float inDist = Mathf.Min(Mathf.Max(qx, qy), 0f);
        return outDist + inDist - r;
    }

    static Color AlphaOver(Color src, Color dst)
    {
        float outA = src.a + dst.a * (1f - src.a);
        if (outA <= 0.0001f) return Color.clear;
        return new Color(
            (src.r * src.a + dst.r * dst.a * (1f - src.a)) / outA,
            (src.g * src.a + dst.g * dst.a * (1f - src.a)) / outA,
            (src.b * src.a + dst.b * dst.a * (1f - src.a)) / outA,
            outA);
    }

    static Texture2D NewTex(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        return tex;
    }
}

