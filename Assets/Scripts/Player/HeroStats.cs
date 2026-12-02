using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum HeroAbility
{
    ChargeAttack,
    SpecialAttack,
    WaterSpecial,
    DoubleJump,
}

[RequireComponent(typeof(Health))]
public class HeroStats : MonoBehaviour
{
    [Header("Level")]
    [Tooltip("Level the hero starts a new game at.")]
    [SerializeField] private int startingLevel = 1;

    [Tooltip("Highest level the hero can reach.")]
    [SerializeField] private int maxLevel = 99;

    [Tooltip("Experience needed to go from level 1 to level 2.")]
    [SerializeField] private int baseExperience = 100;

    [Tooltip("How much harder each level gets.")]
    [SerializeField] private float experienceGrowth = 1.5f;

    [Header("Health")]
    [Tooltip("Max health at level 1.")]
    [SerializeField] private int baseHealth = 32;

    [Tooltip("Max health gained every level.")]
    [SerializeField] private int healthPerLevel = 4;

    [Header("Mana")]
    [Tooltip("Max mana at level 1.")]
    [SerializeField] private int baseMana = 30;

    [Tooltip("Max mana gained every level.")]
    [SerializeField] private int manaPerLevel = 3;

    [Tooltip("Mana regained per second over time.")]
    [SerializeField, Min(0f)] private float manaRegenPerSecond = 2f;

    [Tooltip("Seconds after spending mana before it starts coming back.")]
    [SerializeField, Min(0f)] private float manaRegenDelay = 1f;

    [Header("Attack")]
    [Tooltip("Damage the hero's attack deals at level 1, before the enemy's defense is subtracted.")]
    [SerializeField] private int baseAttack = 5;

    [Tooltip("Attack gained every level.")]
    [SerializeField] private int attackPerLevel = 1;

    [Header("Defense")]
    [Tooltip("Damage subtracted from every hit the hero takes at level 1.")]
    [SerializeField] private int baseDefense = 2;

    [Tooltip("Defense gained every level.")]
    [SerializeField] private int defensePerLevel = 1;

    [Header("Hearts")]
    [Tooltip("Hearts the hero starts a new game with.")]
    [SerializeField] private int startingHearts = 5;

    [Tooltip("Most hearts the hero can carry at the start of the game.")]
    [SerializeField, Min(0)] private int maxHearts = 50;

    [Header("Abilities")]
    [Tooltip("Abilities already unlocked when a new game starts.")]
    [SerializeField] private HeroAbility[] startingAbilities = Array.Empty<HeroAbility>();

    public event Action Changed;
    public event Action<int> LeveledUp;
    public event Action<HeroAbility> AbilityUnlocked;

    private readonly HashSet<HeroAbility> abilities = new HashSet<HeroAbility>();

    // Sub weapons bought at a shop, by Id, and the one the Special Item key throws. Kept in save files.
    private readonly List<string> subWeapons = new List<string>();
    private string equippedSubWeapon = "";

    public SubWeapon EquippedSubWeapon => SubWeapon.Find(equippedSubWeapon);
    public bool OwnsSubWeapon(SubWeapon weapon) => weapon != null && subWeapons.Contains(weapon.Id);
    public bool IsEquipped(SubWeapon weapon) => weapon != null && equippedSubWeapon == weapon.Id;

    // Adds the sub weapon (if it's new) and equips it.
    public void GainSubWeapon(SubWeapon weapon)
    {
        if (weapon == null || string.IsNullOrEmpty(weapon.Id)) return;
        if (!subWeapons.Contains(weapon.Id)) subWeapons.Add(weapon.Id);
        EquipSubWeapon(weapon);
    }

    public void EquipSubWeapon(SubWeapon weapon)
    {
        if (!OwnsSubWeapon(weapon) || equippedSubWeapon == weapon.Id) return;
        equippedSubWeapon = weapon.Id;
        Changed?.Invoke();
    }

    public int Level { get; private set; }
    public int Experience { get; private set; }
    public int Mana { get; private set; }
    public int Hearts { get; private set; }

    // Permanent increases from upgrade chests, on top of what the level gives. Kept in save files.
    public int BonusMaxHealth { get; private set; }
    public int BonusMaxHearts { get; private set; }

    public int ExperienceToNextLevel =>
        Level >= maxLevel ? 0 : Mathf.RoundToInt(baseExperience * Mathf.Pow(Level, experienceGrowth));

    public int MaxHealth => baseHealth + healthPerLevel * (Level - 1) + BonusMaxHealth;
    public int MaxMana => baseMana + manaPerLevel * (Level - 1);
    public int Attack => baseAttack + attackPerLevel * (Level - 1);
    public int Defense => baseDefense + defensePerLevel * (Level - 1);
    public int MaxHearts => maxHearts + BonusMaxHearts;
    public Health Health => health;

    private Health health;

    // Mana is whole points, so the fractions regained each frame build up here until they make a point.
    private float manaRegenProgress;
    private float lastManaSpentTime = float.NegativeInfinity;

    private void Awake()
    {
        health = GetComponent<Health>();

        Level = Mathf.Clamp(startingLevel, 1, maxLevel);
        Mana = MaxMana;
        Hearts = Mathf.Clamp(startingHearts, 0, MaxHearts);
        abilities.UnionWith(startingAbilities);

        health.SetMaxHealth(MaxHealth, true);
        health.Defense = Defense;
        health.Changed += OnHealthChanged;
    }

    private void OnDestroy()
    {
        if (health != null) health.Changed -= OnHealthChanged;
    }

    // Uses scaled time, so it stops while the game is paused or frozen.
    private void Update()
    {
        if (manaRegenPerSecond <= 0f || Mana >= MaxMana || health.Current <= 0
            || Time.time - lastManaSpentTime < manaRegenDelay)
        {
            manaRegenProgress = 0f;
            return;
        }

        manaRegenProgress += manaRegenPerSecond * Time.deltaTime;
        if (manaRegenProgress < 1f) return;

        int regained = Mathf.FloorToInt(manaRegenProgress);
        manaRegenProgress -= regained;
        Mana = Mathf.Min(Mana + regained, MaxMana);
        Changed?.Invoke();
    }

    public HeroSaveData CaptureState()
    {
        return new HeroSaveData
        {
            level = Level,
            experience = Experience,
            health = health.Current,
            mana = Mana,
            hearts = Hearts,
            bonusMaxHealth = BonusMaxHealth,
            bonusMaxHearts = BonusMaxHearts,
            abilities = abilities.Select(ability => ability.ToString()).ToList(),
            subWeapons = new List<string>(subWeapons),
            subWeapon = equippedSubWeapon,
        };
    }

    public void RestoreState(HeroSaveData data)
    {
        // Bonuses first, so the maximums below already include them.
        BonusMaxHealth = Mathf.Max(0, data.bonusMaxHealth);
        BonusMaxHearts = Mathf.Max(0, data.bonusMaxHearts);
        Level = Mathf.Clamp(data.level, 1, maxLevel);
        Experience = Mathf.Clamp(data.experience, 0, Mathf.Max(0, ExperienceToNextLevel - 1));
        Mana = Mathf.Clamp(data.mana, 0, MaxMana);
        Hearts = Mathf.Clamp(data.hearts, 0, MaxHearts);

        abilities.Clear();
        if (data.abilities != null)
        {
            foreach (string saved in data.abilities)
            {
                if (Enum.TryParse(saved, out HeroAbility ability)) abilities.Add(ability);
            }
        }

        subWeapons.Clear();
        if (data.subWeapons != null) subWeapons.AddRange(data.subWeapons.Where(id => !string.IsNullOrEmpty(id)).Distinct());
        equippedSubWeapon = data.subWeapon != null && subWeapons.Contains(data.subWeapon) ? data.subWeapon : "";

        health.SetMaxHealth(MaxHealth, false);
        health.SetCurrent(data.health);
        health.Defense = Defense;

        Changed?.Invoke();
    }

    public void AddExperience(int amount)
    {
        if (amount <= 0 || Level >= maxLevel) return;

        Experience += amount;
        while (Level < maxLevel && Experience >= ExperienceToNextLevel)
        {
            Experience -= ExperienceToNextLevel;
            LevelUp();
        }

        if (Level >= maxLevel) Experience = 0;
        Changed?.Invoke();
    }

    public bool HasAbility(HeroAbility ability)
    {
        return abilities.Contains(ability);
    }

    public void UnlockAbility(HeroAbility ability)
    {
        if (!abilities.Add(ability)) return;

        AbilityUnlocked?.Invoke(ability);
        Changed?.Invoke();
    }

    public bool TrySpendMana(int amount)
    {
        if (amount < 0 || Mana < amount) return false;

        Mana -= amount;
        lastManaSpentTime = Time.time;
        Changed?.Invoke();
        return true;
    }

    public void RestoreMana(int amount)
    {
        if (amount <= 0) return;

        Mana = Mathf.Min(Mana + amount, MaxMana);
        Changed?.Invoke();
    }

    public bool TrySpendHearts(int amount)
    {
        if (amount < 0 || Hearts < amount) return false;

        Hearts -= amount;
        Changed?.Invoke();
        return true;
    }

    public void AddHearts(int amount)
    {
        if (amount <= 0) return;

        Hearts = Mathf.Min(Hearts + amount, MaxHearts);
        Changed?.Invoke();
    }

    // Raises max health for good and refills health, like a Life Max Up.
    public void IncreaseMaxHealth(int amount)
    {
        if (amount <= 0) return;

        BonusMaxHealth += amount;
        health.SetMaxHealth(MaxHealth, true);
        Changed?.Invoke();
    }

    // Raises the most hearts the hero can carry for good, and adds that many hearts.
    public void IncreaseMaxHearts(int amount)
    {
        if (amount <= 0) return;

        BonusMaxHearts += amount;
        Hearts = Mathf.Min(Hearts + amount, MaxHearts);
        Changed?.Invoke();
    }

    private void LevelUp()
    {
        int healthGain = healthPerLevel;
        int manaGain = manaPerLevel;

        Level++;
        health.SetMaxHealth(MaxHealth, false);
        health.Heal(healthGain);
        health.Defense = Defense;
        Mana = Mathf.Min(Mana + manaGain, MaxMana);

        LeveledUp?.Invoke(Level);
    }

    private void OnHealthChanged(int current, int max)
    {
        Changed?.Invoke();
    }
}
