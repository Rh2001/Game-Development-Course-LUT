using UnityEngine;

// Lies hidden until the hero comes near, bursts out of a flare of fire, then sprints at the hero and explodes on
// contact for heavy damage, destroying itself (no experience or drops for that). It's fragile, so a quick hit or
// two kills it first, which counts as a normal kill.
public class BurningGhoul : Enemy
{
    private enum State { Dormant, Appearing, Chasing, Charging, Hurt, Exploded }

    [Header("Appearing")]
    [Tooltip("Appears when the hero comes within this many units sideways...")]
    [SerializeField] private float appearRadius = 7f;

    [Tooltip("...and is at most this far above or below it.")]
    [SerializeField] private float appearHeight = 3f;

    [Tooltip("Seconds it stands in its flare of fire before it starts running.")]
    [SerializeField] private float appearTime = 0.4f;

    [Tooltip("Flames played at its feet as it appears.")]
    [SerializeField] private Sprite[] appearFrames;

    [SerializeField, Min(1f)] private float appearFramesPerSecond = 14f;
    [SerializeField] private float appearScale = 0.8f;

    [Header("Running")]
    [Tooltip("Speed while running at the hero.")]
    [SerializeField] private float runSpeed = 6.5f;

    [Tooltip("Within this many units of the hero it reaches out and charges at Charge Speed.")]
    [SerializeField] private float chargeRange = 3.5f;

    [Tooltip("Speed of the final charge.")]
    [SerializeField] private float chargeSpeed = 9.5f;

    [Header("Explosion")]
    [Tooltip("Damage the explosion does to the hero, before the hero's defense.")]
    [SerializeField] private int explosionDamage = 18;

    [Tooltip("The hero is caught in the explosion within this many units of the ghoul's middle.")]
    [SerializeField] private float explosionRadius = 1.8f;

    [Tooltip("The explosion, played where the ghoul stood.")]
    [SerializeField] private Sprite[] explosionFrames;

    [SerializeField, Min(1f)] private float explosionFramesPerSecond = 16f;
    [SerializeField] private float explosionScale = 1.2f;

    [Tooltip("Played when it explodes.")]
    [SerializeField] private AudioClip[] explosionSounds;

    [SerializeField, Range(0f, 1f)] private float explosionVolume = 1f;

    [Tooltip("Flames left behind when it's killed before reaching the hero.")]
    [SerializeField] private Sprite[] burnOutFrames;

    private static readonly int RunAnim = Animator.StringToHash("Run");
    private static readonly int ChargeAnim = Animator.StringToHash("Charge");

    private State state;
    private float stateTimer;
    private BoxCollider2D hitArea;
    private Collider2D heroBody;

    // The ghoul hurts by exploding, not by touch.
    protected override bool DealsContactDamage => false;

    protected override void Awake()
    {
        base.Awake();
        if (Removed) return;

        foreach (BoxCollider2D box in GetComponents<BoxCollider2D>())
        {
            if (box.isTrigger) hitArea = box;
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        health.Died += BurnOut;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        health.Died -= BurnOut;
    }

    protected override void Start()
    {
        base.Start();
        if (hero != null) heroBody = hero.GetComponent<BoxCollider2D>();

        state = State.Dormant;
        health.Invulnerable = true;
        sprite.enabled = false;
        PlayAnimation(RunAnim);
        animator.speed = 0f;
    }

    private void Update()
    {
        if (IsDead || state == State.Exploded) return;
        stateTimer += Time.deltaTime;

        switch (state)
        {
            case State.Dormant:
                if (HeroAlive() && HeroInAppearRange()) Appear();
                break;

            case State.Appearing:
                FaceHero();
                if (stateTimer >= appearTime) Run();
                break;

            case State.Chasing:
                FaceHero();
                if (HeroAlive() && Mathf.Abs(hero.transform.position.x - transform.position.x) <= chargeRange
                    && Mathf.Abs(hero.transform.position.y - transform.position.y) < 2f)
                    Charge();
                break;

            case State.Charging:
                FaceHero();
                break;

            case State.Hurt:
                if (stateTimer >= hurtStunTime && grounded) Run();
                break;
        }
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (IsDead || state == State.Exploded) return;

        switch (state)
        {
            case State.Chasing: SetHorizontalSpeed(BlockedAhead() ? 0f : facing * runSpeed); break;
            case State.Charging: SetHorizontalSpeed(BlockedAhead() ? 0f : facing * chargeSpeed); break;
            case State.Hurt: break;
            default: SetHorizontalSpeed(0f); break;
        }

        if (state != State.Dormant && TouchingHero()) Explode();
    }

    protected override void OnHurt()
    {
        if (state == State.Exploded) return;
        state = State.Hurt;
        stateTimer = 0f;
    }

    private bool HeroInAppearRange()
    {
        Vector2 offset = hero.transform.position - transform.position;
        return Mathf.Abs(offset.x) <= appearRadius && Mathf.Abs(offset.y) <= appearHeight;
    }

    private bool TouchingHero()
    {
        return HeroAlive() && heroBody != null && hitArea != null && hitArea.bounds.Intersects(heroBody.bounds);
    }

    private void Appear()
    {
        state = State.Appearing;
        stateTimer = 0f;
        FaceHero();
        sprite.enabled = true;
        animator.speed = 1f;
        PlayAnimation(RunAnim, true);
        PlayEffect(appearFrames, appearFramesPerSecond, appearScale, sprite.sortingOrder - 1);
        WakeUp();
    }

    private void Run()
    {
        state = State.Chasing;
        stateTimer = 0f;
        health.Invulnerable = false;
        PlayAnimation(RunAnim);
    }

    private void Charge()
    {
        state = State.Charging;
        stateTimer = 0f;
        PlayAnimation(ChargeAnim);
    }

    // Blows up where it stands: hurts the hero if they're caught in it, then the ghoul is gone.
    private void Explode()
    {
        state = State.Exploded;
        Vector2 center = body.bounds.center;

        if (HeroAlive())
        {
            Vector2 nearest = heroBody != null ? heroBody.ClosestPoint(center) : (Vector2)hero.transform.position;
            if (Vector2.Distance(nearest, center) <= explosionRadius)
                heroHealth.TakeDamage(explosionDamage, center, nearest);
        }

        PlayEffect(explosionFrames, explosionFramesPerSecond, explosionScale, 50);
        PlayClip(explosionSounds, explosionVolume);
        Destroy(gameObject);
    }

    // Killed before it got there: it burns out in a small harmless flare (the usual death effect plays too).
    private void BurnOut()
    {
        if (state == State.Exploded) return;
        PlayEffect(burnOutFrames, appearFramesPerSecond, appearScale, 50);
    }

    private void PlayEffect(Sprite[] frames, float fps, float scale, int order)
    {
        if (frames == null || frames.Length == 0) return;
        SpriteBurst.Spawn(frames, fps, transform.position, scale, facing > 0, sprite.sortingLayerName, order);
    }

    // From a short-lived object, so the sound outlives the ghoul.
    private void PlayClip(AudioClip[] clips, float volume)
    {
        Sfx.PlayDetached(clips, transform.position, volume, $"{name} Explosion Sound");
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 position = transform.position;
        Gizmos.color = new Color(1f, 0.5f, 0.1f);
        Gizmos.DrawWireCube(position + Vector3.up * 1.3f, new Vector3(appearRadius * 2f, appearHeight * 2f, 0f));
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(position + Vector3.up * 1.2f, explosionRadius);
    }
}
