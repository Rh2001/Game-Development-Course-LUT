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

    [Tooltip("Seconds the body stays after dying.")]
    [SerializeField] private float corpseTime;

    [Header("Sounds")]
    [Tooltip("Played once when the enemy first notices the hero.")]
    [SerializeField] private AudioClip[] wakeUpSounds;

    [Tooltip("Played when the enemy dies.")]
    [SerializeField] private AudioClip[] deathSounds;

    [Tooltip("Volume of the wake-up and death sounds.")]
    [SerializeField, Range(0f, 1f)] private float soundVolume = 1f;

    [Header("Drops")]
    [Tooltip("Chance this kind of enemy drops anything when killed, in percent.")]
    [SerializeField, Range(0f, 100f)] private float dropChance = 30f;

    [Tooltip("What this enemy can drop, and how likely each item is once a drop happens.")]
    [SerializeField] private LootTable lootTable;

    [Header("Saving")]
    [Tooltip("Stays dead once killed: the kill goes into the save file, and the enemy doesn't appear when its scene loads again.")]
    [SerializeField] private bool staysDefeated;

    [Tooltip("Name the kill is saved under.")]
    [SerializeField] private string saveId = "";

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

    // Set when a saved kill removes the enemy in Awake. Subclasses' Awake should stop there too.
    protected bool Removed { get; private set; }

    private bool hasWokenUp;

    protected virtual bool DealsContactDamage => true;

    // Which way the art faces, for enemies that change shape mid-fight.
    protected bool SpriteFacesRight
    {
        get => spriteFacesRight;
        set => spriteFacesRight = value;
    }

    // False while an enemy shouldn't be knocked back or interrupted by hits, e.g. mid-attack. It still takes damage.
    protected virtual bool Staggers => true;

    // How long the body stays after dying. Enemies with their own death sequence can ask for longer.
    protected virtual float CorpseTime => corpseTime;

    // True while a death sequence of unknown length (e.g. a dying speech) is still going: the body stays past
    // Corpse Time until it's false.
    protected virtual bool HoldsCorpse => false;

    protected virtual bool StaysDefeated => staysDefeated;
    // The name this enemy's kill is saved under, e.g. for a door that opens once a boss is beaten.
    public string DefeatKey => !string.IsNullOrEmpty(saveId) ? saveId : WorldState.SceneKey("defeated", this);

    private static readonly List<Enemy> active = new List<Enemy>();

    private Collider2D[] colliders;
    private readonly Collider2D[] boxHits = new Collider2D[16];
    private static readonly ContactFilter2D HeroBoxFilter = new ContactFilter2D { useTriggers = true };
    private int currentAnimation;
    private ContactFilter2D solidFilter;
    private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();

    // An enemy that was killed for good is switched off before it can enable, wake or play a sound.
    // Loading a save restores the world state before the scene loads, so this sees the saved kills.
    protected virtual void Awake()
    {
        // Needed first: switching off below still runs OnDisable, which unsubscribes from it.
        health = GetComponent<Health>();

        if (StaysDefeated && WorldState.IsSet(DefeatKey))
        {
            Removed = true;
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }

        rb = GetComponent<Rigidbody2D>();
        sprite = GetComponentInChildren<SpriteRenderer>();
        animator = GetComponentInChildren<Animator>();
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
        Sfx.PlayDetached(clips, transform.position, soundVolume, $"{name} Sound");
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

    // Damages the hero once if any part of them is inside the box, e.g. a sword swing. 'source' is where the blow
    // comes from (for knockback); the hit spark goes where the box and the hero overlap. Returns whether it landed.
    protected bool HitHeroInBox(Vector2 centre, Vector2 size, int damage, Vector2 source)
    {
        if (!HeroAlive()) return false;

        int count = Physics2D.OverlapBox(centre, size, 0f, HeroBoxFilter, boxHits);
        for (int i = 0; i < count; i++)
        {
            Rigidbody2D other = boxHits[i].attachedRigidbody;
            if (other == null || other.gameObject != hero.gameObject) continue;

            heroHealth.TakeDamage(damage, source, Health.OverlapCenter(new Bounds(centre, size), boxHits[i].bounds));
            return true;
        }
        return false;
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

        bool wasInvincible = heroHealth.IsInvincible;
        heroHealth.TakeDamage(contactDamage, transform.position, ContactPoint(other));
        if (!wasInvincible && heroHealth.IsInvincible) OnHitHero();
    }

    // Called when touching the hero actually hurt them (not when the hit was blocked or they were invincible).
    protected virtual void OnHitHero()
    {
    }

    // Where touching the hero landed: the middle of where this enemy's hit area and the hero overlap.
    private Vector2 ContactPoint(Collider2D heroPart)
    {
        foreach (Collider2D mine in colliders)
        {
            if (mine != null && mine.isTrigger && mine.bounds.Intersects(heroPart.bounds))
                return Health.OverlapCenter(mine.bounds, heroPart.bounds);
        }
        return heroPart.ClosestPoint(transform.position);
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
        if (StaysDefeated) WorldState.Set(DefeatKey);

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
        while (HoldsCorpse) yield return null;
        Vanish();
    }

    private void Vanish()
    {
        if (deathEffect != null)
        {
            GameObject effect = Instantiate(deathEffect, DeathEffectPosition(), Quaternion.identity);
            Destroy(effect, deathEffectLifetime);
        }

        Destroy(gameObject);
    }

    // Centred on what the last frame actually draws rather than its whole sprite cell, which for big sheets
    // is mostly empty space above a body lying on the ground. It's also kept low enough that the effect
    // rests on the ground under the body instead of floating above it.
    private Vector3 DeathEffectPosition()
    {
        Bounds drawn = DrawnBounds();
        Vector3 position = drawn.center;

        var effectSprite = deathEffect.GetComponentInChildren<SpriteRenderer>();
        if (effectSprite != null && effectSprite.sprite != null)
        {
            float halfHeight = effectSprite.sprite.bounds.extents.y * Mathf.Abs(deathEffect.transform.localScale.y);
            position.y = Mathf.Min(position.y, drawn.min.y + halfHeight);
        }
        return position;
    }

    private Bounds DrawnBounds()
    {
        Sprite shown = sprite.sprite;
        Vector2[] vertices = shown != null ? shown.vertices : null;
        if (vertices == null || vertices.Length == 0) return sprite.bounds;

        var bounds = new Bounds(ToWorld(vertices[0]), Vector3.zero);
        for (int i = 1; i < vertices.Length; i++) bounds.Encapsulate(ToWorld(vertices[i]));
        return bounds;

        Vector3 ToWorld(Vector2 vertex) =>
            sprite.transform.TransformPoint(new Vector3(sprite.flipX ? -vertex.x : vertex.x, sprite.flipY ? -vertex.y : vertex.y));
    }
}
