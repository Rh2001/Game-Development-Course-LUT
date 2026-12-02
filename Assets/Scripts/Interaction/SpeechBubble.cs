using System.Collections;
using TMPro;
using UnityEngine;

public class SpeechBubble : MonoBehaviour
{
    [SerializeField] private Vector2 offset = new Vector2(0f, 3.2f);
    [SerializeField] private float maxWidth = 9f;
    [SerializeField] private float fontSize = 5f;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Vector2 padding = new Vector2(0.75f, 0.25f);
    [SerializeField] private float minWidth = 2f;
    [SerializeField] private Color textColor = Color.white;
    [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.75f);
    [SerializeField] private float fadeDuration = 0.15f;
    [SerializeField] private int sortingOrder = 100;

    [Tooltip("Letters per second when text is typed out, as in dialogue.")]
    [SerializeField, Min(1f)] private float typingSpeed = 40f;

    public Object Owner { get; private set; }
    public bool IsShowing => root != null && root.activeSelf && Owner != null;

    // True while text shown with typeOut is still appearing.
    public bool IsTyping => typing;

    private GameObject root;
    private TextMeshPro text;
    private SpriteRenderer background;
    private Sprite frame;
    private float alpha;
    private float targetAlpha;
    private bool fading;
    private bool typing;
    private float typed;
    // Set by Configure: the offset is then in world units (e.g. a speaker's head height), whatever the speaker's scale.
    private bool worldOffset;

    public void Configure(Vector2 newOffset, float newFontSize)
    {
        offset = newOffset;
        fontSize = newFontSize;
        worldOffset = true;

        if (root != null)
        {
            Place();
            text.fontSize = fontSize;
        }
    }

    public void Prewarm(string sample)
    {
        if (root == null) Build();
        if (Owner == null && isActiveAndEnabled) StartCoroutine(PrewarmRoutine(sample));
    }

    // Draws the text once while invisible so the font, material and shader
    // are loaded during scene load instead of on first use.
    private IEnumerator PrewarmRoutine(string sample)
    {
        root.SetActive(true);
        text.text = sample;
        text.ForceMeshUpdate(true);

        yield return null;

        if (Owner == null && !fading) root.SetActive(false);
    }

    // typeOut: the frame is sized for the whole message straight away, then the letters appear one by one.
    public void Show(string message, Object owner, bool typeOut = false)
    {
        if (root == null) Build();

        Owner = owner;
        root.SetActive(true);
        string shown = AccentFallback.Compose(message, text.font);
        text.text = shown;
        text.maxVisibleCharacters = int.MaxValue;

        // The text box is made exactly as tall as the whole message and the text hangs from its top, so while
        // it types out each line appears where it will stay instead of the lines pushing each other up.
        float height = text.GetPreferredValues(shown, maxWidth, 0f).y;
        text.rectTransform.sizeDelta = new Vector2(maxWidth, height);
        text.ForceMeshUpdate(true);
        typing = typeOut;
        typed = 0f;
        if (typeOut) text.maxVisibleCharacters = 0;

        Bounds bounds = text.textBounds;
        bool measured = bounds.size.x > 0f && bounds.size.y > 0f && bounds.size.x < maxWidth * 2f;
        background.enabled = measured;
        if (measured)
        {
            Vector2 size = (Vector2)bounds.size + padding * 2f;
            background.transform.localPosition = text.transform.localPosition + bounds.center;
            if (frame != null)
                background.size = FrameSize(size);
            else
                background.transform.localScale = size;
        }

        FadeTo(1f);
    }

    public void Hide()
    {
        if (!IsShowing) return;

        Owner = null;
        FinishTyping();
        FadeTo(0f);
    }

    // Shows the rest of the text being typed out at once.
    public void FinishTyping()
    {
        if (!typing) return;

        typing = false;
        text.maxVisibleCharacters = int.MaxValue;
    }

    private void Build()
    {
        root = new GameObject("Speech Bubble");
        root.transform.SetParent(transform, false);
        Place();

        var backgroundObject = new GameObject("Background");
        backgroundObject.transform.SetParent(root.transform, false);
        background = backgroundObject.AddComponent<SpriteRenderer>();
        frame = UiTheme.Current.Frame;
        if (frame != null)
        {
            background.sprite = frame;
            background.drawMode = SpriteDrawMode.Sliced;
        }
        else
        {
            Texture2D white = Texture2D.whiteTexture;
            background.sprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
        }
        background.sortingOrder = sortingOrder;

        var textObject = new GameObject("Text");
        textObject.transform.SetParent(root.transform, false);
        text = textObject.AddComponent<TextMeshPro>();
        TMP_FontAsset textFont = font != null ? font : UiTheme.Current.Font;
        if (textFont != null) text.font = textFont;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Top;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.rectTransform.pivot = new Vector2(0.5f, 0f);
        text.rectTransform.sizeDelta = new Vector2(maxWidth, 20f);
        text.sortingOrder = sortingOrder + 1;

        SetAlpha(0f);
        root.SetActive(false);
    }

    // Bubbles are the same size over every speaker: a scaled-down speaker (say a boss shrunk to fit) would otherwise
    // shrink its bubble and text with it.
    private void Place()
    {
        Vector3 scale = transform.lossyScale;
        float sx = Mathf.Max(0.0001f, Mathf.Abs(scale.x)), sy = Mathf.Max(0.0001f, Mathf.Abs(scale.y));
        root.transform.localScale = new Vector3(1f / sx, 1f / sy, 1f);
        root.transform.localPosition = worldOffset ? new Vector3(offset.x / sx, offset.y / sy, 0f) : (Vector3)offset;
    }

    // The fade runs in Update rather than a coroutine, because Hide can be called while the object is being
    // switched off (a prompt whose trigger is disabled as its scene unloads), when coroutines can't start.
    private void FadeTo(float target)
    {
        targetAlpha = target;
        fading = true;
        if (fadeDuration <= 0f) FinishFade();
    }

    private void Update()
    {
        if (typing)
        {
            typed += Time.deltaTime * typingSpeed;
            int shown = Mathf.FloorToInt(typed);
            text.maxVisibleCharacters = shown;
            if (shown >= text.textInfo.characterCount) FinishTyping();
        }

        if (!fading) return;

        alpha = Mathf.MoveTowards(alpha, targetAlpha, Time.deltaTime / fadeDuration);
        SetAlpha(alpha);
        if (alpha == targetAlpha) FinishFade();
    }

    // A bubble switched off part way through a fade is left where the fade was heading.
    private void OnDisable()
    {
        if (fading) FinishFade();
    }

    private void FinishFade()
    {
        fading = false;
        alpha = targetAlpha;
        if (root == null) return;

        SetAlpha(alpha);
        if (alpha <= 0f) root.SetActive(false);
    }

    // Never shorter than the frame art, so its ornamented ends aren't squashed; snapped to whole art pixels.
    private Vector2 FrameSize(Vector2 size)
    {
        float ppu = frame.pixelsPerUnit;
        float width = Mathf.Max(size.x, minWidth);
        float height = Mathf.Max(size.y, frame.rect.height / ppu);
        return new Vector2(Mathf.Ceil(width * ppu) / ppu, Mathf.Ceil(height * ppu) / ppu);
    }

    private void SetAlpha(float alpha)
    {
        if (text == null || background == null) return;
        text.color = new Color(textColor.r, textColor.g, textColor.b, textColor.a * alpha);
        Color tint = frame != null ? Color.white : backgroundColor;
        background.color = new Color(tint.r, tint.g, tint.b, tint.a * alpha);
    }
}
