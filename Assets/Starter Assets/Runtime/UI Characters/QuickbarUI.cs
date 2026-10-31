
using UnityEngine;

namespace StarterAssets
{
    public class QuickbarUI : MonoBehaviour
    {
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private QuickbarSlotUI[] slotUIs;

        private void Start()
        {
            if (inventory == null)
                inventory = FindFirstObjectByType<PlayerInventory>();

            Refresh();
        }

        private void Update()
        {
            // Atualização simples para a primeira versão.
            // Mais tarde, podemos usar eventos para evitar
            // atualizar a interface todos os frames.
            Refresh();
        }

        private void Refresh()
        {
            if (inventory == null || slotUIs == null)
                return;

            for (int i = 0; i < slotUIs.Length; i++)
            {
                if (slotUIs[i] == null)
                    continue;

                PlayerInventory.Slot slot =
                    i < inventory.SlotCount
                        ? inventory.Slots[i]
                        : null;

                slotUIs[i].Refresh(
                    slot,
                    i == inventory.SelectedSlot
                );
            }
        }
    }
}