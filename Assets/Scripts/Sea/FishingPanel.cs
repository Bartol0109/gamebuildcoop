using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// The windows of fishing: which bait, how tight the line is, and what was caught. One prefab: Resources/Fishing UI, made by Editor/FishingBuilder.
public class FishingPanel : MonoBehaviour
{
    [Serializable]
    public class Card
    {
        public string bait;
        public Button button;
        public CanvasGroup look;
        public Text left;
        public Text[] chances;
    }

    public UIPanel baits, fight, caught;
    public Card[] cards;
    public Text zone;
    public RectTransform progress, tension;
    public Image tensionColor;
    public Text advice;
    public float barWidth = 500;
    public Image picture;
    public Text title, worth;

    Fishing fishing;

    public static FishingPanel Create(Fishing f)
    {
        var p = Instantiate(Resources.Load<FishingPanel>("Fishing UI"));
        p.name = "Fishing UI";
        MinimalMenuTheme.Dress(p.transform);
        p.fishing = f;
        foreach (var c in p.cards) c.button.onClick.AddListener(() => f.Choose(c.bait));
        return p;
    }

    public void Baits(bool on)
    {
        baits.Show(on);
        if (!on) return;
        bool hot = fishing.Zone != null;
        zone.text = hot ? "HOT ZONE!  Better fish, faster bites" : "What goes on the hook?";
        var gear = FishingGear.Instance;
        foreach (var c in cards)
        {
            int n = gear.Bait(c.bait);
            c.left.text = n > 0 ? $"You have {n}" : "None left";
            c.look.alpha = n > 0 ? 1 : .55f;
            c.button.interactable = n > 0;
            var fish = gear.species.Where(s => s.bait == c.bait).ToArray();
            for (int i = 0; i < c.chances.Length; i++) c.chances[i].text = i < fish.Length ? $"{fish[i].Share(hot)}%" : "";
        }
    }

    public void Keys()
    {
        var k = Keyboard.current;
        if (k == null) return;
        if (k.digit1Key.wasPressedThisFrame) fishing.Choose(cards[0].bait);
        else if (k.digit2Key.wasPressedThisFrame) fishing.Choose(cards[1].bait);
        else if (k.digit3Key.wasPressedThisFrame) fishing.Choose(cards[2].bait);
    }

    public void Fight(bool on) { if (on != fight.IsOpen) fight.Show(on); }

    /// Null puts the sign away.
    public void Catch(FishSpecies s)
    {
        if (!s) { if (caught.IsOpen) caught.Show(false); return; }
        picture.sprite = s.icon;
        title.text = s.displayName;
        worth.text = s.Exotic ? $"Exotic! The fishmonger pays {BeachClub.Whole(s.Worth)}" : $"Guests pay {BeachClub.Whole(s.Worth)}. It goes into a box when you dock at home";
        caught.Show(true);
    }

    static readonly Color calm = new Color(.45f, .78f, .3f), tight = new Color(1, .77f, .16f), red = new Color(.9f, .22f, .16f);

    void Update()
    {
        if (!fight.IsOpen) return;
        float t = fishing.Tension;
        progress.sizeDelta = new Vector2(Mathf.Max(14, barWidth * Mathf.Clamp01(fishing.Progress)), progress.sizeDelta.y);
        tension.sizeDelta = new Vector2(Mathf.Max(14, barWidth * Mathf.Clamp01(t)), tension.sizeDelta.y);
        tensionColor.color = t < .5f ? Color.Lerp(calm, tight, t * 2) : Color.Lerp(tight, red, t * 2 - 1);
        advice.text = fishing.Pulls ? "IT PULLS!  LET GO" : "REEL IN";
        advice.color = fishing.Pulls ? red : MinimalHudSprites.Ink;
    }
}
