
using System.Collections.Generic;
using UnityEngine;

public class PlayerInventory : MonoBehaviour
{
    [System.Serializable]
    public class InventoryEntry
    {
        public ItemData item;
        public int quantity = 1;
    }

    [SerializeField] private List<InventoryEntry> items = new();

    public IReadOnlyList<InventoryEntry> Items => items;

    public bool AddItem(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0)
            return false;

        InventoryEntry existing = items.Find(
            entry => entry.item.itemId == item.itemId
        );

        if (existing != null)
        {
            int available = Mathf.Max(
                0, existing.item.maxStack - existing.quantity
            );

            if (available == 0)
                return false;

            int added = Mathf.Min(amount, available);
            existing.quantity += added;
            amount -= added;

            if (amount <= 0)
                return true;
        }

        if (amount > item.maxStack)
            return false;

        items.Add(new InventoryEntry
        {
            item = item,
            quantity = amount
        });

        return true;
    }

    public bool Contains(ItemData item)
    {
        return item != null &&
            items.Exists(entry => entry.item.itemId == item.itemId);
    }

    public bool RemoveItem(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0)
            return false;

        InventoryEntry entry = items.Find(
            e => e.item.itemId == item.itemId
        );

        if (entry == null || entry.quantity < amount)
            return false;

        entry.quantity -= amount;

        if (entry.quantity == 0)
            items.Remove(entry);

        return true;
    }
}
