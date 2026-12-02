using System;
using UnityEngine;

public class Health : MonoBehaviour, IDamageable
{
    [SerializeField] private int maxHealth = 16;
    [SerializeField] private int defense;
    [SerializeField] private float invincibilityTime = 1.5f;

    public event Action<Vector2> Damaged;

    // Raised for every hit anywhere that actually does damage, with where the blow landed. Used for hit effects.
    public static event Action<Health, Vector2> AnyHit;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEvents()
    {
        AnyHit = null;
    }

    // A hit was stopped by Block Facing. Passes where it came from.
    public event Action<Vector2> Blocked;
    public event Action Died;
    public event Action<int, int> Changed;

    public int Current { get; private set; }
    public int Max => maxHealth;

    // Damage the last hit actually did, after defense. Set before Damaged is raised, so listeners can read it.
    public int LastDamage { get; private set; }
    public bool IsDead => Current <= 0;
    public bool IsInvincible => Time.time < invincibleUntil;
    public bool Invulnerable { get; set; }

    // While set to 1 or -1, hits coming from that side (right or left) are blocked; hits from behind still land.
    // 0 blocks nothing.
    public int BlockFacing { get; set; }

    public int Defense
    {
        get => defense;
        set => defense = Mathf.Max(0, value);
    }

    private float invincibleUntil;

    // The part of fixed damage below a whole point, kept until it adds up to one, e.g. 3.5 per hit deals 3, 4, 3, 4.
    private float fixedDamageCarry;

    private void Awake()
    {
        Current = maxHealth;
    }

    public void SetMaxHealth(int value, bool refill)
    {
        maxHealth = Mathf.Max(1, value);
        Current = refill ? maxHealth : Mathf.Min(Current, maxHealth);
        Changed?.Invoke(Current, maxHealth);
    }

    public void SetCurrent(int value)
    {
        Current = Mathf.Clamp(value, 1, maxHealth);
        Changed?.Invoke(Current, maxHealth);
    }

    public void TakeDamage(int amount, Vector2 sourcePosition) => TakeDamage(amount, sourcePosition, null);

    // impactPoint is where the blow lands, for the hit effect. Without one it's the edge of this body nearest the source.
    public void TakeDamage(int amount, Vector2 sourcePosition, Vector2? impactPoint)
    {
        if (amount <= 0 || IsDead || IsInvincible || Invulnerable) return;
        if (BlockFacing != 0 && (sourcePosition.x - transform.position.x) * BlockFacing >= 0f)
        {
            Blocked?.Invoke(sourcePosition);
            return;
        }

        int damage = Mathf.Max(1, amount - defense);
        LastDamage = damage;
        Current = Mathf.Max(Current - damage, 0);
        invincibleUntil = Time.time + invincibilityTime;

        Changed?.Invoke(Current, maxHealth);
        AnyHit?.Invoke(this, impactPoint ?? NearestPoint(sourcePosition));
        Damaged?.Invoke(sourcePosition);
        if (IsDead) Died?.Invoke();
    }

    // A hit that always does this much, e.g. a sub weapon: defense doesn't reduce it, and it lands even during the
    // short invincibility after another hit, so rapid throws all count. Fractions carry over to the next hit.
    public void TakeFixedDamage(float amount, Vector2 sourcePosition, Vector2? impactPoint)
    {
        if (amount <= 0f || IsDead || Invulnerable) return;
        if (BlockFacing != 0 && (sourcePosition.x - transform.position.x) * BlockFacing >= 0f)
        {
            Blocked?.Invoke(sourcePosition);
            return;
        }

        float total = amount + fixedDamageCarry;
        int damage = Mathf.FloorToInt(total + 0.0001f);
        fixedDamageCarry = total - damage;
        if (damage <= 0) return;

        LastDamage = damage;
        Current = Mathf.Max(Current - damage, 0);
        invincibleUntil = Mathf.Max(invincibleUntil, Time.time + invincibilityTime);

        Changed?.Invoke(Current, maxHealth);
        AnyHit?.Invoke(this, impactPoint ?? NearestPoint(sourcePosition));
        Damaged?.Invoke(sourcePosition);
        if (IsDead) Died?.Invoke();
    }

    private Vector2 NearestPoint(Vector2 source)
    {
        Collider2D body = null;
        foreach (Collider2D part in GetComponents<Collider2D>())
        {
            if (body == null || (!part.isTrigger && body.isTrigger)) body = part;
        }
        if (body == null) return transform.position;

        Vector2 point = body.ClosestPoint(source);
        return point == source ? (Vector2)body.bounds.center : point;
    }

    // The middle of where two areas overlap, e.g. an attack's hitbox and the body it struck.
    public static Vector2 OverlapCenter(Bounds a, Bounds b)
    {
        Vector2 min = Vector2.Max(a.min, b.min);
        Vector2 max = Vector2.Min(a.max, b.max);
        if (min.x > max.x || min.y > max.y) return b.ClosestPoint(a.center);
        return (min + max) / 2f;
    }

    public void Heal(int amount)
    {
        if (amount <= 0 || IsDead) return;

        Current = Mathf.Min(Current + amount, maxHealth);
        Changed?.Invoke(Current, maxHealth);
    }
}
