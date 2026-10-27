
using UnityEngine;

namespace StarterAssets
{
    public class InventoryItem : MonoBehaviour
    {
        [SerializeField] private ItemData itemData;
        [SerializeField, Min(1)] private int quantity = 1;

        public ItemData ItemData => itemData;
        public int Quantity => quantity;

        public bool TryCollect(PlayerInventory inventory)
        {
            if (inventory == null || itemData == null)
                return false;

            if (!inventory.AddItem(itemData, quantity))
                return false;

            gameObject.SetActive(false);
            return true;
        }
    }
}
