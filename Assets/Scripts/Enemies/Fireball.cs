using System.Collections.Generic;
using UnityEngine;

// A projectile that flies in a straight line, hurts the hero on contact and bursts against walls and floors.
// It passes through one-way platforms, other enemies, the enemy that threw it and whatever the thrower was
// standing on, so an enemy on a ledge can shoot down past its own edge.
[RequireComponent(typeof(SpriteRenderer))]
public class Fireball : MonoBehaviour
{
    [Tooltip("Frames the fireball loops through while flying.")]
    [SerializeField] private Sprite[] frames;

    [Tooltip("Frames per second of the flying animation.")]
    [SerializeField, Min(0.1f)] private float framesPerSecond = 10f;

    [Tooltip("Damage done to the hero on a hit.")]
    [SerializeField, Min(1)] private int damage = 5;

    [Tooltip("Radius of the fireball's hit area, in units.")]
    [SerializeField, Min(0.05f)] private float hitRadius = 0.4f;

    [Tooltip("Seconds before a fireball that hasn't hit anything fizzles out.")]
    [SerializeField, Min(0.1f)] private float lifetime = 4f;

    [Tooltip("Seconds the fireball takes to flare up and fade when it hits something.")]
    [SerializeField, Min(0.01f)] private float burstTime = 0.2f;

    [Tooltip("How much bigger the fireball grows as it bursts.")]
    [SerializeField, Min(1f)] private float burstGrowth = 1.8f;

    private readonly List<Collider2D> overlaps = new List<Collider2D>();
    private readonly List<Collider2D> passThrough = new List<Collider2D>();

    private SpriteRenderer spriteRenderer;
    private ContactFilter2D filter;
    private Transform owner;
    private Vector2 velocity;
    private Vector3 baseScale;
    private float age;
    private float burstAge = -1f;

    public static Fireball Launch(Fireball prefab, Vector2 position, Vector2 velocity, Transform owner, IEnumerable<Collider2D> ignore = null)
    {
        Fireball fireball = Instantiate(prefab, position, Quaternion.identity);
        fireball.velocity = velocity;
        fireball.owner = owner;
        if (ignore != null) fireball.passThrough.AddRange(ignore);
        fireball.spriteRenderer.flipX = velocity.x < 0f;
        return fireball;
    }

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        filter = new ContactFilter2D { useTriggers = true };
        baseScale = transform.localScale;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (burstAge >= 0f)
        {
            Burst(dt);
            return;
        }

        age += dt;
        if (frames != null && frames.Length > 0)
            spriteRenderer.sprite = frames[Mathf.FloorToInt(age * framesPerSecond) % frames.Length];

        transform.position += (Vector3)(velocity * dt);
        if (age >= lifetime || CheckHits()) burstAge = 0f;
    }

    private bool CheckHits()
    {
        int count = Physics2D.OverlapCircle(transform.position, hitRadius, filter, overlaps);
        for (int i = 0; i < count; i++)
        {
            Collider2D other = overlaps[i];
            if (owner != null && other.transform.IsChildOf(owner)) continue;
            if (passThrough.Contains(other)) continue;

            Rigidbody2D body = other.attachedRigidbody;
            HeroController hero = body != null ? body.GetComponent<HeroController>() : null;
            if (hero != null)
            {
                if (other.isTrigger) continue;
                hero.Stats.Health.TakeDamage(damage, transform.position, transform.position);
                return true;
            }

            if (other.isTrigger || OneWayPlatform.IsOneWay(other)) continue;
            if (body != null && (body.bodyType != RigidbodyType2D.Static || body.GetComponent<Enemy>() != null)) continue;
            return true;
        }
        return false;
    }

    private void Burst(float dt)
    {
        burstAge += dt;
        float t = Mathf.Clamp01(burstAge / burstTime);
        transform.localScale = baseScale * Mathf.Lerp(1f, burstGrowth, t);
        Color color = spriteRenderer.color;
        color.a = 1f - t;
        spriteRenderer.color = color;
        if (t >= 1f) Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0.1f);
        Gizmos.DrawWireSphere(transform.position, hitRadius);
    }
}
