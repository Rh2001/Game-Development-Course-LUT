using UnityEngine;

public interface IDamageable
{
    void TakeDamage(int amount, Vector2 sourcePosition);
}

// For damageable things that want to know exactly where a blow landed, e.g. to put the hit spark there.
// The hero's attacks call this version when a target has it.
public interface IDamageableAt : IDamageable
{
    void TakeDamage(int amount, Vector2 sourcePosition, Vector2 impactPoint);
}
