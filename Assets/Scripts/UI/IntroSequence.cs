using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Writes out paragraphs of story text one letter at a time. Used for the intro, and as an interlude when a scene
// transition sends the hero through this scene on the way to a new area: then the transition picks which
// chapter is shown, and the hero carries on to the transition's target scene afterwards.
public class IntroSequence : MonoBehaviour
{
    [System.Serializable]
    private class Chapter
    {
        [Tooltip("Name a scene transition uses to pick this text, in its Interlude Chapter field.")]
        public string id = "";

        [Tooltip("The paragraphs shown for this chapter, one at a time.")]
        [TextArea(3, 10)] public string[] paragraphs = new string[0];
    }

    [SerializeField] private TMP_Text text;

    [Tooltip("Shown when the scene is played on its own, and for interludes whose chapter isn't in Chapters.")]
    [SerializeField, TextArea(3, 10)] private string[] paragraphs;

    [Tooltip("Text for each place the hero can arrive from as an interlude.")]
    [SerializeField] private Chapter[] chapters = new Chapter[0];

    [Tooltip("Scene loaded afterwards when this isn't playing as an interlude.")]
    [SerializeField] private string nextScene = "Hub";

    [Tooltip("World flag set as the story hands over to Next Scene, e.g. so the town knows to play its opening.")]
    [SerializeField] private string flagWhenDone = "hub_opening_pending";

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
    private string[] shown;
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
        shown = ChooseParagraphs();
        StartCoroutine(Play());
    }

    private string[] ChooseParagraphs()
    {
        string wanted = SceneTravel.InInterlude ? SceneTravel.InterludeChapter : null;
        if (!string.IsNullOrEmpty(wanted))
        {
            foreach (Chapter chapter in chapters)
            {
                if (chapter != null && chapter.id == wanted) return chapter.paragraphs;
            }
            Debug.LogWarning($"{name}: no chapter called '{wanted}', so the default paragraphs are shown.", this);
        }
        return paragraphs ?? new string[0];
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

        for (int i = 0; i < shown.Length; i++)
        {
            if (i > 0) yield return FadeText(0f);

            yield return TypeParagraph(shown[i]);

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
        if (SceneTravel.InInterlude) SceneTravel.ContinueJourney();
        else
        {
            if (!string.IsNullOrEmpty(flagWhenDone)) WorldState.Set(flagWhenDone);
            ScreenFader.LoadScene(nextScene);
        }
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
