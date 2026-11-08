
using UnityEngine;
using UnityEngine.UI;
using TMPro;


namespace StarterAssets
{
public class QuickbarSlotUI : MonoBehaviour
{
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text quantityText;
    [SerializeField] private GameObject selectionHighlight;

    public void Refresh(PlayerInventory.Slot slot, bool selected)
    {
        bool hasItem = slot != null && !slot.IsEmpty;

        if (iconImage != null)
        {
            iconImage.enabled = hasItem;
            iconImage.sprite = hasItem ? slot.item.icon : null;
        }

        if (quantityText != null)
        {
            quantityText.text =
                hasItem && slot.quantity > 1
                    ? slot.quantity.ToString()
                    : "";
        }

        if (selectionHighlight != null)
            selectionHighlight.SetActive(selected);
    }
}
}