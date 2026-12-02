using System.Collections.Generic;
using UnityEngine;

// A small burning skull that drifts about near where it was placed. When it sees the hero it stops, turns to look
// at them and lets out its sound, then comes at them, curving after them as they move and speeding up to twice its
// starting speed, and explodes on impact with the hero or a wall. Shot down first, it bursts harmlessly. It flies,
// so it isn't held up by gravity or knocked back.
public class FireSkull : Enemy
{
    private enum State { Wandering, Flaring, Homing, Exploded }

    [Header("Wandering")]
    [Tooltip("Drifts around within this many units of where it was placed.")]
    [SerializeField] private float wanderRadius = 3.5f;

    [SerializeField] private float wanderSpeed = 1.5f;

    [Tooltip("How far it bobs up and down while drifting.")]
    [SerializeField] private float bobHeight = 0.25f;

    [SerializeField] private float bobFrequency = 1.5f;

    [Header("Noticing the hero")]
    [Tooltip("Notices the hero within this many units, if no wall is in between.")]
    [SerializeField] private float sightRange = 8f;

    [Tooltip("Seconds it stops and stares at the hero, its sound playing, before it comes at them: the hero's warning.")]
    [SerializeField] private float flareTime = 0.5f;

    [Tooltip("Played every time it notices the hero, as it turns to look at them.")]
    [SerializeField] private AudioClip[] noticeSounds;

    [SerializeField, Range(0f, 1f)] private float noticeVolume = 1f;

    [Tooltip("How quickly it speeds up and slows down while drifting, in units per second per second.")]
    [SerializeField] private float acceleration = 12f;

    [Header("Homing")]
    [Tooltip("Speed it sets off at when it comes for the hero.")]
    [SerializeField] private float startSpeed = 7f;

    [Tooltip("Speed it builds up to while homing in: twice its starting speed.")]
    [SerializeField] private float topSpeed = 14f;

    [Tooltip("Seconds it takes to build up from Start Speed to Top Speed.")]
    [SerializeField, Min(0.01f)] private float speedUpTime = 1f;

    [Tooltip("How sharply it can turn after the hero, in degrees per second.")]
    [SerializeField] private float turnRate = 200f;

    [Tooltip("Gives up and drifts again once the hero is further away than this.")]
    [SerializeField] private float loseRange = 16f;

    [Header("Explosion")]
    [Tooltip("Damage the explosion does to the hero, before the hero's defense.")]
    [SerializeField] private int explosionDamage = 10;

    [Tooltip("The hero is caught in the explosion within this many units of the skull.")]
    [SerializeField] private float explosionRadius = 1.6f;

    [Tooltip("The explosion, the wizard's burning frames.")]
    [SerializeField] private Sprite[] explosionFrames;

    [SerializeField, Min(1f)] private float explosionFramesPerSecond = 16f;

    [Tooltip("Size of the explosion.")]
    [SerializeField] private float explosionScale = 0.8f;

    [Tooltip("Size of the harmless burst when it's shot down.")]
    [SerializeField] private float shotDownScale = 0.5f;

    [Tooltip("Played when it explodes.")]
    [SerializeField] private AudioClip[] explosionSounds;

    [SerializeField, Range(0f, 1f)] private float explosionVolume = 1f;

    private static readonly int FlyAnim = Animator.StringToHash("Fly");

    private State state;
    private float stateTimer;
    private float age;
    private Vector2 home;
    private Vector2 wanderTarget;
    private Vector2 velocity;
    private Vector2 position;
    private BoxCollider2D hitArea;
    private Collider2D heroBody;
    private ContactFilter2D levelFilter;
    private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
    private readonly List<Collider2D> overlaps = new List<Collider2D>();

    // It hurts by exploding, not by touch.
    protected override bool DealsContactDamage => false;
    protected override bool Staggers => false;

    protected override void Awake()
    {
        base.Awake();
        if (Removed) return;

        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        foreach (BoxCollider2D box in GetComponents<BoxCollider2D>())
        {
            if (box.isTrigger) hitArea = box;
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        health.Died += BurstWhenShot;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        health.Died -= BurstWhenShot;
    }

    protected override void Start()
    {
        base.Start();
        if (hero != null) heroBody = hero.GetComponent<BoxCollider2D>();
        levelFilter = new ContactFilter2D { useTriggers = false };
        home = position = rb.position;
        age = Random.value * 10f;
        PickWanderTarget();
        state = State.Wandering;
        PlayAnimation(FlyAnim);
    }

    private void Update()
    {
        if (IsDead || state == State.Exploded) return;
        stateTimer += Time.deltaTime;

        switch (state)
        {
            case State.Wandering:
                if (SeesHero())
                {
                    // Stops, turns to look at the hero and lets out its sound, every time it spots them.
                    state = State.Flaring;
                    stateTimer = 0f;
                    FaceHero();
                    PlayClip(noticeSounds, noticeVolume);
                }
                break;

            case State.Flaring:
                FaceHero();
                if (stateTimer >= flareTime)
                {
                    // Sets straight off at the hero at its starting speed.
                    state = State.Homing;
                    stateTimer = 0f;
                    velocity = (HeroCenter() - position).normalized * startSpeed;
                }
                break;

            case State.Homing:
                if (!HeroAlive() || DistanceToHero() > loseRange)
                {
                    home = position;
                    PickWanderTarget();
                    state = State.Wandering;
                }
                break;
        }
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (IsDead || state == State.Exploded) return;

        float dt = Time.fixedDeltaTime;
        age += dt;

        switch (state)
        {
            case State.Wandering: Drift(dt); break;
            case State.Flaring: velocity = Vector2.MoveTowards(velocity, Vector2.zero, acceleration * 3f * dt); break;
            case State.Homing: Home(dt); break;
        }

        position += velocity * dt;
        float bob = state == State.Homing ? 0f : Mathf.Sin(age * bobFrequency * Mathf.PI * 2f) * bobHeight;
        rb.MovePosition(position + Vector2.up * bob);

        if (state == State.Homing && (TouchingHero() || TouchingWall())) Explode();
    }

    // Floats towards a random spot near home at an easy pace, picking a new one on arrival.
    private void Drift(float dt)
    {
        Vector2 toTarget = wanderTarget - position;
        if (toTarget.magnitude < 0.2f || PathBlocked(position, wanderTarget)) PickWanderTarget();

        Vector2 desired = toTarget.normalized * wanderSpeed;
        velocity = Vector2.MoveTowards(velocity, desired, acceleration * 0.25f * dt);
        if (Mathf.Abs(velocity.x) > 0.05f) facing = velocity.x > 0f ? 1 : -1;
    }

    // Turns towards the hero at a limited rate, so it curves in rather than snapping round, while building up from
    // its starting speed to twice that. It keeps looking at the hero the whole way.
    private void Home(float dt)
    {
        Vector2 toHero = HeroCenter() - position;
        float speed = Mathf.Lerp(startSpeed, topSpeed, stateTimer / speedUpTime);
        Vector2 heading = velocity.sqrMagnitude > 0.0001f ? velocity.normalized : toHero.normalized;
        Vector3 turned = Vector3.RotateTowards(heading, toHero.normalized, turnRate * Mathf.Deg2Rad * dt, 0f);
        velocity = (Vector2)turned * speed;
        FaceHero();
    }

    private void PickWanderTarget()
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            Vector2 candidate = home + Random.insideUnitCircle * wanderRadius;
            if (!PathBlocked(position, candidate))
            {
                wanderTarget = candidate;
                return;
            }
        }
        wanderTarget = home;
    }

    private Vector2 HeroCenter()
    {
        return heroBody != null ? (Vector2)heroBody.bounds.center : (Vector2)hero.transform.position + Vector2.up * 1.3f;
    }

    private bool SeesHero()
    {
        return HeroAlive() && Vector2.Distance(HeroCenter(), position) <= sightRange && !PathBlocked(position, HeroCenter());
    }

    // Walls and floors are in the way; one-way platforms, triggers and moving bodies aren't.
    private bool PathBlocked(Vector2 from, Vector2 to)
    {
        int count = Physics2D.Linecast(from, to, levelFilter, hits);
        for (int i = 0; i < count; i++)
        {
            if (IsWall(hits[i].collider)) return true;
        }
        return false;
    }

    private bool TouchingHero()
    {
        return HeroAlive() && heroBody != null && hitArea != null && hitArea.bounds.Intersects(heroBody.bounds);
    }

    private bool TouchingWall()
    {
        int count = Physics2D.OverlapCircle(position, 0.3f, levelFilter, overlaps);
        for (int i = 0; i < count; i++)
        {
            if (IsWall(overlaps[i])) return true;
        }
        return false;
    }

    private bool IsWall(Collider2D other)
    {
        if (other == null || other.isTrigger) return false;
        if (other.attachedRigidbody != null && other.attachedRigidbody.bodyType != RigidbodyType2D.Static) return false;
        return !OneWayPlatform.IsOneWay(other);
    }

    // Blows up where it is: hurts the hero if they're caught in it, then the skull is gone.
    private void Explode()
    {
        state = State.Exploded;

        if (HeroAlive())
        {
            Vector2 nearest = heroBody != null ? heroBody.ClosestPoint(position) : (Vector2)hero.transform.position;
            if (Vector2.Distance(nearest, position) <= explosionRadius)
                heroHealth.TakeDamage(explosionDamage, position, nearest);
        }

        PlayExplosion(explosionScale);
        PlayClip(explosionSounds, explosionVolume);
        Destroy(gameObject);
    }

    // Shot down before it got there: it bursts in a small harmless flash of the same flames.
    private void BurstWhenShot()
    {
        if (state == State.Exploded) return;
        PlayExplosion(shotDownScale);
    }

    private void PlayExplosion(float scale)
    {
        if (explosionFrames == null || explosionFrames.Length == 0) return;

        // The frames grow up from their bottom edge; drop them so the blast is centred on the skull.
        float height = explosionFrames[0].bounds.size.y * scale;
        Vector3 at = new Vector3(position.x, position.y - height * 0.45f, 0f);
        SpriteBurst.Spawn(explosionFrames, explosionFramesPerSecond, at, scale, facing > 0, sprite.sortingLayerName, 50);
    }

    // From a short-lived object, so the sound outlives the skull.
    private void PlayClip(AudioClip[] clips, float volume)
    {
        Sfx.PlayDetached(clips, position, volume, $"{name} Sound");
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 at = Application.isPlaying ? (Vector3)home : transform.position;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(at, wanderRadius);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, sightRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
}
