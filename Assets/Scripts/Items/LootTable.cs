using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

[CreateAssetMenu(menuName = "Items/Loot Table", fileName = "New Loot Table")]
public class LootTable : ScriptableObject
{
    public const string DefaultResourcePath = "EnemyLoot";

    [Serializable]
    public class Drop
    {
        [Tooltip("The pickup that drops.")]
        public ItemPickup pickup;

        [Tooltip("Chance this is the pickup that drops, once the enemy's own Drop Chance has passed, in percent.")]
        [Range(0f, 100f)] public float chance;
    }

    [Tooltip("What drops once an enemy's Drop Chance passes.")]
    [SerializeField] private List<Drop> drops = new List<Drop>();

    private static LootTable defaultTable;

    public static LootTable Default => defaultTable != null ? defaultTable : defaultTable = Resources.Load<LootTable>(DefaultResourcePath);

    public void Roll(Vector2 position)
    {
        float total = 0f;
        foreach (Drop drop in drops)
        {
            if (drop.pickup != null && drop.chance > 0f) total += drop.chance;
        }
        if (total <= 0f) return;

        float roll = Random.value * total;
        ItemPickup chosen = null;
        foreach (Drop drop in drops)
        {
            if (drop.pickup == null || drop.chance <= 0f) continue;

            chosen = drop.pickup;
            roll -= drop.chance;
            if (roll <= 0f) break;
        }

        if (chosen != null) ItemPickup.Spawn(chosen, position);
    }
}
