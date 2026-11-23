using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum HeroAbility
{
    ChargeAttack,
    SpecialAttack,
    WaterSpecial,
}

[RequireComponent(typeof(Health))]
public class HeroStats : MonoBehaviour
{
    [Header("Level")]
    [Tooltip("Level the hero starts a new game at. A loaded save overrides this.")]
    [SerializeField] private int startingLevel = 1;

    [Tooltip("Highest level the hero can reach. Experience stops counting once this is reached.")]
    [SerializeField] private int maxLevel = 99;

    [Tooltip("Experience needed to go from level 1 to level 2. Every later level is scaled from this number.")]
    [SerializeField] private int baseExperience = 100;

    [Tooltip("How much harder each level gets. Experience needed = Base Experience × level ^ this. 1 = the same every level, 1.5 = gently steeper, 2 = much steeper.")]
    [SerializeField] private float experienceGrowth = 1.5f;

    [Header("Health")]
    [Tooltip("Max health at level 1.")]
    [SerializeField] private int baseHealth = 32;

    [Tooltip("Max health gained every level. Current health also goes up by this amount on level up.")]
    [SerializeField] private int healthPerLevel = 4;

    [Header("Mana")]
    [Tooltip("Max mana at level 1.")]
    [SerializeField] private int baseMana = 30;

    [Tooltip("Max mana gained every level. Current mana also goes up by this amount on level up.")]
    [SerializeField] private int manaPerLevel = 3;

    [Header("Attack")]
    [Tooltip("Damage the hero's attack deals at level 1, before the enemy's defense is subtracted.")]
    [SerializeField] private int baseAttack = 5;

    [Tooltip("Attack gained every level.")]
    [SerializeField] private int attackPerLevel = 1;

    [Header("Defense")]
    [Tooltip("Damage subtracted from every hit the hero takes at level 1. A hit always deals at least 1 damage.")]
    [SerializeField] private int baseDefense = 2;

    [Tooltip("Defense gained every level.")]
    [SerializeField] private int defensePerLevel = 1;

    [Header("Hearts")]
    [Tooltip("Hearts the hero starts a new game with. Hearts are spent on special items and don't change with level.")]
    [SerializeField] private int startingHearts = 5;

    [Tooltip("Most hearts the hero can carry. Extra pickups past this are wasted.")]
    [SerializeField] private int maxHearts = 99;

    [Header("Abilities")]
    [Tooltip("Abilities already unlocked when a new game starts. Leave empty for normal play; add abilities here to test them. A loaded save overrides this.")]
    [SerializeField] private HeroAbility[] startingAbilities = Array.Empty<HeroAbility>();

    public event Action Changed;
    public event Action<int> LeveledUp;
    public event Action<HeroAbility> AbilityUnlocked;

    private readonly HashSet<HeroAbility> abilities = new HashSet<HeroAbility>();

    public int Level { get; private set; }
    public int Experience { get; private set; }
    public int Mana { get; private set; }
    public int Hearts { get; private set; }

    public int ExperienceToNextLevel =>
        Level >= maxLevel ? 0 : Mathf.RoundToInt(baseExperience * Mathf.Pow(Level, experienceGrowth));

    public int MaxHealth => baseHealth + healthPerLevel * (Level - 1);
    public int MaxMana => baseMana + manaPerLevel * (Level - 1);
    public int Attack => baseAttack + attackPerLevel * (Level - 1);
    public int Defense => baseDefense + defensePerLevel * (Level - 1);
    public int MaxHearts => maxHearts;
    public Health Health => health;

    private Health health;

    private void Awake()
    {
        health = GetComponent<Health>();

        Level = Mathf.Clamp(startingLevel, 1, maxLevel);
        Mana = MaxMana;
        Hearts = Mathf.Clamp(startingHearts, 0, maxHearts);
        abilities.UnionWith(startingAbilities);

        health.SetMaxHealth(MaxHealth, true);
        health.Defense = Defense;
        health.Changed += OnHealthChanged;
    }

    private void OnDestroy()
    {
        if (health != null) health.Changed -= OnHealthChanged;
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
            abilities = abilities.Select(ability => ability.ToString()).ToList(),
        };
    }

    public void RestoreState(HeroSaveData data)
    {
        Level = Mathf.Clamp(data.level, 1, maxLevel);
        Experience = Mathf.Clamp(data.experience, 0, Mathf.Max(0, ExperienceToNextLevel - 1));
        Mana = Mathf.Clamp(data.mana, 0, MaxMana);
        Hearts = Mathf.Clamp(data.hearts, 0, maxHearts);

        abilities.Clear();
        if (data.abilities != null)
        {
            foreach (string saved in data.abilities)
            {
                if (Enum.TryParse(saved, out HeroAbility ability)) abilities.Add(ability);
            }
        }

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

        Hearts = Mathf.Min(Hearts + amount, maxHearts);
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
