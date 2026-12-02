using System;
using System.Collections.Generic;
using UnityEngine;

public class Inventory : MonoBehaviour
{
    [Tooltip("What the hero is carrying, by item Id and amount.")]
    [SerializeField] private List<ItemStack> items = new List<ItemStack>();

    [Tooltip("Euros the hero has, earned by selling items at a shop and spent buying there.")]
    [SerializeField, Min(0)] private int money;

    public event Action Changed;
    public event Action<ItemDefinition, int> ItemAdded;

    public IReadOnlyList<ItemStack> Items => items;
    public int Money => money;

    public int TotalValue
    {
        get
        {
            int total = 0;
            foreach (ItemStack stack in items)
            {
                ItemDefinition item = ItemDatabase.Find(stack.id);
                if (item != null) total += item.Value * stack.count;
            }
            return total;
        }
    }

    public int Count(ItemDefinition item)
    {
        return item == null ? 0 : Count(item.Id);
    }

    public int Count(string id)
    {
        ItemStack stack = Find(id);
        return stack != null ? stack.count : 0;
    }

    public void Add(ItemDefinition item, int amount = 1)
    {
        if (item == null || amount <= 0) return;
        if (string.IsNullOrEmpty(item.Id))
        {
            Debug.LogWarning($"{item.name} has no Id, so it can't go in the inventory.", item);
            return;
        }

        ItemStack stack = Find(item.Id);
        if (stack == null) items.Add(stack = new ItemStack { id = item.Id });
        stack.count += amount;

        ItemAdded?.Invoke(item, amount);
        Changed?.Invoke();
    }

    public bool Remove(ItemDefinition item, int amount = 1)
    {
        if (item == null || amount <= 0) return false;

        ItemStack stack = Find(item.Id);
        if (stack == null || stack.count < amount) return false;

        stack.count -= amount;
        if (stack.count == 0) items.Remove(stack);
        Changed?.Invoke();
        return true;
    }

    public void AddMoney(int amount)
    {
        if (amount <= 0) return;

        money += amount;
        Changed?.Invoke();
    }

    public bool TrySpendMoney(int amount)
    {
        if (amount < 0 || money < amount) return false;

        money -= amount;
        Changed?.Invoke();
        return true;
    }

    public InventorySaveData CaptureState()
    {
        var data = new InventorySaveData { money = money };
        foreach (ItemStack stack in items)
        {
            if (stack.count > 0) data.items.Add(new ItemStack { id = stack.id, count = stack.count });
        }
        return data;
    }

    // Unknown Ids are kept rather than dropped, so renaming or removing an item never silently empties a save.
    public void RestoreState(InventorySaveData data)
    {
        items.Clear();
        money = Mathf.Max(0, data?.money ?? 0);
        if (data?.items != null)
        {
            foreach (ItemStack saved in data.items)
            {
                if (saved == null || string.IsNullOrEmpty(saved.id) || saved.count <= 0) continue;

                ItemStack stack = Find(saved.id);
                if (stack == null) items.Add(new ItemStack { id = saved.id, count = saved.count });
                else stack.count += saved.count;
            }
        }
        Changed?.Invoke();
    }

    private ItemStack Find(string id)
    {
        foreach (ItemStack stack in items)
        {
            if (stack.id == id) return stack;
        }
        return null;
    }
}
