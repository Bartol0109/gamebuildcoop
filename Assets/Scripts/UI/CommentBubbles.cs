using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// What guests say, in a small bubble that stays over their head.
public class CommentBubbles : MonoBehaviour
{
    public RectTransform bubble;
    public float seconds = 3.6f;
    [Tooltip("Metres: clear up to the first, gone at the second.")]
    public Vector2 near = new Vector2(6, 8.5f);

    class Spoken { public RectTransform rect; public Transform head; public float above, age, length, check, seen; public bool clear, started; public CanvasGroup group; }

    readonly List<Spoken> all = new List<Spoken>();
    Camera view;

    [Tooltip("Leaves room for the status text below, in metres.")]
    public float lift = .14f;

    public int Count => all.Count;

    void Awake() => bubble.gameObject.SetActive(false);

    public void Say(Transform head, float above, string words)
    {
        if (string.IsNullOrEmpty(words)) return;
        Coop.Heard(head, above, words);
        foreach (var old in all) if (old.head == head) old.length = Mathf.Min(old.length, old.age + .15f);
        var r = Instantiate(bubble, bubble.parent);
        r.gameObject.SetActive(true);
        var text = r.GetComponentInChildren<Text>();
        text.text = words;
        r.sizeDelta = new Vector2(text.preferredWidth + 54, r.sizeDelta.y);
        all.Add(new Spoken { rect = r, head = head, above = above + lift, length = seconds + words.Length * .03f, group = r.GetComponent<CanvasGroup>() });
        LateUpdate();
    }

    void LateUpdate()
    {
        if (!view) view = Camera.main;
        for (int i = all.Count - 1; i >= 0; i--)
        {
            var s = all[i];
            s.age += Time.deltaTime;
            if (s.age > s.length || !s.head || !s.head.gameObject.activeInHierarchy || !view) { Destroy(s.rect.gameObject); all.RemoveAt(i); continue; }
            Vector3 at = view.WorldToScreenPoint(s.head.position + Vector3.up * s.above);
            Vector3 eye = view.transform.position, mouth = s.head.position;
            if ((s.check -= Time.deltaTime) <= 0)
            {
                s.check = .25f;
                s.clear = !Physics.Linecast(eye, mouth + Vector3.up * s.above, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
            }
            float want = s.clear ? Mathf.InverseLerp(near.y, near.x, Vector3.Distance(eye, mouth)) : 0;
            s.seen = s.started ? Mathf.MoveTowards(s.seen, want, Time.deltaTime * 5) : want;
            s.started = true;
            float u = Mathf.Clamp01(s.age / .22f) - 1, pop = 1 + 2.2f * u * u * u + 1.2f * u * u;
            s.group.alpha = at.z < .2f ? 0 : s.seen * Mathf.Clamp01((s.length - s.age) / .25f);
            float size = Mathf.Clamp(4.5f / Mathf.Max(at.z, .5f), .6f, 1), unit = bubble.parent.lossyScale.y;
            s.rect.position = new Vector3(at.x, Mathf.Min(at.y + 30 * size * unit, Screen.height - 84 * unit), 0);      // above the line that says what they wait for
            s.rect.localScale = Vector3.one * (pop * size);
        }
    }
}
