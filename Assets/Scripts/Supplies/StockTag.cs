using UnityEngine;
using UnityEngine.UI;

/// A small sign at the place where something is taken. It only appears when there is not much left.
public class StockTag : MonoBehaviour
{
    public Supply supply;
    public GameObject sign;
    public Text words;
    public Graphic board;
    [Tooltip("Lies over the box when it is empty.")]
    public GameObject cover;
    public Color few = new Color(1, .84f, .35f), none = new Color(.9f, .3f, .22f);

    void Start()
    {
        StockManager.Instance.Changed += Refresh;
        Refresh();
    }

    void OnDestroy() { if (StockManager.Instance) StockManager.Instance.Changed -= Refresh; }

    void Refresh()
    {
        int left = StockManager.Instance.Portions(supply);
        sign.SetActive(StockManager.Instance.IsLow(supply));
        if (cover) cover.SetActive(left == 0);
        words.text = left == 0 ? "EMPTY" : left.ToString();
        words.color = left == 0 ? Color.white : new Color(.27f, .14f, .05f);
        board.color = left == 0 ? none : few;
    }
}