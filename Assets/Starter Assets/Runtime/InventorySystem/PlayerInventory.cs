using System.Collections.Generic;
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.UI;
#endif

namespace StarterAssets
{
    public class PlayerInventory : MonoBehaviour
    {
        [System.Serializable]
        public class Slot
        {
            public ItemData item;
            public int quantity;

            // Actual collected object, including its runtime state
            public GameObject instance;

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
        [SerializeField] private QuickbarSlotUI quickbarSlotUI;
        private StarterAssetsInputs _input;

        private GameObject equippedObject;
        public GameObject EquippedObject => equippedObject;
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

            if (quickbarSlotUI == null)
                quickbarSlotUI = GetComponent<QuickbarSlotUI>();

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
            if (_input.drop)
            {

                ItemData item = GetSelectedItem();

                if (item != null && item.itemId != "0")
                {
                    RemoveItem(item);
                }
            }
        }

        private void FixedUpdate()
        {

            // Mantém o comportamento de utilização contínua
            ItemData item = GetSelectedItem();
            
            if(item == null)
            {
                SelectSlot(0);
            }

            if (item != null && _input.use)
            {
                item.action.Use(gameObject, item);
            }

            
            if (item != null && item.itemId != "0" && equippedObject != null)
            {
                Rigidbody rb = equippedObject.GetComponent<Rigidbody>();

                if (rb != null)
                    rb.isKinematic = true;

                Collider col = equippedObject.GetComponent<Collider>();

                if (col != null)
                    col.enabled = false;
            }
        }

        public bool AddItem(ItemData item, int amount = 1, GameObject collectedObject = null)
        {
            if (item == null || amount <= 0)
                return false;

            // Objects with individual runtime state get their own slot.
            if (collectedObject != null)
            {
                if (amount != 1)
                    return false;

                int emptyIndex = FindEmptySlot();

                if (emptyIndex < 0)
                    return false;

                Slot slot = slots[emptyIndex];

                slot.item = item;
                slot.quantity = 1;
                slot.instance = collectedObject;

                collectedObject.transform.SetParent(transform);
                collectedObject.SetActive(false);

                SelectSlot(selectedSlot);
                return true;
            }

            // Normal stacking behaviour.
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
        public bool RemoveItem(ItemData item)
        {
            if (item == null)
                return false;

            Slot slot = slots[selectedSlot];

            if (slot.item != item || slot.quantity <= 0)
                return false;

            GameObject objectToDrop = slot.instance;

            // If this item was never instantiated, create it from its prefab.
            if (objectToDrop == null && item.prefab != null)
            {
                objectToDrop = Instantiate(item.prefab);
            }

            if (objectToDrop != null)
            {
                objectToDrop.transform.SetParent(null);

                objectToDrop.transform.position =
                    transform.position + transform.forward * 2f + Vector3.up * 0.5f;

                objectToDrop.SetActive(true);

                Rigidbody rb = objectToDrop.GetComponent<Rigidbody>();

                if (rb != null)
                    rb.isKinematic = false;

                Collider col = objectToDrop.GetComponent<Collider>();

                if (col != null)
                    col.enabled = true;
            }

            slot.item = null;
            slot.quantity = 0;
            slot.instance = null;

            equippedObject = null;

            SelectSlot(0);

            return true;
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

            // Store the previously equipped object.
            if (equippedObject != null)
            {
                equippedObject.SetActive(false);
                equippedObject.transform.SetParent(transform);

                equippedObject = null;
            }

            selectedSlot = index;

            Slot slot = slots[selectedSlot];
            ItemData item = slot.item;

            if (item == null || !item.canBeEquipped)
                return;

            if (itemHolder == null)
                return;

            // Retrieve the actual collected object.
            if (slot.instance != null)
            {
                equippedObject = slot.instance;
            }
            // Otherwise, create an instance from the original prefab.
            else if (item.prefab != null)
            {
                equippedObject = Instantiate(item.prefab);
                slot.instance = equippedObject;
            }

            if (equippedObject == null)
                return;

            equippedObject.transform.SetParent(itemHolder);

            equippedObject.transform.localPosition = Vector3.zero;
            equippedObject.transform.localRotation = itemHolder.transform.localRotation;

            equippedObject.SetActive(true);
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