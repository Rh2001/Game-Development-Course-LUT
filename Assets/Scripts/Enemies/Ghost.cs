using UnityEngine;

// A hooded ghost with a lantern. It hangs in the air, bobbing, until the hero comes near; then its halo flares and
// it floats after them, slowly gathering speed and drifting straight through walls and floors. It gives up and
// drifts home if the hero gets far enough away. Killed, it fades out as it rises.
public class Ghost : Enemy
{
    private enum State { Drifting, Chasing, Returning }

    [Header("Noticing")]
    [Tooltip("It starts floating after the hero once they come within this distance, in units.")]
    [SerializeField] private float noticeRange = 9f;

    [Tooltip("It gives up and drifts back to where it was placed once the hero is this far away, in units.")]
    [SerializeField] private float loseRange = 20f;

    [Header("Floating")]
    [Tooltip("Top speed while floating after the hero, in units per second.")]
    [SerializeField] private float floatSpeed = 2.6f;

    [Tooltip("How quickly it gets up to speed and turns, in units per second per second.")]
    [SerializeField] private float acceleration = 3f;

    [Tooltip("Speed drifting back home, in units per second.")]
    [SerializeField] private float returnSpeed = 1.5f;

    [Tooltip("Height above the hero's feet it aims for, in units.")]
    [SerializeField] private float aimHeight = 1.4f;

    [Tooltip("How far it bobs up and down, in units.")]
    [SerializeField] private float bobHeight = 0.25f;

    [Tooltip("Bobs per second.")]
    [SerializeField] private float bobFrequency = 0.6f;

    [Header("Look")]
    [Tooltip("How see-through it is, from 0 to 1.")]
    [SerializeField, Range(0.1f, 1f)] private float opacity = 0.85f;

    [Tooltip("How far up it drifts while fading away on death, in units.")]
    [SerializeField] private float deathRise = 1.2f;

    private static readonly int FloatAnim = Animator.StringToHash("Float");
    private static readonly int HauntAnim = Animator.StringToHash("Haunt");

    private State state = State.Drifting;
    private Vector2 home;
    private Vector2 velocity;
    private Vector2 knockback;
    private float hurtTimer;
    private float bobTime;
    private float deathTimer = -1f;

    protected override void Awake()
    {
        base.Awake();
        if (Removed) return;
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        bobTime = Random.value * 10f;
    }

    protected override void Start()
    {
        base.Start();
        home = rb.position;
        PlayAnimation(FloatAnim);
        SetAlpha(opacity);
    }

    private void Update()
    {
        if (deathTimer >= 0f)
        {
            deathTimer += Time.deltaTime;
            float t = Mathf.Clamp01(deathTimer / Mathf.Max(CorpseTime, 0.01f));
            SetAlpha(opacity * (1f - t));
            return;
        }

        if (IsDead) return;
        // A slow shimmer, so it never quite looks solid.
        SetAlpha(opacity * (0.85f + 0.15f * Mathf.Sin(Time.time * 3.1f)));
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        float dt = Time.fixedDeltaTime;

        if (IsDead)
        {
            rb.MovePosition(rb.position + Vector2.up * (deathRise / Mathf.Max(CorpseTime, 0.01f)) * dt);
            return;
        }

        bobTime += dt;
        Vector2 bob = Vector2.up * (Mathf.Sin(bobTime * bobFrequency * Mathf.PI * 2f) * bobHeight);
        Vector2 bobStep = bob - Vector2.up * (Mathf.Sin((bobTime - dt) * bobFrequency * Mathf.PI * 2f) * bobHeight);

        // Knocked back by a hit: slides away and slows, then carries on.
        if (hurtTimer > 0f)
        {
            hurtTimer -= dt;
            knockback = Vector2.MoveTowards(knockback, Vector2.zero, 12f * dt);
            rb.MovePosition(rb.position + knockback * dt);
            return;
        }

        UpdateState();

        Vector2 target = Vector2.zero;
        float speed = 0f;
        switch (state)
        {
            case State.Chasing:
                target = (Vector2)hero.transform.position + Vector2.up * aimHeight;
                speed = floatSpeed;
                FaceHero();
                break;
            case State.Returning:
                target = home;
                speed = returnSpeed;
                if (Mathf.Abs(home.x - rb.position.x) > 0.1f) facing = home.x > rb.position.x ? 1 : -1;
                break;
            default:
                if (HeroAlive()) FaceHero();
                break;
        }

        Vector2 wanted = Vector2.zero;
        if (speed > 0f)
        {
            Vector2 toTarget = target - rb.position;
            // Eases in over the last unit so it settles instead of jittering on the spot.
            wanted = toTarget.normalized * speed * Mathf.Clamp01(toTarget.magnitude);
        }
        velocity = Vector2.MoveTowards(velocity, wanted, acceleration * dt);
        rb.MovePosition(rb.position + velocity * dt + bobStep);
    }

    private void UpdateState()
    {
        bool heroAround = HeroAlive();
        float distance = heroAround ? DistanceToHero() : float.MaxValue;

        switch (state)
        {
            case State.Drifting:
            case State.Returning:
                if (distance <= noticeRange) StartChasing();
                else if (state == State.Returning && Vector2.Distance(rb.position, home) < 0.2f)
                {
                    state = State.Drifting;
                    velocity = Vector2.zero;
                    PlayAnimation(FloatAnim);
                }
                break;
            case State.Chasing:
                if (distance > loseRange)
                {
                    state = State.Returning;
                    PlayAnimation(FloatAnim);
                }
                break;
        }
    }

    private void StartChasing()
    {
        state = State.Chasing;
        PlayAnimation(HauntAnim);
        WakeUp();
    }

    protected override void OnHurt()
    {
        // The base gives the body a knockback velocity; a floating body moves itself, so it's taken over here.
        knockback = rb.linearVelocity;
        rb.linearVelocity = Vector2.zero;
        velocity = Vector2.zero;
        hurtTimer = hurtStunTime;
        if (state != State.Chasing) StartChasing();
    }

    protected override void OnDied()
    {
        rb.linearVelocity = Vector2.zero;
        deathTimer = 0f;
        PlayAnimation(FloatAnim);
    }

    private void SetAlpha(float alpha)
    {
        Color color = sprite.color;
        color.a = alpha;
        sprite.color = color;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.5f, 0.8f, 1f);
        Gizmos.DrawWireSphere(transform.position, noticeRange);
        Gizmos.color = new Color(0.5f, 0.8f, 1f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, loseRange);
    }
}
