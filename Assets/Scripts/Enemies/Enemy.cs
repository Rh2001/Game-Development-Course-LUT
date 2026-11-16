using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(Health))]
public abstract class Enemy : MonoBehaviour
{
    [Header("Combat")]
    [SerializeField] private int contactDamage = 6;
    [SerializeField] private int experienceReward = 25;
    [SerializeField] private Vector2 hurtKnockback = new Vector2(3f, 3f);
    [SerializeField] protected float hurtStunTime = 0.25f;
    [SerializeField] private Color hurtFlashColor = new Color(1f, 0.4f, 0.4f);
    [SerializeField] private float hurtFlashTime = 0.1f;

    [Header("Visuals")]
    [SerializeField] private bool spriteFacesRight;
    [SerializeField] private GameObject deathEffect;
    [SerializeField] private float deathEffectLifetime = 0.5f;

    [Tooltip("Seconds the body stays after dying, so a death animation can play, before it vanishes in the death effect. 0 removes it at once.")]
    [SerializeField] private float corpseTime;

    [Header("Sounds")]
    [Tooltip("Played once when the enemy first notices the hero. One is picked at random if there are several. Leave empty for silence.")]
    [SerializeField] private AudioClip[] wakeUpSounds;

    [Tooltip("Played when the enemy dies. One is picked at random if there are several. Leave empty for silence.")]
    [SerializeField] private AudioClip[] deathSounds;

    [Tooltip("Volume of the wake-up and death sounds.")]
    [SerializeField, Range(0f, 1f)] private float soundVolume = 1f;

    [Header("Drops")]
    [Tooltip("Chance this kind of enemy drops anything when killed, in percent. If it does, the loot table picks what drops.")]
    [SerializeField, Range(0f, 100f)] private float dropChance = 30f;

    [Tooltip("What this enemy can drop, and how likely each item is once a drop happens. Leave empty to use the shared EnemyLoot table in Assets/Resources.")]
    [SerializeField] private LootTable lootTable;

    protected Rigidbody2D rb;
    protected BoxCollider2D body;
    protected SpriteRenderer sprite;
    protected Animator animator;
    protected Health health;
    protected HeroController hero;
    protected Health heroHealth;

    protected int facing = -1;
    protected bool grounded;
    protected bool IsDead { get; private set; }

    private bool hasWokenUp;

    protected virtual bool DealsContactDamage => true;

    // False while an enemy shouldn't be knocked back or interrupted by hits, e.g. mid-attack. It still takes damage.
    protected virtual bool Staggers => true;

    // How long the body stays after dying. Enemies with their own death sequence can ask for longer.
    protected virtual float CorpseTime => corpseTime;

    private static readonly List<Enemy> active = new List<Enemy>();

    private Collider2D[] colliders;
    private int currentAnimation;
    private ContactFilter2D solidFilter;
    private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sprite = GetComponentInChildren<SpriteRenderer>();
        animator = GetComponentInChildren<Animator>();
        health = GetComponent<Health>();
        rb.freezeRotation = true;

        foreach (BoxCollider2D box in GetComponents<BoxCollider2D>())
        {
            if (!box.isTrigger) body = box;
        }

        colliders = GetComponents<Collider2D>();
        solidFilter = new ContactFilter2D { useTriggers = false };
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry()
    {
        active.Clear();
    }

    protected virtual void OnDestroy()
    {
        active.Remove(this);
    }

    // Call when the enemy first notices the hero. Plays a wake-up sound the first time only.
    protected void WakeUp()
    {
        if (hasWokenUp) return;
        hasWokenUp = true;
        PlaySound(wakeUpSounds);
    }

    // Plays from a short-lived object of its own, so the sound isn't cut off when the enemy is destroyed.
    private void PlaySound(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return;

        AudioClip clip = clips[Random.Range(0, clips.Length)];
        if (clip == null) return;

        var player = new GameObject($"{name} Sound").AddComponent<AudioSource>();
        player.transform.position = transform.position;
        player.outputAudioMixerGroup = VolumeSettings.SfxGroup;
        player.PlayOneShot(clip, soundVolume);
        Destroy(player.gameObject, clip.length);
    }

    private void IgnoreOtherEnemies()
    {
        active.RemoveAll(enemy => enemy == null);

        foreach (Enemy other in active)
        {
            foreach (Collider2D mine in colliders)
            {
                foreach (Collider2D theirs in other.colliders)
                    Physics2D.IgnoreCollision(mine, theirs);
            }
        }

        active.Add(this);
    }

    protected virtual void OnEnable()
    {
        health.Damaged += HandleDamaged;
        health.Died += HandleDied;
    }

    protected virtual void OnDisable()
    {
        health.Damaged -= HandleDamaged;
        health.Died -= HandleDied;
    }

    protected virtual void Start()
    {
        IgnoreOtherEnemies();

        hero = FindFirstObjectByType<HeroController>();
        if (hero == null) return;

        heroHealth = hero.Stats.Health;
        foreach (Collider2D heroCollider in hero.GetComponents<Collider2D>())
            Physics2D.IgnoreCollision(body, heroCollider);
    }

    protected virtual void FixedUpdate()
    {
        grounded = CheckGround();
    }

    private void LateUpdate()
    {
        sprite.flipX = (facing > 0) != spriteFacesRight;
    }

    protected virtual void OnHurt()
    {
    }

    protected virtual void OnDied()
    {
    }

    protected bool HeroAlive()
    {
        return hero != null && heroHealth != null && !heroHealth.IsDead;
    }

    protected float DistanceToHero()
    {
        return Vector2.Distance(hero.transform.position, transform.position);
    }

    protected void FaceHero()
    {
        if (!HeroAlive()) return;

        float dx = hero.transform.position.x - transform.position.x;
        if (Mathf.Abs(dx) > 0.1f) facing = dx > 0f ? 1 : -1;
    }

    protected void SetHorizontalSpeed(float speed)
    {
        rb.linearVelocity = new Vector2(speed, rb.linearVelocity.y);
    }

    // Solves the jump so the arc peaks height above the higher of the two points and comes down on target.
    protected void LaunchToward(Vector2 target, float height, float maxHorizontalSpeed)
    {
        float gravity = Mathf.Abs(Physics2D.gravity.y) * rb.gravityScale;
        float dx = target.x - transform.position.x;
        float dy = target.y - transform.position.y;
        float apex = height + Mathf.Max(0f, dy);

        float riseSpeed = Mathf.Sqrt(2f * gravity * apex);
        float airTime = riseSpeed / gravity + Mathf.Sqrt(2f * Mathf.Max(apex - dy, 0.01f) / gravity);
        float horizontalSpeed = Mathf.Clamp(dx / airTime, -maxHorizontalSpeed, maxHorizontalSpeed);

        rb.linearVelocity = new Vector2(horizontalSpeed, riseSpeed);
    }

    protected bool BlockedAhead()
    {
        if (!grounded) return false;

        var direction = new Vector2(facing, 0f);
        int count = body.Cast(direction, solidFilter, hits, 0.1f);
        for (int i = 0; i < count; i++)
        {
            if (!IsDynamic(hits[i]) && !OneWayPlatform.IsOneWay(hits[i].collider) && Mathf.Abs(hits[i].normal.x) > 0.7f) return true;
        }

        Bounds bounds = body.bounds;
        var frontFoot = new Vector2(facing > 0 ? bounds.max.x + 0.1f : bounds.min.x - 0.1f, bounds.min.y + 0.05f);
        count = Physics2D.Raycast(frontFoot, Vector2.down, solidFilter, hits, 1f);
        for (int i = 0; i < count; i++)
        {
            if (!IsDynamic(hits[i])) return false;
        }
        return true;
    }

    protected void PlayAnimation(int animation, bool restart = false)
    {
        if (animation == currentAnimation && !restart) return;

        currentAnimation = animation;
        animator.Play(animation, 0, 0f);
    }

    private bool CheckGround()
    {
        int count = body.Cast(Vector2.down, solidFilter, hits, 0.05f);
        for (int i = 0; i < count; i++)
        {
            if (!IsDynamic(hits[i]) && hits[i].normal.y > 0.6f && OneWayPlatform.CanStandOn(hits[i], body)) return true;
        }
        return false;
    }

    private static bool IsDynamic(RaycastHit2D hit)
    {
        return hit.rigidbody != null && hit.rigidbody.bodyType == RigidbodyType2D.Dynamic;
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (IsDead || !DealsContactDamage || !HeroAlive()) return;
        if (other.attachedRigidbody == null || other.attachedRigidbody.gameObject != hero.gameObject) return;

        heroHealth.TakeDamage(contactDamage, transform.position);
    }

    private void HandleDamaged(Vector2 source)
    {
        if (health.IsDead) return;

        StartCoroutine(Flash());
        if (!Staggers) return;

        int away = source.x > transform.position.x ? -1 : 1;
        facing = -away;
        rb.linearVelocity = new Vector2(hurtKnockback.x * away, hurtKnockback.y);
        OnHurt();
    }

    private IEnumerator Flash()
    {
        sprite.color = hurtFlashColor;
        yield return new WaitForSeconds(hurtFlashTime);
        sprite.color = Color.white;
    }

    private void HandleDied()
    {
        IsDead = true;

        if (hero != null) hero.Stats.AddExperience(experienceReward);

        LootTable loot = lootTable != null ? lootTable : LootTable.Default;
        if (loot != null && dropChance > 0f && Random.value * 100f <= dropChance)
            loot.Roll(body != null ? (Vector2)body.bounds.center : (Vector2)transform.position);

        PlaySound(deathSounds);

        if (CorpseTime <= 0f)
        {
            Vanish();
            return;
        }

        rb.linearVelocity = new Vector2(0f, Mathf.Min(rb.linearVelocity.y, 0f));
        OnDied();
        StartCoroutine(VanishAfterCorpseTime());
    }

    private IEnumerator VanishAfterCorpseTime()
    {
        yield return new WaitForSeconds(CorpseTime);
        Vanish();
    }

    private void Vanish()
    {
        if (deathEffect != null)
        {
            GameObject effect = Instantiate(deathEffect, sprite.bounds.center, Quaternion.identity);
            Destroy(effect, deathEffectLifetime);
        }

        Destroy(gameObject);
    }
}
