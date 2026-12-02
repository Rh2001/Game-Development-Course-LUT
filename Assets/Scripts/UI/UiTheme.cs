using TMPro;
using UnityEngine;
using UnityEngine.UI;

[CreateAssetMenu(fileName = "UI Theme", menuName = "UI/Theme")]
public class UiTheme : ScriptableObject
{
    public const string ResourcePath = "UI Theme";

    // Matches the HUD canvas, so one canvas unit is one art pixel.
    public static readonly Vector2 HudResolution = new Vector2(384f, 216f);
    public const float HudPixelsPerUnit = 16f;
    private const float FallbackHeight = 19f;

    [Tooltip("Frame drawn behind HUD labels and every interaction bubble.")]
    [SerializeField] private Sprite frame;

    [Tooltip("Ornate frame drawn behind bigger menus, like a shop.")]
    [SerializeField] private Sprite panel;

    [Tooltip("TextMeshPro font for HUD labels.")]
    [SerializeField] private TMP_FontAsset font;

    [Tooltip("Size of HUD label text, in pixels of the 384x216 screen the HUD is drawn at.")]
    [SerializeField] private float fontSize = 11f;

    [Tooltip("Colour of HUD label text.")]
    [SerializeField] private Color textColor = new Color(0.86f, 0.77f, 0.49f);

    [Tooltip("Space between the text and the frame's left and right ends, in HUD pixels.")]
    [SerializeField] private float padding = 12f;

    [Tooltip("Narrowest a HUD label gets, in HUD pixels.")]
    [SerializeField] private float minWidth = 64f;

    private static UiTheme current;

    public Sprite Frame => frame;
    public Sprite Panel => panel;
    public Color TextColor => textColor;
    public TMP_FontAsset Font => font;
    public float FontSize => fontSize;
    public float FrameHeight => frame != null ? frame.rect.height * HudPixelsPerUnit / frame.pixelsPerUnit : FallbackHeight;

    public static UiTheme Current
    {
        get
        {
            if (current != null) return current;

            current = Resources.Load<UiTheme>(ResourcePath);
            if (current == null)
            {
                Debug.LogWarning($"No UiTheme named '{ResourcePath}' in a Resources folder, so labels and bubbles are drawn without a frame.");
                current = CreateInstance<UiTheme>();
            }
            return current;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        current = null;
    }

    public static RectTransform CreateHudCanvas(string name, int sortingOrder)
    {
        var canvasObject = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));

        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;
        canvas.sortingOrder = sortingOrder;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = HudResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;
        scaler.referencePixelsPerUnit = HudPixelsPerUnit;

        return (RectTransform)canvasObject.transform;
    }

    public RectTransform CreateFramedLabel(Transform parent, string label)
    {
        var rect = (RectTransform)new GameObject(label, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);

        var background = rect.gameObject.AddComponent<Image>();
        background.sprite = frame;
        background.type = Image.Type.Sliced;
        background.raycastTarget = false;

        var text = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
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
        string shown = AccentFallback.Compose(label, text.font);
        text.text = shown;

        float width = Mathf.Max(minWidth, Mathf.Ceil(text.GetPreferredValues(shown).x) + padding * 2f);
        rect.sizeDelta = new Vector2(Mathf.Round(width), FrameHeight);
        return rect;
    }
}
