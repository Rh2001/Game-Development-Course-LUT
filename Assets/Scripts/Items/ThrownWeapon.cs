using System.Collections.Generic;
using UnityEngine;

// A sub weapon the hero has thrown: it flies straight, hits the first enemy (or anything else that takes damage)
// in its path for the sub weapon's fixed damage, and stops against walls and floors. It passes through the hero,
// one-way platforms and triggers that can't be hurt.
[RequireComponent(typeof(SpriteRenderer))]
public class ThrownWeapon : MonoBehaviour
{
    [Tooltip("Radius of the hit area, in units.")]
    [SerializeField, Min(0.02f)] private float hitRadius = 0.25f;

    [Tooltip("Seconds before it vanishes if it hasn't hit anything.")]
    [SerializeField, Min(0.1f)] private float lifetime = 1.2f;

    [Tooltip("Seconds it takes to fade out after hitting something.")]
    [SerializeField, Min(0.01f)] private float fadeTime = 0.08f;

    private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();

    private SpriteRenderer spriteRenderer;
    private ContactFilter2D filter;
    private HeroController thrower;
    private float damage;
    private Vector2 velocity;
    private float age;
    private float fadeAge = -1f;

    public static ThrownWeapon Throw(SubWeapon weapon, Vector2 position, int facing, HeroController thrower)
    {
        if (weapon == null || weapon.Projectile == null) return null;

        ThrownWeapon thrown = Instantiate(weapon.Projectile, position, Quaternion.identity);
        thrown.thrower = thrower;
        thrown.damage = weapon.Damage;
        thrown.velocity = new Vector2(facing * weapon.Speed, 0f);
        thrown.spriteRenderer.flipX = facing < 0;
        return thrown;
    }

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        filter = new ContactFilter2D { useTriggers = true };
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (fadeAge >= 0f)
        {
            fadeAge += dt;
            Color color = spriteRenderer.color;
            color.a = 1f - Mathf.Clamp01(fadeAge / fadeTime);
            spriteRenderer.color = color;
            if (fadeAge >= fadeTime) Destroy(gameObject);
            return;
        }

        age += dt;
        Vector2 step = velocity * dt;
        // Swept, so a fast throw can't skip through a thin enemy or wall between frames.
        if (HitAlong(step) || age >= lifetime)
        {
            fadeAge = 0f;
            return;
        }
        transform.position += (Vector3)step;
    }

    private bool HitAlong(Vector2 step)
    {
        float distance = step.magnitude;
        int count = Physics2D.CircleCast(transform.position, hitRadius, distance > 0f ? step / distance : Vector2.right, filter, hits, distance);
        hits.Sort((a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < count; i++)
        {
            Collider2D other = hits[i].collider;
            Rigidbody2D body = other.attachedRigidbody;
            if (thrower != null && body != null && body.gameObject == thrower.gameObject) continue;
            if (body != null && body.GetComponent<HeroController>() != null) continue;

            var target = other.GetComponentInParent<IDamageable>();
            // A secret wall that only breaks to a crouching attack is just stone to a thrown weapon.
            if (target is BreakableWall secret && secret.CrouchAttacksOnly) target = null;
            if (target != null && !(target is Health dead && dead.IsDead))
            {
                Strike(target, hits[i].point);
                transform.position = hits[i].centroid;
                return true;
            }

            if (other.isTrigger || OneWayPlatform.IsOneWay(other)) continue;
            if (body != null && body.bodyType != RigidbodyType2D.Static) continue;

            transform.position = hits[i].centroid;
            return true;
        }
        return false;
    }

    private void Strike(IDamageable target, Vector2 impact)
    {
        Vector2 from = thrower != null ? (Vector2)thrower.transform.position : (Vector2)transform.position - velocity;
        if (target is Health health)
            health.TakeFixedDamage(damage, from, impact);
        else if (target is IDamageableAt precise)
            precise.TakeDamage(Mathf.CeilToInt(damage), from, impact);
        else
            target.TakeDamage(Mathf.CeilToInt(damage), from);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.6f, 0.9f, 1f);
        Gizmos.DrawWireSphere(transform.position, hitRadius);
    }
}
