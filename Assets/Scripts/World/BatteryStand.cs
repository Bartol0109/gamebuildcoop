using UnityEngine;
using UnityEngine.UI;

/// New batteries for the robot, on the counter of the Tech Market.
public class BatteryStand : Interactable
{
    public Shopkeeper keeper;

    public override bool ClickToo => true;
    static float Money => RestaurantEconomy.Instance ? RestaurantEconomy.Instance.Balance : 0;

    public override string Prompt(PlayerInteractor p) => !WaiterRobot.Instance ? "Batteries for the waiter robot"
        : Money + .001f < WaiterRobot.BatteryPrice ? $"Need {BeachClub.Whole(WaiterRobot.BatteryPrice)} to buy a battery"
        : $"Buy Robot Battery - {BeachClub.Whole(WaiterRobot.BatteryPrice)}" + (WaiterRobot.Instance.Batteries > 0 ? $" (you have {WaiterRobot.Instance.Batteries})" : "");
    public override bool Usable(PlayerInteractor p) => WaiterRobot.Instance && Money + .001f >= WaiterRobot.BatteryPrice;

    public override void Interact(PlayerInteractor p)
    {
        if (!Usable(p)) return;
        WaiterRobot.Instance.AddBattery();
        RestaurantEconomy.Instance.Add(-WaiterRobot.BatteryPrice);
        GameAudio.Play(Sfx.Cash, Focus);
        GameUI.Say("Battery bought! Put it into the robot when it runs low");
        if (keeper) keeper.Thank();
    }

    /// Three of them in a row, and a small copy of a wall sign behind.
    public static BatteryStand Create(Transform counter, Vector3 place, Transform sign)
    {
        var go = new GameObject("Robot Batteries") { layer = GameLayers.World };
        go.SetActive(false);
        go.transform.SetParent(counter, false);
        go.transform.localPosition = place;
        var stand = go.AddComponent<BatteryStand>();
        var meshes = new System.Collections.Generic.List<MeshFilter>();
        Material green = ScooterVisuals.MakeMatTrimMat(), dark = ScooterVisuals.MakeWoodDarkMat(), light = ScooterVisuals.MakeMatBaseMat();
        for (int i = -1; i <= 1; i++)
        {
            ScooterVisuals.Cyl("Cell", go.transform, new Vector3(i * .13f, .085f, 0), .05f, .13f, Vector3.zero, green, GameLayers.World, meshes);
            ScooterVisuals.Cyl("Foot", go.transform, new Vector3(i * .13f, .01f, 0), .052f, .02f, Vector3.zero, dark, GameLayers.World, meshes);
            ScooterVisuals.Cyl("Top", go.transform, new Vector3(i * .13f, .16f, 0), .052f, .02f, Vector3.zero, dark, GameLayers.World, meshes);
            ScooterVisuals.Cyl("Pole", go.transform, new Vector3(i * .13f, .178f, 0), .02f, .016f, Vector3.zero, light, GameLayers.World, meshes);
        }
        if (sign)
        {
            foreach (int q in new[] { -1, 1 }) ScooterVisuals.Cyl("Post", go.transform, new Vector3(q * .2f, .13f, .075f), .011f, .26f, Vector3.zero, dark, GameLayers.World, null);
            var copy = Instantiate(sign, go.transform);
            copy.localPosition = new Vector3(0, .3f, .075f);
            copy.localRotation = Quaternion.Euler(0, 180, 0);
            copy.localScale = sign.localScale * .42f;
            foreach (var t in copy.GetComponentsInChildren<Text>(true))
                if (t.name == "Name") t.text = "ROBOT BATTERY"; else if (t.name == "Money") { t.text = BeachClub.Whole(WaiterRobot.BatteryPrice); t.fontSize = 88; }
        }
        stand.glowing = meshes.ToArray();
        stand.focus = new GameObject("Focus").transform;
        stand.focus.SetParent(go.transform, false);
        stand.focus.localPosition = new Vector3(0, .12f, 0);
        stand.focusRadius = .2f;
        stand.priority = 1;
        go.SetActive(true);
        return stand;
    }
}
