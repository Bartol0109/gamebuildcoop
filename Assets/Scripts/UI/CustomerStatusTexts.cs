using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Over every guest: a small face that shows the mood, and a line that says what they are waiting for.
/// The line fades with distance first, the face can be seen across the room. Nothing shows through walls.
[DefaultExecutionOrder(70)]
public class CustomerStatusTexts : MonoBehaviour
{
    public RectTransform label;
    [Tooltip("The line is fully visible up to the first distance, gone at the second.")]
    public Vector2 distance = new Vector2(7, 10);
    [Tooltip("The same for the face.")]
    public Vector2 faceDistance = new Vector2(13, 17);
    [Tooltip("Angry, neutral, happy.")]
    public Sprite[] faces = new Sprite[3];

    public bool Visible { get; set; } = true;

    class Tag
    {
        public RectTransform rect;
        public Text text;
        public CanvasGroup words;
        public Image face;
        /// The board behind the words, if there is one.
        public Image pill;
        public float check, faceSeen, pop = 1, width;
        public bool clear;
        public string line;
        public Feeling feeling;
    }

    readonly Dictionary<CustomerController, Tag> tags = new Dictionary<CustomerController, Tag>();
    GuestRoom guests;
    Camera view;

    void Awake()
    {
        label.gameObject.SetActive(false);
        guests = FindAnyObjectByType<GuestRoom>();
    }

    public int Shown { get { int n = 0; foreach (var t in tags.Values) if (t.words.alpha > .05f) n++; return n; } }

    void LateUpdate()
    {
        if (!view) view = Camera.main;
        if (!view || !guests) return;
        foreach (var g in guests.Guests)
        {
            var c = g.GetComponent<CustomerController>();
            bool here = c.isActiveAndEnabled && c.StatusText != "";
            if (!tags.TryGetValue(c, out var t))
            {
                if (!here) continue;
                var r = Instantiate(label, label.parent);
                r.gameObject.SetActive(true);
                tags[c] = t = new Tag { rect = r, text = r.GetComponentInChildren<Text>(), words = r.GetComponentInChildren<CanvasGroup>(), face = r.Find("Face").GetComponent<Image>(), pill = r.Find("Pill") is { } p ? p.GetComponent<Image>() : null, feeling = c.Feeling };
                t.face.sprite = faces[(int)t.feeling];
                t.check = Random.value * .3f;
                t.words.alpha = 0;
            }
            float want = 0, wantFace = 0;
            if (here)
            {
                Vector3 over = g.head.position + Vector3.up * (c.bubble.above - .02f), at = view.WorldToScreenPoint(over);
                if ((t.check -= Time.unscaledDeltaTime) < 0)
                {
                    t.check = .25f;
                    t.clear = !Physics.Linecast(view.transform.position, over, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
                }
                if (Visible && at.z > .3f && t.clear)
                {
                    float far = Vector3.Distance(view.transform.position, over);
                    want = Mathf.InverseLerp(distance.y, distance.x, far);
                    wantFace = Mathf.InverseLerp(faceDistance.y, faceDistance.x, far);
                }
                Write(t, c);
                // right in front of somebody their head is higher than the screen
                t.rect.position = new Vector3(at.x, Mathf.Min(at.y, Screen.height - 128 * label.parent.lossyScale.y), 0);
                t.rect.localScale = Vector3.one * Mathf.Clamp(4.2f / Mathf.Max(at.z, .5f), .62f, 1);
                if (at.z < .3f) t.words.alpha = t.faceSeen = 0;
            }
            t.words.alpha = Mathf.MoveTowards(t.words.alpha, want * .95f, Time.unscaledDeltaTime * 5);
            t.faceSeen = Mathf.MoveTowards(t.faceSeen, wantFace, Time.unscaledDeltaTime * 5);
            t.face.color = new Color(1, 1, 1, t.faceSeen);
            if (t.pill)
            {
                t.pill.color = new Color(1, 1, 1, t.words.alpha);
                t.pill.rectTransform.sizeDelta = new Vector2(t.width + 26, t.pill.rectTransform.sizeDelta.y);
            }
            // beside the words; alone in the middle when they are too far away to be read
            t.pop = Mathf.MoveTowards(t.pop, 1, Time.unscaledDeltaTime * 2.2f);
            t.face.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(0, t.pill ? (t.face.rectTransform.sizeDelta.x - t.width) / 2 - 3 : -t.width / 2, t.words.alpha * 1.1f), 0);
            t.face.rectTransform.localScale = Vector3.one * (1 + .55f * Mathf.Sin(t.pop * Mathf.PI));
        }
    }

    void Write(Tag t, CustomerController c)
    {
        if (t.feeling != c.Feeling)
        {
            t.feeling = c.Feeling;
            t.face.sprite = faces[(int)t.feeling];
            t.pop = 0;
            t.line = null;
        }
        if (t.line == c.StatusText) return;
        t.line = c.StatusText;
        t.text.text = t.line;       // the face beside it says the rest
        t.width = t.text.preferredWidth + t.face.rectTransform.sizeDelta.x + 6;
        t.text.rectTransform.anchoredPosition = new Vector2((t.face.rectTransform.sizeDelta.x + 6) / 2, 0);
    }
}
