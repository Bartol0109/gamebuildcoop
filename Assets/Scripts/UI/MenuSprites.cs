using System;
using System.Collections.Generic;
using UnityEngine;

/// The small white pictures on the buttons, and the bigger cards. All drawn in code, in the style of MinimalHudSprites.
public static class MenuSprites
{
    static readonly Dictionary<string, Sprite> made = new Dictionary<string, Sprite>();

    static Sprite Keep(string name, Func<Sprite> make)
    {
        if (made.TryGetValue(name, out var s) && s) return s;
        return made[name] = make();
    }

    static readonly Color Milk = new Color(1, .994f, .98f);

    public static Sprite Window => Keep("window", () => MinimalHudSprites.MakeRounded(112, 28, 2, 3, new Color(.984f, .969f, .933f, .985f), MinimalHudSprites.Border, new Color(.22f, .165f, .086f, .3f), 40));
    public static Sprite Soft => Keep("soft", () => MinimalHudSprites.MakeRounded(64, 18, 1.5f, 2, Milk, MinimalHudSprites.Border, MinimalHudSprites.Shadow, 24));
    public static Sprite Bright => Keep("bright", () => MinimalHudSprites.MakeRounded(64, 18, 1.5f, 2, MinimalHudSprites.Orange, MinimalHudSprites.OrangeDark, new Color(.45f, .2f, 0, .28f), 24));
    public static Sprite Frame => Keep("frame", () => MinimalHudSprites.MakeRounded(64, 18, 4, 0, new Color(.961f, .51f, .086f, 0), MinimalHudSprites.Orange, Color.clear, 24));
    public static Sprite Ring => Keep("ring", () => MinimalHudSprites.MakeRounded(96, 46, 9, 0, new Color(1, 1, 1, 0), Color.white, Color.clear, 0));
    public static Sprite Knob => Keep("knob", () => MinimalHudSprites.MakeRounded(96, 44, 13, 2, Milk, MinimalHudSprites.Orange, new Color(.3f, .15f, 0, .3f), 0));

    /// The point below a speech bubble. Its upper edge is open, so that it grows out of the bubble.
    public static Sprite Tail => Keep("tail", () =>
    {
        const int w = 64, h = 48;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // two slanting sides that meet in a round tip
                float d = (Mathf.Abs(x + .5f - w / 2f) * .8f - (y + .5f - 9) * .6f) - 3;
                if (y < 9) d = new Vector2(x + .5f - w / 2f, y + .5f - 9).magnitude - 4;
                var c = Color.Lerp(MinimalHudSprites.Border, new Color(.984f, .969f, .933f), Mathf.Clamp01(-d - 2.5f));
                c.a = Mathf.Clamp01(.5f - d);
                tex.SetPixel(x, y, c);
            }
        tex.Apply(false, true);
        var s = Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.one / 2);
        s.hideFlags = HideFlags.DontSave;
        return s;
    });

    // ------------------------------------------------------------------ distances, in a square from -1 to 1
    static float Box(Vector2 p, float x, float y, float w, float h, float r)
    {
        var q = new Vector2(Mathf.Abs(p.x - x) - w + r, Mathf.Abs(p.y - y) - h + r);
        return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - r;
    }
    static float Dot(Vector2 p, float x, float y, float r) => (p - new Vector2(x, y)).magnitude - r;
    static float Line(Vector2 p, float ax, float ay, float bx, float by, float thick)
    {
        Vector2 a = new Vector2(ax, ay), ab = new Vector2(bx, by) - a;
        return (p - a - ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude)).magnitude - thick;
    }
    static float Any(params float[] d) => Mathf.Min(d);
    static float Less(float a, float b) => Mathf.Max(a, -b);

    static float Shape(string what, Vector2 p)
    {
        switch (what)
        {
            case "Disk": return Less(Less(Box(p, 0, 0, .58f, .58f, .1f), Box(p, .04f, .4f, .26f, .19f, .03f)), Box(p, 0, -.28f, .36f, .2f, .04f));
            case "Friends": return Any(Dot(p, -.28f, .3f, .23f), Dot(p, .34f, .22f, .19f), Mathf.Max(Dot(p, -.28f, -.5f, .42f), -(p.y + .5f)), Mathf.Max(Dot(p, .36f, -.5f, .32f), -(p.y + .5f), -Dot(p, -.28f, -.5f, .5f)));
            case "Folder": return Any(Box(p, 0, -.08f, .62f, .4f, .08f), Box(p, -.3f, .34f, .3f, .14f, .07f));
            case "Play": return Mathf.Max(-(p.x + .3f), ((p.x - .5f) * .6f + Mathf.Abs(p.y) * .95f) / 1.124f) - .1f;
            case "Pause": return Any(Box(p, -.27f, 0, .15f, .52f, .08f), Box(p, .27f, 0, .15f, .52f, .08f));
            case "Plus": return Any(Line(p, -.5f, 0, .5f, 0, .13f), Line(p, 0, -.5f, 0, .5f, .13f));
            case "Cross": return Any(Line(p, -.38f, -.38f, .38f, .38f, .13f), Line(p, -.38f, .38f, .38f, -.38f, .13f));
            case "Check": return Any(Line(p, -.5f, -.02f, -.14f, -.38f, .13f), Line(p, -.14f, -.38f, .52f, .4f, .13f));
            case "Back": return Any(Line(p, .2f, .48f, -.28f, 0, .13f), Line(p, -.28f, 0, .2f, -.48f, .13f));
            case "Gear":
            {
                float a = Mathf.Atan2(p.y, p.x), step = Mathf.PI / 4;
                a = Mathf.Repeat(a + step / 2, step) - step / 2;
                var q = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * p.magnitude;
                return Less(Any(Dot(p, 0, 0, .5f), Box(q, .5f, 0, .2f, .13f, .05f)), Dot(p, 0, 0, .22f));
            }
            case "Home": return Any(Mathf.Max(-(p.y - .02f), (Mathf.Abs(p.x) * .62f + (p.y - .66f) * .74f) / .966f) - .05f, Less(Box(p, 0, -.26f, .44f, .36f, .08f), Box(p, 0, -.42f, .13f, .24f, .05f)));
            case "Exit": return Any(Line(p, -.12f, .55f, -.55f, .55f, .1f), Line(p, -.55f, .55f, -.55f, -.55f, .1f), Line(p, -.55f, -.55f, -.12f, -.55f, .1f), Line(p, -.15f, 0, .55f, 0, .11f), Line(p, .28f, .28f, .56f, 0, .11f), Line(p, .28f, -.28f, .56f, 0, .11f));
            case "Tools": return Any(Line(p, -.55f, .42f, .55f, .42f, .07f), Line(p, -.55f, 0, .55f, 0, .07f), Line(p, -.55f, -.42f, .55f, -.42f, .07f), Dot(p, -.2f, .42f, .18f), Dot(p, .28f, 0, .18f), Dot(p, -.08f, -.42f, .18f));
            case "Cup": return Any(Box(p, -.1f, -.2f, .4f, .34f, .16f), Mathf.Abs(Dot(p, .32f, -.14f, .2f)) - .075f, Line(p, -.24f, .34f, -.24f, .56f, .065f), Line(p, .04f, .34f, .04f, .56f, .065f));
            case "Burger": return Any(Mathf.Max(Dot(p, 0, .06f, .56f), -(p.y - .14f)), Line(p, -.5f, -.04f, .5f, -.04f, .085f), Box(p, 0, -.37f, .54f, .14f, .11f));
            case "Clock": return Any(Mathf.Abs(Dot(p, 0, 0, .62f)) - .11f, Line(p, 0, 0, 0, .34f, .09f), Line(p, 0, 0, .24f, -.1f, .09f));
            case "Star":
            {
                float a = Mathf.Repeat(Mathf.Atan2(p.x, p.y) + Mathf.PI / 5, Mathf.PI * 2 / 5) - Mathf.PI / 5;
                var q = new Vector2(Mathf.Abs(Mathf.Sin(a)), Mathf.Cos(a)) * p.magnitude;
                Vector2 tip = new Vector2(0, .8f), dent = new Vector2(Mathf.Sin(Mathf.PI / 5), Mathf.Cos(Mathf.PI / 5)) * .4f, n = new Vector2(tip.y - dent.y, dent.x).normalized;
                return Vector2.Dot(q - tip, n) - .06f;
            }
            case "Tray": return Any(Mathf.Max(Dot(p, 0, -.22f, .54f), -(p.y + .14f)), Line(p, -.62f, -.36f, .62f, -.36f, .08f), Dot(p, 0, .42f, .1f));
            case "Hat": return Any(Dot(p, -.32f, .18f, .28f), Dot(p, .32f, .18f, .28f), Dot(p, 0, .32f, .32f), Box(p, 0, -.06f, .38f, .26f, .05f), Box(p, 0, -.5f, .38f, .1f, .05f));
            case "Glass": return Any(Mathf.Max(Mathf.Abs(p.x) - .3f - p.y * .14f, Mathf.Abs(p.y + .1f) - .46f) - .05f, Line(p, .08f, .3f, .3f, .72f, .06f));
            case "Fish": return Any(Mathf.Max(Dot(p, -.1f, -.45f, .72f), Dot(p, -.1f, .45f, .72f)), Mathf.Max(Mathf.Abs(p.y) - (p.x - .3f) * .9f, p.x - .66f));
            default: return Dot(p, 0, 0, .3f);
        }
    }

    public static Sprite Glyph(string what) => Keep("glyph " + what, () =>
    {
        const int n = 96;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave };
        var c = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Shape(what, new Vector2(x + .5f, y + .5f) / (n / 2f) - Vector2.one);
                c[y * n + x] = new Color(1, 1, 1, Mathf.Clamp01(.5f - d * n / 2));
            }
        tex.SetPixels32(c);
        tex.Apply(true, true);
        var s = Sprite.Create(tex, new Rect(0, 0, n, n), Vector2.one / 2);
        s.hideFlags = HideFlags.DontSave;
        return s;
    });
}
