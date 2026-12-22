using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Everything drawn on the screen for the kitchen: the hint while working, the list of layers of the burger,
/// and a small gauge over each patty on the fire.
public class StationPanel : MonoBehaviour
{
    [Header("While working")]
    public UIPanel hint;
    public Text hintText;

    [Header("Burger")]
    public UIPanel recipe;
    public Text recipeTitle, note;
    public RecipeRow row;
    public float rowHeight = 66;
    public Button finish, discard;

    [Header("Meat")]
    [Tooltip("Floats over the stacks and says how many are left.")]
    public Text stacks;

    [Header("Fries")]
    public UIPanel waste;
    public Button throwFries;

    [Header("Grill")]
    public CookingGauge gauge;
    [Tooltip("Gauges show from this close.")]
    public float gaugeDistance = 3.2f;

    readonly List<RecipeRow> rows = new List<RecipeRow>();
    readonly List<CookingGauge> gauges = new List<CookingGauge>();
    AssemblyStation assembly;
    Camera view;
    FryerStation fryer;

    void Start()
    {
        fryer = FindAnyObjectByType<FryerStation>();
        throwFries.onClick.AddListener(() => { if (!CoopCast.Press(CoopCast.Button.ThrowFries) && fryer) fryer.Discard(); });
        row.gameObject.SetActive(false);
        gauge.gameObject.SetActive(false);
        finish.onClick.AddListener(() => { if (!CoopCast.Press(CoopCast.Button.Finish) && assembly) assembly.Finish(assembly.User); });
        discard.onClick.AddListener(() => { if (!CoopCast.Press(CoopCast.Button.Discard) && assembly) assembly.Discard(); });
    }

    void Update()
    {
        var active = Station.Active;
        if (hint.IsOpen != (bool)active) hint.Show(active);
        if (active && hintText.text != active.hint) hintText.text = active.hint;

        bool spoiled = fryer && active == fryer && fryer.HasWaste;
        if (waste.IsOpen != spoiled) waste.Show(spoiled);

        var now = active as AssemblyStation;
        if (now != assembly)
        {
            if (assembly) assembly.Changed -= Refresh;
            assembly = now;
            recipe.Show(now);
            if (now) { now.Changed += Refresh; Build(); Refresh(); }
        }
        if (assembly && assembly.recipe != built)
        {
            Build();
            Refresh();
        }
        if (assembly) finish.interactable = discard.interactable = assembly.CanFinish && !assembly.Dragging;
    }

    void OnDestroy() { if (assembly) assembly.Changed -= Refresh; }

    Recipe built;

    void Build()
    {
        built = assembly.recipe;
        foreach (var r in rows) Destroy(r.gameObject);
        rows.Clear();
        var steps = assembly.recipe.steps;
        recipeTitle.text = assembly.recipe.result.displayName.ToUpperInvariant();
        float step = Mathf.Min(rowHeight, 6 * rowHeight / steps.Length);      // longer lists get smaller lines
        for (int i = 0; i < steps.Length; i++)
        {
            var r = Instantiate(row, row.transform.parent);
            r.gameObject.SetActive(true);
            r.transform.localScale = Vector3.one * Mathf.Min(1, step / rowHeight * 1.06f);
            ((RectTransform)r.transform).anchoredPosition += Vector2.down * ((steps.Length - 1 - i) * step);    // the bottom bun is at the bottom
            r.icon.sprite = steps[i].icon;
            r.label.text = steps[i].displayName;
            rows.Add(r);
        }
    }

    void Refresh()
    {
        int there_ = assembly.Pieces;
        for (int i = 0; i < rows.Count; i++)
        {
            bool there = i < there_, right = there && i < assembly.recipe.steps.Length && assembly.recipe.Fits(assembly.Piece(i).what, i) && assembly.Piece(i).ready;
            rows[i].Set(there, right, i == there_);
        }
        note.text = assembly.Note;
    }

    void LateUpdate()
    {
        if (!view) view = Camera.main;
        var rack = Station.Active is AssemblyStation a ? a.rack : Station.Active is CookingStation c ? c.rack : null;
        stacks.enabled = rack && view;
        if (stacks.enabled)
        {
            stacks.text = rack.HasRoom ? $"Patties {rack.Count} / {rack.Capacity}" : $"Patties {rack.Count} / {rack.Capacity}  FULL";
            Vector3 p = view.WorldToScreenPoint(rack.Focus + Vector3.down * .04f - rack.transform.forward * .23f);
            stacks.rectTransform.position = new Vector3(p.x, p.y, 0);
        }
        int n = 0;
        if (view)
            foreach (var p in Patty.All)
            {
                if (!p.OnHeat && !(p.Item.IsHeld && p.Heat > 0)) continue;
                Vector3 at = view.WorldToScreenPoint(p.transform.position + Vector3.up * .1f);
                if (at.z < .1f || at.z > gaugeDistance || p.Item.IsHeld) continue;
                while (gauges.Count <= n) gauges.Add(Instantiate(gauge, gauge.transform.parent));
                gauges[n].gameObject.SetActive(true);
                gauges[n++].Set(p, at);
            }
        if (view)
            foreach (var f in GrillFish.All)
            {
                if (!f.OnHeat) continue;
                Vector3 at = view.WorldToScreenPoint(f.transform.position + Vector3.up * .06f + view.transform.right * .25f);
                if (at.z < .1f || at.z > gaugeDistance) continue;
                while (gauges.Count <= n) gauges.Add(Instantiate(gauge, gauge.transform.parent));
                gauges[n].gameObject.SetActive(true);
                gauges[n++].Set(f, at);
            }
        if (view && fryer)
            foreach (var b in fryer.baskets)
            {
                if (b.Count == 0 || b.Heat <= 0 && !b.InOil) continue;
                Vector3 at = view.WorldToScreenPoint(b.transform.position + Vector3.up * .2f);
                if (at.z < .1f || at.z > gaugeDistance) continue;
                while (gauges.Count <= n) gauges.Add(Instantiate(gauge, gauge.transform.parent));
                gauges[n].gameObject.SetActive(true);
                gauges[n++].Set(b, at);
            }
        for (; n < gauges.Count; n++) gauges[n].gameObject.SetActive(false);
    }
}
