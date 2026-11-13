using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class IntroSequence : MonoBehaviour
{
    [SerializeField] private TMP_Text text;
    [SerializeField, TextArea(3, 10)] private string[] paragraphs;
    [SerializeField] private string nextScene = "Hub";

    [Header("Timing")]
    [SerializeField] private float startDelay = 0.5f;
    [SerializeField] private float charactersPerSecond = 35f;
    [SerializeField] private float letterFadeDuration = 0.3f;
    [SerializeField] private float punctuationPause = 0.25f;
    [SerializeField] private float paragraphFadeDuration = 0.5f;

    [Header("Optional")]
    [SerializeField] private GameObject continuePrompt;

    private const string PauseCharacters = ".,!?;:";

    private CanvasGroup textGroup;
    private float[] revealTimes;
    private byte[] baseAlpha;
    private bool leaving;

    private void Awake()
    {
        textGroup = text.GetComponent<CanvasGroup>();
        if (textGroup == null) textGroup = text.gameObject.AddComponent<CanvasGroup>();

        text.text = string.Empty;
        if (continuePrompt != null) continuePrompt.SetActive(false);
    }

    private void Start()
    {
        StartCoroutine(Play());
    }

    private void Update()
    {
        if (!leaving && SkipPressed())
        {
            StopAllCoroutines();
            StartCoroutine(Leave());
        }
    }

    private IEnumerator Play()
    {
        yield return new WaitForSecondsRealtime(startDelay);

        for (int i = 0; i < paragraphs.Length; i++)
        {
            if (i > 0) yield return FadeText(0f);

            yield return TypeParagraph(paragraphs[i]);

            SetPromptVisible(true);
            yield return null;
            while (!AdvancePressed()) yield return null;
            SetPromptVisible(false);
        }

        yield return Leave();
    }

    private IEnumerator TypeParagraph(string paragraph)
    {
        text.text = paragraph;
        text.ForceMeshUpdate();
        PrepareReveal();
        ApplyReveal(0f);
        textGroup.alpha = 1f;

        float duration = revealTimes.Length > 0 ? revealTimes[revealTimes.Length - 1] + letterFadeDuration : 0f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            yield return null;
            elapsed = AdvancePressed() ? duration : elapsed + Time.unscaledDeltaTime;
            ApplyReveal(elapsed);
        }
    }

    private void PrepareReveal()
    {
        TMP_TextInfo info = text.textInfo;
        revealTimes = new float[info.characterCount];
        baseAlpha = new byte[info.characterCount];

        float time = 0f;
        for (int i = 0; i < info.characterCount; i++)
        {
            TMP_CharacterInfo character = info.characterInfo[i];
            revealTimes[i] = time;
            time += 1f / charactersPerSecond;
            if (PauseCharacters.IndexOf(character.character) >= 0) time += punctuationPause;

            if (character.isVisible)
                baseAlpha[i] = info.meshInfo[character.materialReferenceIndex].colors32[character.vertexIndex].a;
        }
    }

    // Fades each letter in individually by editing the alpha of its four mesh vertices.
    private void ApplyReveal(float elapsed)
    {
        TMP_TextInfo info = text.textInfo;
        for (int i = 0; i < info.characterCount; i++)
        {
            TMP_CharacterInfo character = info.characterInfo[i];
            if (!character.isVisible) continue;

            float t = letterFadeDuration > 0f
                ? Mathf.Clamp01((elapsed - revealTimes[i]) / letterFadeDuration)
                : (elapsed >= revealTimes[i] ? 1f : 0f);

            byte alpha = (byte)(baseAlpha[i] * Mathf.SmoothStep(0f, 1f, t));
            Color32[] colors = info.meshInfo[character.materialReferenceIndex].colors32;
            for (int v = 0; v < 4; v++)
                colors[character.vertexIndex + v].a = alpha;
        }

        text.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
    }

    private IEnumerator FadeText(float target)
    {
        float start = textGroup.alpha;
        float elapsed = 0f;

        while (elapsed < paragraphFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            textGroup.alpha = Mathf.Lerp(start, target, elapsed / paragraphFadeDuration);
            yield return null;
        }

        textGroup.alpha = target;
    }

    private IEnumerator Leave()
    {
        leaving = true;
        SetPromptVisible(false);
        yield return FadeText(0f);
        ScreenFader.LoadScene(nextScene);
    }

    private void SetPromptVisible(bool visible)
    {
        if (continuePrompt != null) continuePrompt.SetActive(visible);
    }

    private static bool AdvancePressed()
    {
        return (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            || (Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame))
            || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame)
            || (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame);
    }

    private static bool SkipPressed()
    {
        return (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
    }
}
