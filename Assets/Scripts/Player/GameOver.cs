using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// What happens when the character dies: the death animation plays out, the music fades away and a game over
// tune plays. Then the game picks up again from the last save, or from the start in the hub if there's no save.
[RequireComponent(typeof(Health))]
public class GameOver : MonoBehaviour
{
    [Header("Slow Motion")]
    [Tooltip("How fast the game runs while the character falls, e.g. 0.35 is about a third of normal speed. 1 turns the slow motion off.")]
    [SerializeField, Range(0.05f, 1f)] private float slowMotionSpeed = 0.35f;

    [Tooltip("Real seconds the game stays at full slow motion.")]
    [SerializeField, Min(0f)] private float slowMotionHold = 0.6f;

    [Tooltip("Real seconds the game takes to speed back up to normal afterwards.")]
    [SerializeField, Min(0f)] private float slowMotionRecover = 0.8f;

    [Header("Red Flash")]
    [Tooltip("Colour of the single screen flash when the character dies. Its alpha is how strong the flash gets at its peak: keep it low so it stays gentle. Alpha 0 turns it off.")]
    [SerializeField] private Color flashColor = new Color(0.7f, 0f, 0f, 0.28f);

    [Tooltip("Real seconds the flash takes to come up.")]
    [SerializeField, Min(0f)] private float flashIn = 0.08f;

    [Tooltip("Real seconds the flash takes to fade away. Keep it soft rather than snappy.")]
    [SerializeField, Min(0.1f)] private float flashOut = 0.6f;

    [Header("Music And Restart")]
    [Tooltip("Played once after the music has faded out. The game restarts when it ends.")]
    [SerializeField] private AudioClip music;

    [Tooltip("Volume of the game over music.")]
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.8f;

    [Tooltip("Seconds to wait once the death animation has finished before the music starts to fade.")]
    [SerializeField, Min(0f)] private float pauseAfterDeath = 0.5f;

    [Tooltip("Seconds the level's music takes to fade away.")]
    [SerializeField, Min(0f)] private float musicFadeOut = 1.5f;

    [Tooltip("Seconds to wait before restarting when there's no game over music.")]
    [SerializeField, Min(0f)] private float silentWait = 2f;

    [Tooltip("Scene the game starts over in when there's no save file.")]
    [SerializeField] private string restartScene = "Hub";

    [Tooltip("Save slot that's loaded after dying, if there is a save in it.")]
    [SerializeField, Min(0)] private int saveSlot;

    private Health health;
    private Animator animator;
    private const int FlashSortingOrder = 100;

    private float normalFixedStep;
    private GameObject flash;
    private bool running;
    private bool slowed;

    private void Awake()
    {
        health = GetComponent<Health>();
        animator = GetComponentInChildren<Animator>();
    }

    private void OnEnable()
    {
        health.Died += OnDied;
    }

    // Never leave the game slowed down, e.g. if the scene changes mid slow motion.
    private void OnDisable()
    {
        health.Died -= OnDied;
        if (slowed) SetSpeed(1f);
        if (flash != null) Destroy(flash);
    }

    private void OnDied()
    {
        if (running) return;
        running = true;
        StartCoroutine(RedFlash());
        StartCoroutine(SlowMotion());
        StartCoroutine(Run());
    }

    // One soft flash, never repeated, drawn over the HUD and under the screen fader. On real time so the
    // slow motion doesn't stretch it.
    private IEnumerator RedFlash()
    {
        if (flashColor.a <= 0f) yield break;

        RectTransform canvas = UiTheme.CreateHudCanvas("Death Flash", FlashSortingOrder);
        flash = canvas.gameObject;
        var image = new GameObject("Flash", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.rectTransform.SetParent(canvas, false);
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.offsetMin = Vector2.zero;
        image.rectTransform.offsetMax = Vector2.zero;
        image.raycastTarget = false;

        float elapsed = 0f;
        while (elapsed < flashIn + flashOut)
        {
            elapsed += Time.unscaledDeltaTime;
            float strength = elapsed < flashIn ? elapsed / Mathf.Max(flashIn, 0.001f) : 1f - (elapsed - flashIn) / flashOut;
            image.color = new Color(flashColor.r, flashColor.g, flashColor.b, flashColor.a * Mathf.Clamp01(strength));
            yield return null;
        }

        Destroy(flash);
        flash = null;
    }

    // Runs on real time so it keeps going while the game itself is slowed down. While something else has
    // paused the game, such as the level up popup, it waits rather than overriding the pause.
    private IEnumerator SlowMotion()
    {
        if (slowMotionSpeed >= 1f) yield break;

        while (Time.timeScale == 0f) yield return null;
        normalFixedStep = Time.fixedDeltaTime / Time.timeScale;
        slowed = true;
        SetSpeed(slowMotionSpeed);
        yield return new WaitForSecondsRealtime(slowMotionHold);

        float elapsed = 0f;
        while (elapsed < slowMotionRecover)
        {
            if (Time.timeScale > 0f)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / slowMotionRecover);
                SetSpeed(Mathf.Lerp(slowMotionSpeed, 1f, t * t));
            }
            yield return null;
        }

        while (Time.timeScale == 0f) yield return null;
        SetSpeed(1f);
        slowed = false;
    }

    // The physics step shrinks with the game speed so movement stays smooth instead of stepping.
    private void SetSpeed(float speed)
    {
        Time.timeScale = speed;
        Time.fixedDeltaTime = normalFixedStep * speed;
    }

    private IEnumerator Run()
    {
        yield return new WaitForSeconds(DeathAnimationLength() + pauseAfterDeath);

        MusicDirector.Silence(musicFadeOut, false);
        yield return new WaitForSeconds(musicFadeOut);

        float wait = silentWait;
        if (music != null)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.outputAudioMixerGroup = VolumeSettings.MasterGroup;
            source.clip = music;
            source.volume = musicVolume;
            source.Play();
            wait = music.length;
        }
        yield return new WaitForSeconds(wait);

        while (ScreenFader.IsBusy) yield return null;
        if (SaveSystem.HasSave(saveSlot) && SaveSystem.LoadGame(saveSlot)) yield break;

        // No save to go back to, so it's a fresh start: nothing opened or beaten carries over.
        WorldState.Clear();
        ScreenFader.LoadScene(restartScene);
    }

    // Each character's death clip is named after it, e.g. HeroDeath or WaterPriestessDeath.
    private float DeathAnimationLength()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return 0f;

        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
        {
            if (clip != null && clip.name.EndsWith("Death")) return clip.length;
        }
        return 0f;
    }
}
