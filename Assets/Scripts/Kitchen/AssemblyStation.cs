using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// The burger table: ingredients are dragged out of their boxes, meat comes straight off the stacks beside the grill.
/// Anything goes; what it is worth is decided by FoodQuality, and by the guest. The AI chef builds with the same
/// Make / Add / Finish the mouse uses.
public class AssemblyStation : Station
{
    [Serializable]
    public class Box
    {
        public Ingredient ingredient;
        public Transform place;
        public float radius = .125f;
        [Tooltip("Only for sauces: the bottle that stands there.")]
        public GameObject bottle;
        public bool Here => !bottle || bottle.activeSelf;
        public Vector3 Centre => place.position + Vector3.up * (bottle ? .1f : 0);
    }

    [Header("Burger")]
    [Tooltip("The recipe being made; follows the order the cook is working on.")]
    public Recipe recipe;
    public Box[] boxes;
    [Tooltip("What a patty from the grill counts as.")]
    public Ingredient meat;
    public Transform buildSpot, platter;
    public PattyRack rack;
    [Tooltip("Where finished food goes.")]
    public KitchenPass pass;
    [Tooltip("Only so that the stack still fits under the camera.")]
    public int tallest = 14;

    public IReadOnlyList<IngredientPiece> Stack => stack;
    public bool CanFinish => told != null ? toldFinish : stack.Count > 0 && !stack.Exists(p => p.InBottle);
    /// What lies there, also in the game of a friend, who only hears about it.
    public int Pieces => told != null ? told.Count : stack.Count;
    public (Ingredient what, bool ready) Piece(int i) => told != null ? told[i] : (stack[i].ingredient, stack[i].Ready);
    List<(Ingredient, bool)> told;
    bool toldFinish;

    public void Told(Recipe making, List<(Ingredient, bool)> pieces, bool finish, string note)
    {
        (recipe, told, toldFinish, Note) = (making ? making : recipe, pieces, finish, note);
        Changed?.Invoke();
    }
    public List<DishLayer> Layers => stack.ConvertAll(p => p.Layer);
    /// Finished, but the pass was full: it stays here until there is room.
    public bool Waiting { get; private set; }
    /// A hint about the recipe, never a rule.
    public string Note { get; private set; } = "";
    /// The stack changed.
    public event Action Changed;

    readonly List<IngredientPiece> stack = new List<IngredientPiece>();
    /// Whose burger has to wait for room on the pass.
    Order.Line waitingFor;

    void Start() => Check();

    float Height { get { float h = 0; foreach (var p in stack) h += p.ingredient.height; return h; } }
    /// Something else stands where the burger should be built.
    bool Blocked => !IsFree(buildSpot.position, .1f, HeldItem);

    // ------------------------------------------------------------------ shared by the player and the AI chef
    /// Looks up what the cook should be making. Without an order it is simply the last recipe again.
    public Order.Line Begin(Object who)
    {
        var task = OrderManager.Instance.Claim(who);
        if (task != null && task.Recipe && !Waiting) recipe = task.Recipe;
        Check();
        return task;
    }

    Box BoxOf(Ingredient i) { foreach (var b in boxes) if (b.ingredient == i) return b; return null; }
    public Transform PlaceOf(Ingredient i) => BoxOf(i)?.place;

    /// One piece out of its box. Null when the box is empty.
    public IngredientPiece Make(Ingredient i)
    {
        if (!StockManager.Use(i)) return null;
        var piece = Instantiate(i.model, PlaceOf(i).position, worktop.rotation).AddComponent<IngredientPiece>();
        piece.name = i.displayName;
        piece.ingredient = i;
        if (i.bottle) piece.FromBottle(i.bottle, BoxOf(i).bottle);
        return piece;
    }

    /// A patty becomes a layer like any other.
    public IngredientPiece Make(Patty p)
    {
        rack.Remove(p);
        if (p.TryGetComponent(out IngredientPiece piece)) return piece;
        p.Item.Pin(true);
        piece = p.gameObject.AddComponent<IngredientPiece>();
        piece.ingredient = meat;
        piece.patty = p;
        return piece;
    }

    public Vector3 NextSpot => buildSpot.position + Vector3.up * Height;

    public void Add(IngredientPiece piece)
    {
        Vector3 spot = NextSpot;
        stack.Add(piece);
        piece.transform.SetParent(buildSpot, true);
        StartCoroutine(Settle(piece, spot));
        Check();
    }

    /// Whatever is stacked becomes one burger on the pass. False, and nothing is lost, while the pass is full.
    public bool Finish(Object who)
    {
        Check();
        if (!CanFinish || Dragging) { GameAudio.Play(Sfx.No); return false; }
        if (!pass.HasRoom)
        {
            if (!Waiting || who == Player) { GameUI.Say("The Kitchen Pass is full"); GameAudio.Play(Sfx.No); }
            if (!Waiting) waitingFor = OrderManager.Instance.TaskOf(who);
            Waiting = true;
            return false;
        }
        var task = Waiting ? waitingFor : OrderManager.Instance.TaskOf(who);
        var made = Instantiate(recipe.result.prefab, pass.transform.position, Quaternion.identity);
        made.name = recipe.result.displayName;
        made.GetComponent<Dish>().recipe = recipe;
        made.GetComponent<Dish>().Build(Layers);
        Empty();
        pass.Put(made);
        var line = OrderManager.Instance.Prepared(made.GetComponent<Servable>(), task);
        GameAudio.Play(Sfx.Done);
        GameUI.Say(line != null ? $"Order Ready \u2013 Table {line.order.table:00}" : $"{made.name} is on the Kitchen Pass");
        Leave();
        return true;
    }

    void Empty()
    {
        foreach (var p in stack) if (p) { p.gameObject.SetActive(false); Destroy(p.gameObject); }
        stack.Clear();
        Waiting = false;
        Check();
    }

    /// Takes the unfinished burger apart: meat back to the stacks, the rest back into the boxes. Nothing is lost.
    public void Dismantle()
    {
        foreach (var p in stack)
        {
            p.transform.SetParent(null, true);
            if (p.patty) { Loose(p.patty); Destroy(p); } else { p.PutAway(); StartCoroutine(Return(p)); }
        }
        stack.Clear();
        Waiting = false;
        Check();
    }

    /// Meat that isn't on a burger goes back to the stacks, and if those are full onto the platter.
    public void Loose(Patty p)
    {
        if (rack.Add(p)) return;
        Vector3 spot = platter.position;
        for (int i = 0; i < 12 && !IsFree(spot, .1f, p.Item); i++) spot = platter.position + Vector3.up * ((i + 1) * .045f);
        LayDown(p.Item, spot);
    }

    /// Straight into the bin with it.
    public void Discard()
    {
        if (stack.Count == 0 || Dragging) return;
        Empty();
        GameAudio.Play(Sfx.Trash, buildSpot.position);
        GameUI.Say("Thrown away");
    }

    // ------------------------------------------------------------------ working with the mouse
    public override string Prompt(PlayerInteractor p) => base.Prompt(p) == prompt && Waiting && pass.HasRoom ? "Send Burger To The Pass" : base.Prompt(p);

    public override void Interact(PlayerInteractor p)
    {
        if (Waiting && pass.HasRoom && !p.InHand) { Finish(p); return; }
        base.Interact(p);
    }

    protected override bool Accepts(Carryable item) => item.GetComponent<Patty>();
    protected override string NoRoom => "Both patty stacks are full";
    protected override bool HasRoom(Carryable item) => rack.HasRoom;
    protected override void PutAway(Carryable item) => rack.Add(item.GetComponent<Patty>());
    protected override void Entered() => Begin(Player);
    protected override void Left() { if (!Waiting) Dismantle(); }

    protected override void Offers(List<Offer> list)
    {
        OfferItems(list);
        OfferStacks(list, rack);
        for (int i = 0; i < boxes.Length; i++) if (boxes[i].Here && StockManager.Has(boxes[i].ingredient)) list.Add(new Offer { what = boxes[i].place, centre = boxes[i].Centre, radius = boxes[i].radius, box = i + 1 });
        if (stack.Count > 0 && !stack[stack.Count - 1].InBottle) list.Add(new Offer { what = stack[stack.Count - 1], centre = buildSpot.position + Vector3.up * (Height - .01f), radius = .13f });
    }

    protected override void PickUp(Offer o)
    {
        IngredientPiece piece;
        if (o.box > 0) piece = Make(boxes[o.box - 1].ingredient);
        else if (o.what is IngredientPiece top)
        {
            piece = top;
            stack.Remove(top);
            top.transform.SetParent(null, true);
            Waiting = false;
        }
        else if (o.what.TryGetComponent(out Patty p)) piece = Make(p);
        else { Grip(o.what.transform, (Carryable)o.what); return; }
        if (!piece) return;
        Grip(piece.transform, piece.patty ? piece.patty.Item : null);
        Check();
    }

    protected override bool Snap(Vector3 point, out Vector3 spot)
    {
        spot = NextSpot;
        return Held.GetComponent<IngredientPiece>() && stack.Count < tallest && Flat(point - spot) < .2f && !Blocked;
    }

    protected override void Released(Transform thing, Carryable item, bool snapped, Vector3 spot)
    {
        var piece = thing.GetComponent<IngredientPiece>();
        if (snapped) Add(piece);
        else if (piece && piece.patty) { Loose(piece.patty); Destroy(piece); }
        else if (piece) { piece.PutAway(); StartCoroutine(Return(piece)); }
        else LayDown(item, spot);
        Check();
    }

    IEnumerator Settle(IngredientPiece piece, Vector3 spot)
    {
        Vector3 from = piece.transform.position;
        Quaternion turn = piece.transform.rotation, flat = Quaternion.Euler(0, turn.eulerAngles.y, 0);
        for (float t = 0; t < 1; t += Time.deltaTime / .1f)
        {
            if (!piece || !stack.Contains(piece)) yield break;
            piece.transform.SetPositionAndRotation(Vector3.Lerp(from, spot, t * t), Quaternion.Slerp(turn, flat, t));
            yield return null;
        }
        if (!piece || !stack.Contains(piece)) yield break;
        piece.transform.SetPositionAndRotation(spot, flat);
        if (piece.InBottle) { piece.Squeeze(); yield break; }
        GameAudio.Play(Sfx.Snap, spot);
        for (int i = 0; i < stack.Count; i++) stack[i].Squash(2.2f * (i + 1) / stack.Count);    // the pile gives a little, the top most
    }

    /// Back where it came from.
    IEnumerator Return(IngredientPiece piece)
    {
        StockManager.Return(piece.ingredient);
        var place = PlaceOf(piece.ingredient);
        Vector3 from = piece.transform.position, to = place ? place.position : from;
        for (float t = 0; t < 1; t += Time.deltaTime / .22f)
        {
            if (!piece) yield break;
            piece.transform.position = Vector3.Lerp(from, to, t * t * (3 - 2 * t)) + Vector3.up * (.08f * Mathf.Sin(t * Mathf.PI));
            yield return null;
        }
        if (piece) Destroy(piece.gameObject);
        GameAudio.Play(Sfx.Place, to);
    }

    void Check()
    {
        int extra = stack.Count - recipe.steps.Length;
        Note = Waiting ? "The Kitchen Pass is full" : stack.Count == 0 ? Blocked ? "Something is in the way" : "Start with any ingredient"
            : extra > 0 ? $"{extra} more than in the recipe" : $"{stack.Count} of {recipe.steps.Length} layers";
        Changed?.Invoke();
    }

    public override void Clear()
    {
        Leave();
        Empty();
        foreach (var p in Patty.All.ToArray()) if (p.Item.IsFree && Over(p.transform.position)) Destroy(p.gameObject);
    }
}
