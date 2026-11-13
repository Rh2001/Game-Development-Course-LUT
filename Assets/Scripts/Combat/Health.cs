using System;
using UnityEngine;

public class Health : MonoBehaviour, IDamageable
{
    [SerializeField] private int maxHealth = 16;
    [SerializeField] private int defense;
    [SerializeField] private float invincibilityTime = 1.5f;

    public event Action<Vector2> Damaged;
    public event Action Died;
    public event Action<int, int> Changed;

    public int Current { get; private set; }
    public int Max => maxHealth;
    public bool IsDead => Current <= 0;
    public bool IsInvincible => Time.time < invincibleUntil;
    public bool Invulnerable { get; set; }

    public int Defense
    {
        get => defense;
        set => defense = Mathf.Max(0, value);
    }

    private float invincibleUntil;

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

    public void TakeDamage(int amount, Vector2 sourcePosition)
    {
        if (amount <= 0 || IsDead || IsInvincible || Invulnerable) return;

        int damage = Mathf.Max(1, amount - defense);
        Current = Mathf.Max(Current - damage, 0);
        invincibleUntil = Time.time + invincibilityTime;

        Changed?.Invoke(Current, maxHealth);
        Damaged?.Invoke(sourcePosition);
        if (IsDead) Died?.Invoke();
    }

    public void Heal(int amount)
    {
        if (amount <= 0 || IsDead) return;

        Current = Mathf.Min(Current + amount, maxHealth);
        Changed?.Invoke(Current, maxHealth);
    }
}
