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

    public Object Owner { get; private set; }
    public bool IsShowing => root != null && root.activeSelf && Owner != null;

    private GameObject root;
    private TextMeshPro text;
    private SpriteRenderer background;
    private Sprite frame;
    private Coroutine fade;

    public void Configure(Vector2 newOffset, float newFontSize)
    {
        offset = newOffset;
        fontSize = newFontSize;

        if (root != null)
        {
            root.transform.localPosition = offset;
            text.fontSize = fontSize;
        }
    }

    public void Prewarm(string sample)
    {
        if (root == null) Build();
        if (Owner == null) StartCoroutine(PrewarmRoutine(sample));
    }

    // Draws the text once while invisible so the font, material and shader
    // are loaded during scene load instead of on first use.
    private IEnumerator PrewarmRoutine(string sample)
    {
        root.SetActive(true);
        text.text = sample;
        text.ForceMeshUpdate(true);

        yield return null;

        if (Owner == null && fade == null) root.SetActive(false);
    }

    public void Show(string message, Object owner)
    {
        if (root == null) Build();

        Owner = owner;
        root.SetActive(true);
        text.text = message;
        text.ForceMeshUpdate(true);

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
        FadeTo(0f);
    }

    private void Build()
    {
        root = new GameObject("Speech Bubble");
        root.transform.SetParent(transform, false);
        root.transform.localPosition = offset;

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
        if (font != null) text.font = font;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Bottom;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.rectTransform.pivot = new Vector2(0.5f, 0f);
        text.rectTransform.sizeDelta = new Vector2(maxWidth, 20f);
        text.sortingOrder = sortingOrder + 1;

        SetAlpha(0f);
        root.SetActive(false);
    }

    private void FadeTo(float target)
    {
        if (fade != null) StopCoroutine(fade);
        fade = StartCoroutine(Fade(target));
    }

    private IEnumerator Fade(float target)
    {
        float start = text.alpha;
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            SetAlpha(Mathf.Lerp(start, target, elapsed / fadeDuration));
            yield return null;
        }

        SetAlpha(target);
        if (target <= 0f) root.SetActive(false);
        fade = null;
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
        text.color = new Color(textColor.r, textColor.g, textColor.b, textColor.a * alpha);
        Color tint = frame != null ? Color.white : backgroundColor;
        background.color = new Color(tint.r, tint.g, tint.b, tint.a * alpha);
    }
}
