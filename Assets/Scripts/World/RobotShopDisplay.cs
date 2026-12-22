using UnityEngine;
using UnityEngine.UI;

/// A waiter robot on its stand in the Tech Market. One is enough for the restaurant; the player picks the colour.
public class RobotShopDisplay : Interactable
{
    public float cost = 3000;
    public int variant;
    public Text price;
    public Shopkeeper keeper;

    public bool Sold { get; private set; }

    public override bool ClickToo => true;
    static float Money => RestaurantEconomy.Instance ? RestaurantEconomy.Instance.Balance : 0;
    string Label => WaiterRobot.Names[variant] + " Waiter Robot";

    public override string Prompt(PlayerInteractor p) => Sold ? null : WaiterRobot.Instance ? "You already have a waiter robot"
        : Money + .001f < cost ? $"Need {BeachClub.Whole(cost)} to buy {Label}" : $"Buy {Label} - {BeachClub.Whole(cost)}";
    public override bool Usable(PlayerInteractor p) => !Sold && !WaiterRobot.Instance && Money + .001f >= cost;

    public override void Interact(PlayerInteractor p)
    {
        if (!Usable(p)) return;
        RestaurantEconomy.Instance.Add(-cost);
        GameAudio.Play(Sfx.Cash, Focus);
        GameUI.Say("Your robot is in the store room. Switch it on there!");
        if (keeper) keeper.Thank();
        Deliver();
    }

    /// Also for one that was bought in a saved game.
    public WaiterRobot Deliver()
    {
        var robot = WaiterRobot.Employ(gameObject, variant);
        MarkSold();
        return robot;
    }

    public void MarkSold()
    {
        Sold = true;
        foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
        foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
        glowing = new MeshFilter[0];
        if (price) { price.text = "SOLD!"; price.color = new Color(.17f, .70f, .64f); }
    }
}
