using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Items/Item Database", fileName = "ItemDatabase")]
public class ItemDatabase : ScriptableObject
{
    public const string ResourcePath = "ItemDatabase";

    [Tooltip("Every item in the game. Saved inventories are matched back to these by Id, so an item missing from this list has no value or icon when loaded.")]
    [SerializeField] private List<ItemDefinition> items = new List<ItemDefinition>();

    private static ItemDatabase instance;

    public static ItemDatabase Instance => instance != null ? instance : instance = Resources.Load<ItemDatabase>(ResourcePath);

    public IReadOnlyList<ItemDefinition> Items => items;

    public static ItemDefinition Find(string id)
    {
        ItemDatabase database = Instance;
        if (database == null || string.IsNullOrEmpty(id)) return null;

        foreach (ItemDefinition item in database.items)
        {
            if (item != null && item.Id == id) return item;
        }
        return null;
    }
}
