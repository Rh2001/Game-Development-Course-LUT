using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ItemPickupPopup : MonoBehaviour
{
    public enum Corner
    {
        BottomRight,
        TopRight,
    }

    [Header("Look")]
    [Tooltip("Frame drawn behind each item name. Its border is set in the Sprite Editor so the ornamented ends keep their shape when it stretches to fit the name.")]
    [SerializeField] private Sprite frame;

    [Tooltip("TextMeshPro font for the item names. Leave empty for the default TMP font.")]
    [SerializeField] private TMP_FontAsset font;

    [Tooltip("Size of the item names, in pixels of the 384x216 screen the HUD is drawn at.")]
    [SerializeField] private float fontSize = 11f;

    [Tooltip("Colour of the item names.")]
    [SerializeField] private Color textColor = new Color(0.86f, 0.77f, 0.49f);

    [Tooltip("Space between the name and the frame's left and right ends, in HUD pixels.")]
    [SerializeField] private float padding = 12f;

    [Tooltip("Narrowest the frame gets, in HUD pixels, so short names still show the whole frame.")]
    [SerializeField] private float minWidth = 64f;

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

    // Matches the HUD canvas, so one canvas unit is one art pixel.
    private static readonly Vector2 ReferenceResolution = new Vector2(384f, 216f);
    private const float ReferencePixelsPerUnit = 16f;
    private const float FallbackHeight = 19f;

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
        if (root == null) CreateCanvas();

        var entryObject = new GameObject(label, typeof(RectTransform), typeof(CanvasGroup));
        var rect = (RectTransform)entryObject.transform;
        rect.SetParent(root, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, corner == Corner.TopRight ? 1f : 0f);

        var background = entryObject.AddComponent<Image>();
        background.sprite = frame;
        background.type = Image.Type.Sliced;
        background.raycastTarget = false;

        var text = new GameObject("Name", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        text.rectTransform.SetParent(rect, false);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;
        if (font != null) text.font = font;
        text.fontSize = fontSize;
        text.color = textColor;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.text = label;

        float height = frame != null ? frame.rect.height * ReferencePixelsPerUnit / frame.pixelsPerUnit : FallbackHeight;
        float width = Mathf.Max(minWidth, Mathf.Ceil(text.GetPreferredValues(label).x) + padding * 2f);
        rect.sizeDelta = new Vector2(Mathf.Round(width), height);

        var entry = new Entry { rect = rect, group = entryObject.GetComponent<CanvasGroup>() };
        entry.group.alpha = 0f;
        entries.Insert(0, entry);

        float fadeStart = fadeInTime + showTime;
        for (int i = maxShown; i < entries.Count; i++)
            entries[i].age = Mathf.Max(entries[i].age, fadeStart);
    }

    private void CreateCanvas()
    {
        var canvasObject = new GameObject("Item Pickup Names", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));

        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;
        canvas.sortingOrder = sortingOrder;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;
        scaler.referencePixelsPerUnit = ReferencePixelsPerUnit;

        root = (RectTransform)canvasObject.transform;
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
