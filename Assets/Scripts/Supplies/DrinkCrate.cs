using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Shows in a crate the bottles that were bought, as many kinds as there are.
[RequireComponent(typeof(SupplyBox))]
public class DrinkCrate : MonoBehaviour
{
    public Transform[] places;
    public Supply[] supplies;
    [Tooltip("The bottle of each.")]
    public GameObject[] bottles;

    void Start()
    {
        var cargo = GetComponent<SupplyBox>().cargo;
        var all = new List<Supply>();
        foreach (var c in cargo) for (int i = 0; i < c.packs; i++) all.Add(c.supply);
        if (all.Count == 0) return;
        for (int i = 0; i < places.Length; i++)
        {
            int kind = System.Array.IndexOf(supplies, all[i * all.Count / places.Length]);
            if (kind >= 0) Instantiate(bottles[kind], places[i]);
        }
    }
}
