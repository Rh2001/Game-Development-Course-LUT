using System.Collections.Generic;
using UnityEngine;

// The frame, font and text colour come from the UI Theme asset in Resources.
public class ItemPickupPopup : MonoBehaviour
{
    public enum Corner
    {
        BottomRight,
        TopRight,
    }

    [Header("Placement")]
    [Tooltip("Corner of the screen the names appear in.")]
    [SerializeField] private Corner corner = Corner.BottomRight;

    [Tooltip("Distance from the screen edges, in HUD pixels.")]
    [SerializeField] private Vector2 margin = new Vector2(6f, 6f);

    [Tooltip("Gap between stacked names, in HUD pixels.")]
    [SerializeField] private float spacing = 2f;

    [Tooltip("Most names shown at once. Another pickup pushes the oldest one out.")]
    [SerializeField, Min(1)] private int maxShown = 4;

    [Tooltip("Draw order against other screen UI. The HUD uses 10.")]
    [SerializeField] private int sortingOrder = 11;

    [Header("Timing")]
    [Tooltip("Seconds each name stays fully visible.")]
    [SerializeField] private float showTime = 2f;

    [Tooltip("Seconds a name takes to fade in.")]
    [SerializeField] private float fadeInTime = 0.08f;

    [Tooltip("Seconds a name takes to fade out.")]
    [SerializeField] private float fadeOutTime = 0.35f;

    [Tooltip("How quickly older names slide out of the way when a new one arrives. Higher is snappier.")]
    [SerializeField] private float slideSpeed = 14f;

    private class Entry
    {
        public RectTransform rect;
        public CanvasGroup group;
        public float age;
        public float offset;
        public bool placed;
    }

    private readonly List<Entry> entries = new List<Entry>();
    private HeroController hero;
    private RectTransform root;

    private void Awake()
    {
        hero = GetComponent<HeroController>();
    }

    private void OnEnable()
    {
        ItemPickup.Collected += OnCollected;
    }

    private void OnDisable()
    {
        ItemPickup.Collected -= OnCollected;
    }

    private void OnDestroy()
    {
        if (root != null) Destroy(root.gameObject);
    }

    private void OnCollected(HeroController collector, ItemDefinition item, int amount)
    {
        if (collector != hero || item == null) return;
        Show(amount > 1 ? $"{item.DisplayName} x{amount}" : item.DisplayName);
    }

    public void Show(string label)
    {
        if (root == null) root = UiTheme.CreateHudCanvas("Item Pickup Names", sortingOrder);

        RectTransform rect = UiTheme.Current.CreateFramedLabel(root, label);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, corner == Corner.TopRight ? 1f : 0f);

        var entry = new Entry { rect = rect, group = rect.gameObject.AddComponent<CanvasGroup>() };
        entry.group.alpha = 0f;
        entries.Insert(0, entry);

        float fadeStart = fadeInTime + showTime;
        for (int i = maxShown; i < entries.Count; i++)
            entries[i].age = Mathf.Max(entries[i].age, fadeStart);
    }

    // Unscaled time, so names keep fading while the game is paused (for example during the level up freeze).
    private void Update()
    {
        if (entries.Count == 0) return;

        float dt = Time.unscaledDeltaTime;
        float slide = 1f - Mathf.Exp(-slideSpeed * dt);
        float target = margin.y;

        foreach (Entry entry in entries)
        {
            entry.age += dt;
            entry.offset = entry.placed ? Mathf.Lerp(entry.offset, target, slide) : target;
            entry.placed = true;

            float y = Mathf.Round(entry.offset);
            entry.rect.anchoredPosition = new Vector2(-margin.x, corner == Corner.TopRight ? -y : y);
            entry.group.alpha = Alpha(entry.age);
            target += entry.rect.sizeDelta.y + spacing;
        }

        float lifetime = fadeInTime + showTime + fadeOutTime;
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            if (entries[i].age < lifetime) continue;
            Destroy(entries[i].rect.gameObject);
            entries.RemoveAt(i);
        }
    }

    private float Alpha(float age)
    {
        if (age < fadeInTime) return age / fadeInTime;

        float fadeStart = fadeInTime + showTime;
        if (age < fadeStart) return 1f;
        return fadeOutTime > 0f ? Mathf.Clamp01(1f - (age - fadeStart) / fadeOutTime) : 0f;
    }
}
