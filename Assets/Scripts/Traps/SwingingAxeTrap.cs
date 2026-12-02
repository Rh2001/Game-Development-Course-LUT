using UnityEngine;

// An axe on a chain that hangs from a ceiling beam. It rests tucked up under the beam, rattles its chain as a
// warning, drops and swings through the space below, hangs for a moment, then is hauled back up.
// Triggered mode starts that when the hero walks underneath; Periodic mode repeats it on a timer.
// Only the steel blade (and its motion trail) hurts, using a hit area measured from each frame of the art.
// Place it with its pivot on the underside of a ceiling.
public class SwingingAxeTrap : MonoBehaviour
{
    public enum Mode { Triggered, Periodic }

    private enum Phase { Idle, Warning, Swinging, Hanging, Retracting }

    [Header("Behaviour")]
    [SerializeField] private Mode mode = Mode.Triggered;

    [Tooltip("Triggered: the hero sets it off within this many units to either side of the beam...")]
    [SerializeField] private float triggerHalfWidth = 3f;

    [Tooltip("...and no more than this far below it.")]
    [SerializeField] private float triggerDepth = 9f;

    [Tooltip("Periodic: seconds between swings, counted from when the axe is back up.")]
    [SerializeField, Min(0f)] private float interval = 2f;

    [Tooltip("Periodic: seconds before the first swing.")]
    [SerializeField, Min(0f)] private float startDelay;

    [Tooltip("Seconds the axe stays tucked up after it's back, before it can go again.")]
    [SerializeField, Min(0f)] private float cooldown = 1f;

    [Tooltip("Seconds it hangs at the bottom before being hauled back up.")]
    [SerializeField, Min(0f)] private float hangTime = 0.6f;

    [Header("Damage")]
    [Tooltip("Damage a hit does to the hero, before the hero's defense.")]
    [SerializeField] private int damage = 10;

    [Header("Animation")]
    [SerializeField] private Sprite[] idleFrames;
    [SerializeField] private Sprite[] warningFrames;
    [SerializeField] private Sprite[] swingFrames;
    [SerializeField] private Sprite[] hangFrames;
    [SerializeField] private Sprite[] retractFrames;

    [Tooltip("The hit area of each swing frame in units, relative to the pivot.")]
    [SerializeField] private Rect[] swingHitAreas;

    [SerializeField] private Rect[] hangHitAreas;
    [SerializeField] private Rect[] retractHitAreas;

    [SerializeField, Min(1f)] private float idleFramesPerSecond = 8f;
    [SerializeField, Min(1f)] private float warningFramesPerSecond = 15f;
    [SerializeField, Min(1f)] private float swingFramesPerSecond = 16f;
    [SerializeField, Min(1f)] private float hangFramesPerSecond = 8f;
    [SerializeField, Min(1f)] private float retractFramesPerSecond = 12f;

    [Header("Sound")]
    [Tooltip("Played as the chain rattles before the drop.")]
    [SerializeField] private AudioClip[] warningSounds;

    [Tooltip("Played as the axe drops and swings.")]
    [SerializeField] private AudioClip[] swingSounds;

    [Tooltip("Played as the axe is hauled back up.")]
    [SerializeField] private AudioClip[] retractSounds;

    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;

    [Tooltip("Sounds only play while the axe is on screen or within this many units of the screen's edge.")]
    [SerializeField, Min(0f)] private float hearingMargin = 4f;

    private SpriteRenderer sprite;
    private AudioSource audioSource;
    private HeroController hero;
    private Collider2D heroBody;
    private Phase phase = Phase.Idle;
    private float phaseTime;
    private float readyAt;
    private Rect currentHitArea;
    private bool audioPaused;

    private void Awake()
    {
        sprite = GetComponent<SpriteRenderer>();
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.outputAudioMixerGroup = VolumeSettings.SfxGroup;
    }

    private void Start()
    {
        hero = FindFirstObjectByType<HeroController>();
        if (hero != null) heroBody = hero.GetComponent<BoxCollider2D>();
        readyAt = Time.time + (mode == Mode.Periodic ? startDelay : 0f);
        Enter(Phase.Idle);
    }

    private void Update()
    {
        PauseSoundWhileFrozen();
        phaseTime += Time.deltaTime;

        switch (phase)
        {
            case Phase.Idle:
                Loop(idleFrames, idleFramesPerSecond);
                if (Time.time >= readyAt && ShouldStart()) Enter(Phase.Warning);
                break;
            case Phase.Warning:
                if (PlayOnce(warningFrames, warningFramesPerSecond, null)) Enter(Phase.Swinging);
                break;
            case Phase.Swinging:
                if (PlayOnce(swingFrames, swingFramesPerSecond, swingHitAreas)) Enter(Phase.Hanging);
                break;
            case Phase.Hanging:
                Loop(hangFrames, hangFramesPerSecond, hangHitAreas);
                if (phaseTime >= hangTime) Enter(Phase.Retracting);
                break;
            case Phase.Retracting:
                if (PlayOnce(retractFrames, retractFramesPerSecond, retractHitAreas))
                {
                    readyAt = Time.time + (mode == Mode.Periodic ? Mathf.Max(interval, cooldown) : cooldown);
                    Enter(Phase.Idle);
                }
                break;
        }
    }

    private void FixedUpdate()
    {
        if (currentHitArea.width <= 0f || hero == null || heroBody == null) return;

        Health heroHealth = hero.Stats.Health;
        if (heroHealth.IsDead) return;

        Bounds hit = WorldHitArea();
        if (!hit.Intersects(heroBody.bounds)) return;

        Vector2 impact = Health.OverlapCenter(hit, heroBody.bounds);
        heroHealth.TakeDamage(damage, hit.center, impact);
    }

    private bool ShouldStart()
    {
        if (mode == Mode.Periodic) return true;
        if (hero == null || hero.Stats.Health.IsDead) return false;

        Vector2 offset = hero.transform.position - transform.position;
        return Mathf.Abs(offset.x) <= triggerHalfWidth && offset.y <= 0.5f && offset.y >= -triggerDepth;
    }

    private void Enter(Phase next)
    {
        phase = next;
        phaseTime = 0f;
        currentHitArea = default;

        switch (next)
        {
            case Phase.Warning: Play(warningSounds); break;
            case Phase.Swinging: Play(swingSounds); break;
            case Phase.Retracting: Play(retractSounds); break;
        }
    }

    private void Loop(Sprite[] frames, float fps, Rect[] areas = null)
    {
        if (frames == null || frames.Length == 0) return;
        int index = (int)(phaseTime * fps) % frames.Length;
        Show(frames, areas, index);
    }

    // Returns true once the last frame has been shown for its full time.
    private bool PlayOnce(Sprite[] frames, float fps, Rect[] areas)
    {
        if (frames == null || frames.Length == 0) return true;
        int index = (int)(phaseTime * fps);
        if (index >= frames.Length) return true;
        Show(frames, areas, index);
        return false;
    }

    private void Show(Sprite[] frames, Rect[] areas, int index)
    {
        sprite.sprite = frames[index];
        currentHitArea = areas != null && index < areas.Length ? areas[index] : default;
    }

    private Bounds WorldHitArea()
    {
        Rect r = currentHitArea;
        float x = sprite.flipX ? -r.center.x : r.center.x;
        Vector3 center = transform.TransformPoint(new Vector3(x, r.center.y, 0f));
        Vector3 scale = transform.lossyScale;
        return new Bounds(center, new Vector3(r.width * Mathf.Abs(scale.x), r.height * Mathf.Abs(scale.y), 1f));
    }

    private void Play(AudioClip[] clips)
    {
        if (!Audible()) return;
        AudioClip clip = Sfx.Pick(clips);
        if (clip != null) audioSource.PlayOneShot(clip, volume);
    }

    private bool Audible()
    {
        Camera view = Camera.main;
        if (view == null || !view.orthographic) return true;

        float halfHeight = view.orthographicSize + hearingMargin;
        float halfWidth = view.orthographicSize * view.aspect + hearingMargin;
        Vector2 offset = transform.position - view.transform.position;
        return Mathf.Abs(offset.x) <= halfWidth && Mathf.Abs(offset.y) <= halfHeight;
    }

    private void PauseSoundWhileFrozen()
    {
        bool frozen = Time.timeScale == 0f;
        if (frozen == audioPaused) return;
        audioPaused = frozen;
        if (frozen) audioSource.Pause();
        else audioSource.UnPause();
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 p = transform.position;
        if (mode == Mode.Triggered)
        {
            Gizmos.color = new Color(1f, 0.8f, 0.2f);
            Gizmos.DrawWireCube(p + Vector3.down * triggerDepth / 2f, new Vector3(triggerHalfWidth * 2f, triggerDepth, 0f));
        }
        if (Application.isPlaying && currentHitArea.width > 0f)
        {
            Gizmos.color = Color.red;
            Bounds b = WorldHitArea();
            Gizmos.DrawWireCube(b.center, b.size);
        }
    }
}
