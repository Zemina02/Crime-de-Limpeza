/* 
using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    public class PlayerInventory : MonoBehaviour
    {
        [System.Serializable]
        public class InventoryEntry
        {
            public ItemData item;
            public int quantity = 1;
        }

        [SerializeField] private ItemData hands;

        [SerializeField] private List<InventoryEntry> items = new();

        public IReadOnlyList<InventoryEntry> Items => items;

        private void Start()
        {
            items.Add(new InventoryEntry
            {
               item = hands,
               quantity = 1 
            });
            
        }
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
} */


using System.Collections.Generic;
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StarterAssets{
public class PlayerInventory : MonoBehaviour
{
    [System.Serializable]
    public class Slot
    {
        public ItemData item;
        public int quantity;

        public bool IsEmpty => item == null;
    }

    [Header("Inventário")]
    [SerializeField, Min(1)] private int slotCount = 2;
    [SerializeField] private List<Slot> slots = new List<Slot>();

    [Header("Equipamento")]
    [SerializeField] private Transform itemHolder;
    [SerializeField] private ItemData startingItem;

    [Header("Referências existentes")]
    [SerializeField] private PlayerInteraction playerInteraction;
	private StarterAssetsInputs _input;

    private GameObject equippedObject;
    private int selectedSlot = 0;

    public IReadOnlyList<Slot> Slots => slots;
    public int SelectedSlot => selectedSlot;
    public int SlotCount => slots.Count;

    private void Awake()
    {

        if (playerInteraction == null)
            playerInteraction = GetComponent<PlayerInteraction>();

        if (_input == null)
            _input = GetComponent<StarterAssetsInputs>();

        // Criar os slots vazios.
        slots.Clear();

        for (int i = 0; i < slotCount; i++)
            slots.Add(new Slot());
    }

    private void Start()
    {
        if (startingItem != null)
            AddItem(startingItem);

        SelectSlot(0);
    }

    private void Update()
    {
        HandleSlotInput();
        if (_input.interact)
        {
            playerInteraction.HandleInteract();
            
        }
    }

    private void FixedUpdate()
    {

        // Mantém o comportamento de utilização contínua
        ItemData item = GetSelectedItem();

        if (item != null && _input.use){
            item.action.Use(gameObject);
            }
    }

    public bool AddItem(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0)
            return false;

        // Primeiro, preencher pilhas que já existem.
        if (item.maxStack > 1)
        {
            for (int i = 0; i < slots.Count && amount > 0; i++)
            {
                Slot slot = slots[i];

                if (slot.item != item)
                    continue;

                int available = item.maxStack - slot.quantity;
                int added = Mathf.Min(available, amount);

                slot.quantity += added;
                amount -= added;
            }
        }

        // Depois, ocupar slots vazios.
        while (amount > 0)
        {
            int emptyIndex = FindEmptySlot();

            if (emptyIndex < 0)
                return false;

            int added = Mathf.Min(amount, item.maxStack);

            slots[emptyIndex].item = item;
            slots[emptyIndex].quantity = added;

            amount -= added;
        }

        SelectSlot(selectedSlot);
        return true;
    }

    public bool RemoveItem(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0)
            return false;

        int total = 0;

        foreach (Slot slot in slots)
        {
            if (slot.item == item)
                total += slot.quantity;
        }

        if (total < amount)
            return false;

        for (int i = slots.Count - 1; i >= 0 && amount > 0; i--)
        {
            Slot slot = slots[i];

            if (slot.item != item)
                continue;

            int removed = Mathf.Min(slot.quantity, amount);

            slot.quantity -= removed;
            amount -= removed;

            if (slot.quantity <= 0)
            {
                slot.item = null;
                slot.quantity = 0;
            }
        }

        SelectSlot(selectedSlot);
        return true;
    }

    public bool Contains(ItemData item)
    {
        if (item == null)
            return false;

        foreach (Slot slot in slots)
        {
            if (slot.item == item && slot.quantity > 0)
                return true;
        }

        return false;
    }

    public ItemData GetSelectedItem()
    {
        if (selectedSlot < 0 || selectedSlot >= slots.Count)
            return null;

        return slots[selectedSlot].item;
    }

    public void SelectSlot(int index)
    {
        if (index < 0 || index >= slots.Count)
            return;

        selectedSlot = index;

        // Destruir o modelo anteriormente equipado.
        if (equippedObject != null)
        {
            Destroy(equippedObject);
            equippedObject = null;
        }

        ItemData item = GetSelectedItem();

        if (item == null || !item.canBeEquipped)
            return;

        if (item.heldPrefab != null && itemHolder != null)
        {
            equippedObject = Instantiate(item.heldPrefab, itemHolder);
            equippedObject.transform.localPosition = Vector3.zero;
            equippedObject.transform.localRotation = itemHolder.transform.rotation;
        }
    }

    private int FindEmptySlot()
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].IsEmpty)
                return i;
        }

        return -1;
    }

    private void HandleSlotInput()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && _input != null)
        {
            if (_input.slot1)
                SelectSlot(0);
            if (_input.slot2)
                SelectSlot(1);

        }
#else
//idk susgestoes do chatputa maradas, nao faz nada resumidamente ... unlesss 
        if (Input.GetKeyDown(KeyCode.Alpha1)) SelectSlot(0);
        if (Input.GetKeyDown(KeyCode.Alpha2)) SelectSlot(1);
        if (Input.GetKeyDown(KeyCode.Alpha3)) SelectSlot(2);
        if (Input.GetKeyDown(KeyCode.Alpha4)) SelectSlot(3);
        if (Input.GetKeyDown(KeyCode.Alpha5)) SelectSlot(4);

        float scroll = Input.mouseScrollDelta.y;

        if (scroll > 0)
            SelectSlot((selectedSlot - 1 + slots.Count) % slots.Count);
        else if (scroll < 0)
            SelectSlot((selectedSlot + 1) % slots.Count);
#endif
    }
}
}