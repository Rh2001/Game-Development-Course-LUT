using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[Serializable]
public class DialogueLine
{
    [Tooltip("Who says the line: the speech bubble appears over their head.")]
    public Transform speaker;

    [TextArea(2, 4)]
    public string text;
}

// A conversation: lines said one after another in the same framed speech bubbles as signs. Each line types out,
// and Interact, Attack or Jump shows the rest of it, then moves on to the next line. Start it with Play, e.g.
// from a DialogueTrigger. It doesn't stop the hero by itself; whatever plays it decides that.
public class Dialogue : MonoBehaviour
{
    [SerializeField] private DialogueLine[] lines =
    {
        new DialogueLine { text = "Write the first line here." },
    };

    [Tooltip("Seconds a line stays up after it has finished typing before moving on by itself.")]
    [SerializeField, Min(0f)] private float autoAdvanceTime;

    [Tooltip("Seconds before a new line accepts a button press.")]
    [SerializeField, Min(0f)] private float inputDelay = 0.2f;

    [Tooltip("Gap between the top of the speaker's body and the bottom of their speech bubble, in units.")]
    [SerializeField] private float bubbleGap = 0.6f;

    [Tooltip("Pause between one line closing and the next one opening, in seconds.")]
    [SerializeField, Min(0f)] private float pauseBetweenLines = 0.15f;

    // True while any dialogue in the scene is being played, e.g. so other things can wait for it.
    public static bool AnyPlaying => playing > 0;

    public bool IsPlaying { get; private set; }

    private static int playing;
    private InputAction[] advanceActions;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        playing = 0;
    }

    private void Awake()
    {
        InputActionMap map = InputSystem.actions != null ? InputSystem.actions.FindActionMap("Player") : null;
        advanceActions = map == null
            ? new InputAction[0]
            : new[] { map.FindAction("Interact"), map.FindAction("Attack"), map.FindAction("Jump") };
    }

    // Prepares the bubbles and the font's letters while the scene loads, so the first line doesn't stall.
    private void Start()
    {
        var hero = FindFirstObjectByType<HeroController>();
        foreach (DialogueLine line in lines)
        {
            Transform speaker = SpeakerOf(line, hero);
            if (speaker != null) BubbleFor(speaker).Prewarm(line.text);
        }
    }

    private void OnDisable()
    {
        if (IsPlaying) Finish();
    }

    public void Play(Action onFinished = null)
    {
        if (IsPlaying) return;
        StartCoroutine(PlayLines(onFinished));
    }

    // Plays the dialogue as a little scene: the hero stops where they are (finishing a jump first), turns to
    // face faceTowards if one is given, and gets control back once the last line closes. A level-up that's
    // pausing the game is let finish first, since it hands the hero's control back when it ends.
    public void PlayCutscene(Transform faceTowards, Action onFinished = null, float settleTime = 1.5f)
    {
        if (IsPlaying) return;
        StartCoroutine(Cutscene(faceTowards, settleTime, onFinished));
    }

    private IEnumerator Cutscene(Transform faceTowards, float settleTime, Action onFinished)
    {
        while (Time.timeScale == 0f) yield return null;

        var hero = FindFirstObjectByType<HeroController>();
        bool stopped = hero != null && !hero.Stats.Health.IsDead;
        if (stopped)
        {
            hero.SetInputEnabled(false);
            var body = hero.GetComponent<Rigidbody2D>();
            for (float waited = 0f; waited < settleTime; waited += Time.deltaTime)
            {
                if (hero.IsGrounded && (body == null || Mathf.Abs(body.linearVelocity.x) < 0.1f)) break;
                yield return null;
            }

            if (faceTowards != null)
            {
                int side = faceTowards.position.x >= hero.transform.position.x ? 1 : -1;
                if (side != hero.Facing) hero.PlaceAt(hero.transform.position, side, true);
            }
        }

        bool done = false;
        Play(() => done = true);
        while (!done) yield return null;

        // A frame later, so the button that closed the last line doesn't also make the hero attack or jump.
        yield return null;
        if (stopped && hero != null && !hero.Stats.Health.IsDead) hero.SetInputEnabled(true);
        onFinished?.Invoke();
    }

    private IEnumerator PlayLines(Action onFinished)
    {
        IsPlaying = true;
        playing++;
        var hero = FindFirstObjectByType<HeroController>();

        // A speaker's "press to talk" prompt shares their speech bubble, so it would stay up until they first speak.
        // Hide it now; whatever started the conversation brings it back afterwards if the hero is still in range.
        foreach (DialogueLine line in lines)
        {
            Transform speaker = SpeakerOf(line, hero);
            if (speaker != null && speaker.TryGetComponent(out SpeechBubble prompt) && prompt.Owner is InteractionPrompt)
                prompt.Hide();
        }

        foreach (DialogueLine line in lines)
        {
            Transform speaker = SpeakerOf(line, hero);
            if (speaker == null || string.IsNullOrEmpty(line.text)) continue;

            SpeechBubble bubble = BubbleFor(speaker);
            bubble.Show(line.text, this, true);

            float shownAt = Time.time;
            float typedAt = -1f;
            while (true)
            {
                yield return null;
                if (bubble.Owner != this) break;

                if (!bubble.IsTyping && typedAt < 0f) typedAt = Time.time;
                bool pressed = Time.time - shownAt >= inputDelay && AdvancePressed();

                if (bubble.IsTyping)
                {
                    if (pressed) bubble.FinishTyping();
                    continue;
                }

                bool timedOut = autoAdvanceTime > 0f && Time.time - typedAt >= autoAdvanceTime;
                if (pressed || timedOut) break;
            }

            if (bubble.Owner == this) bubble.Hide();
            if (pauseBetweenLines > 0f) yield return new WaitForSeconds(pauseBetweenLines);
        }

        Finish();
        onFinished?.Invoke();
    }

    private void Finish()
    {
        IsPlaying = false;
        playing = Mathf.Max(0, playing - 1);
    }

    private bool AdvancePressed()
    {
        foreach (InputAction action in advanceActions)
        {
            if (action != null && action.WasPressedThisFrame()) return true;
        }
        return false;
    }

    // A line given to any playable character (or to nobody) is said by whichever one the player is using.
    private static Transform SpeakerOf(DialogueLine line, HeroController hero)
    {
        if (line.speaker != null && line.speaker.GetComponent<HeroController>() == null) return line.speaker;
        return hero != null ? hero.transform : null;
    }

    // One bubble per speaker, the same one signs use, raised to sit just over the speaker's head.
    private SpeechBubble BubbleFor(Transform speaker)
    {
        SpeechBubble bubble = speaker.GetComponent<SpeechBubble>();
        if (bubble == null) bubble = speaker.gameObject.AddComponent<SpeechBubble>();

        float top = HeadHeight(speaker);
        float lift = speaker.TryGetComponent(out SpeechBubbleHeight height) ? height.ExtraHeight : 0f;
        if (top > 0f) bubble.Configure(new Vector2(0f, top + bubbleGap + lift), 5f);
        return bubble;
    }

    // Height of the speaker's solid body above their position, which for characters is at their feet.
    // Townsfolk with no solid body (only an interaction trigger) use the top of what's drawn of their sprite
    // instead: its outline, not its frame, since a frame can have lots of empty space above the character.
    private static float HeadHeight(Transform speaker)
    {
        foreach (Collider2D part in speaker.GetComponents<Collider2D>())
        {
            if (!part.isTrigger) return part.bounds.max.y - speaker.position.y;
        }

        var renderer = speaker.GetComponentInChildren<SpriteRenderer>();
        if (renderer == null || renderer.sprite == null) return 0f;

        float top = float.MinValue;
        foreach (Vector2 point in renderer.sprite.vertices) top = Mathf.Max(top, point.y);
        return renderer.transform.TransformPoint(new Vector3(0f, top, 0f)).y - speaker.position.y;
    }
}
