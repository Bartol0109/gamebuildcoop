using System;
using UnityEngine;
using UnityEngine.UI;

/// The list of saved games: the autosave and a few places of one's own. The same page saves and loads.
/// It is put together when it is opened for the first time, so neither the scene nor a prefab needs it.
public class SavePage : MonoBehaviour
{
    const float Wide = 700, High = 88, Gap = 11, Top = 104;

    class Row { public int slot; public Button button; public MenuButton look; public Text label; public SaveGame.Data data; }

    public UIPanel Panel { get; private set; }

    Row[] rows;
    Text title;
    Image sign;
    bool saving, inGame;
    Action<int, SaveGame.Data> load;
    Row asked;
    float askedFor;

    /// 'beside' is another page of the same menu. 'load' gets the place that was picked.
    public static SavePage Create(UIPanel beside, bool inGame, Action back, Action<int, SaveGame.Data> load)
    {
        var o = new GameObject("Save Page", typeof(RectTransform)) { layer = 5 };
        o.SetActive(false);
        o.transform.SetParent(beside.transform.parent, false);
        o.transform.SetSiblingIndex(beside.transform.GetSiblingIndex() + 1);
        var page = o.AddComponent<SavePage>();
        page.Panel = o.AddComponent<UIPanel>();
        (page.inGame, page.load) = (inGame, load);
        page.Build(beside.GetComponentInChildren<Text>(true), back);
        return page;
    }

    void Build(Text like, Action back)
    {
        rows = new Row[SaveGame.Slots + (inGame ? 0 : 1)];       // while playing, the autosave is the game itself
        float all = Top + rows.Length * (High + Gap) + 72 + 30, up = all / 2;
        MinimalMenuTheme.Card(transform, Wide, all);
        sign = MinimalMenuTheme.Sign(transform, "Disk", -Wide / 2 + 66, up - 54, 54);
        title = MinimalMenuTheme.Line("Title", transform, like, 34, false, 54, up - 54, Wide - 100, 60);
        float y = up - Top - High / 2;
        for (int i = 0; i < rows.Length; i++, y -= High + Gap)
        {
            var r = rows[i] = new Row { slot = inGame ? i + 1 : i };
            r.button = MinimalMenuTheme.Make("Slot", transform, like, 28, 0, y, Wide - 64, High);
            r.look = r.button.GetComponent<MenuButton>();
            r.label = r.look.label;
            r.look.labelMin += new Vector2(0, 32);
            r.look.labelMax += new Vector2(0, -8);
            var more = MinimalMenuTheme.Line("More", r.button.transform, like, 19, true, 0, 0, 0, 0);
            more.rectTransform.anchorMin = Vector2.zero;
            more.rectTransform.anchorMax = Vector2.one;
            more.rectTransform.offsetMin = new Vector2(r.look.labelMin.x, 10);
            more.rectTransform.offsetMax = new Vector2(-12, -48);
            r.look.more = more;
            r.look.moreAt = more.rectTransform.anchoredPosition;
            (r.look.moreInk, r.look.moreOver) = (more.color, new Color(1, .96f, .9f));
            r.button.onClick.AddListener(() => Pick(r));
        }
        MinimalMenuTheme.Make("Back", transform, like, 28, 0, y + High / 2 - 36, 260, 72).onClick.AddListener(() => back());
        transform.Find("Back").GetComponentInChildren<Text>().text = "Back";
    }

    public void Open(bool toSave)
    {
        saving = toSave;
        title.text = saving ? "Save Game" : "Load Game";
        sign.transform.GetChild(0).GetComponent<Image>().sprite = MenuSprites.Glyph(saving ? "Disk" : "Folder");
        Fill();
    }

    void Fill()
    {
        asked = null;
        foreach (var r in rows)
        {
            r.data = SaveGame.Peek(r.slot);
            var d = r.data;
            string name = r.slot == 0 ? "Autosave" : $"Slot {r.slot}";
            r.label.text = d == null ? (saving ? $"{name}  -  Save here" : $"{name}  -  Empty") : $"{name}  -  Day {d.day}";
            r.look.more.text = d == null ? "Nothing saved here yet" : $"{RestaurantEconomy.Text(d.Money)}   ·   {PlayerRoles.Name(d.Role)}   ·   {SaveGame.When(r.slot, d):dd.MM.yyyy  HH:mm}";
            r.look.glyph.sprite = MenuSprites.Glyph(r.slot == 0 ? "Clock" : d == null ? "Plus" : "Disk");
            r.button.interactable = saving || d != null;
        }
    }

    void Pick(Row r)
    {
        string careful = saving ? r.data != null ? "Overwrite this save?" : null
            : inGame ? "Load this game?" : r.slot > 0 && SaveGame.OnlyInAutosave() ? "Replace the autosave?" : null;
        if (careful != null && asked != r)
        {
            Fill();
            asked = r;
            askedFor = 5;
            r.label.text = careful;
            r.look.more.text = saving ? "Click again to replace it" : "Click again  -  what isn't in a slot yet will be lost";
            return;
        }
        if (!saving) { load(r.slot, r.data); return; }
        bool done = SaveGame.To(r.slot);
        Fill();
        r.look.more.text = done ? "Saved!" : "Can't save right now, try again in a moment";
    }

    void Update()
    {
        if (asked != null && (askedFor -= Time.unscaledDeltaTime) <= 0) Fill();
    }
}
